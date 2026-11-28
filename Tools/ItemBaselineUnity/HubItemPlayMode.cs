// Diagnostic only: copy into a marked disposable project's Editor/W0 folder.
using System;
using System.Collections;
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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NecrocisEditor
{
    [Serializable]
    internal class HubItemReport
    {
        public string status, failure, unityVersion, projectRoot, saveRoot;
        public int menuFrame, hubFrame, finalFrame;
        public List<string> checks = new List<string>();
        public List<string> consoleErrors = new List<string>();
        public List<string> captures = new List<string>();
    }

    // Runs item scenarios in a real Normal session inside the marked disposable Unity project.
    internal static class HubItemPlayMode
    {
        [Serializable] private sealed class IsolationMarker { public string sourceRoot, projectRoot; }
        private static HubItemReport report;
        private static Func<PlayerController, IEnumerator> cases;
        public static string ReportPath { get; private set; }
        private static string saveRoot, firstGameplayScene;
        private static bool continueExistingSlot;
        private static double deadline, beginPlayAt;
        private static int phase, initialFrame, hubFrame;
        private static bool active, finishing, previousOptionsEnabled;
        private static EnterPlayModeOptions previousOptions;

        public static void Run(string suite, HubItemReport destination, Func<PlayerController, IEnumerator> scenario, bool allowGameView = false, string continueFrom = null, string initialScene = "Hub")
        {
            report = destination;
            cases = scenario;
            string projectRoot = RequireIsolatedCopy(allowGameView);
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Begin checks in Edit Mode.");
            ReportPath = Path.GetFullPath(Argument("-" + suite + "Report") ?? Path.Combine("output", suite + "-checks.json"));
            if (Within(ReportPath, Path.Combine(projectRoot, "Assets")) || Within(ReportPath, Path.Combine(projectRoot, "Packages"))
                || Within(ReportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", suite + "-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            firstGameplayScene = initialScene;
            continueExistingSlot = continueFrom != null;
            if (continueExistingSlot)
            {
                if (!Within(Path.GetFullPath(continueFrom), Path.Combine(projectRoot, "tmp")))
                    throw new InvalidOperationException("Continue only from an isolated play-mode test save.");
                foreach (var file in Directory.GetFiles(continueFrom, "*", SearchOption.AllDirectories))
                {
                    var copy = Path.Combine(saveRoot, Path.GetRelativePath(continueFrom, file));
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(file, copy);
                }
            }
            PlayerSettings.companyName = "NecrocisItemChecks";
            PlayerSettings.productName = suite + "_" + Guid.NewGuid().ToString("N");
            report.unityVersion = Application.unityVersion;
            report.projectRoot = projectRoot;
            report.saveRoot = saveRoot;
            phase = 0; active = true; finishing = false;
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
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Item checks timed out.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0
                        && EditorApplication.timeSinceStartup >= beginPlayAt) EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 4) return;
                if (phase == 0) { initialFrame = Time.frameCount; phase = 1; return; }
                if (phase == 1)
                {
                    if (Time.frameCount < initialFrame + 5) return;
                    var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
                    if (menu == null || menu.NewGameButton == null || menu.NormalDifficultyButton == null) return;
                    Check(SceneManager.GetActiveScene().name == "MainMenu", "actual MainMenu scene is active");
                    report.menuFrame = Time.frameCount;
                    if (continueExistingSlot)
                    {
                        Check(SaveService.HasContinueSave(GameDifficulty.Normal), "prior process Normal slot available");
                        menu.ContinueButton.onClick.Invoke();
                        // A single valid slot starts immediately. Multiple slots present the picker.
                        if (menu.ContinueOverlay.activeSelf)
                            HubCombatFixture.Get<UnityEngine.UI.Button>(menu, "normalContinueButton").onClick.Invoke();
                    }
                    else
                    {
                        Check(!SaveService.HasContinueSave(GameDifficulty.Normal), "fresh isolated save has no continue slot");
                        menu.NewGameButton.onClick.Invoke();
                        Check(menu.DifficultyOverlay.activeSelf, "New Game opens difficulty selection");
                        menu.NormalDifficultyButton.onClick.Invoke();
                    }
                    phase = 2; return;
                }
                if (phase == 2)
                {
                    if (SceneManager.GetActiveScene().name != firstGameplayScene) return;
                    hubFrame = Time.frameCount; phase = 3; return;
                }
                if (Time.frameCount < hubFrame + 30) return;
                report.hubFrame = hubFrame; report.finalFrame = Time.frameCount;
                Check(report.finalFrame >= hubFrame + 30, firstGameplayScene + " advances at least 30 frames");
                var players = UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                Check(players.Length == 1, "exactly one active player");
                Check(SaveService.HasActiveSession && !SaveService.IsRestorePending, "Normal session restoration completed");
                phase = 4;
                players[0].StartCoroutine(Drive(cases(players[0])));
            }
            catch (Exception error) { Stop(error.ToString()); }
        }

        private static System.Collections.IEnumerator Drive(System.Collections.IEnumerator cases)
        {
            while (true)
            {
                object next;
                try
                {
                    if (!cases.MoveNext()) { Stop(null); yield break; }
                    next = cases.Current;
                }
                catch (Exception error) { Stop(error.ToString()); yield break; }
                yield return next;
            }
        }

        internal static void Check(bool result, string label)
        {
            if (!result) throw new InvalidOperationException(label);
            report.checks.Add(label);
        }

        internal static void Capture(Camera camera, RenderTexture target, string name)
        {
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var previous = RenderTexture.active;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                texture.Apply();
                var pixels = texture.GetPixels32();
                var bg = pixels[0];
                Check(pixels.Count(c => Math.Abs(c.r - bg.r) + Math.Abs(c.g - bg.g) + Math.Abs(c.b - bg.b) > 14) > 120, "visible scene foreground " + name);
                string file = name + ".png";
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(ReportPath), file), texture.EncodeToPNG());
                report.captures.Add(file);
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.Destroy(texture);
            }
        }

        private static string RequireIsolatedCopy(bool allowGameView)
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string markerPath = Path.Combine(root, ".w0-isolated-project.json");
            if ((!Application.isBatchMode && !allowGameView) || !File.Exists(markerPath))
                throw new InvalidOperationException("Use a marked isolated project and the supported editor mode for this suite.");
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
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            GameplayFocusOwner.TestFocusOverride = null;
            SaveService.ResetStaticStateForTests();
            EditorApplication.Exit(report.failure == null && report.consoleErrors.Count == 0 ? 0 : 1);
        }
    }
}

