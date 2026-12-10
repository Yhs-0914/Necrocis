using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
public static class ParasiticBombFieldChecks
{
    const string Id = "parasitic_bomb";
    [Serializable] sealed class Frame
    {
        public int stage, tick; public float primaryHp, innerHp, farHp;
        public bool visual;
        public string pose;
    }
    [Serializable] sealed class Report : HubItemReport
    {
        public List<Frame> frames = new List<Frame>();
        public List<float> received = new List<float>();
        public int missSeed, successSeed, visiblePoses, displacedPixels;
        public bool pausedPoseHeld, pooledReplay, independentOverlap;
        public float visualRadius;
        public string pipelineAsset;
        public int localSamples, matchedLocalSamples;
    }
    public static void Run()
    {
        var r = new Report();
        HubItemPlayMode.Run("bombField", r, p => Record(p, r), allowGameView: true);
    }
    static int Sample(bool success)
    {
        for (int seed = 1; seed < 100000; seed++)
        {
            UnityEngine.Random.InitState(seed);
            if (Enumerable.Range(0, 3).All(_ => (UnityEngine.Random.value < .2f) == success))
                return seed;
        }
        throw new InvalidOperationException("No matching seed");
    }
    static IEnumerator Record(PlayerController owner, Report r)
    {
        var previousPipeline = QualitySettings.renderPipeline;
        var args = Environment.GetCommandLineArgs();
        int qualityArg = Array.IndexOf(args, "-bombQuality");
        if (qualityArg >= 0)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(
                $"Assets/_Project/Settings/{args[qualityArg + 1]}_RPAsset.asset");
            Check(asset != null, "requested render pipeline asset exists");
            // Standalone strips the Mobile quality level, so select its actual URP asset directly.
            QualitySettings.renderPipeline = asset;
        }
        Begin(owner);
        Reset();
        var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                         .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
        portal.TryEnterPortal(owner.gameObject);
        while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
            yield return null;
        for (int i = 0; i < 45; i++)
            yield return null;
        var biome = BiomeManager.Active;
        var entry = owner.transform.position;
        var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -8, 7);
        foreach (var sp in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
            sp.enabled = false;
        foreach (var sp in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
            sp.enabled = false;
        foreach (var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
            h.enabled = false;
        var arena = UnityEngine.Object.FindFirstObjectByType<MidBossArenaController>();
        if (arena != null)
            arena.enabled = false;
        foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
            e.gameObject.SetActive(false);
        owner.SpawnAt(lane);
        owner.FaceDirection(PlayerController.Direction.Right);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 4);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
        owner.HealthComponent.GrantTemporaryInvincibility(90);
        var rule =
            AssetDatabase
                .LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules()
                .First(x => x.name == "Macrophage");
        var point = FieldMuzzle(owner) + Vector3.right * 2.5f;
        point.y = biome.GetGroundHeight(point) + rule.heightOffset;
        EnemyController Spawn(Vector3 at, int hp)
        {
            at.y = biome.GetGroundHeight(at) + rule.heightOffset;
            var e = new GameObject(rule.name).AddComponent<EnemyController>();
            e.ConfigureWithContext(null, rule, at, at, EnemySpawnContextFactory.CaptureForBiome(biome, rule, at));
            e.SetAiSuppressed(true);
            e.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            e.GetComponent<EnemyContactDamage>().enabled = false;
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, hp, true);
            e.SuppressExperienceReward = true;
            Physics.SyncTransforms();
            return e;
        }
        var inner = Spawn(point + new Vector3(.4f,0,2.3f),20);
        var outer = Spawn(point + new Vector3(3.8f,0,3.4f),20);
        var ui = owner.GetComponent<PlayerItemInventoryUI>();
        while (!InputManager.Instance.Contexts.CanOpenAuxiliary || Time.timeScale <= 0)
            yield return null;
        r.pipelineAsset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name;
        if (qualityArg >= 0) Check(r.pipelineAsset == args[qualityArg + 1]+"_RPAsset", "active play-mode pipeline: " + r.pipelineAsset);
        var camera = DontStarveCamera.GetActiveCamera();
        float zoom = camera.orthographicSize, oldStep = Time.captureDeltaTime, oldFixed = Time.fixedDeltaTime;
        camera.orthographicSize = 6;
        DontStarveCamera.Instance.SnapToTarget();
        var orig = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(orig);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var board = InputSystem.AddDevice<Keyboard>("089 field keys");
        var rng = UnityEngine.Random.state;
        var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
        Directory.CreateDirectory(dir);
        var prior = EnemyDefeatBindings.PlayerKillReaction;
        int seedForKill = 0, callbacks = 0;
        EnemyDefeatBindings.PlayerKillReaction = (e, host) =>
        {
            UnityEngine.Random.InitState(seedForKill);
            callbacks++;
            prior(e, host);
        };
        try
        {
            r.missSeed = Sample(false);
            r.successSeed = Sample(true);
            Time.fixedDeltaTime = .025f;
            Time.captureDeltaTime = .0250001f;
            Check(ui.RequestReward(new[] { Id }, _ => {}), "open real 089 card");
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Id) && !ui.IsOpen, "equip from the reward card");
            yield return new WaitForSeconds(.3f);
            var observed = new Gate();
            GameObject originalBurst = null;
            bool inspectedRipple = false;
            using (inner.BindDamageGate(observed))
            {
                for (int stage = 0; stage < 2; stage++)
                {
                    var primary = Spawn(point, 1);
                    seedForKill = stage == 0 ? r.missSeed : r.successSeed;
                    var gate = new Gate();
                    Set(attack, "lastAttackTime", double.NegativeInfinity);
                    using (primary.BindDamageGate(gate))
                    {
                        for (int n = 0; n < 70; n++)
                        {
                            InputSystem.QueueStateEvent(board, n == 16 ? new KeyboardState(Key.W) : new KeyboardState());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            var texture = ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(dir, r.frames.Count.ToString("D3")+".jpg"), texture.EncodeToJPG(92));
                            UnityEngine.Object.Destroy(texture);
                            var burst = GameObject.Find("ParasiticBombVisual");
                            string pose = burst != null ? burst.GetComponent<SpriteRenderer>().sprite.name : "";
                            r.frames.Add(new Frame { stage=stage, tick=n, primaryHp=primary==null ? 0 : primary.Stats.CurrentHealth,
                                innerHp=inner.Stats.CurrentHealth, farHp=outer.Stats.CurrentHealth,
                                visual=burst!=null, pose=pose });
                            if (!inspectedRipple && (pose == "Rupture_04" || pose == "Rupture_05"))
                            {
                                inspectedRipple = true;
                                originalBurst = burst;
                                Check(Vector3.Distance(burst.transform.position, point) < .08f, "burst at original defeat point");
                                r.visualRadius = burst.transform.lossyScale.x * 4f;
                                Equal(4f, r.visualRadius, "authored front follows 4m radius");
                                var inspect = CheckDisplacement(camera, burst, r);
                                while (inspect.MoveNext()) yield return inspect.Current;
                            }
                        }
                        Check(gate.Hits.Count == 1 && (primary == null || primary.IsDead || !primary.gameObject.activeInHierarchy), "W killed the primary in stage " + stage);
                    }
                    Check(callbacks == stage+1, "registered original kill " + callbacks);
                    Check(inner.Stats.CurrentHealth == (stage == 0 ? 20 : 16) && outer.Stats.CurrentHealth == 20,
                          "field health after roll " + stage + " is " + inner.Stats.CurrentHealth + "/" + outer.Stats.CurrentHealth);
                }
                r.received.AddRange(observed.Hits.Select(x => x.damage));
                Check(r.received.SequenceEqual(new[] { 4f }), "exactly one blast");
                Check(r.frames.Any(f => f.stage == 1 && f.visual) && !r.frames.Any(f => f.stage == 0 && f.visual),
                      "native blast visible only on successful roll");
                r.visiblePoses = r.frames.Where(f => f.visual).Select(f => f.pose).Distinct().Count();
                Check(inspectedRipple && r.visiblePoses >= 14, "distinct rupture poses at 40 fps: " + r.visiblePoses);
                Check(!originalBurst.activeSelf, "completed blast returned to pool");
                var first = Spawn(point, 1);
                first.TakeDamage(2, owner.GetHealthEffectSource("basic/melee"));
                r.pooledReplay = originalBurst.activeSelf && originalBurst.GetComponent<SpriteRenderer>().sprite.name == "Rupture_00";
                Check(r.pooledReplay, "next eligible kill reuses the same object from frame zero");
                var previousCenter = originalBurst.transform.position;
                var second = Spawn(point + Vector3.right * 5, 1);
                second.TakeDamage(2, owner.GetHealthEffectSource("basic/melee"));
                r.independentOverlap = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)
                    .Count(sr => sr.gameObject.name == "ParasiticBombVisual" && sr.sprite.name == "Rupture_00") == 2;
                Check(r.independentOverlap && originalBurst.transform.position == previousCenter, "two simultaneous blasts retain separate origins");
            }
        }
        finally
        {
            EnemyDefeatBindings.PlayerKillReaction = prior;
            UnityEngine.Random.state = rng;
            InputSystem.RemoveDevice(board);
            InputSystem.settings = orig;
            UnityEngine.Object.Destroy(settings);
            Time.captureDeltaTime = oldStep;
            Time.fixedDeltaTime = oldFixed;
            camera.orthographicSize = zoom;
            if (qualityArg >= 0) QualitySettings.renderPipeline = previousPipeline;
        }
    }
    // Compare alternating frames at the same scaled time, changing only the local refraction pass.
    static IEnumerator CheckDisplacement(Camera camera, GameObject burst, Report r)
    {
        var owner = burst.GetComponent("ParasiticBombRupture");
        var ripple = owner.GetType().Assembly.GetType("Necrocis.ParasiticBombRipple");
        var flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
        var enable = ripple.GetMethod("Begin", flags);
        var disable = ripple.GetMethod("End", flags);
        var args = new object[] { owner };
        var surface = burst.GetComponent<SpriteRenderer>();
        var pose = surface.sprite;
        // The normal attack camera uses unscaled shake. Hold it still for the pixel comparison.
        var follow = DontStarveCamera.Instance;
        bool followed = follow.enabled;
        follow.enabled = false;
        float originalScale = Time.timeScale;
        Time.timeScale = 0f;
        bool removed = false;
        var images = new List<Texture2D>();
        try
        {
            for (int n = 0; n < 3; n++)
            {
                if (n == 1) { disable.Invoke(null, args); removed = true; }
                if (n == 2) { enable.Invoke(null, args); removed = false; }
                yield return null;
                yield return new WaitForEndOfFrame();
                images.Add(ScreenCapture.CaptureScreenshotAsTexture());
            }
            r.pausedPoseHeld = surface.sprite == pose;
            Check(r.pausedPoseHeld, "paused rupture stays on the same animation frame");
            var first = images[0].GetPixels32(); var off = images[1].GetPixels32(); var last = images[2].GetPixels32();
            Vector3 screen = camera.WorldToScreenPoint(burst.transform.position);
            float span = Vector3.Distance(screen, camera.WorldToScreenPoint(burst.transform.position + camera.transform.right * 4));
            float age = (float)owner.GetType().GetProperty("Age", Fields).GetValue(owner);
            float lift = span * (5f/205f) * (1f - Mathf.InverseLerp(.055f, .17f, age));
            int maxShift = Mathf.CeilToInt(lift) + 1;
            float opacity = .85f * (1f - Mathf.InverseLerp(.11f, .17f, age));
            for (int y = Mathf.Max(maxShift, (int)(screen.y-span)); y < Mathf.Min(Screen.height, screen.y+span); y++)
            for (int x = Mathf.Max(0, (int)(screen.x-span)); x < Mathf.Min(Screen.width, screen.x+span); x++)
            {
                int index = y * images[0].width + x;
                var a = first[index]; var b = off[index]; var c = last[index];
                int change = Math.Abs(a.r-b.r) + Math.Abs(a.g-b.g) + Math.Abs(a.b-b.b);
                if (!a.Equals(c) || change < 4) continue;
                r.displacedPixels++;
                if (change < 16) continue;
                r.localSamples++;
                // The lifted patch must sample the world immediately below the pixel.
                // Adjacent integer offsets bracket filtering and render-target scale.
                for (int offset = Mathf.Max(1, Mathf.FloorToInt(lift)-1); offset <= maxShift; offset++)
                {
                    var neighbour = off[index - offset * images[0].width];
                    int error = Mathf.RoundToInt(Mathf.Abs(a.r-Mathf.Lerp(b.r,neighbour.r,opacity))
                        + Mathf.Abs(a.g-Mathf.Lerp(b.g,neighbour.g,opacity))
                        + Mathf.Abs(a.b-Mathf.Lerp(b.b,neighbour.b,opacity)));
                    if (error < change * .7f + 3) { r.matchedLocalSamples++; break; }
                }
            }
            Check(r.localSamples > 25 && r.matchedLocalSamples > r.localSamples * .65,
                $"live frame refraction samples the neighbouring ground: {r.matchedLocalSamples}/{r.localSamples}");
            Check(r.displacedPixels > 80, "observed pixels moved by refraction alone: " + r.displacedPixels);
        }
        finally
        {
            if (removed) enable.Invoke(null, args);
            foreach (var screenshot in images) UnityEngine.Object.Destroy(screenshot);
            follow.enabled = followed;
            Time.timeScale = originalScale;
        }
    }

}
}
