// Actual input, time, combat, lifecycle and rendered checks in a marked disposable project only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NecrocisEditor
{
    public static class SustainedBeamChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        [Serializable] private sealed class Marker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class Hit { public double time; public float damage; public string effect; }
        [Serializable] private sealed class Case { public string name; public int hits, frame; public double time; public float[] damage; }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, projectRoot, saveRoot, graphicsDevice;
            public string scope = "Actual MainMenu/Hub and virtual W input; controlled runtime stats and captureDeltaTime; current clock and combo semantics, lifecycle and optional real URP renders. Not a natural encounter balance approval.";
            public int menuFrame, hubFrame, finalFrame;
            public List<string> checks = new List<string>(), consoleErrors = new List<string>(), captures = new List<string>();
            public List<Case> cases = new List<Case>();
        }
        private sealed class Probe : IEnemyDamageGate
        {
            public readonly List<Hit> hits = new List<Hit>();
            public Action onHit;
            public DamageBlockReason EvaluateDamage(EnemyController target, float damage, HealthDeltaPreview preview)
            {
                hits.Add(new Hit { time = Time.timeAsDouble, damage = damage, effect = preview.Source.EffectId });
                var callback = onHit; onHit = null; callback?.Invoke();
                return DamageBlockReason.None;
            }
        }
        private sealed class Target : IDisposable
        {
            public EnemyController enemy;
            public readonly Probe probe = new Probe();
            private readonly IDisposable lease;
            public Target(Vector3 point)
            {
                var go = new GameObject("SustainedBeamTarget"); go.transform.position = point;
                enemy = go.AddComponent<EnemyController>();
                enemy.Configure(null, new EnemySpawnRuleConfig { name = "Beam fixture", maxHealth = 50000, expReward = 0, moveSpeed = 0, attackDamage = 0 }, point, point);
                lease = enemy.BindDamageGate(probe);
            }
            public void Dispose() { lease.Dispose(); if (enemy != null) { enemy.gameObject.SetActive(false); UnityEngine.Object.Destroy(enemy.gameObject); } }
        }
        private static Report report;
        private static string reportPath, saveRoot, captureDir;
        private static bool active, finishing, previousOptionsEnabled;
        private static bool? previousFocus;
        private static EnterPlayModeOptions previousOptions;
        private static double deadline, beginAt;
        private static int phase, frame, hubFrame, routineFrame;
        private static float oldCaptureDelta;
        private static IEnumerator routine;
        private static SustainedBeamFrameDriver frameDriver;
        private static double caseDeadline;
        private static Keyboard keyboard;
        private static InputSettings originalInputSettings, fixtureInputSettings;
        private static PlayerController player;
        private static PlayerStats stats;
        private static PlayerItemManager inventory;
        private static PlayerItemCombatEffects effects;
        private static PlayerAttack attack;
        private static Transform muzzle;
        private static Target near, far;
        private static readonly Vector3 Origin = new Vector3(3000, 20, 3000);
        private static readonly string[] Ids = { "luminous_tissue", "beam_organ", "focusing_organ" };
        private static readonly HashSet<string> voidLaunches = new HashSet<string>();
        private static readonly Dictionary<string, float> splitLaunches = new Dictionary<string, float>();
        private static Camera captureCamera;
        private static RenderTexture captureTarget;

        public static void Run()
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string markerPath = Path.Combine(root, ".w0-isolated-project.json");
            if (!Application.isBatchMode || !File.Exists(markerPath)) throw new InvalidOperationException("Marked isolated batch project required.");
            var marker = JsonUtility.FromJson<Marker>(File.ReadAllText(markerPath));
            if (Path.GetFullPath(marker.projectRoot) != root || Path.GetFullPath(marker.sourceRoot) == root) throw new InvalidOperationException("Invalid isolate marker.");
            reportPath = Path.GetFullPath(Argument("-sustainedReport") ?? "output/sustained-beam.json");
            foreach (string folder in new[] { "Assets", "Packages", "ProjectSettings" })
                if (reportPath.StartsWith(Path.Combine(root, folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new InvalidOperationException("Report must be outside game files.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            captureDir = Argument("-sustainedVisualDir");
            if (captureDir != null) Directory.CreateDirectory(captureDir);
            saveRoot = Path.Combine(root, "tmp", "sustained-saves-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisSustainedChecks"; PlayerSettings.productName = "Beam_" + Guid.NewGuid().ToString("N");
            report = new Report { projectRoot = root, saveRoot = saveRoot, graphicsDevice = SystemInfo.graphicsDeviceType.ToString() };
            active = true; finishing = false; phase = 0; routineFrame = -1;
            previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled; previousOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            previousFocus = GameplayFocusOwner.TestFocusOverride; GameplayFocusOwner.TestFocusOverride = true;
            SaveService.UseStorageRootForTests(saveRoot); Application.runInBackground = true;
            oldCaptureDelta = Time.captureDeltaTime;
            EditorApplication.update += Tick; EditorApplication.playModeStateChanged += PlayState; Application.logMessageReceived += Log;
            deadline = EditorApplication.timeSinceStartup + 300;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single); beginAt = EditorApplication.timeSinceStartup + 2;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void IsolateStorage() { if (active) SaveService.UseStorageRootForTests(saveRoot); }
        private static void Tick()
        {
            if (!active || finishing) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Sustained beam checks timed out.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0 && EditorApplication.timeSinceStartup >= beginAt) EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 0) { frame = Time.frameCount; phase = 1; return; }
                if (phase == 1)
                {
                    if (Time.frameCount < frame + 5) return;
                    var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>(); if (menu == null || menu.NewGameButton == null || menu.NormalDifficultyButton == null) return;
                    report.menuFrame = Time.frameCount; menu.NewGameButton.onClick.Invoke(); menu.NormalDifficultyButton.onClick.Invoke(); phase = 2; return;
                }
                if (phase == 2) { if (SceneManager.GetActiveScene().name != "Hub") return; hubFrame = Time.frameCount; phase = 3; return; }
                if (phase == 3)
                {
                    if (Time.frameCount < hubFrame + 30) return;
                    report.hubFrame = hubFrame; Setup(); routine = Cases(); phase = 4;
                    frameDriver = new GameObject("SustainedBeamFrameDriver").AddComponent<SustainedBeamFrameDriver>();
                    frameDriver.Advance = AdvanceRoutine;
                }

            }
            catch (Exception error) { Stop(error.ToString()); }
        }
        private static void AdvanceRoutine()
        {
            if (!active || finishing || phase != 4) return;
            try
            {
                if (Time.frameCount == routineFrame) return;
                routineFrame = Time.frameCount;
                foreach (var p in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                {
                    if (Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.VoidCellChild)
                        voidLaunches.Add(p.GetInstanceID() + ":" + Get<uint>(p, "launchGeneration"));
                    if (Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.SplitChild)
                        splitLaunches[p.GetInstanceID() + ":" + Get<uint>(p, "launchGeneration")] = Get<float>(p, "damage");
                }
                if (!routine.MoveNext()) Stop(null);
                else if (Time.timeAsDouble > caseDeadline) throw new TimeoutException("Case clock expired: W=" + InputManager.Instance.RangedAttackAction.IsPressed() + " readable=" + InputManager.Instance.Gameplay.CanReadGameplay + " active=" + Get<bool>(attack, "sustainedBeamActive") + " release=" + Get<bool>(attack, "sustainedNeedsRelease") + " facing=" + player.GetLogicalFacingDirection() + " position=" + player.transform.position + " near=" + near.enemy.transform.position + " hits=" + near.probe.hits.Count + " lines=" + Lines().Count + " time=" + Time.timeAsDouble + " lastAttack=" + Get<double>(attack, "lastAttackTime"));
            }
            catch (Exception error) { Stop(error.ToString()); }
        }
        private static void Setup()
        {
            player = PlayerController.Instance; Check(player != null, "actual Hub player exists");
            stats = player.GetComponent<PlayerStats>(); inventory = player.GetComponent<PlayerItemManager>();
            effects = player.GetComponent<PlayerItemCombatEffects>(); attack = player.GetComponent<PlayerAttack>();
            var reward = SaveService.FindWorldReward(CampaignRewardRules.StarterRewardId); var ui = player.GetComponent<PlayerItemInventoryUI>();
            if (!reward.collected)
            {
                if (!ui.IsOpen) Invoke(ui, "TryOpenStartingReward");
                Invoke(ui, "SelectReward", Get<List<string>>(ui, "rewardOptions").First(inventory.CanAcquireItem));
            }
            Check(reward.collected && !ui.IsOpen && Time.timeScale > 0, "real starter selection resumes gameplay");
            inventory.ClearAllItems();
            originalInputSettings = InputSystem.settings;
            fixtureInputSettings = UnityEngine.Object.Instantiate(originalInputSettings);
            fixtureInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            fixtureInputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = fixtureInputSettings;
            keyboard = InputSystem.AddDevice<Keyboard>("SustainedBeamFixture");
            Time.captureDeltaTime = 1f / 60f;
            player.transform.position = Origin;
            var body = player.GetComponent<Rigidbody>(); if (body != null) { body.isKinematic = false; body.constraints = RigidbodyConstraints.FreezeAll; }
            muzzle = new GameObject("SustainedBeamMuzzle").transform; muzzle.position = Origin;
            ConfigureAttack();
            near = new Target(Origin + Vector3.forward * 3); far = new Target(Origin + Vector3.forward * 7);
            Physics.SyncTransforms();
        }
        private static void ConfigureAttack()
        {
            Set(attack, "firePoint", muzzle); Set(attack, "projectileRange", 10f); Set(attack, "attackCooldown", .75f);
            Set(attack, "projectileSpawnOffset", 0f); Set(attack, "projectileSpawnHeight", 0f); Set(attack, "projectileSpawnExtraHeight", 0f); Set(attack, "beamHeightOffset", .75f);
            Set(attack, "rangedTargetMask", (LayerMask)(~0)); Set(player, "lastMoveDirection", Vector3.forward);
            stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 100); stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            stats.RuntimeStats.SetCurrentHealth(stats.MaxHealth); Set(effects, "cellProliferationChance", 0f);
            Equal(100, PlayerCombatCalculator.GetBasicAttackDamage(stats), "controlled base damage100");
        }
        private static IEnumerator Cases()
        {
            for (int tier = 0; tier < 3; tier++)
            {
                Reset(Ids[tier]); SetKeys(); yield return null; yield return null; SetKeys(Key.W);
                while (near.probe.hits.Count == 0) yield return null;
                double start = near.probe.hits[0].time;
                while (Time.timeAsDouble < start + .71) yield return null;
                int expected = new[] { 20, 25, 30 }[tier];
                var display = attack.ReadBasicAttackDisplay();
                Equal(expected, display.RangedDamage, "display uses actual beam pulse basis tier" + tier);
                Equal(.25f, display.RangedInterval, "display uses actual beam pulse interval tier" + tier);
                Check(near.probe.hits.Count == 3 && far.probe.hits.Count == 3, "tier" + tier + " held W gives three pulses to both targets; near=" + near.probe.hits.Count + " far=" + far.probe.hits.Count + " elapsed=" + (Time.timeAsDouble - start));
                foreach (var hit in near.probe.hits) Equal(expected, hit.damage, "tier" + tier + " independent pulse damage");
                Check(Lines().Count == 1 && Lines()[0].gameObject.activeSelf, "one persistent renderer during held W tier" + tier);
                Record("tier" + tier + "-hold"); Capture("tier" + (tier + 1) + "-held");
                SetKeys(); yield return null; yield return null;
                int count = near.probe.hits.Count; double end = Time.timeAsDouble + .4;
                while (Time.timeAsDouble < end) yield return null;
                Check(near.probe.hits.Count == count && Lines().Count == 0, "release stops damage and persistent visuals tier" + tier);
                Capture("tier" + (tier + 1) + "-released");
            }
            Reset(Ids[0]); SetKeys(); yield return null; yield return null; SetKeys(Key.W);
            while (near.probe.hits.Count == 0) yield return null;
            double first = near.probe.hits[0].time;
            for (int i = 0; i < 4; i++) { SetKeys(); yield return null; SetKeys(Key.W); yield return null; }
            Check(Time.timeAsDouble - first < .25 && near.probe.hits.Count == 1, "rapid release/repress does not bypass pulse cooldown");
            SetKeys(); yield return null; yield return null;

            Reset(Ids[1]); stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed, 2); SetKeys(Key.W);
            while (near.probe.hits.Count == 0) yield return null;
            first = near.probe.hits[0].time; while (Time.timeAsDouble < first + .71) yield return null;
            Check(near.probe.hits.Count == 6, "attack speed2 gives six pulses before .75seconds"); Record("speed2");
            SetKeys(); yield return null; yield return null;

            Reset(Ids[0], "dilute_mucus", "reflux_organ"); SetKeys(Key.W);
            while (near.probe.hits.Count == 0) yield return null;
            Equal(26, near.probe.hits[0].damage, "tier1 piercing/reflux bonuses remain additive");
            Acquire(Ids[2]); int before = near.probe.hits.Count;
            while (near.probe.hits.Count == before) yield return null;
            Equal(39, near.probe.hits.Last().damage, "next held pulse uses upgraded tier3 and original bonuses");
            var oldLine = Lines()[0]; Set(player, "lastMoveDirection", Vector3.right); yield return null; yield return null;
            var line = Lines()[0].GetComponent<LineRenderer>();
            Check(Vector3.Dot((HubCombatFixture.BeamSegment(line)).normalized, Vector3.right) > .99f, "held renderer follows changed facing between pulses");
            Check(oldLine == Lines()[0], "turning reuses the existing renderer"); Capture("turned");
            Set(player, "lastMoveDirection", Vector3.forward);
            Check(inventory.RemoveItem(Ids[2]), "remove live beam stage"); yield return null; yield return null;
            Check(Lines().Count == 0, "item removal releases held renderers");
            Acquire(Ids[0]); while (Lines().Count == 0) yield return null;
            Equal(26, near.probe.hits.Last().damage, "reacquired stage1 uses current damage instead of removed stage3");
            SetKeys(); yield return null; yield return null;

            Reset(Ids[1]); SetKeys(Key.W); while (near.probe.hits.Count == 0) yield return null;
            first = near.probe.hits[0].time;
            far.enemy.transform.position = Origin + Vector3.right * 20; Physics.SyncTransforms();
            while (Time.timeAsDouble < first + .56) yield return null;
            Check(near.probe.hits.Count == 3 && far.probe.hits.Count == 1, "target leaving beam stops receiving later periods");
            far.enemy.transform.position = Origin + Vector3.forward * 7; Physics.SyncTransforms();
            while (Time.timeAsDouble < first + .81) yield return null;
            Check(far.probe.hits.Count == 2, "target re-entering beam receives next period only");
            Record("target-exit-entry"); SetKeys(); yield return null; yield return null;

            Reset(Ids[0], "overheated_organ", "void_cell", "rupture_muscle");
            Set(effects, "voidCellChance", 1f); Set(effects, "overheatPerStackAttackSpeedBonus", 0f); Set(effects, "overheatMaxStacks", 100);
            // The 060 target and its child must be on actual playable floor.
            Vector3 offset = HubRoom.Instance.GetPlayerSpawnPosition() - Origin;
            player.transform.position += offset;
            muzzle.position += offset;
            near.enemy.transform.position += offset;
            far.enemy.transform.position += offset;
            Physics.SyncTransforms();
            voidLaunches.Clear(); SetKeys(Key.W);
            while (near.probe.hits.Count == 0) yield return null;
            first = near.probe.hits[0].time; while (Time.timeAsDouble < first + 1.56) yield return null;
            Equal(3, (int)HubCombatFixture.Call(Get<object>(Get<object>(effects, "timed"), "overheatRuntime"), "StacksAt", Time.timeAsDouble), "overheat advances three times across seven beam periods");
            Equal(3, inventory.CaptureSavedItems().Single(row => row.itemId == "rupture_muscle").ruptureMuscleAttacks, "rupture receives three basic-attack notifications");
            Check(voidLaunches.Count == 3, "guaranteed void proc launches three children, not seven; actual=" + voidLaunches.Count);
            Record("basic-trigger-cadence"); SetKeys(); yield return null; yield return null;
            player.transform.position -= offset;
            muzzle.position -= offset;
            near.enemy.transform.position -= offset;
            far.enemy.transform.position -= offset;
            Physics.SyncTransforms();

            Reset(Ids[1], "cell_proliferation"); Set(effects, "cellProliferationChance", 1f); SetKeys(Key.W);
            while (near.probe.hits.Count == 0) yield return null;
            first = near.probe.hits[0].time; while (Time.timeAsDouble < first + .31) yield return null;
            Check(near.probe.hits.Count == 2, "two direct periods reserve two proliferation attacks");
            SetKeys(); yield return null; yield return null;
            while (Time.timeAsDouble < first + .91) yield return null;
            Check(near.probe.hits.Count == 4, "two already reserved attacks execute after W release");
            Equal(17.5f, near.probe.hits[2].damage, "reserved pulse keeps70percent of25damage"); Equal(17.5f, near.probe.hits[3].damage, "second pulse is independently reserved");
            Check(Lines().Count == 0, "reserved flashes do not create a new sustained channel"); Record("proliferation-after-release");

            Reset(Ids[0], "split_tissue"); SetKeys(Key.W);
            while (near.probe.hits.Count == 0) yield return null;
            first = near.probe.hits[0].time; while (Time.timeAsDouble < first + .56) yield return null;
            Check(splitLaunches.Count == 6, "three periods split once per line, not once per held segment; launches=" + splitLaunches.Count);
            foreach (float damage in splitLaunches.Values) Equal(7, damage, "tier1 nominal20 creates tier2 child7");
            Record("split-each-period"); SetKeys(); yield return null; yield return null;

            Reset(Ids[2], "double_core", "laryngeal_nerve"); SetKeys(Key.W);
            while (Lines().Count == 0) yield return null;
            Check(Lines().Count == 3, "held double-core plus backshot has exactly three maintained lines"); Capture("multi-back");
            inventory.RemoveItem("double_core"); inventory.RemoveItem("laryngeal_nerve"); yield return null; yield return null;
            Check(Lines().Count == 1, "removing extra lines returns unused renderer instances");
            Time.timeScale = 0; yield return null; yield return null;
            Check(Lines().Count == 0, "pause removes maintained visuals"); Time.timeScale = 1;
            int heldCount = near.probe.hits.Count; double until = Time.timeAsDouble + .3; while (Time.timeAsDouble < until) yield return null;
            Check(near.probe.hits.Count == heldCount, "unpausing with W still held requires release");
            SetKeys(); yield return null; yield return null; SetKeys(Key.W); while (Lines().Count == 0) yield return null;
            attack.enabled = false; Check(Lines().Count == 0, "disable immediately returns all held renderers"); attack.enabled = true;
            yield return null; yield return null; Check(Lines().Count == 0, "re-enable with held W cannot resurrect channel");
            SetKeys(); yield return null; yield return null;

            Reset(Ids[1]); SetKeys(Key.W); while (Lines().Count == 0) yield return null;
            Check(SaveService.TrySaveActiveRun(out string error), "save while W is held: " + error);
            SaveService.UseStorageRootForTests(saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out error), "continue held-beam save: " + error);
            Check(SaveService.TryRestorePendingSession(out var biome, out error), "restore held-beam save: " + error);
            Check(Lines().Count == 0 && inventory.ContainsItem(Ids[1]), "restore retains tier but releases unsaved channel");
            yield return null; yield return null; Check(Lines().Count == 0, "held W after restore does not restart channel");
            ConfigureAttack(); player.transform.position = Origin; SetKeys(); yield return null; yield return null; SetKeys(Key.W);
            while (Lines().Count == 0) yield return null;
            Check(inventory.ContainsItem(Ids[1]), "fresh input after restore uses saved beam stage");
            SetKeys(); yield return null; yield return null;

            Reset(Ids[0]); Time.captureDeltaTime = .1f; SetKeys(Key.W);
            while (near.probe.hits.Count == 0) yield return null;
            first = near.probe.hits[0].time; while (Time.timeAsDouble < first + 1.05) yield return null;
            Check(near.probe.hits.Count == 5, "10fps fixture retains .25second cadence without frame-rounding drift"); Record("10fps");
            SetKeys(); yield return null; yield return null; Time.captureDeltaTime = 1f / 60f;

            Reset(Ids[0]); Time.captureDeltaTime = .6f; SetKeys(Key.W);
            while (near.probe.hits.Count == 0) yield return null;
            first = near.probe.hits[0].time; while (Time.timeAsDouble < first + 1.1) yield return null;
            Check(near.probe.hits.Count == 5, "long frame processes elapsed periods instead of dropping hits"); Record("long-frame-catchup");
            SetKeys(); yield return null; yield return null; Time.captureDeltaTime = 1f / 60f;

            Reset(Ids[0]); SetKeys(Key.W); while (near.probe.hits.Count == 0) yield return null;
            InputContextLease callbackModal = null;
            near.probe.onHit = () => callbackModal = InputManager.Instance.Contexts.Register(new object(), 10000, true);
            Time.captureDeltaTime = .6f;
            while (callbackModal == null) yield return null;
            Check(near.probe.hits.Count == 2 && Time.timeScale == 0, "a hit callback opens modal during the first overdue period");
            Check(Lines().Count == 0, "mid-hit pause cancels later overdue periods in the same frame");
            callbackModal.Dispose(); Time.captureDeltaTime = 1f / 60f;
            SetKeys(); yield return null; yield return null;

            Reset(); SetKeys(Key.W); double normalEnd = Time.timeAsDouble + 1.0; while (Time.timeAsDouble < normalEnd) yield return null;
            Check(near.probe.hits.Count == 1, "ordinary projectile W remains press-only rather than held autofire"); Record("ordinary-W-regression");
            SetKeys(); yield return null; yield return null;

            Reset(Ids[0]); SetKeys(Key.W); while (Lines().Count == 0) yield return null;
            using (InputManager.Instance.Contexts.Register(new object(), 10000, false, blocksGameplay: true))
            {
                int beforeModal = near.probe.hits.Count; yield return null; yield return null;
                Check(Lines().Count == 0 && near.probe.hits.Count == beforeModal, "non-pausing modal blocks both held damage and visuals");
            }
            yield return null; yield return null; Check(Lines().Count == 0, "modal dismissal requires fresh W input");
            SetKeys(); yield return null; yield return null; SetKeys(Key.W); while (Lines().Count == 0) yield return null;
            GameplayFocusOwner.TestFocusOverride = false;
            yield return null; yield return null;
            Check(Lines().Count == 0 && Time.timeScale == 0, "focus loss uses real focus/pause/input-owner transition to stop channel");
            GameplayFocusOwner.TestFocusOverride = true; yield return null; yield return null;
            Check(Lines().Count == 0, "focus return with held W waits for neutral input");
            SetKeys(); yield return null; yield return null; SetKeys(Key.W); while (Lines().Count == 0) yield return null;
            Scene original = SceneManager.GetActiveScene(); Scene temporary = SceneManager.CreateScene("SustainedBoundary_" + Guid.NewGuid().ToString("N"));
            Check(SceneManager.SetActiveScene(temporary), "switch active scene with a living persistent player");
            yield return null; yield return null; Check(Lines().Count == 0, "active scene boundary stops the held channel");
            SceneManager.SetActiveScene(original); var unload = SceneManager.UnloadSceneAsync(temporary);
            while (!unload.isDone) yield return null;
            Check(Lines().Count == 0, "returning to original scene cannot revive old held input");
            SetKeys(); yield return null; yield return null;

            Reset(Ids[0]); SetKeys(Key.W); while (Lines().Count == 0) yield return null;
            var coordinator = player.GetComponent<PlayerDamageCoordinator>(); var health = player.GetComponent<Health>();
            coordinator.Bind(null, stats, null, effects);
            coordinator.ApplyBypassDamage(stats.MaxHealth + 1, HealthEffectSource.ForOwner(stats, "sustained-audit-death"));
            Check(stats.IsDead, "controlled owner health actually reaches death"); yield return null; yield return null;
            Check(Lines().Count == 0, "dead owner cannot retain a maintained beam");
            coordinator.Bind(player, stats, health, effects); health.ResetHealth(); SetKeys(); yield return null; yield return null;
        }
        private static void Reset(params string[] ids)
        {
            caseDeadline = Time.timeAsDouble + 5;
            splitLaunches.Clear();
            attack.StopAllCoroutines(); Invoke(attack, "StopSustainedBeam", false); inventory.ClearAllItems();
            foreach (var p in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)) p.gameObject.SetActive(false);
            Set(attack, "lastAttackTime", float.NegativeInfinity); Set(attack, "lastBasicAttackEventTime", double.NegativeInfinity);
            Set(attack, "sustainedNeedsRelease", false); ConfigureAttack();
            near.probe.hits.Clear(); far.probe.hits.Clear();
            Set(effects, "voidCellChance", .2f); Set(effects, "overheatPerStackAttackSpeedBonus", .06f); Set(effects, "overheatMaxStacks", 10);
            foreach (string id in ids) Acquire(id); Physics.SyncTransforms();
        }
        private static List<Component> Lines() => ((IEnumerable)Get<object>(attack, "sustainedVisuals")).Cast<Component>().ToList();
        private static void SetKeys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        private static void Record(string name) => report.cases.Add(new Case { name = name, hits = near.probe.hits.Count, damage = near.probe.hits.Select(x => x.damage).ToArray(), time = Time.timeAsDouble, frame = Time.frameCount });
        private static void Capture(string name)
        {
            if (captureDir == null) return;
            Check(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "graphics available for " + name);
            if (captureCamera == null)
            {
                captureCamera = new GameObject("SustainedCaptureCamera").AddComponent<Camera>(); captureCamera.enabled = false;
                captureCamera.orthographic = true; captureCamera.orthographicSize = 12; captureCamera.clearFlags = CameraClearFlags.SolidColor;
                captureCamera.backgroundColor = new Color(.06f, .07f, .09f); captureCamera.cullingMask = 1 << 31;
                captureCamera.transform.position = Origin + new Vector3(0, 24, 0); captureCamera.transform.rotation = Quaternion.Euler(90, 0, 0);
                captureTarget = new RenderTexture(960, 720, 24); captureTarget.Create();
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Images/enemy/B세포 IDLE (1).png");
                Check(sprite != null, "render fixture uses an existing game enemy sprite");
                foreach (var target in new[] { near, far })
                {
                    var visual = new GameObject("BeamTargetSprite"); visual.transform.SetParent(target.enemy.transform, false);
                    visual.transform.localPosition = new Vector3(0, .6f, 0); visual.transform.rotation = Quaternion.Euler(90, 0, 0);
                    var sr = visual.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingOrder = 100; visual.layer = 31;
                }
            }
            foreach (var visual in Lines())
            {
                visual.gameObject.layer = 31;
                var line = visual.GetComponent<LineRenderer>();
                Equal(2f * effects.BeamRadius * 1.15f, line.endWidth, name + " visible width matches hit diameter");
                Check(line.enabled && !visual.GetComponent<RuntimePoolAutoReturn>().enabled, name + " maintained line does not auto-expire between pulses");
            }
            RenderPipeline.SubmitRenderRequest(captureCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = captureTarget });
            var prior = RenderTexture.active; var tex = new Texture2D(960, 720, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = captureTarget; tex.ReadPixels(new Rect(0, 0, 960, 720), 0, 0); tex.Apply();
                var pixels = tex.GetPixels32(); var bg = pixels[0];
                int foreground = pixels.Count(c => Math.Abs(c.r - bg.r) + Math.Abs(c.g - bg.g) + Math.Abs(c.b - bg.b) > 12);
                Check(foreground > 50, name + " contains rendered scene foreground");
                string file = Path.Combine(captureDir, name + ".png"); File.WriteAllBytes(file, tex.EncodeToPNG()); report.captures.Add(file);
            }
            finally { RenderTexture.active = prior; UnityEngine.Object.Destroy(tex); }
        }
        private static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Private).GetValue(o);
        private static void Set(object o, string name, object value) => o.GetType().GetField(name, Private).SetValue(o, value);
        private static void Invoke(object o, string name, params object[] args) => o.GetType().GetMethod(name, Private).Invoke(o, args);
        private static void Acquire(string id) => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " " + reason);
        private static void Equal(float expected, float actual, string label) => Check(Math.Abs(expected - actual) < .0001f, label + " expected=" + expected + " actual=" + actual);
        private static void Check(bool value, string label) { if (!value) throw new InvalidOperationException(label); report.checks.Add(label); }
        private static string Argument(string name) { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        private static void Log(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.consoleErrors.Add(type + ": " + message + "\n" + stack); }
        private static void Stop(string error)
        {
            if (finishing) return; finishing = true; report.failure = error; report.finalFrame = Time.frameCount;
            if (frameDriver != null) { frameDriver.Advance = null; UnityEngine.Object.Destroy(frameDriver.gameObject); }
            Time.timeScale = 1; Time.captureDeltaTime = oldCaptureDelta;
            if (keyboard != null) { InputSystem.RemoveDevice(keyboard); keyboard = null; }
            if (originalInputSettings != null) InputSystem.settings = originalInputSettings;
            if (fixtureInputSettings != null) UnityEngine.Object.Destroy(fixtureInputSettings);
            near?.Dispose(); far?.Dispose(); if (attack != null) { attack.StopAllCoroutines(); Invoke(attack, "StopSustainedBeam", false); }
            if (captureCamera != null) UnityEngine.Object.Destroy(captureCamera.gameObject);
            if (captureTarget != null) { captureTarget.Release(); UnityEngine.Object.Destroy(captureTarget); }
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; else Finish();
        }
        private static void PlayState(PlayModeStateChange state) { if (finishing && state == PlayModeStateChange.EnteredEditMode) Finish(); }
        private static void Finish()
        {
            active = false; EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= PlayState; Application.logMessageReceived -= Log;
            EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled; EditorSettings.enterPlayModeOptions = previousOptions; GameplayFocusOwner.TestFocusOverride = previousFocus;
            report.status = report.failure == null && report.consoleErrors.Count == 0 ? "PASS" : "FAIL";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true)); SaveService.ResetStaticStateForTests(); EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
        }
    }
    [DefaultExecutionOrder(30000)]
    public sealed class SustainedBeamFrameDriver : MonoBehaviour
    {
        public Action Advance;
        private void LateUpdate() => Advance?.Invoke();
    }

}
