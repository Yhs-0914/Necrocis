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
    public static class BeamCombatChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] private sealed class IsolationMarker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class HitObservation
        {
            public string label;
            public float expected, emitted, enemyHp, remainder;
            public int calls;
        }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, saveRoot;
            public string scope = "Actual isolated MainMenu-to-Hub beam combat. Real RangedAttack, targeting, compatibility and queued coroutine execution with controlled positions/times. No visual approval.";
            public int menuFrame, hubFrame, finalFrame, scenarios, profiles, combinationOrders, nearestCases, compatibilityCases, callbackCases, largeTargetCases, delayedCases, delayedWaitFrames, lifecycleCases, atomicRevivalCases;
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
        private static bool? previousFocusOverride;
        private static double delayedWallStart;

        public static void Run()
        {
            string projectRoot = RequireIsolatedCopy();
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Begin checks in Edit Mode.");
            reportPath = Path.GetFullPath(Argument("-beamCombatReport") ?? "output/beam-combat-checks.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets")) || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", "beam-combat-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisBeamCombatChecks";
            PlayerSettings.productName = "BeamCombatChecks_" + Guid.NewGuid().ToString("N");
            report = new Report { unityVersion = Application.unityVersion, projectRoot = projectRoot, saveRoot = saveRoot };
            phase = 0; active = true; finishing = false;
            previousFocusOverride = GameplayFocusOwner.TestFocusOverride;
            GameplayFocusOwner.TestFocusOverride = true;
            SaveService.UseStorageRootForTests(saveRoot);
            previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            previousOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            Application.logMessageReceived += ObserveLog;
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.update += Tick;
            deadline = EditorApplication.timeSinceStartup + 600;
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
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Beam combat checks timed out.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0
                        && EditorApplication.timeSinceStartup >= beginPlayAt) EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 4) { AdvanceDelayedChecks(); return; }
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
                phase = 4; delayedIndex = 0; StartDelayedCase();
            }
            catch (Exception error) { Stop(error.ToString()); }
        }
        private sealed class DamageProbe : IEnemyDamageGate
        {
            public readonly List<float> Values = new List<float>();
            public readonly List<HealthEffectSource> Sources = new List<HealthEffectSource>();
            public DamageBlockReason Block;
            public Action OnHit;
            public DamageBlockReason EvaluateDamage(EnemyController target, float damage, HealthDeltaPreview preview)
            {
                Values.Add(damage); Sources.Add(preview.Source);
                var callback = OnHit; OnHit = null; callback?.Invoke();
                return Block;
            }
        }
        private sealed class Target : IDisposable
        {
            public readonly EnemyController Enemy;
            public readonly DamageProbe Probe = new DamageProbe();
            public readonly Dictionary<HealthEffectSource, decimal> ExpectedBySource = new Dictionary<HealthEffectSource, decimal>();
            public int CheckedCalls;
            private readonly IDisposable lease;
            public Target(Vector3 position)
            {
                var go = new GameObject("BeamCombatTarget"); go.transform.position = position;
                Enemy = go.AddComponent<EnemyController>();
                Enemy.Configure(null, new EnemySpawnRuleConfig { name = "BeamCombatTarget", maxHealth = 2000, expReward = 0, moveSpeed = 0, attackDamage = 0 }, position, position);
                lease = Enemy.BindDamageGate(Probe);
                Equal(2000, Enemy.Stats.CurrentHealth, "beam target starts at 2000 HP");
            }
            public Collider Collider => Enemy.GetComponent<Collider>();
            public void Dispose()
            {
                lease.Dispose();
                if (Enemy != null) { Enemy.gameObject.SetActive(false); UnityEngine.Object.Destroy(Enemy.gameObject); }
            }
        }
        private sealed class AttackFixture : IDisposable
        {
            public readonly Vector3 Origin, Direction, Right;
            private readonly GameObject firePointObject;
            private readonly Transform oldFirePoint;
            private readonly Vector3 oldPlayerPosition;
            private readonly float oldRange, oldOffset, oldHeight, oldExtra, oldBeamHeight, oldBaseAttack, oldChance, oldDelay;
            private readonly float oldUnstableMin, oldUnstableMax, oldUnstableThreshold;
            private readonly LayerMask oldMask;
            private readonly bool movedPlayer;
            public AttackFixture(bool nearPlayer = false)
            {
                oldPlayerPosition = player.transform.position;
                Origin = new Vector3(300 + ++fixtureLocation * 50, 20, 100);
                Direction = player.GetLogicalFacingDirection(); Direction = new Vector3(Direction.x, 0, Direction.z).normalized;
                if (Direction.sqrMagnitude < .0001f) Direction = Vector3.forward;
                Right = Vector3.Cross(Vector3.up, Direction);
                movedPlayer = nearPlayer;
                if (nearPlayer) player.transform.position = Origin;
                firePointObject = new GameObject("BeamCombatFirePoint"); firePointObject.transform.position = Origin;
                oldFirePoint = Get<Transform>(attack, "firePoint"); oldRange = Get<float>(attack, "projectileRange");
                oldOffset = Get<float>(attack, "projectileSpawnOffset"); oldHeight = Get<float>(attack, "projectileSpawnHeight");
                oldExtra = Get<float>(attack, "projectileSpawnExtraHeight"); oldBeamHeight = Get<float>(attack, "beamHeightOffset");
                oldMask = Get<LayerMask>(attack, "rangedTargetMask"); oldBaseAttack = stats.RuntimeStats.GetBaseValue(CharacterStatType.AttackPower);
                oldChance = Get<float>(effects, "cellProliferationChance"); oldDelay = Get<float>(attack, "cellProliferationDelay");
                oldUnstableMin = Get<float>(effects, "unstableCellMinProjectileSpeedMultiplier");
                oldUnstableMax = Get<float>(effects, "unstableCellMaxProjectileSpeedMultiplier");
                oldUnstableThreshold = Get<float>(effects, "unstableCellSlowThreshold");
                Set(attack, "firePoint", firePointObject.transform); Set(attack, "projectileRange", 40f); Set(attack, "projectileSpawnOffset", 0f);
                Set(attack, "projectileSpawnHeight", 0f); Set(attack, "projectileSpawnExtraHeight", 0f); Set(attack, "beamHeightOffset", .75f);
                Set(attack, "rangedTargetMask", (LayerMask)(~0)); Set(effects, "cellProliferationChance", 0f);
                Set(attack, "cellProliferationDelay", .5f); stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 100);
                Equal(100, PlayerCombatCalculator.GetBasicAttackDamage(stats), "real basic attack has controlled 100 base damage");
            }
            public void Dispose()
            {
                attack.StopAllCoroutines();
                Set(attack, "firePoint", oldFirePoint); Set(attack, "projectileRange", oldRange); Set(attack, "projectileSpawnOffset", oldOffset);
                Set(attack, "projectileSpawnHeight", oldHeight); Set(attack, "projectileSpawnExtraHeight", oldExtra); Set(attack, "beamHeightOffset", oldBeamHeight);
                Set(attack, "rangedTargetMask", oldMask); Set(attack, "cellProliferationDelay", oldDelay); Set(effects, "cellProliferationChance", oldChance);
                Set(effects, "unstableCellMinProjectileSpeedMultiplier", oldUnstableMin);
                Set(effects, "unstableCellMaxProjectileSpeedMultiplier", oldUnstableMax);
                Set(effects, "unstableCellSlowThreshold", oldUnstableThreshold);
                stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, oldBaseAttack);
                if (movedPlayer) player.transform.position = oldPlayerPosition;
                UnityEngine.Object.Destroy(firePointObject);
            }
        }
        private static readonly string[] BeamIds = { "luminous_tissue", "beam_organ", "focusing_organ" };
        private static readonly string[] PiercingIds = { "dilute_mucus", "piercing_mucus", "binding_mucus" };
        private static readonly decimal[] Bases = { .2m, .25m, .3m };
        private static PlayerController player;
        private static PlayerStats stats;
        private static PlayerItemManager inventory;
        private static PlayerItemCombatEffects effects;
        private static PlayerAttack attack;
        private static Health health;
        private static PlayerDamageCoordinator coordinator;
        private static int fixtureLocation;
        private static void ExecuteChecks(PlayerController actualPlayer)
        {
            player = actualPlayer; stats = player.GetComponent<PlayerStats>(); inventory = player.GetComponent<PlayerItemManager>();
            effects = player.GetComponent<PlayerItemCombatEffects>(); attack = player.GetComponent<PlayerAttack>();
            health = player.GetComponent<Health>(); coordinator = player.GetComponent<PlayerDamageCoordinator>();
            Check(stats != null && inventory != null && effects != null && attack != null && health != null && coordinator != null, "actual Hub beam bindings exist");
            Check(inventory.ItemCount == 0, "fresh Hub begins without items");
            CompleteStarterReward();
            for (int tier = 0; tier < 3; tier++)
            {
                Reset(BeamIds[tier]);
                var profile = effects.CaptureBeamProfile();
                Check(profile.MaxTargets == int.MaxValue, "beam profile direct target cap tier " + tier);
                Equal((float)Bases[tier], profile.DamageMultiplier, "beam profile base multiplier tier " + tier);
                Equal((float)(Bases[tier] * 100m), profile.ScaleDamage(100), "beam profile decimal scaling tier " + tier);
                report.profiles++;
                for (int piercing = -1; piercing < 3; piercing++)
                    foreach (bool reflux in new[] { false, true })
                        foreach (bool reversed in new[] { false, true }) CheckCombination(tier, piercing, reflux, reversed, false);
                CheckCombination(tier, 2, true, false, true);
                CheckMultiAndBack(tier);
                CheckHoming(tier);
                CheckSplit(tier);
                CheckExplosion(tier);
                CheckManyTargets(tier);
            }
            CheckNearest(); CheckGatedNearest(); CheckTieBreak(); CheckCallbackUpgrade(); CheckCallbackRemoval();
            Reset();
        }
        private static void CheckCombination(int tier, int piercing, bool reflux, bool reversed, bool reflected)
        {
            var ids = new List<string> { BeamIds[tier] };
            if (piercing >= 0) ids.Add(PiercingIds[piercing]);
            if (reflux) ids.Add("reflux_organ"); if (reflected) ids.Add("vascular_reflection");
            if (reversed) ids.Reverse(); Reset(ids.ToArray());
            decimal bonus = (piercing < 0 ? 0m : (piercing + 1) / 10m) + (reflux ? .2m : 0m) + (reflected ? .15m : 0m);
            decimal expected = 100m * Bases[tier] * (1m + bonus);
            string label = "tier " + tier + " pierce " + piercing + " reflux " + reflux + " reversed " + reversed + " reflection " + reflected;
            Equal((float)expected, effects.CaptureBeamProfile().ScaleDamage(100), label + " converted profile damage");
            using (var fixture = new AttackFixture())
            using (var far = new Target(fixture.Origin + fixture.Direction * 12))
            using (var near = new Target(fixture.Origin + fixture.Direction * 3))
            using (var middle = new Target(fixture.Origin + fixture.Direction * 7))
            {
                for (int repeat = 0; repeat < 4; repeat++)
                {
                    Fire(); Expect(near, new[] { expected }, label + " nearest pass " + repeat);
                    Expect(middle, new[] { expected }, label + " middle pass " + repeat);
                    Expect(far, new[] { expected }, label + " far pass " + repeat);
                }
            }
            report.combinationOrders++; report.scenarios++;
        }
        private static void CheckNearest()
        {
            Reset(BeamIds[0]);
            using (var fixture = new AttackFixture())
            using (var far = new Target(fixture.Origin + fixture.Direction * 12))
            using (var near = new Target(fixture.Origin + fixture.Direction * 4))
            using (var off = new Target(fixture.Origin + fixture.Direction * 2 + fixture.Right * 5))
            using (var dead = new Target(fixture.Origin + fixture.Direction * 2))
            {
                near.Enemy.gameObject.AddComponent<BoxCollider>().size = new Vector3(.5f, 1, .5f);
                dead.Enemy.TakeDamage(3000, HealthEffectSource.ForOwner(dead, "audit-dead"));
                int deadCalls = dead.Probe.Values.Count;
                Fire(); Expect(near, new[] { 20m }, "piercing pulse deduplicates receiving colliders");
                Expect(far, new[] { 20m }, "tier1 pulse also hits farther target");
                Expect(off, Array.Empty<decimal>(), "closer off-beam target excluded");
                Check(dead.Probe.Values.Count == deadCalls, "dead nearer target excluded");
            }
            report.nearestCases++; report.scenarios++;
        }
        private static void CheckGatedNearest()
        {
            Reset(BeamIds[0]);
            using (var fixture = new AttackFixture())
            using (var near = new Target(fixture.Origin + fixture.Direction * 3))
            using (var far = new Target(fixture.Origin + fixture.Direction * 8))
            {
                near.Probe.Block = DamageBlockReason.Immune; Fire();
                Check(near.Probe.Values.Count == 1, "nearest valid target still consumes single direct attempt when immune");
                Equal(20, near.Probe.Values[0], "immune nearest receives the direct request"); Equal(2000, near.Enemy.Stats.CurrentHealth, "immune gate preserves HP");
                Expect(far, new[] { 20m }, "piercing pulse continues past an immune target");
            }
            report.nearestCases++; report.scenarios++;
        }
        private static void CheckTieBreak()
        {
            Reset(BeamIds[0]);
            using (var fixture = new AttackFixture())
            using (var first = new Target(fixture.Origin + fixture.Direction * 5))
            using (var second = new Target(fixture.Origin + fixture.Direction * 5))
            {
                Check(first.Enemy.LogicalLife.Id < second.Enemy.LogicalLife.Id, "tie fixture has ordered logical lives");
                Fire(); Expect(first, new[] { 20m }, "first equal-distance target receives pulse");
                Expect(second, new[] { 20m }, "second equal-distance target also receives pulse");
            }
            report.nearestCases++; report.scenarios++;
        }
        private static void CheckMultiAndBack(int tier)
        {
            Reset(BeamIds[tier], "double_core", "laryngeal_nerve");
            using (var fixture = new AttackFixture())
            {
                var targets = new List<Target>();
                try
                {
                    float half = effects.GetSpreadAngleForCount(2) / 2f;
                    foreach (float angle in new[] { -half, half })
                    {
                        var direction = Quaternion.Euler(0, angle, 0) * fixture.Direction;
                        targets.Add(new Target(fixture.Origin + direction * 29)); targets.Add(new Target(fixture.Origin + direction * 36));
                    }
                    targets.Add(new Target(fixture.Origin - fixture.Direction * 5)); targets.Add(new Target(fixture.Origin - fixture.Direction * 10));
                    Fire();
                    for (int i = 0; i < 4; i++) Expect(targets[i], new[] { 100m * Bases[tier] * .7m }, "multishot target " + i + " tier " + tier);
                    for (int i = 4; i < 6; i++) Expect(targets[i], new[] { 100m * Bases[tier] * .75m }, "back beam target " + i + " tier " + tier);
                }
                finally { foreach (var target in targets) target.Dispose(); }
            }
            report.compatibilityCases++; report.scenarios++;
        }
        private static void CheckHoming(int tier)
        {
            Reset(BeamIds[tier], "homing_cell");
            using (var fixture = new AttackFixture(true))
            {
                Vector3 aimed = Quaternion.Euler(0, 30, 0) * fixture.Direction;
                using (var first = new Target(fixture.Origin + aimed * 6))
                using (var second = new Target(fixture.Origin + aimed * 12))
                using (var outsideCone = new Target(fixture.Origin + Quaternion.Euler(0, -70, 0) * fixture.Direction * 3))
                {
                    Fire(); Expect(first, new[] { 100m * Bases[tier] }, "homing nearest in front cone tier " + tier);
                    Expect(second, new[] { 100m * Bases[tier] }, "homing second line target tier " + tier);
                    Expect(outsideCone, Array.Empty<decimal>(), "closer target outside aim cone ignored tier " + tier);
                }
            }
            report.compatibilityCases++; report.scenarios++;
        }
        private static void CheckSplit(int tier)
        {
            Reset(BeamIds[tier], "split_tissue");
            using (var fixture = new AttackFixture())
            using (var first = new Target(fixture.Origin + fixture.Direction * 4))
            using (var second = new Target(fixture.Origin + fixture.Direction * 10))
            {
                var old = new HashSet<Projectile>(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)); Fire();
                var children = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Where(p => !old.Contains(p) && Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.SplitChild).ToArray();
                try
                {
                    Check(children.Length == 2, "one beam line spawns exactly two split children tier " + tier);
                    foreach (var child in children) Equal((float)(100m * Bases[tier] * .35m), Get<float>(child, "damage"), "split child receives correct beam-derived damage tier " + tier);
                    Expect(first, new[] { 100m * Bases[tier] }, "split-compatible direct first target tier " + tier);
                    Expect(second, new[] { 100m * Bases[tier] }, "split-compatible direct second target tier " + tier);
                    using (var childTarget = new Target(fixture.Origin + fixture.Right * 10))
                    {
                        children[0].transform.position = childTarget.Enemy.transform.position; Physics.SyncTransforms();
                        Invoke(children[0], "HandleHit", childTarget.Collider);
                        Expect(childTarget, new[] { 100m * Bases[tier] * .35m }, "split child actual hit tier " + tier);
                        Check(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Count(p => !old.Contains(p)) == 1,
                            "split child does not generate further children tier " + tier);
                    }
                }
                finally { foreach (var child in children) if (child != null) child.gameObject.SetActive(false); }
            }
            report.compatibilityCases++; report.scenarios++;
        }
        private static void CheckExplosion(int tier)
        {
            Reset(BeamIds[tier], "explosive_blood_cell");
            using (var fixture = new AttackFixture())
            using (var primary = new Target(fixture.Origin + fixture.Direction * 4))
            using (var neighbor = new Target(fixture.Origin + fixture.Direction * 4 + fixture.Right * 2))
            using (var far = new Target(fixture.Origin + fixture.Direction * 12))
            {
                Fire(); decimal expected = 100m * Bases[tier] * .7m;
                Expect(primary, new[] { expected }, "explosive beam direct primary tier " + tier);
                Expect(neighbor, new[] { expected }, "separate explosion can hit off-line neighbor even for one-target beam tier " + tier);
                Expect(far, new[] { expected }, "explosive beam direct far target tier " + tier);
            }
            report.compatibilityCases++; report.scenarios++;
        }
        private static void CheckManyTargets(int tier)
        {
            Reset(BeamIds[tier]);
            using (var fixture = new AttackFixture())
            {
                var targets = new List<Target>();
                try
                {
                    for (int i = 0; i < 65; i++) targets.Add(new Target(fixture.Origin + fixture.Direction * (2 + i * .3f)));
                    Fire(); foreach (var target in targets) Expect(target, new[] { 100m * Bases[tier] }, "beam exceeds initial overlap buffer without omissions tier " + tier);
                }
                finally { foreach (var target in targets) target.Dispose(); }
            }
            report.largeTargetCases++; report.scenarios++;
        }
        private static void CheckCallbackUpgrade()
        {
            Reset(BeamIds[0], "double_core");
            using (var fixture = new AttackFixture())
            {
                var targets = new List<Target>(); bool upgraded = false;
                try
                {
                    float half = effects.GetSpreadAngleForCount(2) / 2f;
                    foreach (float angle in new[] { -half, half })
                    {
                        Vector3 dir = Quaternion.Euler(0, angle, 0) * fixture.Direction;
                        targets.Add(new Target(fixture.Origin + dir * 29)); targets.Add(new Target(fixture.Origin + dir * 36));
                    }
                    foreach (var target in targets) target.Probe.OnHit = () => { if (!upgraded) { upgraded = true; Acquire(BeamIds[2]); } };
                    Fire(); Check(upgraded, "first synchronous hit upgrades beam family");
                    for (int i = 0; i < targets.Count; i++) Expect(targets[i], new[] { 14m }, "entire initial volley keeps tier1 cap and damage target " + i);
                    Fire(); foreach (var target in targets) Expect(target, new[] { 21m }, "next volley uses tier3 snapshot");
                }
                finally { foreach (var target in targets) target.Dispose(); }
            }
            report.callbackCases++; report.scenarios++;
        }
        private static void CheckCallbackRemoval()
        {
            Reset(BeamIds[2]);
            using (var fixture = new AttackFixture())
            using (var first = new Target(fixture.Origin + fixture.Direction * 4))
            using (var second = new Target(fixture.Origin + fixture.Direction * 9))
            {
                bool removed = false;
                Action remove = () => { if (!removed) { removed = true; Check(inventory.RemoveItem(BeamIds[2]), "callback removes beam"); } };
                first.Probe.OnHit = remove; second.Probe.OnHit = remove; Fire();
                Check(removed, "removal callback executed"); Expect(first, new[] { 30m }, "current beam first hit retained after callback removal");
                Expect(second, new[] { 30m }, "current beam remaining hit retained after callback removal");
            }
            report.callbackCases++; report.scenarios++;
        }
        private static int delayedIndex, delayedStage, delayedFrame;
        private static float delayedStart;
        private static AttackFixture delayedFixture;
        private static readonly List<Target> delayedTargets = new List<Target>();
        private static HealthEffectSource delayedSource;
        private static bool delayedDeathBound;
        private static Scene delayedOriginalScene, delayedTemporaryScene;
        private static void StartDelayedCase()
        {
            var contexts = InputManager.ExistingInstance?.Contexts;
            string pauseOwners = contexts == null ? "none" : string.Join(",", Get<Dictionary<long, object>>(contexts.Pause, "owners").Values.Select(x => x.GetType().Name));
            Check(Time.timeScale > 0f, "scaled game time is running under the scoped Editor focus fixture; scale=" + Time.timeScale
                + " focus=" + GameplayFocusOwner.TestFocusOverride + " top=" + contexts?.TopOwner?.GetType().Name + " pauseOwners=" + pauseOwners);
            delayedWallStart = EditorApplication.timeSinceStartup;
            if (delayedIndex >= 14) { Reset(); Stop(null); return; }
            int tier = delayedIndex == 4 ? 2 : 0;
            Reset(BeamIds[tier], "cell_proliferation");
            delayedFixture = new AttackFixture(delayedIndex == 7);
            Set(effects, "cellProliferationChance", 1f);
            if (delayedIndex == 8)
            {
                Acquire("unstable_cell");
                Set(effects, "unstableCellMinProjectileSpeedMultiplier", .5f);
                Set(effects, "unstableCellMaxProjectileSpeedMultiplier", .5f);
                Set(effects, "unstableCellSlowThreshold", .8f);
            }
            if (delayedIndex == 9) { Acquire(PiercingIds[2]); Acquire("reflux_organ"); }
            if (delayedIndex == 13)
            {
                inventory.SplitRegenerationUsedForRun = false;
                Acquire("split_regeneration");
            }
            delayedTargets.Add(new Target(delayedFixture.Origin + delayedFixture.Direction * 4));
            delayedTargets.Add(new Target(delayedFixture.Origin + delayedFixture.Direction * 10));
            delayedSource = effects.GetItemHealthEffectSource("cell_proliferation", "beam");
            delayedStart = Time.time; delayedFrame = Time.frameCount; delayedStage = 0;
            decimal initialDamage = delayedIndex == 8 ? 26m : delayedIndex == 9 ? 30m : 100m * Bases[tier];
            Fire(); Expect(delayedTargets[0], new[] { initialDamage }, "delayed case " + delayedIndex + " initial primary");
            Expect(delayedTargets[1], new[] { initialDamage }, "delayed case " + delayedIndex + " initial far");
            switch (delayedIndex)
            {
                case 0: Acquire(BeamIds[2]); break;
                case 1: Check(inventory.RemoveItem(BeamIds[0]), "remove beam while reserved"); break;
                case 2: Check(inventory.RemoveItem("cell_proliferation"), "remove proliferation while reserved"); break;
                case 3:
                    Check(inventory.RemoveItem(BeamIds[0]), "remove beam while reserved together");
                    Check(inventory.RemoveItem("cell_proliferation"), "remove proliferation while reserved together"); break;
                case 4:
                    Check(inventory.RemoveItem(BeamIds[2]), "remove high beam while reserved"); Acquire(BeamIds[0]); break;
                case 5: attack.enabled = false; break;
                case 6:
                    coordinator.Bind(null, stats, null, effects); delayedDeathBound = true;
                    coordinator.ApplyBypassDamage(stats.MaxHealth + 1, HealthEffectSource.ForOwner(stats, "beam-audit-death"));
                    Check(stats.IsDead, "owner is actually dead before delayed execution"); break;
                case 7: PrepareLiveComposition(); break;
                case 8:
                    Set(effects, "unstableCellMinProjectileSpeedMultiplier", 1.5f);
                    Set(effects, "unstableCellMaxProjectileSpeedMultiplier", 1.5f); break;
                case 9:
                    Check(inventory.RemoveItem(PiercingIds[2]), "remove high piercing after reserving converted beam");
                    Acquire(PiercingIds[0]);
                    Check(inventory.RemoveItem("reflux_organ"), "remove reflux after reserving converted beam"); break;
                case 10:
                    Check(SaveService.TrySaveActiveRun(out string saveError), "save actual session while beam reservation is pending: " + saveError);
                    string saveFile = new SaveFileStore(saveRoot).GetPath("normal.json");
                    Check(File.Exists(saveFile), "queued-session fixture writes isolated normal save file");
                    var saved = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(saveFile));
                    Check(saved.schemaVersion == 2 && saved.player.items.Any(x => x.itemId == BeamIds[0])
                        && saved.player.items.Any(x => x.itemId == "cell_proliferation"), "pending-beam save retains both owned items under schema2");
                    SaveService.UseStorageRootForTests(saveRoot);
                    Check(SaveService.TryContinue(GameDifficulty.Normal, out saveError), "continue actual saved session before queued beam fires: " + saveError);
                    Check(SaveService.TryRestorePendingSession(out var biome, out saveError), "restore actual session before queued beam fires: " + saveError);
                    Check(biome == BiomeType.None && !SaveService.IsRestorePending && inventory.ContainsItem(BeamIds[0])
                        && inventory.ContainsItem("cell_proliferation"), "restored session owns the same items but not the former live reservation");
                    Check(player == PlayerController.Instance && attack.isActiveAndEnabled && !player.IsDead,
                        "in-place restore keeps same active living player, so cancellation cannot rely on object destruction");
                    break;
                case 11:
                    delayedOriginalScene = SceneManager.GetActiveScene();
                    delayedTemporaryScene = SceneManager.CreateScene("BeamReservationLifecycle_" + Guid.NewGuid().ToString("N"));
                    Check(SceneManager.SetActiveScene(delayedTemporaryScene), "switch active scene to a temporary empty scene while reservation is pending");
                    Check(SceneManager.GetActiveScene().handle != delayedOriginalScene.handle
                        && player == PlayerController.Instance && attack.isActiveAndEnabled, "persistent player remains active across scene-handle change");
                    break;
                case 12:
                    attack.enabled = false; attack.enabled = true;
                    Check(attack.isActiveAndEnabled && !player.IsDead, "attack is already re-enabled before delayed deadline");
                    break;
                case 13:
                    stats.RuntimeStats.SetCurrentHealth(1);
                    var revival = coordinator.ApplyBypassDamage(100, HealthEffectSource.ForOwner(stats, "beam-audit-atomic-revival"));
                    Check(revival.Revived && !revival.Died && attack.isActiveAndEnabled,
                        "atomic split regeneration changes health lifetime without disabling attack");
                    Equal(4, stats.CurrentHealth, "atomic revival retains existing four-HP behavior");
                    break;
            }
        }
        private static void PrepareLiveComposition()
        {
            foreach (var target in delayedTargets) target.Enemy.gameObject.SetActive(false);
            Acquire("double_core"); Acquire("laryngeal_nerve"); Acquire("homing_cell");
            Vector3 aimed = Quaternion.Euler(0, 30, 0) * delayedFixture.Direction;
            var aimAnchor = new Target(delayedFixture.Origin + aimed * 6); aimAnchor.Collider.enabled = false; delayedTargets.Add(aimAnchor);
            float half = effects.GetSpreadAngleForCount(2) / 2f;
            foreach (float angle in new[] { -half, half })
                delayedTargets.Add(new Target(delayedFixture.Origin + Quaternion.Euler(0, angle, 0) * aimed * 30));
            delayedTargets.Add(new Target(delayedFixture.Origin - aimed * 5));
            Physics.SyncTransforms();
        }
        private static void AdvanceDelayedChecks()
        {
            if (EditorApplication.timeSinceStartup - delayedWallStart > 20)
                throw new TimeoutException("Reserved beam fixture did not advance: timeScale=" + Time.timeScale + " frame=" + Time.frameCount);
            float elapsed = Time.time - delayedStart;
            if (delayedStage == 0 && elapsed >= .25f)
            {
                foreach (var target in delayedTargets) Check(target.Probe.Values.Count == target.CheckedCalls, "reserved volley has not fired before .5 seconds case " + delayedIndex);
                delayedStage = 1;
            }
            if (delayedStage == 1 && elapsed >= .7f)
            {
                if (delayedIndex == 7)
                {
                    Expect(delayedTargets[0], Array.Empty<decimal>(), "live composition old primary inactive");
                    Expect(delayedTargets[1], Array.Empty<decimal>(), "live composition old far inactive");
                    Expect(delayedTargets[2], Array.Empty<decimal>(), "aim anchor is not a receiving collider");
                    Expect(delayedTargets[3], new[] { 9.8m }, "reserved base uses live double-core left line and homing");
                    Expect(delayedTargets[4], new[] { 9.8m }, "reserved base uses live double-core right line and homing");
                    Expect(delayedTargets[5], new[] { 10.5m }, "reserved base uses live rear shot");
                    Check(delayedTargets[3].Probe.Sources.Last() == delayedSource && delayedTargets[4].Probe.Sources.Last() == delayedSource,
                        "forward reserved lines retain original proliferation source");
                }
                else if (delayedIndex == 5 || delayedIndex == 6 || delayedIndex == 10 || delayedIndex == 11 || delayedIndex == 12)
                {
                    foreach (var target in delayedTargets) Expect(target, Array.Empty<decimal>(), "owner/session lifecycle boundary cancels reservation case " + delayedIndex);
                }
                else
                {
                    decimal amount = delayedIndex == 4 ? 21m : delayedIndex == 8 ? 18.2m : delayedIndex == 9 ? 21m : 14m;
                    Expect(delayedTargets[0], new[] { amount }, "reserved profile damage primary case " + delayedIndex);
                    Expect(delayedTargets[1], new[] { amount }, "reserved profile target cap far case " + delayedIndex);
                    Check(delayedTargets[0].Probe.Sources.Last() == delayedSource, "queued attack retains captured source after inventory mutation case " + delayedIndex);
                }
                delayedStage = 2;
            }
            if (delayedStage == 2 && elapsed >= 1.2f)
            {
                foreach (var target in delayedTargets) Check(target.Probe.Values.Count == target.CheckedCalls, "reserved volley executes at most once case " + delayedIndex);
                Check(Time.frameCount > delayedFrame, "real frames advanced during delayed case " + delayedIndex);
                report.delayedWaitFrames += Time.frameCount - delayedFrame; report.delayedCases++; report.scenarios++;
                if (delayedIndex >= 10 && delayedIndex <= 12) report.lifecycleCases++;
                if (delayedIndex == 13) report.atomicRevivalCases++;
                CleanupDelayed(); delayedIndex++; StartDelayedCase();
            }
        }
        private static void CleanupDelayed()
        {
            if (attack != null) { attack.StopAllCoroutines(); attack.enabled = true; }
            if (delayedDeathBound) { coordinator.Bind(player, stats, health, effects); delayedDeathBound = false; health.ResetHealth(); }
            foreach (var target in delayedTargets) target.Dispose(); delayedTargets.Clear();
            delayedFixture?.Dispose(); delayedFixture = null;
            if (delayedTemporaryScene.IsValid() && delayedTemporaryScene.isLoaded)
            {
                if (delayedOriginalScene.IsValid() && delayedOriginalScene.isLoaded) SceneManager.SetActiveScene(delayedOriginalScene);
                SceneManager.UnloadSceneAsync(delayedTemporaryScene);
            }
            delayedTemporaryScene = default; delayedOriginalScene = default;
        }
        private static void Fire() { Physics.SyncTransforms(); Invoke(attack, "RangedAttack"); }
        private static void Expect(Target target, decimal[] expected, string label)
        {
            int count = target.Probe.Values.Count - target.CheckedCalls;
            Check(count == expected.Length, label + " hit count expected=" + expected.Length + " actual=" + count);
            for (int i = 0; i < expected.Length; i++)
            {
                int index = target.CheckedCalls + i; float actual = target.Probe.Values[index];
                Equal((float)expected[i], actual, label + " emitted damage");
                var source = target.Probe.Sources[index]; target.ExpectedBySource.TryGetValue(source, out decimal total);
                target.ExpectedBySource[source] = total + expected[i];
                report.hits.Add(new HitObservation { label = label, expected = (float)expected[i], emitted = actual,
                    enemyHp = target.Enemy.Stats.CurrentHealth, remainder = target.Enemy.Stats.DamageRemainder(source), calls = count });
            }
            target.CheckedCalls = target.Probe.Values.Count;
            decimal whole = 0;
            foreach (var pair in target.ExpectedBySource)
            {
                decimal floor = decimal.Floor(pair.Value); whole += floor;
                Equal((float)(pair.Value - floor), target.Enemy.Stats.DamageRemainder(pair.Key), label + " exact source remainder");
            }
            Equal(2000 - (float)whole, target.Enemy.Stats.CurrentHealth, label + " exact settled HP");
        }
        private static void CompleteStarterReward()
        {
            var reward = SaveService.FindWorldReward(CampaignRewardRules.StarterRewardId);
            var ui = player.GetComponent<PlayerItemInventoryUI>();
            Check(reward != null && ui != null, "actual Hub starter reward and inventory UI exist");
            if (!reward.collected)
            {
                if (!ui.IsOpen) Invoke(ui, "TryOpenStartingReward");
                Check(ui.IsOpen, "actual mandatory starter choice is open");
                var choices = Get<List<string>>(ui, "rewardOptions");
                string choice = choices.First(inventory.CanAcquireItem);
                Invoke(ui, "SelectReward", choice);
                Check(reward.collected && !ui.IsOpen, "actual starter button callback claims reward and closes its pause lease");
                inventory.ClearAllItems();
                health.ResetHealth();
            }
            Check(Time.timeScale > 0f, "real starter selection resumes scaled gameplay time");
        }

        private static void Reset(params string[] ids)
        {
            attack?.StopAllCoroutines(); inventory.ClearAllItems(); health.ResetHealth();
            foreach (var id in ids) Acquire(id);
        }
        private static void Acquire(string id) => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " reason=" + reason);
        private static void Set(object instance, string field, object value) => instance.GetType().GetField(field, Fields).SetValue(instance, value);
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
            if (EditorApplication.isPlaying) report.finalFrame = Time.frameCount;
            CleanupDelayed();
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
            GameplayFocusOwner.TestFocusOverride = previousFocusOverride;
            report.status = report.failure != null || report.consoleErrors.Count != 0 ? "FAIL" : "PASS";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            SaveService.ResetStaticStateForTests();
            EditorApplication.Exit(report.failure == null && report.consoleErrors.Count == 0 ? 0 : 1);
        }
    }
}
