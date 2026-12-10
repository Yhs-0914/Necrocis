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
public static class GrotesqueGrowthFieldChecks
{
    const string Id = "grotesque_growth";
    [Serializable]
    sealed class Frame
    {
        public double time;
        public int form, hits;
        public float ratio, attack, move, hp, width;
    }
    [Serializable]
    sealed class Report : HubItemReport
    {
        public List<Frame> frames = new List<Frame>();
        public List<float> hits = new List<float>();
        public List<int> hitForms = new List<int>();
        public List<float> walk = new List<float>();
        public float wallRetreat;
        public double changeTime;
        public float normalWidth;
        public int firstForm;
    }
    static SavedItemStateData Row() => inv.CaptureSavedItems().Single(x => x.itemId == Id);
    static int Seed(bool small)
    {
        for (int seed = 1; seed < 10000; seed++)
        {
            UnityEngine.Random.InitState(seed);
            if ((UnityEngine.Random.value < .5f) == small)
                return seed;
        }
        throw new InvalidOperationException();
    }
    public static void Run()
    {
        var r = new Report();
        HubItemPlayMode.Run("growthField", r, p => Combat(p, r), allowGameView: true);
    }
    public static void RunWalk()
    {
        var r = new Report();
        HubItemPlayMode.Run("growthWalk", r, p => Walk(p, r), allowGameView: true);
    }
    static IEnumerator Walk(PlayerController owner, Report r)
    {
        Begin(owner);
        Reset();
        var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                         .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
        portal.TryEnterPortal(owner.gameObject);
        while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
            yield return null;
        for (int n = 0; n < 45; n++)
            yield return null;
        var biome = BiomeManager.Active;
        var entry = owner.transform.position;
        float groundOffset = entry.y - biome.GetGroundHeight(entry);
        var lane = FindFlatFieldLane(biome, entry, groundOffset, -8, 8);
        var arena = UnityEngine.Object.FindFirstObjectByType<MidBossArenaController>();
        var boss = Get<EnemyController>(arena, "activeBoss");
        foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
            if (e != boss)
                e.gameObject.SetActive(false);
        owner.HealthComponent.GrantTemporaryInvincibility(60);
        var original = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(original);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var board = InputSystem.AddDevice<Keyboard>("087 movement");
        float oldStep = Time.captureDeltaTime, oldFixed = Time.fixedDeltaTime;
        var rb = owner.GetComponent<Rigidbody>();
        Vector3 Position() =>
            owner.GetComponent<CharacterController>() == null && rb != null ? rb.position : owner.transform.position;
        void RestoreForm(GrotesqueGrowthForm f) => effects.RestorePersistentItemStates(new[] {
            new SavedItemStateData { itemId = Id, grotesqueGrowthForm = f, grotesqueGrowthSecondsRemaining = 10 }
        });
        void Keys(params Key[] keys) => InputSystem.QueueStateEvent(board, new KeyboardState(keys));
        try
        {
            Time.fixedDeltaTime = Time.captureDeltaTime = .02f;
            foreach (var f in new[] { GrotesqueGrowthForm.None, GrotesqueGrowthForm.Small, GrotesqueGrowthForm.Large })
            {
                owner.SpawnAt(lane - Vector3.right * 4);
                Keys();
                yield return new WaitForSeconds(.16f);
                if (f != GrotesqueGrowthForm.None)
                {
                    if (!inv.ContainsItem(Id))
                        Acquire(Id);
                    RestoreForm(f);
                }
                Keys(Key.RightArrow);
                yield return new WaitForSeconds(.16f);
                yield return new WaitForEndOfFrame();
                float x = Position().x;
                double start = Time.fixedTimeAsDouble;
                for (int i = 0; i < 25; i++)
                {
                    yield return null;
                    yield return new WaitForEndOfFrame();
                }
                float speed = (Position().x - x) / (float)(Time.fixedTimeAsDouble - start);
                r.walk.Add(speed);
                Check(Mathf.Abs(speed - owner.MoveSpeed) < .016f,
                      "native arrow-key displacement matches " + f + " speed " + speed);
                Keys();
                yield return null;
            }

            RestoreForm(GrotesqueGrowthForm.Small);
            var center = boss.transform.position;
            var here = center + Vector3.left * 2;
            here.y = biome.GetGroundHeight(here) + groundOffset;
            owner.SpawnAt(here);
            Physics.SyncTransforms();
            if (!arena.IsLocked)
                Call(arena, "TryActivateFromCollider", owner.GetComponent<Collider>());
            Check(arena.IsLocked, "locked real regional arena");
            while (Get<bool>(arena, "bossIntroPlaying"))
                yield return null;
            var pattern = boss.GetComponent<IntestineBossPattern>();
            if (pattern != null)
                pattern.SetEncounterActive(false);
            boss.SetAiSuppressed(true);
            RestoreForm(GrotesqueGrowthForm.Small);
            Check(MidBossArenaController.TryClampPlayerMovementInsideLockedArena(center, center + Vector3.right * 100,
                                                                                 0f, out var edge),
                  "locate actual closed arena wall");
            var approach = edge - Vector3.right * 2f;
            approach.y = biome.GetGroundHeight(approach) + groundOffset;
            owner.SpawnAt(approach);
            Keys();
            yield return new WaitForSeconds(.14f);
            Keys(Key.RightArrow);
            yield return new WaitForSeconds(.55f);
            yield return new WaitForEndOfFrame();
            float stopped = Position().x;
            yield return new WaitForSeconds(.16f);
            yield return new WaitForEndOfFrame();
            Check(Mathf.Abs(Position().x - stopped) < .04f && stopped >= approach.x + .2f,
                  "small form reaches and stops at arena wall");
            // Apply the large form at this same position without resetting the actor.
            RestoreForm(GrotesqueGrowthForm.Large);
            yield return new WaitForSeconds(.22f);
            yield return new WaitForEndOfFrame();
            float largeAtWall = Position().x;
            Check(largeAtWall <= edge.x + .03f, "growth at the wall leaves player inside");
            Keys(Key.LeftArrow);
            yield return new WaitForSeconds(.4f);
            yield return new WaitForEndOfFrame();
            r.wallRetreat = largeAtWall - Position().x;
            Check(r.wallRetreat > 2f, "large form moves away after growing at wall: " + r.wallRetreat);
        }
        finally
        {
            InputSystem.RemoveDevice(board);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
            Time.fixedDeltaTime = oldFixed;
            Time.captureDeltaTime = oldStep;
        }
    }
    static IEnumerator Combat(PlayerController owner, Report r)
    {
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
        var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -5, 7);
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
        owner.HealthComponent.GrantTemporaryInvincibility(60);
        float normalSize = owner.transform.localScale.x;
        r.normalWidth = owner.HitCollider.bounds.size.x;
        var rule =
            AssetDatabase
                .LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules()
                .First(x => x.name == "Macrophage");
        var p = FieldMuzzle(owner) + Vector3.right * 2.2f;
        p.y = biome.GetGroundHeight(p) + rule.heightOffset;
        var target = new GameObject(rule.name).AddComponent<EnemyController>();
        target.ConfigureWithContext(null, rule, p, p, EnemySpawnContextFactory.CaptureForBiome(biome, rule, p));
        target.SetAiSuppressed(true);
        target.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
        target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
        target.GetComponent<EnemyContactDamage>().enabled = false;
        var ui = owner.GetComponent<PlayerItemInventoryUI>();
        while (!InputManager.Instance.Contexts.CanOpenAuxiliary || Time.timeScale <= 0)
            yield return null;
        var camera = DontStarveCamera.GetActiveCamera();
        float zoom = camera.orthographicSize, step = Time.captureDeltaTime;
        camera.orthographicSize = 4.8f;
        DontStarveCamera.Instance.SnapToTarget();
        var orig = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(orig);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var keyboard = InputSystem.AddDevice<Keyboard>("087 actual combat keys");
        var rng = UnityEngine.Random.state;
        var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
        Directory.CreateDirectory(dir);
        try
        {
            Time.captureDeltaTime = .0250001f;
            int smallSeed = Seed(true), largeSeed = Seed(false);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(.3f);
            double start = Time.timeAsDouble, picked = -1;
            var gate = new Gate();
            int currentForm = 0;
            gate.Callback =
                _ => r.hitForms.Add(currentForm);
            using (target.BindDamageGate(gate))
            {
                for (int n = 0; n < 560; n++)
                {
                    if (n == 36)
                    {
                        Check(ui.RequestReward(new[] { Id },
                                               _ =>
                                               {}),
                              "native reward opens for 087");
                        var button = Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single();
                        UnityEngine.Random.InitState(smallSeed);
                        button.onClick.Invoke();
                        Check(inv.ContainsItem(Id) && !ui.IsOpen, "reward selects 087");
                        picked = Time.timeAsDouble;
                        r.firstForm = (int)Row().grotesqueGrowthForm;
                        Check(r.firstForm != 0, "shape applied on card selection");
                    }
                    if (picked >= 0 && r.changeTime == 0 && Time.timeAsDouble - picked > 9.9)
                        UnityEngine.Random.InitState(r.firstForm == (int)GrotesqueGrowthForm.Small ? largeSeed
                                                                                                   : smallSeed);
                    currentForm = inv.ContainsItem(Id) ? (int)Row().grotesqueGrowthForm : 0;
                    bool fire = n % 36 == 19 && (picked < 0 || Math.Abs(Time.timeAsDouble - picked - 10) > .55);
                    InputSystem.QueueStateEvent(keyboard, fire ? new KeyboardState(Key.W) : new KeyboardState());
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    currentForm = inv.ContainsItem(Id) ? (int)Row().grotesqueGrowthForm : 0;
                    if (picked >= 0 && currentForm != r.firstForm && r.changeTime == 0)
                        r.changeTime = Time.timeAsDouble - picked;
                    if (n % 2 != 0)
                        continue;
                    Physics.SyncTransforms();
                    r.frames.Add(new Frame { time = Time.timeAsDouble - start, form = currentForm,
                                             hits = gate.Hits.Count, hp = target.Stats.CurrentHealth,
                                             ratio = owner.transform.localScale.x / normalSize,
                                             attack = owner.Stats.AttackPower, move = owner.MoveSpeed,
                                             width = owner.HitCollider.bounds.size.x });
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, (r.frames.Count - 1).ToString("D3") + ".jpg"),
                                       tex.EncodeToJPG(90));
                    UnityEngine.Object.Destroy(tex);
                }
            }
            r.hits.AddRange(gate.Hits.Select(h => h.damage));
            Check(r.changeTime >= 9.999 && r.changeTime < 10.06, "native ten-second transition");
            foreach (var form in new[] { 0, 1, 2 })
            {
                var samples = r.frames.Where(f => f.form == form).ToArray();
                Check(samples.Length > 0, "rendered form " + form);
                float ratio = form == 1 ? .75f : form == 2 ? 1.35f : 1f;
                Check(samples.All(f => Math.Abs(f.ratio - ratio) < .0001 &&
                                       Math.Abs(f.width / r.normalWidth - ratio) < .002),
                      "body and hurtbox agree " + form);
                var hits = r.hits.Where((h, i) => r.hitForms[i] == form).ToArray();
                Check(hits.Length > 0 && hits.All(h => Math.Abs(h - (form == 2 ? 4.5f : 4f)) < .001),
                      "real W damage in form " + form);
            }
        }
        finally
        {
            UnityEngine.Random.state = rng;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = orig;
            UnityEngine.Object.Destroy(settings);
            Time.captureDeltaTime = step;
            camera.orthographicSize = zoom;
        }
    }
}
}
