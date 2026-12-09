using System;
using System.Collections;
using System.IO;
using System.Linq;
using Necrocis;
using ProceduralMap;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class LandingPadChecks
    {
        private const string Pad = PlayerItemIds.LandingPadId;
        private const string Armor = PlayerItemIds.ExoskeletonId;
        private const string Shield = PlayerItemIds.PlateletMembraneId;
        private const string Skin = PlayerItemIds.ReflectiveSkinId;
        private static readonly string[] Movement = { PlayerItemIds.CiliatedSoleId, PlayerItemIds.FrictionMucusId,
            PlayerItemIds.AfterimageFiberId, PlayerItemIds.ElasticJointId, PlayerItemIds.PressurePouchId };
        private static HealthEffectSource Source => HealthEffectSource.ForOwner(player, "116-test");

        private sealed class Route : IPlayerTerrainQueries
        {
            internal bool lava, allows = true;
            public bool IsReady => true;
            public bool TryBindPlayer(UnityEngine.Object player, Action<Vector3> bindSpawn) => false;
            public bool CanPlayerMove(Vector3 from, Vector3 to, Vector2 half) => false;
            public bool CanStartTraversal(Vector3 from, Vector3 to, Vector2 half) => allows;
            public bool TryGetClimbDestination(Vector3 from, Vector3 facing, out Vector3 destination)
            { destination = from + Vector3.right * 2; return !lava; }
            public bool TryGetLavaJumpDestination(Vector3 from, Vector3 facing, out Vector3 destination)
            { destination = from + Vector3.right * 4; return lava; }
            public bool TryGetClearTraversalLanding(Vector3 destination, Vector3 facing, Vector2 half, out Vector3 landing)
            { landing = destination; return true; }
            public int GetHeightLevel(Vector3 position) => lava ? 0 : 1;
        }

        public static void Run() => HubItemPlayMode.Run("landing", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-landingPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -landingPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 116 report.");
            HubItemPlayMode.Run("landingContinue", new HubItemReport(), Continue, continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("landingVisual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var entry = inv.ItemEntries.Single(item => item.ItemId == Pad);
            Check(inv.ItemEntries.Count == 108, "Hub contains 108 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Pad), "116 uses the original catalog sprite");
            Check(entry.CardDescription.Contains("완료 후 2초") && entry.CardDescription.Contains("-20%")
                && entry.CardDescription.Contains("10초"), "116 card shows duration, reduction and cooldown");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Pad) == CampaignRewardRole.Survival
                && CampaignRewardRules.ChooseOffers(catalog, null, Pad, 3).Contains(Pad)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Pad }, Pad, 3).Contains(Pad), "116 is a unique survival reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Pad }, _ => { }), "real 116 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Pad) && !inv.TryAcquireItem(Pad, out _), "reward grants one copy");

            var motor = owner.GetComponent<ProceduralTerrainMotor>();
            Vector3 origin = owner.transform.position;
            var keys = AddKeyboard(out var original, out var settings);
            var route = new Route();
            try
            {
                yield return new WaitForSeconds(.7f);
                owner.FaceDirection(PlayerController.Direction.Right);
                Set(owner, "lastDashTime", float.NegativeInfinity);
                Keys(keys, Key.Space);
                yield return null;
                Check(Get<bool>(owner, "isDashing"), "Space starts native dash in Hub");
                Keys(keys);
                yield return new WaitForSeconds(.21f);
                Check(State().landingPadCooldownRemaining == 0, "normal dash does not arm 116");
                Check(owner.BeginBossDisplacement(), "boss displacement can move the player");
                owner.SetBossDisplacementPosition(origin);
                owner.EndBossDisplacement();
                Check(State().landingPadCooldownRemaining == 0, "boss displacement and spawn do not arm 116");

                motor.SetTerrainContext(route);
                Set(motor, "baseWorldY", origin.y);
                owner.UnlockY();
                route.allows = false;
                Keys(keys, Key.Space);
                yield return new WaitForSeconds(2.12f);
                Check(!motor.IsTraversing && State().landingPadCooldownRemaining == 0, "a refused route cannot arm 116");
                yield return Release(keys);
                route.allows = true;
                yield return StartTraversal(keys, motor);
                motor.SetTerrainContext(null);
                yield return new WaitForSeconds(.22f);
                Check(State().landingPadCooldownRemaining == 0, "cancelling during traversal grants no guard");
                motor.SetTerrainContext(route);
                owner.SpawnAt(origin);
                yield return Land(keys, motor);
                Check(State().landingPadGuardRemaining > 1.9 && State().landingPadCooldownRemaining > 9.9,
                    "normal climb starts the 2 second guard and 10 second cooldown");
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 20, true);
                owner.HealthComponent.ResetHealth();
                var foe = Enemy(origin + Vector3.forward * 6);
                owner.HealthComponent.GrantTemporaryInvincibility(.3f);
                Check(owner.TryTakeDamage(new EnemyDamageRequest(5, foe)).HpBlock == DamageBlockReason.Invincible
                    && State().landingPadGuardRemaining > 0, "invincible direct hit leaves the guard intact");
                Equal(2, Hit(new EnemyDamageRequest(2, null, Source, EnemyDamageKind.Environment).WithAmount(2).WithEffect("hazard")).HpApplied,
                    "environment damage keeps its amount through request copies");
                Check(State().landingPadGuardRemaining > 0, "environment does not consume guard");
                var status = owner.GetComponent<PlayerStatusEffectController>()
                    ?? owner.gameObject.AddComponent<PlayerStatusEffectController>();
                Call(owner.HealthComponent, "StopInvincibilityRoutine");
                status.ApplyDamageOverTime(.07f, .07f, new EnemyDamageRequest(1, foe));
                yield return new WaitForSeconds(.1f);
                Equal(17, owner.Stats.CurrentHealth, "real periodic effect applies its full damage");
                Check(State().landingPadGuardRemaining > 0, "periodic damage does not consume guard");
                var damage = owner.GetComponent<PlayerDamageCoordinator>();
                Equal(1, damage.ApplyBypassDamage(1, Source).HpApplied, "bypass damage stays unchanged");
                Equal(1, ((DamageResult)Call(damage, "PayHealthCost", 1f, Source)).HpApplied, "health cost stays unchanged");
                Check(State().landingPadGuardRemaining > 0, "bypass and cost leave guard intact");
                Equal(4, Hit(new EnemyDamageRequest(5, foe)).HpApplied, "first direct combat hit goes from 5 to 4");
                Equal(5, Hit(new EnemyDamageRequest(5, foe)).HpApplied, "second direct combat hit is unreduced");
                double ready = Time.timeAsDouble + State().landingPadCooldownRemaining;
                route.lava = true;
                yield return Land(keys, motor);
                Check(State().landingPadGuardRemaining == 0 && Math.Abs(Time.timeAsDouble + State().landingPadCooldownRemaining - ready) < .03,
                    "new terrain completion during cooldown does not refresh either timer");
                while (Time.timeAsDouble <= ready) yield return null;
                yield return Land(keys, motor);
                Check(State().landingPadGuardRemaining > 1.9, "lava crossing rearms after cooldown");
                yield return new WaitForSeconds(2.04f);
                owner.HealthComponent.ResetHealth();
                Equal(5, Hit(new EnemyDamageRequest(5, foe)).HpApplied, "unused guard expires before damage after 2 seconds");

                foreach (var order in new[] { new[] { Pad, Armor, Shield, Skin }, new[] { Skin, Shield, Armor, Pad } })
                {
                    Reset(order);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 20, true);
                    owner.HealthComponent.ResetHealth();
                    foe = Enemy(origin + Vector3.forward * 6);
                    owner.SpawnAt(origin);
                    yield return Land(keys, motor);
                    Equal(8, Hit(new EnemyDamageRequest(15, foe)).HpApplied, "armor and 116 reduce 15 to 9 before shield absorbs 1");
                    Equal(994, foe.Stats.CurrentHealth, "reflection is based on the final 8 HP loss");
                }
                Reset(Pad, Shield);
                owner.HealthComponent.ResetHealth();
                yield return Land(keys, motor);
                var absorbed = Hit(new EnemyDamageRequest(1, null, Source));
                Check(absorbed.HpBlock == DamageBlockReason.Absorbed && State().landingPadGuardRemaining == 0,
                    "eligible hit consumes guard even when shield absorbs the result");
                Equal(.2f, inv.CaptureSavedItems().Single(x => x.itemId == Shield).plateletMembraneShield,
                    "guard reduction is applied before shield");

                foreach (var order in new[] { new[] { Pad }.Concat(Movement).ToArray(), Movement.Reverse().Append(Pad).ToArray() })
                {
                    Reset(order);
                    owner.SpawnAt(origin);
                    yield return Land(keys, motor);
                    var items = inv.CaptureSavedItems();
                    Check(State().landingPadGuardRemaining > 1.9
                        && items.Single(x => x.itemId == Movement[0]).ciliatedSoleBuffRemaining == 0
                        && items.Single(x => x.itemId == Movement[2]).afterimageFiberWindowRemaining == 0
                        && items.Single(x => x.itemId == Movement[3]).elasticJointBuffRemaining == 0
                        && items.Single(x => x.itemId == Movement[4]).pressurePouchCooldownRemaining == 0
                        && GameObject.Find("FrictionMucusTrace") == null, "terrain event arms only 116 with " + string.Join("/", order));
                }
                owner.HealthComponent.ResetHealth();
                var saved = State();
                Check(SaveService.TrySaveActiveRun(out _), "save an active 116 guard and cooldown");
                var panel = owner.GetComponent<PlayerItemTestPanel>();
                Call(panel, "ShowPanel");
                Get<InputField>(panel, "searchField").text = Pad;
                Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                Call(panel, "HidePanel");
                Check(!inv.ContainsItem(Pad) && Movement.All(inv.ContainsItem), "F8 removes only 116");
                Equal(5, Hit(new EnemyDamageRequest(5, null, Source)).HpApplied, "F8 removal clears active protection");
                Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                    "restore an actual Normal slot");
                var restored = State();
                Check(Math.Abs(saved.landingPadGuardRemaining - restored.landingPadGuardRemaining) < .04
                    && Math.Abs(saved.landingPadCooldownRemaining - restored.landingPadCooldownRemaining) < .04,
                    "both timers restore with their remaining time");
                Equal(4, Hit(new EnemyDamageRequest(5, null, Source)).HpApplied, "restored guard mitigates the first hit");
                // The normal application-quit autosave must also capture an unused guard for the next process.
                yield return new WaitForSeconds((float)State().landingPadCooldownRemaining + .05f);
                owner.HealthComponent.ResetHealth();
                owner.SpawnAt(origin);
                yield return Land(keys, motor);
                Check(State().landingPadGuardRemaining > 1.9 && SaveService.TrySaveActiveRun(out _),
                    "leave the normal slot armed for a cold Continue");
            }
            finally { motor.SetTerrainContext(null); ReleaseKeyboard(keys, original, settings); }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(inv.ContainsItem(Pad) && Movement.All(inv.ContainsItem), "fresh MainMenu Continue restores all six movement items");
            var state = State();
            Check(state.landingPadCooldownRemaining > 0 && state.landingPadGuardRemaining > 0,
                $"fresh process restores the still-active guard ({state.landingPadGuardRemaining:F3}s) and cooldown ({state.landingPadCooldownRemaining:F3}s)");
            Equal(4, Hit(new EnemyDamageRequest(5, null, Source)).HpApplied, "guard works in fresh process");
            Check(State().landingPadGuardRemaining == 0 && State().landingPadCooldownRemaining > 0,
                "first hit consumes guard while keeping the cooldown");
            yield return null;
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            Reset(Pad);
            bool lava = Environment.GetCommandLineArgs().Contains("-landingLava");
            BiomeType biome = lava ? BiomeType.Stomach : BiomeType.Intestine;
            SceneLoader.Instance.LoadBiome(biome);
            while (SceneManager.GetActiveScene().name != SceneLoader.GetSceneName(biome) || SceneLoader.Instance.IsLoading) yield return null;
            var map = UnityEngine.Object.FindFirstObjectByType<MapGenerator>();
            var terrain = UnityEngine.Object.FindFirstObjectByType<BiomeRuntimeContext>();
            while (map == null || terrain == null || !terrain.IsReady)
            {
                yield return null;
                map = UnityEngine.Object.FindFirstObjectByType<MapGenerator>();
                terrain = UnityEngine.Object.FindFirstObjectByType<BiomeRuntimeContext>();
            }
            yield return new WaitForSeconds(.75f);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<StomachAcidCycle>(FindObjectsSortMode.None)) hazard.enabled = false;
            var motor = owner.GetComponent<ProceduralTerrainMotor>();
            var route = FindRoute(map, terrain, motor, owner.transform.position, lava);
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(Vector3.Lerp(route.start, route.destination, .5f));
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = lava ? 6.5f : 5.5f;
            owner.SpawnAt(route.start);
            owner.FaceDirection(route.facing);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 20, true);
            owner.HealthComponent.ResetHealth();
            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                Set(owner, "lastDashTime", Time.time);
                Keys(keys, Key.Space);
                yield return new WaitForSeconds(1.67f);
                var frames = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(frames);
                bool moved = false, hit = false;
                double landedAt = double.PositiveInfinity;
                for (int frame = 0; frame < 83; frame++)
                {
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (motor.IsTraversing) { moved = true; Keys(keys); }
                    if (moved && !motor.IsTraversing && double.IsPositiveInfinity(landedAt))
                    {
                        Vector3 delta = owner.transform.position - route.destination;
                        delta.y = 0;
                        Check(delta.sqrMagnitude < .01f, "normal traversal reaches the validated landing");
                        Check(State().landingPadGuardRemaining > 1.9 && State().landingPadCooldownRemaining > 9.9,
                            "actual map landing opens the 2 second protection window");
                        landedAt = Time.timeAsDouble;
                    }
                    // Let the landing accent show before delivering a controlled direct combat hit.
                    if (!hit && Time.timeAsDouble >= landedAt + .12)
                    {
                        Equal(4, Hit(new EnemyDamageRequest(5, null, Source)).HpApplied, "real map landing reduces a 5 HP direct hit to 4");
                        hit = true;
                    }
                    if (frame % 2 != 0) continue;
                    var screen = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(frames, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                    finally { UnityEngine.Object.Destroy(screen); }
                }
                Check(moved && hit && State().landingPadGuardRemaining == 0, "map capture includes traversal, landing and first-hit consumption");
                if (!lava)
                {
                    yield return new WaitForSeconds((float)State().landingPadCooldownRemaining + .05f);
                    var descent = FindRoute(map, terrain, motor, owner.transform.position, false, descending: true);
                    owner.SpawnAt(descent.start);
                    owner.FaceDirection(descent.facing);
                    Set(owner, "lastDashTime", Time.time);
                    yield return Land(keys, motor);
                    Check(State().landingPadGuardRemaining > 1.9, "actual Intestine descent arms the guard");
                    Equal(4, Hit(new EnemyDamageRequest(5, null, Source)).HpApplied, "descent also reduces the first 5 HP hit to 4");
                }
            }
            finally { ReleaseKeyboard(keys, original, settings); }
        }

        private static (Vector3 start, Vector3 destination, PlayerController.Direction facing) FindRoute(MapGenerator map,
            BiomeRuntimeContext terrain, ProceduralTerrainMotor motor, Vector3 spawn, bool lava, bool descending = false)
        {
            var directions = new[] { PlayerController.Direction.Right, PlayerController.Direction.Left,
                PlayerController.Direction.Up, PlayerController.Direction.Down };
            var cells = from x in Enumerable.Range(1, map.MapWidth - 2)
                        from y in Enumerable.Range(1, map.MapHeight - 2)
                        let cell = map.Data.GetCell(x, y)
                        where !cell.HasCliff && !cell.IsVoid && (!cell.HasLava || cell.HasStomachRock)
                        let p = map.GetCellCenterWorld(x, y)
                        orderby (p - spawn).sqrMagnitude
                        select p;
            foreach (var from in cells)
            foreach (var facing in directions)
            {
                Vector3 direction = PlayerController.DirectionToVector(facing);
                bool foundClimb = terrain.TryGetClimbDestination(from, direction, out var to);
                if (lava ? (foundClimb || !terrain.TryGetLavaJumpDestination(from, direction, out to)) : !foundClimb)
                    continue;
                if (!lava && (terrain.GetHeightLevel(to) < terrain.GetHeightLevel(from)) != descending)
                    continue;
                if (!terrain.TryGetClearTraversalLanding(to, direction, motor.TerrainHalfExtents, out to)
                    || !terrain.CanStartTraversal(from, to, motor.TerrainHalfExtents)) continue;
                Vector3 start = from;
                start.y = Get<float>(motor, "baseWorldY") + terrain.GetHeightLevel(start) * Get<float>(motor, "heightStep");
                Check(true, lava ? "found a real Stomach lava crossing"
                    : descending ? "found a real Intestine descent" : "found a real Intestine ascent");
                return (start, to, facing);
            }
            throw new InvalidOperationException("No safe traversal route on the active map.");
        }

        private static SavedItemStateData State() => inv.CaptureSavedItems().Single(item => item.itemId == Pad);
        private static DamageResult Hit(EnemyDamageRequest damage)
        {
            Call(player.HealthComponent, "StopInvincibilityRoutine");
            return player.TryTakeDamage(damage);
        }
        private static IEnumerator StartTraversal(Keyboard keys, ProceduralTerrainMotor motor)
        {
            Keys(keys, Key.Space);
            double deadline = Time.timeAsDouble + 2.4;
            while (!motor.IsTraversing && Time.timeAsDouble < deadline) yield return null;
            Check(motor.IsTraversing, "held Space enters native terrain traversal");
            Keys(keys);
        }
        private static IEnumerator Land(Keyboard keys, ProceduralTerrainMotor motor)
        {
            yield return StartTraversal(keys, motor);
            double deadline = Time.timeAsDouble + .8;
            while (motor.IsTraversing && Time.timeAsDouble < deadline) yield return null;
            Check(!motor.IsTraversing, "native terrain traversal completes");
        }
        private static IEnumerator Release(Keyboard keys)
        {
            Keys(keys);
            yield return null;
        }
        private static IEnumerator Drive(IEnumerator scenario)
        {
            using var iterator = (IDisposable)scenario;
            while (scenario.MoveNext())
            {
                if (scenario.Current is IEnumerator child)
                {
                    var steps = Drive(child);
                    using var frames = (IDisposable)steps;
                    while (steps.MoveNext()) yield return steps.Current;
                }
                else yield return scenario.Current;
            }
        }
        private static void Keys(Keyboard keyboard, params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        private static Keyboard AddKeyboard(out InputSettings original, out InputSettings settings)
        {
            original = InputSystem.settings;
            settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            return InputSystem.AddDevice<Keyboard>("116 terrain checks");
        }
        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings original, InputSettings settings)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
}
