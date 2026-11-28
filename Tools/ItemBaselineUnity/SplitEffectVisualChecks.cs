// Rendered integration evidence only. Copy to a marked disposable project's Editor/W0 folder.
// Run with graphics enabled (omit -nographics); no game assets or settings are saved.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NecrocisEditor
{
    public static class SplitEffectVisualChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private const int CaptureLayer = 31;
        private const string SpritePath = "Assets/_Project/Art/Images/enemy/B세포 IDLE (1).png";
        [Serializable] private sealed class Marker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class Capture
        {
            public string name, file;
            public int frame, foregroundPixels;
        }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, saveRoot, graphicsDevice, spriteAsset;
            public string scope = "Actual MainMenu-to-Hub, real split spawning and SplitChild hit, existing status renderers and URP render requests. Controlled sprite pose/camera/layer/stats. Rendered evidence requires human inspection; not a natural-play or tier-art approval.";
            public string executionVisual = "No dedicated execution effect exists in current execution handler; existing generic enemy hit/death feedback is separate.";
            public bool graphicsEnabled, renderedEvidenceProduced, humanVisualApproval;
            public int menuFrame, hubFrame, finalFrame, cases;
            public List<string> checks = new List<string>();
            public List<string> consoleErrors = new List<string>();
            public List<Capture> captures = new List<Capture>();
        }
        private static readonly string[] Names = { "poison", "bleed", "slow", "combined-acid" };
        private static readonly string[][] Items =
        {
            new[] { "toxic_mucosa" }, new[] { "hemorrhage_organ" }, new[] { "freezing_nerve" },
            new[] { "toxic_mucosa", "hemorrhage_organ", "freezing_nerve", "acidic_rupture" }
        };
        private static Report report;
        private static string reportPath, saveRoot, outputDir;
        private static bool active, finishing, previousOptionsEnabled;
        private static bool? previousFocus;
        private static EnterPlayModeOptions previousOptions;
        private static double deadline, beginPlayAt;
        private static int phase, initialFrame, hubFrame, caseIndex, caseFrame;
        private static float hitTime;
        private static PlayerController player;
        private static PlayerItemManager inventory;
        private static PlayerItemCombatEffects effects;
        private static EnemyController enemy;
        private static SpriteRenderer body;
        private static EnemyStatusEffectController status;
        private static Sprite sprite;
        private static Camera camera;
        private static RenderTexture target;
        private static readonly Vector3 Origin = new Vector3(3000, 20, 3000);

        public static void Run()
        {
            string root = RequireIsolatedCopy();
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Begin in Edit Mode.");
            reportPath = Path.GetFullPath(Argument("-visualReport") ?? "output/split-effect-visuals.json");
            foreach (string folder in new[] { "Assets", "Packages", "ProjectSettings" })
                if (Within(reportPath, Path.Combine(root, folder))) throw new InvalidOperationException("Report cannot be inside game assets/settings.");
            outputDir = Path.GetDirectoryName(reportPath); Directory.CreateDirectory(outputDir);
            saveRoot = Path.Combine(root, "tmp", "split-visual-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisSplitVisualChecks";
            PlayerSettings.productName = "VisualChecks_" + Guid.NewGuid().ToString("N");
            report = new Report { unityVersion = Application.unityVersion, projectRoot = root, saveRoot = saveRoot,
                graphicsDevice = SystemInfo.graphicsDeviceType.ToString(), graphicsEnabled = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null,
                spriteAsset = SpritePath };
            active = true; finishing = false; phase = 0;
            previousFocus = GameplayFocusOwner.TestFocusOverride; GameplayFocusOwner.TestFocusOverride = true;
            SaveService.UseStorageRootForTests(saveRoot);
            previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled; previousOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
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
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Visual checks timed out.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0 && EditorApplication.timeSinceStartup >= beginPlayAt)
                        EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 0) { initialFrame = Time.frameCount; phase = 1; return; }
                if (phase == 1)
                {
                    if (Time.frameCount < initialFrame + 5) return;
                    var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
                    if (menu == null || menu.NewGameButton == null || menu.NormalDifficultyButton == null) return;
                    report.menuFrame = Time.frameCount;
                    Check(SceneManager.GetActiveScene().name == "MainMenu", "real MainMenu active");
                    menu.NewGameButton.onClick.Invoke(); menu.NormalDifficultyButton.onClick.Invoke(); phase = 2; return;
                }
                if (phase == 2)
                {
                    if (SceneManager.GetActiveScene().name != "Hub") return;
                    hubFrame = Time.frameCount; phase = 3; return;
                }
                if (phase == 3)
                {
                    if (Time.frameCount < hubFrame + 30) return;
                    report.hubFrame = hubFrame;
                    Setup(); caseIndex = 0; BeginCase(); return;
                }
                if (phase == 4 && Time.frameCount >= caseFrame + 2)
                {
                    CaptureFrame(Names[caseIndex] + "-before");
                    HitWithRealSplitChild(); hitTime = Time.time; caseFrame = Time.frameCount; phase = 5; return;
                }
                if (phase == 5 && Time.frameCount >= caseFrame + 2 && Time.time >= hitTime + .25f)
                {
                    AssertOverlays(true); CaptureFrame(Names[caseIndex] + "-after");
                    status.ResetEffects(); ClearPuddles(); caseFrame = Time.frameCount; phase = 6; return;
                }
                if (phase == 6 && Time.frameCount >= caseFrame + 2)
                {
                    AssertOverlays(false); CaptureFrame(Names[caseIndex] + "-cleared");
                    enemy.gameObject.SetActive(false);
                    Check(enemy.GetComponentsInChildren<SpriteRenderer>(true).Where(x => x.name.Contains("Overlay")).All(x => !x.enabled),
                        "enemy disable leaves all status overlays disabled");
                    DestroyEnemy(); report.cases++; caseIndex++;
                    if (caseIndex == Names.Length) { report.renderedEvidenceProduced = true; Stop(null); }
                    else BeginCase();
                }
            }
            catch (Exception error) { Stop(error.ToString()); }
        }
        private static void Setup()
        {
            Check(report.graphicsEnabled, "graphics device is active; omit -nographics when running this tool");
            player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            inventory = player != null ? player.GetComponent<PlayerItemManager>() : null;
            effects = player != null ? player.GetComponent<PlayerItemCombatEffects>() : null;
            Check(player != null && inventory != null && effects != null, "actual Hub player/item bindings exist");
            Check(SaveService.HasActiveSession && !SaveService.IsRestorePending, "actual Normal session is ready");
            CompleteStarterReward();
            sprite = AssetDatabase.LoadAllAssetsAtPath(SpritePath).OfType<Sprite>().OrderBy(x => x.name, StringComparer.Ordinal).FirstOrDefault();
            Check(sprite != null, "real existing B-cell idle sprite loads");
            camera = new GameObject("SplitEffectCaptureCamera").AddComponent<Camera>();
            camera.enabled = false; camera.orthographic = true; camera.orthographicSize = 2.25f; camera.aspect = 1f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.035f, .04f, .055f, 1);
            camera.cullingMask = 1 << CaptureLayer; camera.nearClipPlane = .1f; camera.farClipPlane = 30;
            camera.transform.position = Origin + new Vector3(0, 3.2f, -5);
            camera.transform.LookAt(Origin + Vector3.up * .15f);
            var data = camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false; data.renderShadows = false;
            target = new RenderTexture(640, 640, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.name = "SplitEffectEvidence"; target.Create();
            Check(GraphicsSettings.currentRenderPipeline != null, "existing project render pipeline is active");
            Check(RenderPipeline.SupportsRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target }),
                "installed URP supports SingleCameraRequest");
        }
        private static void BeginCase()
        {
            ClearProjectiles(); ClearPuddles(); inventory.ClearAllItems(); player.GetComponent<Health>().ResetHealth();
            Acquire("split_tissue"); foreach (string id in Items[caseIndex]) Acquire(id);
            var go = new GameObject("SplitVisualEnemy_" + Names[caseIndex]);
            enemy = go.AddComponent<EnemyController>();
            enemy.Configure(null, new EnemySpawnRuleConfig { name = "SplitVisualFixture", maxHealth = 2000,
                moveSpeed = 2, attackDamage = 0, expReward = 0, enableContactDamage = false,
                idleSprites = new[] { sprite }, moveSprites = new[] { sprite }, useBillboard = false, useYSort = false,
                scale = Vector3.one * 1.4f, sortingOrder = 5000 }, Origin, Origin);
            enemy.SetAiSuppressed(true);
            body = Get<SpriteRenderer>(enemy, "spriteRenderer"); status = enemy.GetComponent<EnemyStatusEffectController>();
            Check(body != null && body.sprite == sprite && status != null, "visible real enemy sprite and status receiver are bound");
            body.transform.rotation = camera.transform.rotation;
            SetLayer(go, CaptureLayer);
            Check(!status.IsPoisoned && !status.IsBleeding && !status.IsFrozenVisualActive, "new visual fixture has no prior status");
            caseFrame = Time.frameCount; phase = 4;
        }
        private static void HitWithRealSplitChild()
        {
            var previous = new HashSet<Projectile>(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None));
            var profile = effects.CaptureSplitProfile();
            effects.SpawnCapturedSplitProjectiles(Origin - Vector3.right * 3, Vector3.forward, 100, 1 << CaptureLayer, 10, profile);
            var children = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                .Where(x => !previous.Contains(x) && Get<Projectile.SpawnKind>(x, "spawnKind") == Projectile.SpawnKind.SplitChild).ToArray();
            Check(children.Length == 2, "real split spawn produces two actual pooled children");
            foreach (var child in children.Skip(1)) child.gameObject.SetActive(false);
            var selected = children[0]; selected.transform.position = enemy.transform.position;
            SetLayer(selected.gameObject, CaptureLayer); Physics.SyncTransforms();
            Invoke(selected, "HandleHit", enemy.GetComponent<Collider>());
            Check(enemy.Stats.CurrentHealth == 1965, "actual SplitChild commits the ordinary35 damage");
            Check(!selected.gameObject.activeSelf, "one-hit child returns to its pool");
            SetLayer(enemy.gameObject, CaptureLayer);
            foreach (var puddle in UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None)) SetLayer(puddle.gameObject, CaptureLayer);
            var flash = enemy.GetComponents<MonoBehaviour>().FirstOrDefault(x => x.GetType().Name == "CombatHitFlash");
            Check(flash != null && Get<bool>(flash, "flashing"), "existing generic hit flash is connected to actual child damage");
            Check(body.color != Color.white, "generic hit flash changes the real body renderer before it restores");
        }
        private static void AssertOverlays(bool activeStatus)
        {
            bool poison = activeStatus && (caseIndex == 0 || caseIndex == 3);
            bool bleed = activeStatus && (caseIndex == 1 || caseIndex == 3);
            bool slow = activeStatus && (caseIndex == 2 || caseIndex == 3);
            Check(status.IsPoisoned == poison && status.IsBleeding == bleed && status.IsFrozenVisualActive == slow,
                Names[caseIndex] + " logical status agrees with the visual observation phase");
            AssertOverlay("PoisonOverlay", poison, new Color(.22f, .95f, .3f, .56f));
            AssertOverlay("BleedOverlay", bleed && !poison, new Color(1f, .12f, .16f, .56f));
            var wake = enemy.transform.Find("ColdWake");
            Check(!slow || wake != null, "slowed target owns a wake renderer");
            Check(wake == null || !wake.GetComponent<LineRenderer>().enabled, "stationary or cleared target has no ground trail");
            var drop=enemy.GetComponentsInChildren<LineRenderer>(true).FirstOrDefault(x=>x.name=="BleedMark");
            Check((drop!=null && drop.enabled)==bleed,"blood drop matches bleed");
            Check(body.color == Color.white, "generic hit flash restores original body color before stable screenshot");
            var puddles = UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None);
            Check(puddles.Length == (activeStatus && caseIndex == 3 ? 1 : 0), "acid area exists only in the intended active phase");
            if (puddles.Length == 1)
            {
                var renderer = puddles[0].GetComponentInChildren<SpriteRenderer>();
                Check(renderer != null && renderer.enabled && renderer.sprite != null, "existing acid sprite renderer is active");
                Check(renderer.sprite.name == "Acid pool", "simple acid pool");
                Check(renderer.color.a > 0f && renderer.color.a <= .72f, "acid feedback has visible lifetime alpha");
            }
        }
        private static void AssertOverlay(string name, bool shouldShow, Color expected)
        {
            var overlay = enemy.GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(x => x.name == name);
            if (overlay == null) { Check(!shouldShow, name + " is absent when not needed"); return; }
            Check(overlay.enabled == shouldShow, name + " enabled state matches effect");
            if (!shouldShow) return;
            Check(overlay.sprite != null && overlay.sprite == body.sprite && overlay.flipX == body.flipX, name + " follows actual body sprite after LateUpdate");
            Check(overlay.color == expected, name + " retains existing effect palette");
            Check(overlay.sortingLayerID == body.sortingLayerID && overlay.sortingOrder == body.sortingOrder + 1, name + " draws over its body");
        }
        private static void CaptureFrame(string name)
        {
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var previous = RenderTexture.active;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, false);
            try
            {
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
                var data = pixels.GetPixels32(); Color32 background = data[0]; int foreground = 0;
                foreach (var color in data)
                    if (Math.Abs(color.r - background.r) + Math.Abs(color.g - background.g) + Math.Abs(color.b - background.b) > 12) foreground++;
                Check(foreground > 2000, name + " contains rendered foreground rather than an empty render target");
                string file = Path.Combine(outputDir, name + ".png"); File.WriteAllBytes(file, pixels.EncodeToPNG());
                report.captures.Add(new Capture { name = name, file = file, frame = Time.frameCount, foregroundPixels = foreground });
            }
            finally { RenderTexture.active = previous; UnityEngine.Object.Destroy(pixels); }
        }
        private static void CompleteStarterReward()
        {
            var reward = SaveService.FindWorldReward(CampaignRewardRules.StarterRewardId);
            var ui = player.GetComponent<PlayerItemInventoryUI>();
            Check(reward != null && ui != null, "real Hub starter reward exists");
            if (!reward.collected)
            {
                if (!ui.IsOpen) Invoke(ui, "TryOpenStartingReward");
                var choices = Get<List<string>>(ui, "rewardOptions");
                Invoke(ui, "SelectReward", choices.First(inventory.CanAcquireItem));
                Check(reward.collected && !ui.IsOpen, "real starter callback closes its mandatory pause");
            }
            Check(Time.timeScale > 0, "scaled gameplay time is running without forcing timeScale");
        }
        private static void ClearProjectiles()
        { foreach (var projectile in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)) projectile.gameObject.SetActive(false); }
        private static void ClearPuddles()
        { foreach (var puddle in UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None)) RuntimePool.Release(puddle.gameObject); }
        private static void DestroyEnemy()
        { if (enemy != null) { enemy.gameObject.SetActive(false); UnityEngine.Object.Destroy(enemy.gameObject); } enemy = null; body = null; status = null; }
        private static void SetLayer(GameObject go, int layer)
        { foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }
        private static T Get<T>(object obj, string name) => (T)obj.GetType().GetField(name, Fields).GetValue(obj);
        private static void Invoke(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Fields).Invoke(obj, args);
        private static void Acquire(string id) => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " " + reason);
        private static void Check(bool value, string label)
        { if (!value) throw new InvalidOperationException(label); report.checks.Add(label); }
        private static string RequireIsolatedCopy()
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath)), file = Path.Combine(root, ".w0-isolated-project.json");
            if (!Application.isBatchMode || !File.Exists(file)) throw new InvalidOperationException("Marked isolated batch project required.");
            var marker = JsonUtility.FromJson<Marker>(File.ReadAllText(file));
            if (marker == null || string.IsNullOrEmpty(marker.sourceRoot) || string.IsNullOrEmpty(marker.projectRoot)
                || Path.GetFullPath(marker.projectRoot) != root || Path.GetFullPath(marker.sourceRoot) == root) throw new InvalidOperationException("Invalid isolation marker.");
            return root;
        }
        private static bool Within(string child, string parent) => child == parent || child.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        private static string Argument(string name)
        { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        private static void ObserveLog(string message, string stack, LogType type)
        { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.consoleErrors.Add(type + ": " + message + "\n" + stack); }
        private static void Stop(string failure)
        {
            if (finishing) return;
            report.failure = failure; report.finalFrame = Time.frameCount; finishing = true;
            DestroyEnemy(); ClearPuddles(); ClearProjectiles();
            if (camera != null) UnityEngine.Object.Destroy(camera.gameObject);
            if (target != null) { target.Release(); UnityEngine.Object.Destroy(target); }
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; else Finish();
        }
        private static void OnPlayState(PlayModeStateChange state)
        { if (finishing && state == PlayModeStateChange.EnteredEditMode) Finish(); }
        private static void Finish()
        {
            active = false; EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= OnPlayState;
            Application.logMessageReceived -= ObserveLog;
            EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled; EditorSettings.enterPlayModeOptions = previousOptions;
            GameplayFocusOwner.TestFocusOverride = previousFocus;
            report.status = report.failure == null && report.consoleErrors.Count == 0 ? "PASS" : "FAIL";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            SaveService.ResetStaticStateForTests(); EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
        }
    }
}
