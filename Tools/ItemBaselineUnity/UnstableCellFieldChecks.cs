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
public static class UnstableCellFieldChecks
{
    const string Id = "unstable_cell";
    [Serializable]
    sealed class Frame
    {
        public int trial;
        public double time;
        public float hp;
        public bool flying;
    }
    [Serializable]
    sealed class Shot
    {
        public float speed, baseSpeed, ratio, physicalSpeed, damage, initialHP, endHP, range;
        public double launch, hit;
        public int first, last;
    }
    [Serializable]
    sealed class Report : HubItemReport
    {
        public List<Frame> frames = new List<Frame>();
        public List<Shot> shots = new List<Shot>();
    }
    public static void Run()
    {
        var r = new Report();
        HubItemPlayMode.Run("unstableCellField", r, p => Record(p, r), allowGameView: true);
    }
    static IEnumerator Record(PlayerController owner, Report r)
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
        var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -3, 8);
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
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackRange, 1);
        owner.HealthComponent.GrantTemporaryInvincibility(80);
        var ui = owner.GetComponent<PlayerItemInventoryUI>();
        while (!InputManager.Instance.Contexts.CanOpenAuxiliary || Time.timeScale <= 0)
            yield return null;
        Check(ui.RequestReward(new[] { Id },
                               _ =>
                               {}),
              "real 086 field reward opened");
        Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
        Check(inv.ContainsItem(Id) && !ui.IsOpen, "picked 086 through reward card");
        var rule =
            AssetDatabase
                .LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules()
                .First(x => x.name == "Macrophage");
        var p = FieldMuzzle(owner) + Vector3.right * 5.7f;
        p.y = biome.GetGroundHeight(p) + rule.heightOffset;
        var target = new GameObject(rule.name).AddComponent<EnemyController>();
        target.ConfigureWithContext(null, rule, p, p, EnemySpawnContextFactory.CaptureForBiome(biome, rule, p));
        target.SetAiSuppressed(true);
        target.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
        target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
        target.GetComponent<EnemyContactDamage>().enabled = false;
        var cam = DontStarveCamera.GetActiveCamera();
        float zoom = cam.orthographicSize, step = Time.captureDeltaTime;
        cam.orthographicSize = 6f;
        DontStarveCamera.Instance.SnapToTarget();
        var original = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(original);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var board = InputSystem.AddDevice<Keyboard>("086 W input");
        var originalRandom = UnityEngine.Random.state;
        var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
        Directory.CreateDirectory(dir);
        try
        {
            UnityEngine.Random.InitState(86013);
            Time.captureDeltaTime = .0125001f;
            InputSystem.QueueStateEvent(board, new KeyboardState());
            yield return new WaitForSeconds(.35f);
            Set(attack, "lastAttackTime", double.NegativeInfinity);
            double start = Time.timeAsDouble;
            for (int trial = 0; trial < 28; trial++)
            {
                var s = new Shot { first = r.frames.Count, initialHP = target.Stats.CurrentHealth };
                var g = new Gate();
                Projectile shot = null;
                float firstX = 0;
                double firstT = 0;
                using (target.BindDamageGate(g))
                {
                    for (int n = 0; n < 88; n++)
                    {
                        InputSystem.QueueStateEvent(board, n == 8 ? new KeyboardState(Key.W) : new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (shot == null && s.speed == 0 && n >= 8)
                        {
                            shot = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                                       .SingleOrDefault();
                            if (shot != null)
                            {
                                s.launch = Get<double>(attack, "lastAttackTime") - start;
                                s.speed = Get<float>(shot, "currentSpeed");
                                s.baseSpeed = Get<float>(shot, "speed");
                                s.ratio = s.speed / s.baseSpeed;
                                s.range = Get<float>(shot, "pulseRangeBudget");
                                firstX = shot.transform.position.x;
                                firstT = Time.timeAsDouble;
                            }
                        }
                        bool flying = shot != null && shot.gameObject.activeSelf;
                        if (flying && Time.timeAsDouble - firstT > .05)
                            s.physicalSpeed =
                                (shot.transform.position.x - firstX) / (float)(Time.timeAsDouble - firstT);
                        if (n % 2 != 0)
                            continue;
                        r.frames.Add(new Frame { trial = trial, time = Time.timeAsDouble - start,
                                                 hp = target.Stats.CurrentHealth, flying = flying });
                        var screen = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(dir, (r.frames.Count - 1).ToString("D4") + ".jpg"),
                                           screen.EncodeToJPG(90));
                        UnityEngine.Object.Destroy(screen);
                    }
                }
                Check(g.Hits.Count == 1 && s.ratio >= .5f && s.ratio <= 1.5f,
                      "one real travelling W reached fixed target");
                s.damage = g.Hits[0].damage;
                s.hit = g.Hits[0].time - start;
                s.endHP = target.Stats.CurrentHealth;
                s.last = r.frames.Count - 1;
                r.shots.Add(s);
                Equal(s.ratio <= .8f ? 13 : 10, s.damage, "native collision uses its launch roll");
                Equal(s.damage, s.initialHP - s.endHP, "integer HP loss");
                Check(Math.Abs(s.physicalSpeed - s.speed) < .015, "speed measured from native trajectory");
                if (r.shots.Any(v => v.ratio < .7f) && r.shots.Any(v => v.ratio > 1.28f))
                    break;
            }
            Check(r.shots.Any(v => v.ratio < .7f) && r.shots.Any(v => v.ratio > 1.28f),
                  "both comparison speeds observed at original settings");
        }
        finally
        {
            UnityEngine.Random.state = originalRandom;
            InputSystem.RemoveDevice(board);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
            Time.captureDeltaTime = step;
            cam.orthographicSize = zoom;
        }
    }
}
}
