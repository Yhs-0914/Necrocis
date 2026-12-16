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
            Check(inv.ItemEntries.Count == 105, "Hub contains 105 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Pad), "116 uses the original catalog sprite");
            Check(entry.CardDescription.Contains("100%") && entry.CardDescription.Contains("15초"),
                "116 card shows the block and cooldown");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Pad) == CampaignRewardRole.Survival
                && CampaignRewardRules.ChooseOffers(catalog, null, Pad, 3).Contains(Pad)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Pad }, Pad, 3).Contains(Pad), "116 is a unique survival reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Pad }, _ => { }), "real 116 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Pad) && !inv.TryAcquireItem(Pad, out _), "reward grants one copy");

            Vector3 origin = owner.transform.position;
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 20, true);
            owner.HealthComponent.ResetHealth();
            var foe = Enemy(origin + Vector3.forward * 6);
            var direct = new EnemyDamageRequest(5, foe);
            var hazard = new EnemyDamageRequest(2, null, Source, EnemyDamageKind.Environment);
            var coordinator = owner.GetComponent<PlayerDamageCoordinator>();
            owner.HealthComponent.GrantTemporaryInvincibility(.3f);
            Check(owner.TryTakeDamage(direct).HpBlock == DamageBlockReason.Invincible
                && State().landingPadCooldownRemaining == 0, "invincibility leaves protection ready");
            Equal(1, ((DamageResult)Call(coordinator, "PayHealthCost", 1f, Source)).HpApplied,
                "paying a health cost is separate from damage");
            Check(State().landingPadCooldownRemaining == 0, "health cost does not consume the block");
            Check(Hit(direct).HpBlock == DamageBlockReason.Absorbed && State().landingPadCooldownRemaining > 14.99,
                "first direct hit is fully blocked in Hub with no preceding traversal");
            Equal(19, owner.Stats.CurrentHealth, "fully blocked hit does not change HP");
            Equal(5, Hit(direct).HpApplied, "second hit applies normally during cooldown");
            while (State().landingPadCooldownRemaining > .08) yield return null;
            Equal(2, Hit(hazard).HpApplied, "hazard still hurts immediately before expiry");
            yield return new WaitForSeconds(.11f);
            Check(Hit(hazard).HpBlock == DamageBlockReason.Absorbed && State().landingPadCooldownRemaining > 14.99,
                "environmental hit is blocked when the 15 second cooldown has elapsed");

            Reset(Pad);
            owner.HealthComponent.ResetHealth();
            foe = Enemy(origin + Vector3.forward * 6);
            var status = owner.GetComponent<PlayerStatusEffectController>()
                ?? owner.gameObject.AddComponent<PlayerStatusEffectController>();
            Call(owner.HealthComponent, "StopInvincibilityRoutine");
            status.ApplyDamageOverTime(.07f, .07f, new EnemyDamageRequest(1, foe));
            yield return new WaitForSeconds(.11f);
            Equal(20, owner.Stats.CurrentHealth, "first real periodic tick is fully blocked");
            Check(State().landingPadCooldownRemaining > 14.75, "periodic tick consumes the charge");

            foreach (var order in new[] { new[] { Pad, Armor, Shield, Skin }, new[] { Skin, Shield, Armor, Pad } })
            {
                Reset(order);
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 20, true);
                owner.HealthComponent.ResetHealth();
                foe = Enemy(origin + Vector3.forward * 6);
                float shieldBefore = inv.CaptureSavedItems().Single(x => x.itemId == Shield).plateletMembraneShield;
                Check(Hit(new EnemyDamageRequest(15, foe)).HpBlock == DamageBlockReason.Absorbed,
                    "116 absorbs the entire armored hit in either acquisition order");
                Equal(shieldBefore, inv.CaptureSavedItems().Single(x => x.itemId == Shield).plateletMembraneShield,
                    "first-hit block preserves the shield reserve");
                Equal(1000, foe.Stats.CurrentHealth, "no damage is reflected from a fully blocked hit");
                // 070 fixes each incoming hit at one HP. Only actual HP loss can trigger 071.
                Check(Hit(new EnemyDamageRequest(15, foe)).HpBlock == DamageBlockReason.Absorbed,
                    "the shield absorbs the next armored hit after 116");
                Equal(0, inv.CaptureSavedItems().Single(x => x.itemId == Shield).plateletMembraneShield,
                    "the armored hit spends the one shield point");
                Equal(1000, foe.Stats.CurrentHealth, "shield absorption cannot reflect");
                var reflected = new Gate();
                using (foe.BindDamageGate(reflected))
                {
                    Equal(1, Hit(new EnemyDamageRequest(15, foe)).HpApplied, "exposed armored hit costs one HP");
                    Equal(.75f, reflected.Hits.Single().damage, "reflect 75 percent of committed loss");
                }
            }

            Reset(new[] { Pad }.Concat(Movement).ToArray());
            owner.HealthComponent.ResetHealth();
            Check(Hit(hazard).HpBlock == DamageBlockReason.Absorbed, "new charge ready before saving");
            double saved = State().landingPadCooldownRemaining;
            Check(SaveService.TrySaveActiveRun(out _), "save an actual Normal slot with 116 cooling down");
            var panel = owner.GetComponent<PlayerItemTestPanel>();
            Call(panel, "ShowPanel");
            Get<InputField>(panel, "searchField").text = Pad;
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
            Check(!inv.ContainsItem(Pad) && Movement.All(inv.ContainsItem), "F8 removes only 116");
            Equal(2, Hit(hazard).HpApplied, "removed item no longer blocks damage");
            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "restore the actual Normal slot");
            Check(Math.Abs(saved - State().landingPadCooldownRemaining) < .04, "the saved cooldown restores");
            Equal(2, Hit(hazard).HpApplied, "restoring a cooling-down item does not grant a charge");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(inv.ContainsItem(Pad) && Movement.All(inv.ContainsItem), "fresh MainMenu Continue restores six movement items");
            double remaining = State().landingPadCooldownRemaining;
            Check(remaining > 10 && remaining <= 15, $"fresh process restores {remaining:F3}s of cooldown");
            var hit = new EnemyDamageRequest(2, null, Source);
            Equal(2, Hit(hit).HpApplied, "fresh process respects the restored cooldown");
            yield return new WaitForSeconds((float)State().landingPadCooldownRemaining + .05f);
            Check(Hit(hit).HpBlock == DamageBlockReason.Absorbed, "fresh process recharges after remaining cooldown");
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
                        Check(State().landingPadCooldownRemaining == 0,
                            "actual map landing leaves first-hit protection ready");
                        landedAt = Time.timeAsDouble;
                    }
                    if (!hit && Time.timeAsDouble >= landedAt + .12)
                    {
                        Check(Hit(new EnemyDamageRequest(5, null, Source)).HpBlock == DamageBlockReason.Absorbed,
                            "first hit on the real map is fully blocked");
                        hit = true;
                    }
                    if (frame % 2 != 0) continue;
                    var screen = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(frames, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                    finally { UnityEngine.Object.Destroy(screen); }
                }
                Check(moved && hit && State().landingPadCooldownRemaining > 0, "map capture includes traversal, landing and first-hit consumption");
                if (!lava)
                {
                    yield return new WaitForSeconds((float)State().landingPadCooldownRemaining + .05f);
                    var descent = FindRoute(map, terrain, motor, owner.transform.position, false, descending: true);
                    owner.SpawnAt(descent.start);
                    owner.FaceDirection(descent.facing);
                    Set(owner, "lastDashTime", Time.time);
                    yield return Land(keys, motor);
                    Check(State().landingPadCooldownRemaining == 0, "actual Intestine descent spends no charge");
                    Check(Hit(new EnemyDamageRequest(5, null, Source)).HpBlock == DamageBlockReason.Absorbed,
                        "the recharged protection blocks the first hit after descent");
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
