using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public sealed partial class FinalBossPhaseThreeController
    {
        public enum MobilePattern { None, DashRain, GrabThrow, TentacleCombo, HomingSwarm, Reflection, CellBombs }
        private float collapseDuration;
        private float patternRecovery;
        private bool attacking;
        private bool reflectingAppearance;
        private float chargeEnd, chargeDuration;
        private Transform effectRoot;
        private bool collapseStarted;
        private float collapseElapsed, nextBoundaryHit, nextTimerUpdate;
        private float nextImpactAccent;
        private Rect safeArea;
        private LineRenderer boundaryVisual;
        private Material boundaryMaterial;
        private readonly FinalBossTelegraph[] collapsedFloor = new FinalBossTelegraph[4];
        private FinalBossNeuralVfx neuralBoundary;
        private readonly List<FinalBossTelegraph> playerDangerWarnings = new List<FinalBossTelegraph>();
        private LineRenderer playerFootprint;
        private LineRenderer playerFootprintLink;
        private LineRenderer playerDangerBadge;
        private PlayerController grabbedPlayer;
        private Vector3 grabSafePosition;
        private string patternLabel = "CORE EXPOSED", patternHint = "ATTACK THE MOVING CORE";
        private static readonly Color WarningColor = new Color(1f, .12f, .24f, .48f);
        private static readonly Color ImpactColor = new Color(.35f, .9f, 1f, .6f);
        public MobilePattern CurrentMobilePattern { get; private set; }
        public bool IsTimeAttack => collapseStarted;
        public float TimeRemaining => Mathf.Max(0f, collapseDuration - collapseElapsed);
        private Transform EffectRoot => effectRoot;
        private FinalBossPhaseTwoController Owner => GetComponent<FinalBossPhaseTwoController>();

        private IEnumerator PatternLoop()
        {
            yield return new WaitForSeconds(1f);
            var bag = new List<MobilePattern>();
            MobilePattern previous = MobilePattern.None;
            while (IsActive)
            {
                if (bag.Count == 0)
                {
                    for (int i = 1; i <= 6; i++) bag.Add((MobilePattern)i);
                    for (int i = bag.Count - 1; i > 0; i--)
                    {
                        int j = Random.Range(0, i + 1);
                        MobilePattern swap = bag[i]; bag[i] = bag[j]; bag[j] = swap;
                    }
                    if (bag[0] == previous) { MobilePattern swap = bag[0]; bag[0] = bag[1]; bag[1] = swap; }
                }
                CurrentMobilePattern = bag[0]; bag.RemoveAt(0); previous = CurrentMobilePattern;
                attacking = true;
                switch (CurrentMobilePattern)
                {
                    case MobilePattern.DashRain: yield return DashRain(); break;
                    case MobilePattern.GrabThrow: yield return GrabThrow(); break;
                    case MobilePattern.TentacleCombo: yield return TentacleCombo(); break;
                    case MobilePattern.HomingSwarm: yield return HomingSwarm(); break;
                    case MobilePattern.Reflection: yield return Reflection(); break;
                    case MobilePattern.CellBombs: yield return CellBombs(); break;
                }
                // Prevent unavoidable overlaps with the next grab or tentacle combo.
                while (IsActive && FinalBossHomingProjectile.ActiveCount > 0) yield return null;
                attacking = false;
                CurrentMobilePattern = MobilePattern.None;
                Announce("CORE EXPOSED", "ATTACK NOW / KEEP YOUR DISTANCE");
                yield return new WaitForSeconds(collapseStarted ? 1.1f : patternRecovery);
            }
        }

        private void Announce(string label, string hint)
        {
            patternLabel = label; patternHint = hint;
            Owner?.SetMobilePattern(label, TimerHint(), 2f);
        }

        private string TimerHint() => collapseStarted
            ? $"{(TimeRemaining > 0f ? Mathf.CeilToInt(TimeRemaining) + "s" : "OVERTIME")}  /  {patternHint}"
            : patternHint;

        private WaitForSeconds Windup(float seconds)
        {
            chargeDuration = seconds; chargeEnd = Time.time + seconds;
            return new WaitForSeconds(seconds);
        }

        private Vector3 PlayerPosition => PlayerController.Instance != null ? PlayerController.Instance.transform.position : Position;
        private static Vector3 Flat(Vector3 value) { value.y = 0f; return value; }
        private Vector3 DirectionToPlayer() => Flat(PlayerPosition - Position).sqrMagnitude > .001f
            ? Flat(PlayerPosition - Position).normalized : Vector3.back;
        private Vector3 Floor(Vector3 value) { value.y = GroundHeight(value) + .06f; return value; }

        private void PoseTentacle(FinalBossTentacleVisual limb, Vector3 origin, Vector3 direction,
            float reach, float width, float curl, float energy, float alpha = 1f)
        {
            if (limb == null) return;
            limb.Pose(origin + Vector3.up * 1.9f, Floor(origin + direction * reach) + Vector3.up * .6f,
                width, curl, energy, alpha);
        }

        private IEnumerator PrepareTentacle(FinalBossTentacleVisual limb, Vector3 origin,
            Vector3 direction, float width, float seconds)
        {
            Windup(seconds);
            for (float elapsed = 0f; elapsed < seconds; elapsed += Time.deltaTime)
            {
                float t = Mathf.Clamp01(elapsed / seconds);
                PoseTentacle(limb, origin, direction, Mathf.Lerp(2.8f, 1.4f, t), width,
                    Mathf.Lerp(1.2f, 2f, t), t * .65f, Mathf.Min(1f, t * 5f));
                yield return null;
            }
        }
        private FinalBossTelegraph Circle(Vector3 center, float radius, float duration)
        {
            var warning = FinalBossTelegraph.CreateCircle(EffectRoot, Floor(center), radius, duration + .15f, WarningColor);
            warning.UseNeuralStyle(duration);
            return warning;
        }
        private FinalBossTelegraph Lane(Vector3 origin, Vector3 direction, float length, float width, float duration)
        {
            var warning = FinalBossTelegraph.CreateRectangle(EffectRoot, Floor(origin + direction * length * .5f),
                new Vector2(width, length), duration + .15f, WarningColor);
            warning.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            warning.UseNeuralStyle(duration);
            return warning;
        }

        private void UpdatePlayerDangerCue()
        {
            var player = PlayerController.Instance;
            if (playerDangerWarnings.Count == 0 || player == null || player.IsDead)
            {
                if (playerFootprint != null) playerFootprint.transform.parent.gameObject.SetActive(false);
                return;
            }

            Vector3 playerPosition = player.transform.position;
            bool inDanger = false;
            foreach (FinalBossTelegraph warning in playerDangerWarnings)
            {
                if (warning != null && warning.ContainsGroundPoint(playerPosition))
                {
                    inDanger = true;
                    break;
                }
            }

            if (playerFootprint == null)
            {
                var cue = new GameObject("PhaseIII_PlayerDangerCue");
                cue.transform.SetParent(EffectRoot, false);
                playerFootprint = CreateCueDiamond(cue.transform, "Footprint", .16f, .13f);
                playerFootprintLink = FinalBossNeuralVfx.CreateLine(cue.transform, "FootprintLink", .045f, 5066);
                playerFootprintLink.positionCount = 2;
                playerDangerBadge = CreateCueDiamond(cue.transform, "DangerBadge", .10f, .14f);
            }

            playerFootprint.transform.parent.gameObject.SetActive(true);
            Vector3 ground = Floor(playerPosition) + Vector3.up * .025f;
            playerFootprint.transform.position = ground;
            playerFootprint.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Color tint = inDanger ? new Color(1f, .65f, .18f, 1f) : new Color(.5f, .92f, 1f, .9f);
            playerFootprint.startColor = playerFootprint.endColor = tint;

            SpriteRenderer artwork = player.AuthoredSpriteRenderer;
            Camera camera = DontStarveCamera.GetActiveCamera();
            bool canShowSpriteCue = artwork != null && artwork.enabled && camera != null;
            playerFootprintLink.enabled = canShowSpriteCue;
            playerDangerBadge.enabled = canShowSpriteCue;
            if (!canShowSpriteCue) return;

            Vector3 viewUp = camera.transform.up;
            Bounds bounds = artwork.bounds;
            float verticalExtent = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(viewUp.x), Mathf.Abs(viewUp.y), Mathf.Abs(viewUp.z)));
            Vector3 visualFoot = bounds.center - viewUp * (verticalExtent * .55f);
            playerFootprintLink.SetPosition(0, ground);
            playerFootprintLink.SetPosition(1, visualFoot);
            tint.a = inDanger ? .72f : .54f;
            playerFootprintLink.startColor = playerFootprintLink.endColor = tint;
            Vector3 viewRight = camera.transform.right;
            float horizontalExtent = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(viewRight.x), Mathf.Abs(viewRight.y), Mathf.Abs(viewRight.z)));
            playerDangerBadge.transform.SetPositionAndRotation(bounds.center + viewRight * (horizontalExtent + .18f), camera.transform.rotation);
            if (playerDangerBadge.loop != inDanger)
            {
                playerDangerBadge.loop = inDanger;
                if (inDanger)
                {
                    SetCueDiamond(playerDangerBadge, .10f, .14f);
                }
                else
                {
                    playerDangerBadge.positionCount = 2;
                    playerDangerBadge.SetPosition(0, Vector3.left * .10f);
                    playerDangerBadge.SetPosition(1, Vector3.right * .10f);
                }
            }
            playerDangerBadge.startColor = playerDangerBadge.endColor = inDanger
                ? new Color(1f, .72f, .2f, 1f)
                : new Color(.5f, .92f, 1f, .9f);
        }

        private static LineRenderer CreateCueDiamond(Transform parent, string name, float width, float height)
        {
            var line = FinalBossNeuralVfx.CreateLine(parent, name, .075f, 5067);
            line.useWorldSpace = false;
            line.loop = true;
            SetCueDiamond(line, width, height);
            return line;
        }

        private static void SetCueDiamond(LineRenderer line, float width, float height)
        {
            line.positionCount = 4;
            line.SetPosition(0, Vector3.up * height);
            line.SetPosition(1, Vector3.right * width);
            line.SetPosition(2, Vector3.down * height);
            line.SetPosition(3, Vector3.left * width);
        }

        private readonly struct DashLane
        {
            public readonly Vector3 Origin;
            public readonly Vector3 Direction;
            public readonly float MaxLength;
            public readonly float FullWidth;

            public DashLane(Vector3 origin, Vector3 direction, float maxLength, float fullWidth)
            {
                Origin = origin;
                Direction = direction;
                MaxLength = maxLength;
                FullWidth = fullWidth;
            }

            public bool ContainsTraversedPoint(Vector3 point, Vector3 before, Vector3 after)
            {
                float start = Mathf.Max(0f, Vector3.Dot(before - Origin, Direction));
                float end = Mathf.Min(MaxLength, Vector3.Dot(after - Origin, Direction));
                // Preserve the inclusive lateral edge after subtracting world-space positions.
                const float lateralRoundingTolerance = .00001f;
                return InLane(point, Origin, Direction, start, end, FullWidth * .5f + lateralRoundingTolerance);
            }
        }

        private IEnumerator DashRain()
        {
            Announce("NEURAL RUSH", "LEAVE THE DASH LANE / WATCH THE SKY");
            var lane = new DashLane(Position, DirectionToPlayer(), 12f, 3.2f);
            const float windup = 1.15f, dashDuration = .55f;
            var warning = Lane(lane.Origin, lane.Direction, lane.MaxLength, lane.FullWidth, windup);
            playerDangerWarnings.Add(warning);
            yield return Windup(windup);
            playerDangerWarnings.Remove(warning);
            warning.Dismiss();
            AudioManager.Instance?.PlaySFX("IntestineBossImpact", .7f);
            bool hit = false;
            float nextEcho = 0f;
            bodyLean = -Mathf.Sign(Vector3.Dot(lane.Direction, Vector3.right)) * 12f;
            for (float elapsed = 0f; elapsed < dashDuration;)
            {
                float deltaTime = Time.deltaTime;
                if (Time.timeScale <= 0f || deltaTime <= 0f)
                {
                    yield return null;
                    continue;
                }

                float nextElapsed = Mathf.Min(elapsed + deltaTime, dashDuration);
                float distance = lane.MaxLength * (nextElapsed / dashDuration);
                Vector3 destination = lane.Origin + lane.Direction * distance;
                Vector3 before = Position;
                if (!TryMove(before, Flat(destination - before))) break;
                if (elapsed >= nextEcho)
                {
                    StartCoroutine(DashEcho());
                    nextEcho = elapsed + .075f;
                }

                PlayerController player = PlayerController.Instance;
                if (!hit && player != null && lane.ContainsTraversedPoint(player.transform.position, before, Position))
                {
                    hit = true;
                    player.TakeDamage(FinalBossArena.CreateDamage(arena.Balance.phaseThree.dashDamage, "phase3/dash"));
                }
                elapsed = nextElapsed;
                yield return null;
            }
            // The final movement frame can yield just as the pause menu opens.
            while (Time.timeScale <= 0f) yield return null;
            bodyLean = 0f;
            DontStarveCamera.Instance?.AddCombatImpulse(.2f, .18f);
            for (int wave = 0; wave < 3; wave++)
            {
                Vector3 target = PlayerPosition;
                for (int i = 0; i < 7; i++)
                {
                    float angle = i * Mathf.PI * 2f / 7f + wave * .35f;
                    Vector3 point = i == 0 ? target : target + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (3f + wave);
                    StartCoroutine(FallingCell(point, 1.35f, 1f, false));
                }
                yield return new WaitForSeconds(.65f);
            }
            yield return new WaitForSeconds(1.8f);
        }

        private IEnumerator GrabThrow()
        {
            Announce("SYNAPTIC GRASP", "STEP OUT OF THE NARROW CLAW LANE");
            Vector3 origin = Position, direction = DirectionToPlayer();
            var warning = Lane(origin, direction, 9f, 2.4f, 1.3f);
            FinalBossTentacleVisual claw = FinalBossTentacleVisual.Create(EffectRoot);
            yield return PrepareTentacle(claw, origin, direction, 2.1f, 1.3f);
            warning.Dismiss();
            PlayMeleeAnimation(.65f);
            bool attempted = false;
            for (float t = 0f; t < .3f; t += Time.deltaTime)
            {
                float length = Mathf.Lerp(1.4f, 9f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / .22f), 3f));
                PoseTentacle(claw, origin, direction, length, 2.1f, .3f, 1f);
                PlayerController player = PlayerController.Instance;
                if (!attempted && player != null && InLane(player.transform.position, origin, direction, length, 1.2f))
                {
                    attempted = true;
                    if (player.BeginBossDisplacement())
                    { grabbedPlayer = player; grabSafePosition = player.transform.position; break; }
                }
                yield return null;
            }
            if (grabbedPlayer != null)
            {
                Announce("CAUGHT", "THE CLAW IS THROWING YOU BACK");
                PlayMeleeAnimation(.95f);
                Vector3 start = grabSafePosition;
                for (float t = 0f; t < .3f && grabbedPlayer != null && !grabbedPlayer.IsDead; t += Time.deltaTime)
                {
                    Vector3 held = start + Vector3.up * (Mathf.Sin(t / .3f * Mathf.PI * .5f) * 2f);
                    grabbedPlayer.SetBossDisplacementPosition(held);
                    claw.Pose(origin + Vector3.up * 1.9f, held + Vector3.up * .5f, 2.1f, 1f, 1f);
                    yield return null;
                }
                Vector3 landing = start;
                for (float d = .4f; d <= 7f; d += .4f)
                {
                    Vector3 next = start + direction * d;
                    if (!arena.CanTraverse(landing, next, new Vector2(.7f, .5f))
                        || !CanCrossBoundary(landing, next, new Vector2(.7f, .5f))) break;
                    landing = next;
                }
                var landingWarning = Circle(landing, 1.5f, .7f);
                for (float t = 0f; t < .65f && grabbedPlayer != null && !grabbedPlayer.IsDead; t += Time.deltaTime)
                {
                    float n = Mathf.Clamp01(t / .65f);
                    Vector3 pos = Vector3.Lerp(start, landing, n);
                    pos.y = GroundHeight(pos) + Mathf.Lerp(2f, 0f, n) + Mathf.Sin(n * Mathf.PI) * 2f;
                    grabbedPlayer.SetBossDisplacementPosition(pos);
                    PoseTentacle(claw, origin, direction, Mathf.Lerp(Flat(start - origin).magnitude, 1f, Mathf.SmoothStep(0f, 1f, n)),
                        2.1f, Mathf.Sin(n * Mathf.PI) * -1.2f, 1f - n, 1f - n);
                    yield return null;
                }
                landingWarning.Dismiss();
                if (grabbedPlayer != null && !grabbedPlayer.IsDead)
                {
                    landing.y = GroundHeight(landing);
                    grabbedPlayer.SetBossDisplacementPosition(landing);
                    grabSafePosition = landing;
                    grabbedPlayer.TakeDamage(FinalBossArena.CreateDamage(arena.Balance.phaseThree.grabDamage, "phase3/grab"));
                    Impact(landing, 1.5f);
                }
                ReleaseGrab();
            }
            else
            {
                for (float t = 0f; t < .35f; t += Time.deltaTime)
                {
                    float n = t / .35f;
                    PoseTentacle(claw, origin, direction, Mathf.Lerp(9f, .7f, Mathf.SmoothStep(0f, 1f, n)), 2.1f, n, .5f, 1f - n);
                    yield return null;
                }
            }
            if (claw != null) Destroy(claw.gameObject);
        }

        private void ReleaseGrab()
        {
            if (grabbedPlayer == null) return;
            // Coroutine cancellation must never leave an airborne, input-locked player behind.
            Vector3 position = grabSafePosition; position.y = GroundHeight(position);
            grabbedPlayer.SetBossDisplacementPosition(position);
            grabbedPlayer.EndBossDisplacement();
            grabbedPlayer = null;
        }

        private IEnumerator TentacleCombo()
        {
            Announce("TENTACLE I / PIERCE", "SIDESTEP THE STRAIGHT THRUST");
            yield return Thrust(DirectionToPlayer(), 11f, 2.4f, .95f);
            yield return new WaitForSeconds(.35f);
            Announce("TENTACLE II / SPLIT", "MOVE INTO THE GAPS BETWEEN THE CLAWS");
            Vector3 direction = DirectionToPlayer(), origin = Position;
            var warnings = new List<FinalBossTelegraph>();
            var directions = new List<Vector3>();
            var limbs = new List<FinalBossTentacleVisual>();
            for (int i = -2; i <= 2; i++)
            {
                Vector3 dir = Quaternion.AngleAxis(i * 27f, Vector3.up) * direction;
                directions.Add(dir); warnings.Add(Lane(origin, dir, 9f, 1.6f, 1f));
                limbs.Add(FinalBossTentacleVisual.Create(EffectRoot));
            }
            Windup(1f);
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                for (int i = 0; i < limbs.Count; i++)
                    PoseTentacle(limbs[i], origin, directions[i], Mathf.Lerp(2.8f, 1.4f, t), 1.6f,
                        (i - 2) * .45f, t * .65f, Mathf.Min(1f, t * 5f));
                yield return null;
            }
            foreach (var warning in warnings) warning.Dismiss();
            for (int i = 0; i < directions.Count; i++) StartCoroutine(AnimateThrust(origin, directions[i], 9f, 1.6f, limbs[i]));
            yield return new WaitForSeconds(.75f);
            Announce("TENTACLE III / REAP", "GET OUTSIDE THE CIRCULAR SWEEP");
            origin = Position;
            var circle = Circle(origin, 7.5f, 1.2f);
            FinalBossTentacleVisual sweep = FinalBossTentacleVisual.Create(EffectRoot);
            yield return PrepareTentacle(sweep, origin, Vector3.right, 1.8f, 1.2f);
            circle.Dismiss();
            PlayMeleeAnimation(.85f);
            var wake = FinalBossNeuralVfx.Create(EffectRoot, Floor(origin), FinalBossNeuralVfx.Shape.Sweep,
                7.5f, new Color(.22f, .8f, 1f, .8f));
            bool hit = false;
            for (float t = 0f; t < .85f; t += Time.deltaTime)
            {
                Vector3 dir = Quaternion.AngleAxis(360f * t / .85f, Vector3.up) * Vector3.right;
                PoseTentacle(sweep, origin, dir, 7.5f, 1.8f, -1.1f, 1f);
                wake.SetSweep(-360f * t / .85f, 70f);
                PlayerController player = PlayerController.Instance;
                if (!hit && player != null && InLane(player.transform.position, origin, dir, 7.5f, .9f))
                { player.TakeDamage(FinalBossArena.CreateDamage(arena.Balance.phaseThree.tentacleDamage, "phase3/tentacle-swing")); hit = true; }
                yield return null;
            }
            Destroy(wake.gameObject);
            for (float t = 0f; t < .28f; t += Time.deltaTime)
            {
                float n = t / .28f;
                PoseTentacle(sweep, origin, Vector3.right, Mathf.Lerp(7.5f, .8f, n), 1.8f, n * 1.5f, 1f - n, 1f - n);
                yield return null;
            }
            if (sweep != null) Destroy(sweep.gameObject);
        }

        private IEnumerator Thrust(Vector3 direction, float length, float width, float windup)
        {
            Vector3 origin = Position;
            var warning = Lane(origin, direction, length, width, windup);
            var limb = FinalBossTentacleVisual.Create(EffectRoot);
            yield return PrepareTentacle(limb, origin, direction, width, windup);
            warning.Dismiss();
            yield return AnimateThrust(origin, direction, length, width, limb);
        }

        private IEnumerator AnimateThrust(Vector3 origin, Vector3 direction, float length, float width,
            FinalBossTentacleVisual prepared = null)
        {
            FinalBossTentacleVisual sprite = prepared != null ? prepared : FinalBossTentacleVisual.Create(EffectRoot);
            PlayMeleeAnimation(.62f);
            bool hit = false;
            for (float t = 0f; t < .62f; t += Time.deltaTime)
            {
                float extension = t < .16f ? 1f - Mathf.Pow(1f - t / .16f, 3f)
                    : t < .28f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - .28f) / .34f);
                float reach = Mathf.Lerp(.8f, length, extension);
                PoseTentacle(sprite, origin, direction, reach, width, (1f - extension) * 1.6f,
                    extension, Mathf.Min(1f, (.62f - t) * 8f));
                PlayerController player = PlayerController.Instance;
                if (!hit && t < .28f && player != null && InLane(player.transform.position, origin, direction, reach, width * .5f))
                { player.TakeDamage(FinalBossArena.CreateDamage(arena.Balance.phaseThree.tentacleDamage, "phase3/tentacle-thrust")); hit = true; }
                yield return null;
            }
            if (sprite != null) Destroy(sprite.gameObject);
        }

        private IEnumerator HomingSwarm()
        {
            Announce("SYNAPTIC SWARM", "A LARGE SWARM IS FORMING / KEEP MOVING");
            var warning = Circle(Position, 4f, 1.15f);
            var ports = new FinalBossNeuralVfx[6];
            for (int i = 0; i < ports.Length; i++)
            {
                Vector3 port = Position + Quaternion.Euler(0f, i * 60f, 0f) * Vector3.forward * 3.1f + Vector3.up * 1.6f;
                ports[i] = FinalBossNeuralVfx.Create(EffectRoot, port, FinalBossNeuralVfx.Shape.Halo, .55f,
                    new Color(.24f, .85f, 1f, .85f));
            }
            yield return Windup(1.15f);
            warning.Dismiss();
            for (int wave = 0; wave < 3; wave++)
            {
                for (int i = 0; i < 12; i++)
                {
                    Vector3 direction = Quaternion.AngleAxis(i / 2 * 60f + (i % 2 == 0 ? -10f : 10f) + wave * 6f,
                        Vector3.up) * Vector3.forward;
                    FinalBossHomingProjectile.Launch(EffectRoot, ports[i / 2].transform.position,
                        direction, 1f, 5.2f, 48f, 4.5f, "FinalBoss/PhaseThree/HomingNeuralCell", "phase3/homing-swarm");
                }
                AudioManager.Instance?.PlaySFX("LiverBloodThrow", .5f);
                yield return new WaitForSeconds(.65f);
            }
            foreach (var port in ports) if (port != null) Destroy(port.gameObject);
        }

        private IEnumerator Reflection()
        {
            Announce("REFLECTION INCOMING", "STOP FIRING WHEN THE CYAN SHIELD CLOSES");
            var warning = Circle(Position, 4f, 1.2f);
            yield return Windup(1.2f);
            warning.Dismiss();
            var shield = FinalBossNeuralVfx.Create(EffectRoot, bossRenderer.bounds.center,
                FinalBossNeuralVfx.Shape.Shield, 4.65f, new Color(.22f, .78f, 1f, .85f));
            Owner?.SetMobileReflection(true);
            reflectingAppearance = true;
            Announce("REFLECTION ACTIVE", "HOLD FIRE / THE CORE IS REFLECTING DAMAGE");
            yield return new WaitForSeconds(3f);
            Owner?.SetMobileReflection(false);
            reflectingAppearance = false;
            if (shield != null) Destroy(shield.gameObject);
        }

        private IEnumerator CellBombs()
        {
            Announce("CELLULAR APOCALYPSE", "WATCH THE MARKED LANDING ZONES");
            for (int wave = 0; wave < 4; wave++)
            {
                Vector3 target = PlayerPosition;
                StartCoroutine(FallingCell(target, 2.1f, 1.25f, true));
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Mathf.PI / 3f + wave * .45f;
                    Vector3 point = target + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * Random.Range(4f, 8f);
                    if (arena.IsWalkable(point, Vector2.one * .3f)) StartCoroutine(FallingCell(point, 1.8f, 1.25f, true));
                }
                yield return new WaitForSeconds(.8f);
            }
            yield return new WaitForSeconds(1.8f);
        }

        // Use the same screen point the player sees at the bottom of the billboard.
        private static Vector3 FallingCellFoot(PlayerController player, float floorY)
        {
            Vector3 ground = player.transform.position;
            ground.y = floorY;
            SpriteRenderer art = player.AuthoredSpriteRenderer;
            Camera camera = DontStarveCamera.GetActiveCamera();
            if (art == null || art.sprite == null || !art.enabled || camera == null) return ground;

            Bounds bounds = art.localBounds;
            Vector3 localFoot = bounds.center;
            localFoot.y = bounds.min.y;
            Vector3 screenFoot = camera.WorldToScreenPoint(art.transform.TransformPoint(localFoot));
            Ray ray = camera.ScreenPointToRay(screenFoot);
            Plane floor = new Plane(Vector3.up, ground);
            return floor.Raycast(ray, out float distance) ? ray.GetPoint(distance) : ground;
        }
        private IEnumerator FallingCell(Vector3 point, float radius, float windup, bool bomb)
        {
            const float fallDuration = .4f;
            point = Floor(point);
            PlayerController target = PlayerController.Instance;
            if (target != null)
            {
                Vector3 logicalFoot = target.transform.position;
                logicalFoot.y = point.y;
                point += FallingCellFoot(target, point.y) - logicalFoot;
            }
            var warning = FinalBossTelegraph.CreateCircle(EffectRoot, point, radius, windup + fallDuration, WarningColor);
            warning.UseNeuralStyle(windup + fallDuration, keepUntilDismissed: true);
            yield return new WaitForSeconds(windup);
            SpriteRenderer sprite = AttackSprite(bomb ? "CellBomb" : "HomingNeuralCell", point, Vector3.right, radius);
            var fallTrail = sprite != null ? AddEnergyTrail(sprite.transform, .16f, .28f) : null;
            if (sprite != null)
            {
                Camera camera = DontStarveCamera.GetActiveCamera();
                if (camera != null) sprite.transform.rotation = camera.transform.rotation * Quaternion.Euler(0f, 0f, bomb ? 0f : -90f);
            }
            for (float t = 0f; t < fallDuration; t += Time.deltaTime)
            {
                if (sprite != null)
                {
                    float n = Mathf.Clamp01(t / fallDuration);
                    sprite.transform.position = point + Vector3.up * (12f * (1f - n * n));
                    if (fallTrail != null && t <= Time.deltaTime) fallTrail.Clear();
                }
                yield return null;
            }
            if (sprite != null) Destroy(sprite.gameObject);
            PlayerController player = PlayerController.Instance;
            bool hit = player != null && warning.ContainsGroundPoint(FallingCellFoot(player, point.y));
            warning.Dismiss();
            if (hit)
            {
                float damage = bomb ? arena.Balance.phaseThree.fallingBombDamage : arena.Balance.phaseThree.fallingCellDamage;
                player.TakeDamage(FinalBossArena.CreateDamage(damage, bomb ? "phase3/falling-bomb" : "phase3/falling-cell"));
            }
            Impact(point, radius);
        }

        private SpriteRenderer AttackSprite(string name, Vector3 position, Vector3 direction, float width)
        {
            Sprite sprite = Resources.Load<Sprite>("FinalBoss/PhaseThree/" + name)
                ?? Resources.Load<Sprite>("FinalBoss/PhaseTwo/" + name);
            if (sprite == null) return null;
            var go = new GameObject("PhaseIII_" + name);
            go.transform.SetParent(EffectRoot, true);
            go.transform.position = Floor(position) + Vector3.up * .2f;
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite; renderer.sortingOrder = 5050;
            Camera camera = DontStarveCamera.GetActiveCamera();
            if (camera != null) go.transform.rotation = camera.transform.rotation;
            go.transform.localScale = Vector3.one * (width / Mathf.Max(.01f, sprite.bounds.size.x));
            return renderer;
        }

        private void Impact(Vector3 point, float radius)
        {
            FinalBossNeuralVfx.Create(EffectRoot, Floor(point), FinalBossNeuralVfx.Shape.Burst,
                radius, new Color(.24f, .76f, 1f, .9f), .52f);
            if (Time.time >= nextImpactAccent)
            {
                nextImpactAccent = Time.time + .12f;
                DontStarveCamera.Instance?.AddCombatImpulse(.08f, .1f);
                AudioManager.Instance?.PlaySFX("StomachImpact", .4f);
            }
        }

        internal static TrailRenderer AddEnergyTrail(Transform parent, float width, float duration)
        {
            var go = new GameObject("NeuralFlightTrail"); go.transform.SetParent(parent, false);
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = FinalBossNeuralVfx.EnergyMaterial;
            trail.time = duration; trail.minVertexDistance = .1f;
            trail.startWidth = width; trail.endWidth = 0f;
            trail.startColor = new Color(.4f, .94f, 1f, .6f);
            trail.endColor = new Color(.15f, .3f, .65f, 0f);
            trail.sortingOrder = 5044; trail.emitting = true;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return trail;
        }

        private IEnumerator DashEcho()
        {
            var go = new GameObject("NeuralRushAfterimage"); go.transform.SetParent(EffectRoot, false);
            go.transform.SetPositionAndRotation(bossVisual.position, bossVisual.rotation);
            go.transform.localScale = bossVisual.lossyScale;
            var echo = go.AddComponent<SpriteRenderer>(); echo.sprite = bossRenderer.sprite;
            echo.sharedMaterial = bossRenderer.sharedMaterial; echo.flipX = bossRenderer.flipX;
            echo.sortingOrder = bossRenderer.sortingOrder - 1;
            for (float t = 0f; t < .24f; t += Time.deltaTime)
            { echo.color = new Color(.3f, .72f, 1f, .19f * (1f - t / .24f)); yield return null; }
            Destroy(go);
        }

        private static bool InLane(Vector3 point, Vector3 origin, Vector3 direction, float length, float halfWidth)
            => InLane(point, origin, direction, 0f, length, halfWidth);

        private static bool InLane(Vector3 point, Vector3 origin, Vector3 direction, float start, float end, float halfWidth)
        {
            Vector3 delta = Flat(point - origin);
            float along = Vector3.Dot(delta, direction);
            return along >= start && along <= end && (delta - direction * along).magnitude <= halfWidth;
        }

        private void UpdateCollapse()
        {
            if (!collapseStarted && damageTarget.Stats.HealthNormalized <= arena.Balance.phaseThree.collapseHealthRatio)
            {
                collapseStarted = true; collapseElapsed = 0f;
                AudioManager.Instance?.PlaySFX("BossPhaseChange", .8f);
                var go = new GameObject("PhaseIII_CollapsingNeuralBoundary");
                go.transform.SetParent(EffectRoot, false);
                boundaryVisual = go.AddComponent<LineRenderer>();
                boundaryMaterial = new Material(Shader.Find("Sprites/Default"));
                boundaryVisual.sharedMaterial = boundaryMaterial;
                boundaryVisual.useWorldSpace = true; boundaryVisual.loop = true;
                boundaryVisual.positionCount = 4; boundaryVisual.widthMultiplier = .45f;
                boundaryVisual.sortingOrder = 5090;
                boundaryVisual.startColor = boundaryVisual.endColor = new Color(.3f, 1f, .92f);
                for (int i = 0; i < 4; i++)
                {
                    collapsedFloor[i] = FinalBossTelegraph.CreateFloorOverlay(boundaryVisual.transform, Floor(Position),
                        Vector2.one, new Color(.06f, .01f, .13f, .86f));
                }
                neuralBoundary = FinalBossNeuralVfx.Create(boundaryVisual.transform, Vector3.zero,
                    FinalBossNeuralVfx.Shape.Boundary, 1f, ImpactColor);
                boundaryVisual.enabled = false;
                Announce("TERMINAL COLLAPSE", "THE ARENA IS SHRINKING / FINISH THE CORE");
            }
            if (!collapseStarted) return;
            collapseElapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(collapseElapsed / collapseDuration));
            Vector2 origin = arena.RoomOrigin;
            Vector2 limit = origin + arena.WorldSize;
            Vector2 center = origin + arena.WorldSize * .5f;
            Vector2 half = Vector2.Lerp(new Vector2(arena.WorldSize.x * .5f - 5f, arena.WorldSize.y * .5f - 7f), new Vector2(7f, 6f), t);
            safeArea = new Rect(center - half, half * 2f);
            SetCollapsedFloor(0, new Rect(origin.x, origin.y, safeArea.xMin - origin.x, arena.WorldSize.y));
            SetCollapsedFloor(1, new Rect(safeArea.xMax, origin.y, limit.x - safeArea.xMax, arena.WorldSize.y));
            SetCollapsedFloor(2, new Rect(safeArea.xMin, origin.y, safeArea.width, safeArea.yMin - origin.y));
            SetCollapsedFloor(3, new Rect(safeArea.xMin, safeArea.yMax, safeArea.width, limit.y - safeArea.yMax));
            if (neuralBoundary != null) neuralBoundary.SetBoundary(safeArea);
            if (boundaryVisual != null)
            {
                boundaryVisual.SetPositions(new[] { Floor(new Vector3(safeArea.xMin, 0f, safeArea.yMin)),
                    Floor(new Vector3(safeArea.xMin, 0f, safeArea.yMax)), Floor(new Vector3(safeArea.xMax, 0f, safeArea.yMax)),
                    Floor(new Vector3(safeArea.xMax, 0f, safeArea.yMin)) });
            }
            if (Time.time >= nextTimerUpdate)
            {
                nextTimerUpdate = Time.time + 1f;
                Owner?.SetMobilePattern(patternLabel, TimerHint(), 1.2f);
            }
            PlayerController player = PlayerController.Instance;
            if (player != null && Time.time >= nextBoundaryHit
                && (TimeRemaining <= 0f || !safeArea.Contains(new Vector2(player.transform.position.x, player.transform.position.z))))
            { nextBoundaryHit = Time.time + 1f; player.TakeDamage(FinalBossArena.CreateDamage(TimeRemaining <= 0f ? arena.Balance.phaseThree.overtimeDamage : arena.Balance.phaseThree.boundaryDamage, TimeRemaining <= 0f ? "phase3/overtime" : "phase3/boundary")); }
            // The shrinking edge may overtake the boss too; gently move it into the playable interior.
            Vector3 target = Position;
            target.x = Mathf.Clamp(target.x, safeArea.xMin + footprint.x, safeArea.xMax - footprint.x);
            target.z = Mathf.Clamp(target.z, safeArea.yMin + footprint.y, safeArea.yMax - footprint.y);
            Vector3 step = Flat(target - Position);
            if (!attacking && step.sqrMagnitude > .001f) TryMove(Position, Vector3.ClampMagnitude(step, 4f * Time.deltaTime));
        }

        private void SetCollapsedFloor(int index, Rect area)
        {
            if (collapsedFloor[index] == null) return;
            collapsedFloor[index].transform.position = Floor(new Vector3(area.center.x, 0f, area.center.y));
            collapsedFloor[index].transform.localScale = new Vector3(area.width, 1f, area.height);
        }

        public bool CanCrossBoundary(Vector3 from, Vector3 to, Vector2 halfExtents)
        {
            if (!IsActive || !collapseStarted) return true;
            return CanTraverseSafeArea(safeArea, from, to, halfExtents);
        }

        public static bool CanTraverseSafeArea(Rect area, Vector3 from, Vector3 to, Vector2 halfExtents)
        {
            // Allow an overtaken player to escape inward; never trap them outside the boundary.
            float oldOverflow = BoundaryOverflow(area, from, halfExtents);
            float newOverflow = BoundaryOverflow(area, to, halfExtents);
            return newOverflow <= .001f || newOverflow <= oldOverflow + .00001f;
        }

        private static float BoundaryOverflow(Rect safeArea, Vector3 point, Vector2 extents)
        {
            return Mathf.Max(0f, safeArea.xMin + extents.x - point.x) + Mathf.Max(0f, point.x + extents.x - safeArea.xMax)
                + Mathf.Max(0f, safeArea.yMin + extents.y - point.z) + Mathf.Max(0f, point.z + extents.y - safeArea.yMax);
        }
    }
}
