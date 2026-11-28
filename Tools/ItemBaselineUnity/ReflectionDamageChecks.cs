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
    public static class ReflectionDamageChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] private sealed class IsolationMarker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class HitObservation
        {
            public string label, block;
            public float incoming, hpBefore, hpAfter, hpApplied, reflected;
            public bool revived, died;
        }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, saveRoot;
            public string scope = "Actual isolated MainMenu-to-Hub reflection checks. Real committed HP loss is authoritative; no visual approval. Shield restoration seeds valid state; timer duration is not retested.";
            public int menuFrame, hubFrame, finalFrame, scenarios, acquisitionOrders;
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
            reportPath = Path.GetFullPath(Argument("-reflectionReport") ?? "output/reflection-damage-checks.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets")) || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", "reflection-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisReflectionChecks";
            PlayerSettings.productName = "ReflectionChecks_" + Guid.NewGuid().ToString("N");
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
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Reflection checks timed out.");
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
        private sealed class ReflectionProbe : IEnemyDamageGate
        {
            public int Calls;
            public float Total;
            public DamageBlockReason EvaluateDamage(EnemyController target, float finalDamage, HealthDeltaPreview preview)
            { Calls++; Total += finalDamage; return DamageBlockReason.None; }
        }
        private sealed class Target : IDisposable
        {
            public readonly EnemyController Enemy;
            public readonly ReflectionProbe Probe = new ReflectionProbe();
            private IDisposable lease;
            public Target(Vector3 origin)
            {
                var go = new GameObject("ReflectionRegressionEnemy");
                Enemy = go.AddComponent<EnemyController>();
                Configure(origin);
            }
            public void Configure(Vector3 origin)
            {
                lease?.Dispose();
                var position = origin + new Vector3(10, 0, 0);
                Enemy.Configure(null, new EnemySpawnRuleConfig { name = "ReflectionRegression", maxHealth = 100, expReward = 0 }, position, position);
                lease = Enemy.BindDamageGate(Probe);
            }
            public void Dispose() { lease?.Dispose(); if (Enemy != null) UnityEngine.Object.Destroy(Enemy.gameObject); }
        }
        private static PlayerController player;
        private static PlayerStats stats;
        private static PlayerItemManager inventory;
        private static PlayerItemCombatEffects effects;
        private static PlayerDamageCoordinator coordinator;
        private static Health health;

        private static void ExecuteChecks(PlayerController actualPlayer)
        {
            player = actualPlayer;
            stats = player.GetComponent<PlayerStats>(); inventory = player.GetComponent<PlayerItemManager>();
            effects = player.GetComponent<PlayerItemCombatEffects>(); coordinator = player.GetComponent<PlayerDamageCoordinator>();
            health = player.GetComponent<Health>();
            Check(stats != null && inventory != null && effects != null && coordinator != null && health != null,
                "actual Hub damage and item bindings exist");
            Check(inventory.ItemCount == 0, "fresh Hub inventory is empty");
            Check(ItemDefinitions.TryGet("reflective_skin", out var definition)
                && definition.LegacyDescription == "피격 시 실제 받은 피해의 75% 반사", "canonical reflection description is unchanged");
            Check(Get<float>(effects, "reflectiveSkinDamageRatio") == .75f, "actual Hub reflection ratio remains 75 percent");
            CheckFractional();
            CheckExoskeleton();
            CheckShield();
            CheckCombinedOrders();
            CheckBlocksAndOwnership();
            CheckSourceContinuity();
            CheckCommitCallbacks();
            CheckRevival();
            CheckLethalCap();
            Reset(10, "reflective_skin");
        }
        private static void CheckFractional()
        {
            Reset(10, "reflective_skin");
            using (var target = new Target(player.transform.position))
            {
                var source = effects.GetItemHealthEffectSource("reflective_skin", "reflection");
                for (int i = 1; i <= 16; i++)
                {
                    float loss = i % 4 == 0 ? 1 : 0;
                    var result = Hit(target, .25f, loss, loss * .75f, "quarter-HP step " + i);
                    Equal(10 - i / 4, stats.CurrentHealth, "quarter-HP player cumulative " + i);
                    Equal((i % 4) * .25f, stats.RuntimeStats.DamageRemainder(target.Enemy.GetHealthEffectSource("attack")), "quarter-HP pending player damage " + i);
                    AssertReflectedTotal(target, source, (i / 4) * .75f, "quarter-HP reflected cumulative " + i);
                }
                Check(target.Probe.Calls == 4, "sixteen fractional attempts emit reflection only on four actual HP losses");
            }
            report.scenarios++;
        }
        private static void CheckExoskeleton()
        {
            Reset(10, "reflective_skin", "exoskeleton");
            using (var target = new Target(player.transform.position))
            {
                var source = effects.GetItemHealthEffectSource("reflective_skin", "reflection");
                var losses = new[] { 0, 1, 1, 1 };
                var pending = new[] { .75f, .5f, .25f, 0f };
                for (int i = 0; i < losses.Length; i++)
                {
                    Hit(target, 1f, losses[i], losses[i] * .75f, "exoskeleton step " + (i + 1));
                    Equal(pending[i], stats.RuntimeStats.DamageRemainder(target.Enemy.GetHealthEffectSource("attack")), "exoskeleton pending " + i);
                    AssertReflectedTotal(target, source, i * .75f, "exoskeleton total " + i);
                }
                Equal(7, stats.CurrentHealth, "four reduced incoming HP remove three actual HP");
                Check(target.Probe.Calls == 3, "fractional first exoskeleton hit does not reflect");
            }
            report.scenarios++;
        }
        private static void CheckShield()
        {
            Reset(10, "reflective_skin", "platelet_membrane"); PrimeShield();
            using (var target = new Target(player.transform.position))
            {
                var source = effects.GetItemHealthEffectSource("reflective_skin", "reflection");
                var blocked = Hit(target, 1f, 0, 0, "full shield absorption");
                Check(blocked.HpBlock == DamageBlockReason.Absorbed, "one-HP shield absorbs one HP completely");
                Equal(0, Shield(), "fully used shield has zero remaining");
                Hit(target, 1f, 1, .75f, "hit after shield depletion");
                AssertReflectedTotal(target, source, .75f, "shield depletion reflection");
            }
            report.scenarios++;
            Reset(10, "reflective_skin", "platelet_membrane"); PrimeShield();
            using (var target = new Target(player.transform.position))
            {
                var source = effects.GetItemHealthEffectSource("reflective_skin", "reflection");
                Hit(target, 2.5f, 1, .75f, "partial shield absorption");
                Equal(.5f, stats.RuntimeStats.DamageRemainder(target.Enemy.GetHealthEffectSource("attack")), "shield overflow remainder");
                Hit(target, .5f, 1, .75f, "fractional shield overflow completes next HP");
                AssertReflectedTotal(target, source, 1.5f, "two HP lost after shield reflects one and a half");
            }
            report.scenarios++;
        }
        private static void CheckCombinedOrders()
        {
            string a = "reflective_skin", b = "exoskeleton", c = "platelet_membrane";
            var orders = new[] { new[] { a, b, c }, new[] { a, c, b }, new[] { b, a, c }, new[] { b, c, a }, new[] { c, a, b }, new[] { c, b, a } };
            foreach (var order in orders)
            {
                Reset(10, order); PrimeShield();
                using (var target = new Target(player.transform.position))
                {
                    var source = effects.GetItemHealthEffectSource(a, "reflection");
                    var losses = new[] { 0, 0, 1, 1 };
                    var pending = new[] { 0f, .5f, .25f, 0f };
                    for (int i = 0; i < losses.Length; i++)
                    {
                        Hit(target, 1f, losses[i], losses[i] * .75f, string.Join(" > ", order) + " step " + (i + 1));
                        Equal(pending[i], stats.RuntimeStats.DamageRemainder(target.Enemy.GetHealthEffectSource("attack")), "combined pending step " + i);
                        if (i == 0) Equal(.25f, Shield(), "damage reduction precedes shield consumption");
                    }
                    Equal(8, stats.CurrentHealth, "combined four hits remove two HP regardless of item order");
                    AssertReflectedTotal(target, source, 1.5f, "combined order final reflection");
                    Check(target.Probe.Calls == 2, "combined order reflects exactly twice");
                }
                report.acquisitionOrders++; report.scenarios++;
            }
        }
        private static void CheckBlocksAndOwnership()
        {
            Reset(10);
            using (var target = new Target(player.transform.position)) Hit(target, 2, 2, 0, "without reflective skin");
            report.scenarios++;
            Reset(10, "reflective_skin");
            using (var target = new Target(player.transform.position))
            {
                health.GrantTemporaryInvincibility(10);
                var result = Hit(target, 2, 0, 0, "invincible player", false);
                Check(result.HpBlock == DamageBlockReason.Invincible, "invincibility reports its block reason");
                Equal(0, stats.RuntimeStats.DamageRemainder(target.Enemy.GetHealthEffectSource("attack")), "invincibility does not queue player damage");
            }
            report.scenarios++;
            Reset(10, "reflective_skin");
            var noSource = coordinator.TryApplyIncoming(new EnemyDamageRequest(2, null));
            Equal(2, noSource.HpApplied, "missing attacker still applies incoming HP loss without exception");
            report.scenarios++;
            Reset(10, "reflective_skin");
            using (var target = new Target(player.transform.position))
            {
                var request = new EnemyDamageRequest(2, target.Enemy);
                target.Enemy.gameObject.SetActive(false);
                var result = coordinator.TryApplyIncoming(request);
                Equal(2, result.HpApplied, "inactive source request still commits damage");
                Equal(0, target.Probe.Total, "inactive attacker receives no reflection");
            }
            report.scenarios++;
            Reset(10, "reflective_skin");
            using (var target = new Target(player.transform.position))
            {
                var result = coordinator.ApplyBypassDamage(2, target.Enemy.GetHealthEffectSource("audit-bypass"));
                Equal(2, result.HpApplied, "bypass damage still commits");
                Equal(0, target.Probe.Total, "self/bypass path does not invent an attacker reflection");
            }
            report.scenarios++;
        }
        private static void CheckSourceContinuity()
        {
            Reset(10, "reflective_skin");
            using (var target = new Target(player.transform.position))
            {
                var old = effects.GetItemHealthEffectSource("reflective_skin", "reflection");
                Hit(target, 1, 1, .75f, "before item removal");
                Check(inventory.RemoveItem("reflective_skin"), "remove reflective skin");
                Hit(target, 1, 1, 0, "after item removal");
                Acquire("reflective_skin");
                var next = effects.GetItemHealthEffectSource("reflective_skin", "reflection");
                Check(old != next, "reacquisition owns a new reflection source");
                Hit(target, 1, 1, .75f, "after reacquisition");
                Equal(100, target.Enemy.Stats.CurrentHealth, "new acquisition does not combine with old pending .75");
                Equal(.75f, target.Enemy.Stats.DamageRemainder(old), "old target remainder stays isolated");
                Equal(.75f, target.Enemy.Stats.DamageRemainder(next), "new source retains its own .75");
            }
            report.scenarios++;
        }
        private static void CheckCommitCallbacks()
        {
            Reset(8, "reflective_skin");
            using (var target = new Target(player.transform.position))
            {
                bool called = false;
                Action<CharacterStats, CharacterHealthChangedEventArgs> callback = (sender, args) =>
                { if (!called && args.CurrentValue < args.PreviousValue) { called = true; stats.Heal(2); } };
                stats.RuntimeStats.HealthChanged += callback;
                try { Hit(target, 1, 1, .75f, "HP callback healing does not erase committed damage", true, false); }
                finally { stats.RuntimeStats.HealthChanged -= callback; }
                Check(called, "healing callback executed"); Equal(9, stats.CurrentHealth, "callback healed after one HP committed");
            }
            report.scenarios++;
            Reset(10, "reflective_skin");
            using (var target = new Target(player.transform.position))
            {
                uint generation = target.Enemy.SpawnGeneration; bool called = false;
                Action<CharacterStats, CharacterHealthChangedEventArgs> callback = (sender, args) =>
                { if (!called && args.CurrentValue < args.PreviousValue) { called = true; target.Configure(player.transform.position); } };
                stats.RuntimeStats.HealthChanged += callback;
                try { Hit(target, 1, 1, 0, "attacker recycled during HP callback"); }
                finally { stats.RuntimeStats.HealthChanged -= callback; }
                Check(called && target.Enemy.SpawnGeneration != generation, "attacker changed to a new generation");
                Equal(100, target.Enemy.Stats.CurrentHealth, "new attacker generation is not damaged by stale reflection");
            }
            report.scenarios++;
            Reset(10, "reflective_skin");
            using (var target = new Target(player.transform.position))
            {
                var old = effects.GetItemHealthEffectSource("reflective_skin", "reflection"); bool called = false;
                Action<CharacterStats, CharacterHealthChangedEventArgs> callback = (sender, args) =>
                { if (!called && args.CurrentValue < args.PreviousValue) { called = true; Check(inventory.RemoveItem("reflective_skin"), "callback removes skin"); } };
                stats.RuntimeStats.HealthChanged += callback;
                try { Hit(target, 1, 1, .75f, "item removal during commit preserves this hit's captured effect"); }
                finally { stats.RuntimeStats.HealthChanged -= callback; }
                Equal(.75f, target.Enemy.Stats.DamageRemainder(old), "current hit uses captured pre-removal source");
                Hit(target, 1, 1, 0, "subsequent hit after callback removal does not reflect");
            }
            report.scenarios++;
            Reset(10);
            using (var target = new Target(player.transform.position))
            {
                bool called = false;
                Action<CharacterStats, CharacterHealthChangedEventArgs> callback = (sender, args) =>
                { if (!called && args.CurrentValue < args.PreviousValue) { called = true; Acquire("reflective_skin"); } };
                stats.RuntimeStats.HealthChanged += callback;
                try { Hit(target, 1, 1, 0, "item acquired during commit cannot retroactively reflect"); }
                finally { stats.RuntimeStats.HealthChanged -= callback; }
                Check(called, "acquisition callback executed");
                Hit(target, 1, 1, .75f, "next hit uses newly acquired skin");
            }
            report.scenarios++;
        }
        private static void CheckRevival()
        {
            Reset(10, "reflective_skin", "split_regeneration"); inventory.SplitRegenerationUsedForRun = false;
            using (var target = new Target(player.transform.position))
            {
                var source = effects.GetItemHealthEffectSource("reflective_skin", "reflection");
                Hit(target, 1, 1, .75f, "reflection source before revival");
                stats.RuntimeStats.SetCurrentHealth(10);
                var result = Hit(target, 100, 6, 4.5f, "revival from ten HP to four HP");
                Check(result.Revived && !result.Died, "high-HP lethal hit revives"); Equal(4, stats.CurrentHealth, "revival final HP is four");
                AssertReflectedTotal(target, source, 5.25f, "revival hit preserves old reflected remainder");
            }
            report.scenarios++;
            Reset(1, "reflective_skin", "split_regeneration"); inventory.SplitRegenerationUsedForRun = false;
            using (var target = new Target(player.transform.position))
            {
                var result = Hit(target, 100, 0, 0, "revival from one HP to four HP", true, false);
                Check(result.Revived && !result.Died, "low-HP lethal hit revives"); Equal(4, stats.CurrentHealth, "revival can increase net HP without inventing loss");
            }
            report.scenarios++;
        }
        private static void CheckLethalCap()
        {
            Reset(2, "reflective_skin");
            // Keep the real stats/items/coordinator; suppress only player death presentation for this terminal boundary.
            coordinator.Bind(null, stats, null, effects);
            try
            {
                using (var target = new Target(player.transform.position))
                {
                    var source = effects.GetItemHealthEffectSource("reflective_skin", "reflection");
                    Hit(target, 1, 1, .75f, "pre-lethal reflected remainder");
                    var result = Hit(target, 100, 1, .75f, "overkill reflects remaining one HP, not incoming 100");
                    Check(result.Died && !result.Revived, "terminal hit reports death"); Equal(0, stats.CurrentHealth, "terminal HP reaches zero");
                    AssertReflectedTotal(target, source, 1.5f, "terminal hit preserves captured reflection source despite player lifetime change");
                }
            }
            finally { coordinator.Bind(player, stats, health, effects); Reset(10); }
            report.scenarios++;
        }
        private static DamageResult Hit(Target target, float amount, float expectedLoss, float expectedReflection,
            string label, bool endProtection = true, bool compareFinalHealth = true)
        {
            if (endProtection) Invoke(health, "StopInvincibilityRoutine");
            float beforeHp = stats.CurrentHealth, beforeReflection = target.Probe.Total; int beforeCalls = target.Probe.Calls;
            var result = coordinator.TryApplyIncoming(new EnemyDamageRequest(amount, target.Enemy));
            Check(result.HitAccepted, label + " accepted"); Equal(expectedLoss, result.HpApplied, label + " committed HP loss");
            if (compareFinalHealth) Equal(beforeHp - expectedLoss, stats.CurrentHealth, label + " current HP");
            Equal(expectedReflection, target.Probe.Total - beforeReflection, label + " reflected amount");
            Check(target.Probe.Calls - beforeCalls == (expectedReflection > 0 ? 1 : 0), label + " reflection delivered once or not at all");
            report.hits.Add(new HitObservation { label = label, incoming = amount, hpBefore = beforeHp, hpAfter = stats.CurrentHealth,
                hpApplied = result.HpApplied, reflected = target.Probe.Total - beforeReflection, block = result.HpBlock.ToString(), revived = result.Revived, died = result.Died });
            return result;
        }
        private static void AssertReflectedTotal(Target target, HealthEffectSource source, float expected, string label)
        {
            Equal(expected, target.Probe.Total, label + " emitted total");
            float whole = (float)Math.Floor(expected + .0000001f);
            Equal(100 - whole, target.Enemy.Stats.CurrentHealth, label + " enemy actual HP");
            Equal(expected - whole, target.Enemy.Stats.DamageRemainder(source), label + " enemy fractional remainder");
        }
        private static void Reset(int current, params string[] items)
        {
            inventory.ClearAllItems(); stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            health.ResetHealth(); stats.RuntimeStats.SetCurrentHealth(current);
            foreach (var id in items) Acquire(id);
        }
        private static void PrimeShield()
        {
            // Restore an ordinary valid saved shield state to test absorption without waiting twenty seconds.
            var saved = inventory.CaptureSavedItems();
            var shield = saved.Single(item => item.itemId == "platelet_membrane");
            shield.plateletMembraneShield = 1; shield.plateletMembraneCooldownRemaining = 20;
            inventory.RestoreSavedItems(saved);
            Equal(1, Shield(), "valid saved one-HP shield is restored");
        }
        private static float Shield() => inventory.CaptureSavedItems().Single(item => item.itemId == "platelet_membrane").plateletMembraneShield;
        private static void Acquire(string id) => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " reason=" + reason);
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
