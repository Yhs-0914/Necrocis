// Diagnostic only: copy into a marked disposable project's Editor/W0 folder.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NecrocisEditor
{
    public static class PiercingCombatChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] private sealed class IsolationMarker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class HitObservation
        {
            public string label;
            public float expected, emitted, enemyHp, remainder;
            public bool projectileActive;
        }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, saveRoot;
            public string scope = "Actual isolated MainMenu-to-Hub combat. Real projectile hit/obstacle/homing/return paths, RangedAttack beams and pool reuse. Hit positions/times are controlled; not full physical-flight or visual QA. Only piercing settings are frozen.";
            public int menuFrame, hubFrame, finalFrame, scenarios, profiles, normalCases, homingCases, bounceCases, boomerangOrders, beamCases, childCases, flightCases, poolCases;
            public bool headless = true;
            public List<string> checks = new List<string>();
            public List<HitObservation> hits = new List<HitObservation>();
            public List<string> consoleErrors = new List<string>();
        }
        private static Report report;
        private static string reportPath, saveRoot;
        private static double deadline, beginPlayAt;
        private static int phase, initialFrame, hubFrame;
        private static bool active, finishing, previousOptionsEnabled;
        private static EnterPlayModeOptions previousOptions;

        public static void Run()
        {
            string projectRoot = RequireIsolatedCopy();
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Begin checks in Edit Mode.");
            reportPath = Path.GetFullPath(Argument("-piercingCombatReport") ?? "output/piercing-combat-checks.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets")) || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", "piercing-combat-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisPiercingCombatChecks";
            PlayerSettings.productName = "PiercingCombatChecks_" + Guid.NewGuid().ToString("N");
            report = new Report { unityVersion = Application.unityVersion, projectRoot = projectRoot, saveRoot = saveRoot };
            phase = 0; active = true; finishing = false;
            SaveService.UseStorageRootForTests(saveRoot);
            previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            previousOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            Application.logMessageReceived += ObserveLog;
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.update += Tick;
            deadline = EditorApplication.timeSinceStartup + 240;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single);
            beginPlayAt = EditorApplication.timeSinceStartup + 2;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void IsolateStorage() { if (active) SaveService.UseStorageRootForTests(saveRoot); }
        private static void Tick()
        {
            if (!active || finishing) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Piercing combat checks timed out.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0
                        && EditorApplication.timeSinceStartup >= beginPlayAt) EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 0) { initialFrame = Time.frameCount; phase = 1; return; }
                if (phase == 1)
                {
                    if (Time.frameCount < initialFrame + 5) return;
                    var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
                    if (menu == null || menu.NewGameButton == null || menu.NormalDifficultyButton == null) return;
                    Check(SceneManager.GetActiveScene().name == "MainMenu", "actual MainMenu scene is active");
                    Check(!SaveService.HasContinueSave(GameDifficulty.Normal), "fresh isolated save has no continue slot");
                    report.menuFrame = Time.frameCount;
                    menu.NewGameButton.onClick.Invoke();
                    Check(menu.DifficultyOverlay.activeSelf, "New Game opens difficulty selection");
                    menu.NormalDifficultyButton.onClick.Invoke(); phase = 2; return;
                }
                if (phase == 2)
                {
                    if (SceneManager.GetActiveScene().name != "Hub") return;
                    hubFrame = Time.frameCount; phase = 3; return;
                }
                if (Time.frameCount < hubFrame + 30) return;
                report.hubFrame = hubFrame; report.finalFrame = Time.frameCount;
                Check(report.finalFrame >= hubFrame + 30, "Hub advances at least 30 frames");
                var players = UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                Check(players.Length == 1, "exactly one active player");
                Check(SaveService.HasActiveSession && !SaveService.IsRestorePending, "Normal session restoration completed");
                ExecuteChecks(players[0]);
                Stop(null);
            }
            catch (Exception error) { Stop(error.ToString()); }
        }
        private sealed class DamageProbe : IEnemyDamageGate
        {
            public readonly List<float> Values = new List<float>();
            public DamageBlockReason EvaluateDamage(EnemyController target, float finalDamage, HealthDeltaPreview preview)
            { Values.Add(finalDamage); return DamageBlockReason.None; }
        }
        private sealed class Target : IDisposable
        {
            public readonly EnemyController Enemy;
            public readonly DamageProbe Probe = new DamageProbe();
            public decimal ExpectedTotal;
            private readonly IDisposable lease;
            public Target(Vector3 position)
            {
                var go = new GameObject("PiercingCombatTarget");
                go.transform.position = position;
                Enemy = go.AddComponent<EnemyController>();
                Enemy.Configure(null, new EnemySpawnRuleConfig { name = "PiercingCombatTarget", maxHealth = 1000, expReward = 0 }, position, position);
                lease = Enemy.BindDamageGate(Probe);
                Equal(1000, Enemy.Stats.CurrentHealth, "target fixture starts at exact 1000 HP");
            }
            public Collider Collider => Enemy.GetComponent<Collider>();
            public void Dispose()
            {
                lease.Dispose();
                if (Enemy != null) { Enemy.gameObject.SetActive(false); UnityEngine.Object.Destroy(Enemy.gameObject); }
            }
        }
        private sealed class Shot : IDisposable
        {
            public readonly Projectile Projectile;
            public readonly HealthEffectSource Source;
            private readonly bool pooled;
            public Shot(Vector3 position, Projectile.SpawnKind kind = Projectile.SpawnKind.Normal, GameObject reuse = null)
            {
                pooled = reuse != null;
                var go = reuse ?? new GameObject("PiercingCombatProjectile");
                go.transform.position = position;
                go.SetActive(true);
                Projectile = go.GetComponent<Projectile>() ?? go.AddComponent<Projectile>();
                Source = HealthEffectSource.ForOwner(Projectile, "w2-piercing", ++sourceGeneration);
                Projectile.LaunchWithItemContext(Vector3.forward, 100, ~0, 20, effects, kind, Source);
            }
            public void Dispose()
            {
                if (Projectile == null) return;
                Projectile.gameObject.SetActive(false);
                if (!pooled) UnityEngine.Object.Destroy(Projectile.gameObject);
            }
        }
        private static readonly string[] TierIds = { "dilute_mucus", "piercing_mucus", "binding_mucus" };
        private static readonly int[] TargetCounts = { 2, 3, 3 };
        private static readonly float[] Ratios = { .75f, .75f, .9f };
        private static readonly float[] Bonuses = { .1f, .2f, .3f };
        private static readonly float[][] NormalDamage = { new[] { 100f, 75f }, new[] { 100f, 75f, 56.25f }, new[] { 100f, 90f, 81f } };
        private static readonly float[] Outbound = { 110f, 120f, 130f };
        private static readonly float[] Returning = { 66f, 72f, 78f };
        private static readonly float[] BeamDamage = { 27.5f, 30f, 32.5f };
        private static readonly float[] CombinedBeamDamage = { 36.25f, 38.75f, 41.25f };
        private static PlayerController player;
        private static PlayerItemManager inventory;
        private static PlayerItemCombatEffects effects;
        private static PlayerStats stats;
        private static PlayerAttack attack;
        private static uint sourceGeneration;
        private static int fixtureLocation;

        private static void ExecuteChecks(PlayerController actualPlayer)
        {
            player = actualPlayer;
            inventory = player.GetComponent<PlayerItemManager>();
            effects = player.GetComponent<PlayerItemCombatEffects>();
            stats = player.GetComponent<PlayerStats>();
            attack = player.GetComponent<PlayerAttack>();
            Check(inventory != null && effects != null && stats != null && attack != null, "actual Hub combat and inventory bindings exist");
            Check(inventory.ItemCount == 0, "fresh Hub starts without items");
            for (int tier = 0; tier < 3; tier++)
            {
                CheckProfile(tier);
                CheckNormal(tier);
                CheckHoming(tier);
                CheckBounce(tier);
                foreach (bool reverse in new[] { false, true }) CheckBoomerang(tier, reverse);
                foreach (bool reverse in new[] { false, true }) CheckBeam(tier, reverse, false);
                CheckBeam(tier, false, true);
                CheckChild(tier);
            }
            CheckUpgradeInFlight();
            CheckRemovalInFlight();
            CheckAcquisitionInFlight();
            CheckBoomerangUpgradeInFlight();
            CheckActualPoolReuse();
            Reset();
        }
        private static void CheckProfile(int tier)
        {
            Reset(TierIds[tier]);
            var profile = effects.CapturePiercingProfile();
            Check(profile.MaxTargets == TargetCounts[tier], TierIds[tier] + " total target count includes the first target");
            Equal(Ratios[tier], profile.SubsequentDamageRatio, TierIds[tier] + " per-target remaining ratio");
            Equal(Bonuses[tier], profile.ConversionDamageBonus, TierIds[tier] + " approved boomerang/beam conversion bonus");
            Check(effects.GetPiercingHitCount() == TargetCounts[tier], "legacy getter delegates to effective family tier " + tier);
            report.profiles++;
        }
        private static void CheckNormal(int tier)
        {
            Reset(TierIds[tier]);
            var origin = Origin();
            using (var first = new Target(origin))
            using (var second = new Target(origin + Vector3.forward * 2))
            using (var third = new Target(origin + Vector3.forward * 4))
            using (var fourth = new Target(origin + Vector3.forward * 6))
            using (var shot = new Shot(origin))
            {
                Hit(shot, first, 100, TierIds[tier] + " first target");
                Hit(shot, first, 0, TierIds[tier] + " duplicate target does not consume piercing");
                Hit(shot, second, NormalDamage[tier][1], TierIds[tier] + " second target");
                Hit(shot, third, tier == 0 ? 0 : NormalDamage[tier][2], TierIds[tier] + " third target");
                Check(!shot.Projectile.gameObject.activeSelf, TierIds[tier] + " projectile returns after its exact target limit");
                Hit(shot, fourth, 0, TierIds[tier] + " extra target is not hit after termination");
            }
            report.normalCases++; report.scenarios++;
        }
        private static void CheckHoming(int tier)
        {
            Reset(TierIds[tier], "homing_cell");
            var origin = Origin();
            using (var first = new Target(origin + new Vector3(2, 0, 2)))
            using (var second = new Target(origin + new Vector3(3, 0, 4)))
            using (var third = new Target(origin + new Vector3(4, 0, 6)))
            using (var shot = new Shot(origin))
            {
                Invoke(shot.Projectile, "ApplyHoming", 1f);
                Check(Get<Vector3>(shot.Projectile, "moveDirection").x > .1f, "actual homing turns toward target for tier " + tier);
                Hit(shot, first, 100, "homing first tier " + tier);
                Hit(shot, second, NormalDamage[tier][1], "homing second tier " + tier);
                Hit(shot, third, tier == 0 ? 0 : NormalDamage[tier][2], "homing third tier " + tier);
            }
            report.homingCases++; report.scenarios++;
        }
        private static void CheckBounce(int tier)
        {
            Reset(TierIds[tier], "vascular_reflection");
            var origin = Origin();
            using (var first = new Target(origin))
            using (var second = new Target(origin + Vector3.right * 4))
            using (var third = new Target(origin + Vector3.right * 6))
            using (var shot = new Shot(origin))
            {
                Hit(shot, first, 100, "before wall bounce tier " + tier);
                var wall = new GameObject("PiercingCombatWall");
                try
                {
                    Vector3 bounceOrigin = origin + Vector3.right * 10;
                    shot.Projectile.transform.position = bounceOrigin;
                    wall.transform.position = bounceOrigin + Vector3.forward * 2;
                    wall.AddComponent<BoxCollider>().size = new Vector3(5, 5, .25f);
                    Physics.SyncTransforms();
                    int bounces = Get<int>(shot.Projectile, "remainingBounces");
                    Invoke(shot.Projectile, "AdvanceReflectingFlight", 4f);
                    bool reflected = Get<Vector3>(shot.Projectile, "moveDirection").z < 0;
                    Check(reflected && Get<int>(shot.Projectile, "remainingBounces") == bounces - 1, "actual obstacle spherecast consumes one bounce tier " + tier);
                    Check(Get<Vector3>(shot.Projectile, "moveDirection").z < 0, "wall bounce reverses forward direction tier " + tier);
                    Hit(shot, first, 0, "wall bounce does not reset same-target exclusion tier " + tier);
                    Hit(shot, second, NormalDamage[tier][1], "wall bounce retains second-target falloff tier " + tier);
                    Hit(shot, third, tier == 0 ? 0 : NormalDamage[tier][2], "wall bounce retains target cap tier " + tier);
                }
                finally { wall.SetActive(false); UnityEngine.Object.Destroy(wall); }
            }
            report.bounceCases++; report.scenarios++;
        }
        private static void CheckBoomerang(int tier, bool reverseOrder)
        {
            Reset(reverseOrder ? new[] { "reflux_organ", TierIds[tier] } : new[] { TierIds[tier], "reflux_organ" });
            var origin = Origin();
            using (var a = new Target(origin))
            using (var b = new Target(origin + Vector3.right * 2))
            using (var c = new Target(origin + Vector3.right * 4))
            using (var extra = new Target(origin + Vector3.right * 6))
            using (var shot = new Shot(origin))
            {
                string label = "boomerang tier " + tier + " reversed " + reverseOrder;
                Hit(shot, a, Outbound[tier], label + " outbound first");
                Hit(shot, b, Outbound[tier], label + " outbound second has no piercing falloff");
                Hit(shot, c, Outbound[tier], label + " outbound third preserves three-per-pass");
                Hit(shot, extra, 0, label + " outbound fourth blocked");
                Check(shot.Projectile.gameObject.activeSelf, label + " remains in flight after outbound cap");
                BeginReturn(shot.Projectile);
                Hit(shot, a, Returning[tier], label + " return first preserves sixty-percent multiplier");
                Hit(shot, b, Returning[tier], label + " return second");
                Hit(shot, c, Returning[tier], label + " return third");
                Hit(shot, extra, 0, label + " return fourth blocked");
            }
            report.boomerangOrders++; report.scenarios++;
        }
        private static void CheckBeam(int tier, bool reverseOrder, bool addOtherConversions)
        {
            var ids = reverseOrder ? new List<string> { "beam_organ", TierIds[tier] } : new List<string> { TierIds[tier], "beam_organ" };
            if (addOtherConversions) { ids.Add("reflux_organ"); ids.Add("vascular_reflection"); }
            Reset(ids.ToArray());
            float expectedDamage = addOtherConversions ? CombinedBeamDamage[tier] : BeamDamage[tier];
            Equal(expectedDamage / 100f, effects.BeamDamageMultiplier, "approved additive beam multiplier tier " + tier + " conversions " + addOtherConversions);
            var origin = Origin();
            var direction = player.GetLogicalFacingDirection(); direction.y = 0;
            direction = direction.sqrMagnitude > .0001f ? direction.normalized : Vector3.forward;
            var firePointObject = new GameObject("PiercingBeamFirePoint");
            firePointObject.transform.position = origin;
            Transform oldFirePoint = Get<Transform>(attack, "firePoint");
            float oldRange = Get<float>(attack, "projectileRange"), oldHeight = Get<float>(attack, "projectileSpawnHeight"), oldExtra = Get<float>(attack, "projectileSpawnExtraHeight"), oldBeamHeight = Get<float>(attack, "beamHeightOffset");
            LayerMask oldMask = Get<LayerMask>(attack, "rangedTargetMask");
            float baseAttack = stats.RuntimeStats.GetBaseValue(CharacterStatType.AttackPower);
            var targets = new List<Target>();
            try
            {
                Set(attack, "firePoint", firePointObject.transform); Set(attack, "projectileRange", 20f);
                Set(attack, "projectileSpawnHeight", 0f); Set(attack, "projectileSpawnExtraHeight", 0f); Set(attack, "beamHeightOffset", .75f);
                Set(attack, "rangedTargetMask", (LayerMask)(~0));
                stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 100);
                Equal(100, PlayerCombatCalculator.GetBasicAttackDamage(stats), "controlled real basic attack base damage");
                for (int i = 0; i < 4; i++) targets.Add(new Target(origin + direction * (2 + i * 3)));
                Physics.SyncTransforms();
                HealthEffectSource source = player.GetHealthEffectSource("basic/beam");
                Invoke(attack, "RangedAttack");
                foreach (var target in targets)
                {
                    Check(target.Probe.Values.Count == 1, "actual beam hits each of four targets once tier " + tier);
                    float emitted = target.Probe.Values[0];
                    Record("actual beam tier " + tier + " reverse " + reverseOrder + " conversions " + addOtherConversions, expectedDamage, emitted, target, source, true);
                    Equal(expectedDamage, emitted, "actual RangedAttack beam consumes approved converted damage");
                    target.ExpectedTotal += (decimal)expectedDamage;
                    AssertTarget(target, source, "beam tier " + tier);
                }
            }
            finally
            {
                foreach (var target in targets) target.Dispose();
                stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, baseAttack);
                Set(attack, "firePoint", oldFirePoint); Set(attack, "projectileRange", oldRange);
                Set(attack, "projectileSpawnHeight", oldHeight); Set(attack, "projectileSpawnExtraHeight", oldExtra); Set(attack, "beamHeightOffset", oldBeamHeight); Set(attack, "rangedTargetMask", oldMask);
                UnityEngine.Object.Destroy(firePointObject);
            }
            report.beamCases++; report.scenarios++;
        }
        private static void CheckChild(int tier)
        {
            Reset(TierIds[tier], "reflux_organ");
            var origin = Origin();
            using (var first = new Target(origin))
            using (var second = new Target(origin + Vector3.right * 2))
            using (var shot = new Shot(origin, Projectile.SpawnKind.SplitChild))
            {
                Hit(shot, first, 100, "split child keeps single direct hit without tier/reflux conversion tier " + tier);
                Hit(shot, second, 0, "split child cannot inherit piercing target count tier " + tier);
            }
            report.childCases++; report.scenarios++;
        }
        private static void CheckUpgradeInFlight()
        {
            Reset(TierIds[0]);
            var origin = Origin();
            using (var a = new Target(origin))
            using (var b = new Target(origin + Vector3.right * 2))
            using (var c = new Target(origin + Vector3.right * 4))
            using (var oldShot = new Shot(origin))
            {
                Hit(oldShot, a, 100, "old tier1 flight first hit");
                Acquire(TierIds[2]);
                Hit(oldShot, b, 75, "tier1 flight retains seventy-five-percent ratio after upgrade");
                Hit(oldShot, c, 0, "tier1 flight retains two-target cap after upgrade");
            }
            AssertNewTier3Shot("next shot after tier1-to-tier3 upgrade");
            report.flightCases++; report.scenarios++;
        }
        private static void CheckRemovalInFlight()
        {
            Reset(TierIds[2]);
            var origin = Origin();
            using (var a = new Target(origin))
            using (var b = new Target(origin + Vector3.right * 2))
            using (var c = new Target(origin + Vector3.right * 4))
            using (var shot = new Shot(origin))
            {
                Hit(shot, a, 100, "tier3 first before removal");
                Check(inventory.RemoveItem(TierIds[2]), "remove tier3 during flight");
                Hit(shot, b, 90, "launched tier3 retains second hit after removal");
                Hit(shot, c, 81, "launched tier3 retains third hit after removal");
            }
            using (var a = new Target(origin + Vector3.right * 8))
            using (var b = new Target(origin + Vector3.right * 10))
            using (var shot = new Shot(origin))
            { Hit(shot, a, 100, "new shot after removal first"); Hit(shot, b, 0, "new shot after removal has no piercing"); }
            report.flightCases++; report.scenarios++;
        }
        private static void CheckAcquisitionInFlight()
        {
            Reset();
            var origin = Origin();
            using (var a = new Target(origin))
            using (var b = new Target(origin + Vector3.right * 2))
            using (var shot = new Shot(origin))
            {
                Acquire(TierIds[2]);
                Hit(shot, a, 100, "naked launched shot first after acquisition");
                Hit(shot, b, 0, "acquisition cannot add a target to an existing naked shot");
            }
            report.flightCases++; report.scenarios++;
        }
        private static void CheckBoomerangUpgradeInFlight()
        {
            Reset(TierIds[0], "reflux_organ");
            var origin = Origin();
            using (var a = new Target(origin))
            using (var b = new Target(origin + Vector3.right * 2))
            using (var c = new Target(origin + Vector3.right * 4))
            using (var shot = new Shot(origin))
            {
                Hit(shot, a, 110, "tier1 boomerang launched conversion");
                Acquire(TierIds[2]);
                Hit(shot, b, 110, "boomerang retains captured ten-percent conversion after upgrade");
                Hit(shot, c, 110, "boomerang still has three-per-pass after upgrade");
                BeginReturn(shot.Projectile);
                Hit(shot, a, 66, "return retains old captured conversion and sixty-percent rule");
            }
            using (var a = new Target(origin + Vector3.right * 8))
            using (var shot = new Shot(origin)) Hit(shot, a, 130, "new boomerang uses tier3 thirty-percent conversion");
            report.flightCases++; report.scenarios++;
        }
        private static void CheckActualPoolReuse()
        {
            Reset(TierIds[2]);
            var pool = PlayerProjectilePool.Instance;
            Check(pool != null && pool.IsPrefabAssigned, "actual Hub projectile pool exists");
            var pooled = pool.GetPooledObject();
            Check(pooled != null, "actual pool supplies a projectile");
            var origin = Origin();
            using (var a = new Target(origin))
            using (var b = new Target(origin + Vector3.right * 2))
            using (var c = new Target(origin + Vector3.right * 4))
            using (var shot = new Shot(origin, Projectile.SpawnKind.Normal, pooled))
            { Hit(shot, a, 100, "pooled tier3 first"); Hit(shot, b, 90, "pooled tier3 second"); Hit(shot, c, 81, "pooled tier3 third"); }
            Reset();
            Check(pool.GetPooledObject() == pooled, "pool reuses the same inactive projectile instance");
            using (var a = new Target(origin + Vector3.right * 8))
            using (var b = new Target(origin + Vector3.right * 10))
            using (var shot = new Shot(origin, Projectile.SpawnKind.Normal, pooled))
            {
                Check(Get<int>(shot.Projectile, "currentHitCount") == 0 && Get<int>(shot.Projectile, "remainingBounces") == 0, "pooled flight resets counters");
                Hit(shot, a, 100, "reused no-item projectile first");
                Hit(shot, b, 0, "reused no-item projectile has no stale pierce profile");
            }
            report.poolCases++; report.scenarios++;
        }
        private static void AssertNewTier3Shot(string label)
        {
            var origin = Origin();
            using (var a = new Target(origin))
            using (var b = new Target(origin + Vector3.right * 2))
            using (var c = new Target(origin + Vector3.right * 4))
            using (var shot = new Shot(origin))
            { Hit(shot, a, 100, label + " first"); Hit(shot, b, 90, label + " second"); Hit(shot, c, 81, label + " third"); }
        }
        private static void Hit(Shot shot, Target target, float expected, string label)
        {
            int beforeCalls = target.Probe.Values.Count;
            shot.Projectile.transform.position = target.Enemy.transform.position;
            Physics.SyncTransforms();
            Invoke(shot.Projectile, "HandleHit", target.Collider);
            int calls = target.Probe.Values.Count - beforeCalls;
            float emitted = calls == 1 ? target.Probe.Values[beforeCalls] : 0;
            Record(label, expected, emitted, target, shot.Source, shot.Projectile.gameObject.activeSelf);
            Check(calls == (expected > 0 ? 1 : 0), label + " emits one hit or no hit");
            Equal(expected, emitted, label + " emitted damage");
            target.ExpectedTotal += (decimal)expected;
            AssertTarget(target, shot.Source, label);
        }
        private static void AssertTarget(Target target, HealthEffectSource source, string label)
        {
            decimal whole = decimal.Floor(target.ExpectedTotal);
            // Integer HP is checked independently: 100 * .9 * .9 must remove81, not80 plus.99999 pending.
            Equal(1000 - (float)whole, target.Enemy.Stats.CurrentHealth, label + " exact whole HP settlement");
            Equal((float)(target.ExpectedTotal - whole), target.Enemy.Stats.DamageRemainder(source), label + " exact expected fractional remainder");
        }
        private static void Record(string label, float expected, float emitted, Target target, HealthEffectSource source, bool active)
        {
            report.hits.Add(new HitObservation { label = label, expected = expected, emitted = emitted,
                enemyHp = target.Enemy.Stats.CurrentHealth, remainder = target.Enemy.Stats.DamageRemainder(source), projectileActive = active });
        }
        private static void BeginReturn(Projectile projectile)
        {
            Set(projectile, "traveledDistance", effects.GetBoomerangReturnDistance(20) + 1);
            Invoke(projectile, "UpdateBoomerangState");
            Check(Get<bool>(projectile, "returning") && Get<HashSet<long>>(projectile, "hitEnemyIds").Count == 0, "actual return transition resets per-pass count");
        }
        private static Vector3 Origin() => new Vector3(100 + ++fixtureLocation * 40, 20, 100);
        private static void Reset(params string[] ids)
        { inventory.ClearAllItems(); foreach (string id in ids) Acquire(id); }
        private static void Acquire(string id)
            => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " reason=" + reason);
        private static void Set(object instance, string field, object value)
            => instance.GetType().GetField(field, Fields).SetValue(instance, value);
        private static T Get<T>(object instance, string field)
        {
            var info = instance.GetType().GetField(field, Fields);
            if (info == null) throw new MissingFieldException(instance.GetType().FullName, field);
            return (T)info.GetValue(instance);
        }
        private static void Invoke(object instance, string method, params object[] args)
            => instance.GetType().GetMethod(method, Fields).Invoke(instance, args);
        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            report.checks.Add(message);
        }
        private static void Equal(float expected, float actual, string label)
            => Check(!float.IsNaN(actual) && !float.IsInfinity(actual) && Math.Abs(expected - actual) < .00001f,
                label + " expected=" + expected.ToString("R", CultureInfo.InvariantCulture) + " actual=" + actual.ToString("R", CultureInfo.InvariantCulture));
        private static string RequireIsolatedCopy()
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string markerPath = Path.Combine(root, ".w0-isolated-project.json");
            if (!Application.isBatchMode || !File.Exists(markerPath)) throw new InvalidOperationException("Marked isolated batch project required.");
            var marker = JsonUtility.FromJson<IsolationMarker>(File.ReadAllText(markerPath));
            if (marker == null || string.IsNullOrEmpty(marker.sourceRoot) || string.IsNullOrEmpty(marker.projectRoot)
                || Path.GetFullPath(marker.projectRoot) != root || Path.GetFullPath(marker.sourceRoot) == root)
                throw new InvalidOperationException("Invalid isolation marker.");
            return root;
        }
        private static bool Within(string candidate, string parent)
            => candidate == parent || candidate.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
        private static void ObserveLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                report.consoleErrors.Add(type + ": " + message + "\n" + stack);
        }
        private static void Stop(string failure)
        {
            if (finishing) return;
            report.failure = failure; finishing = true;
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; else Finish();
        }
        private static void OnPlayState(PlayModeStateChange state)
        { if (finishing && state == PlayModeStateChange.EnteredEditMode) Finish(); }
        private static void Finish()
        {
            active = false;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayState;
            Application.logMessageReceived -= ObserveLog;
            EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled;
            EditorSettings.enterPlayModeOptions = previousOptions;
            report.status = report.failure != null || report.consoleErrors.Count != 0 ? "FAIL" : "PASS";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            SaveService.ResetStaticStateForTests();
            EditorApplication.Exit(report.failure == null && report.consoleErrors.Count == 0 ? 0 : 1);
        }
    }
}
