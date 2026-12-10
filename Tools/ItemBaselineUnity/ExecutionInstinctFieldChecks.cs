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
public static class ExecutionInstinctFieldChecks
{
    [Serializable]
    private sealed class Frame
    {
        public double time;
        public int stage, contacts;
        public float hp;
    }
    [Serializable]
    private sealed class Shot
    {
        public int stage, before;
        public float after;
        public List<float> damage;
        public List<string> sources;
    }
    [Serializable]
    private sealed class Report : HubItemReport
    {
        public List<Frame> frames = new List<Frame>();
        public List<Shot> shots = new List<Shot>();
    }
    public static void Run()
    {
        var report = new Report();
        HubItemPlayMode.Run("executionField", report, owner => Combat(owner, report), allowGameView: true);
    }

    private static IEnumerator Combat(PlayerController owner, Report report)
    {
        Begin(owner);
        Reset();
        var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                         .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
        portal.TryEnterPortal(owner.gameObject);
        while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
            yield return null;
        for (int i = 0; i < 50; i++)
            yield return null;
        var biome = BiomeManager.Active;
        Vector3 entry = owner.transform.position;
        var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -5, 5);
        foreach (var sp in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
            sp.enabled = false;
        foreach (var sp in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
            sp.enabled = false;
        foreach (var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
            h.enabled = false;
        var arena = UnityEngine.Object.FindFirstObjectByType<MidBossArenaController>();
        var boss = Get<EnemyController>(arena, "activeBoss");
        Check(boss != null && boss.IsBossEncounter, "native arena boss present");
        arena.enabled = false;
        foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
            if (e != boss)
                e.gameObject.SetActive(false);

        owner.SpawnAt(lane);
        owner.FaceDirection(PlayerController.Direction.Right);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 4);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackRange, 1);
        owner.HealthComponent.GrantTemporaryInvincibility(30);
        var ui = owner.GetComponent<PlayerItemInventoryUI>();
        while (!InputManager.Instance.Contexts.CanOpenAuxiliary || Time.timeScale <= 0)
            yield return null;
        const string id = "execution_instinct";
        Check(ui.RequestReward(new[] { id },
                               _ =>
                               {}),
              "opened real 084 field reward");
        Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
        Check(inv.ContainsItem(id) && !ui.IsOpen, "native reward acquired");

        var rules =
            AssetDatabase
                .LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules()
                .ToDictionary(x => x.name);
        EnemyController Spawn(EnemySpawnRuleConfig rule, Vector3 p)
        {
            p.y = biome.GetGroundHeight(p) + rule.heightOffset;
            var e = new GameObject(rule.name).AddComponent<EnemyController>();
            e.ConfigureWithContext(null, rule, p, p, EnemySpawnContextFactory.CaptureForBiome(biome, rule, p));
            e.SetAiSuppressed(true);
            e.SuppressExperienceReward = true;
            e.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            e.GetComponent<EnemyContactDamage>().enabled = false;
            return e;
        }
        var eliteRule = AssetDatabase
                            .LoadAssetAtPath<BiomeEliteSpawnConfig>(
                                "Assets/_Project/Data/BiomeElites/IntestineBiomeEliteSpawnConfig.asset")
                            .monsters.First();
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
        var keyboard = InputSystem.AddDevice<Keyboard>("084 native combat keys");
        var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
        Directory.CreateDirectory(dir);
        var originalRandom = UnityEngine.Random.state;
        try
        {
            int low = ExecutionInstinctItemChecks.SeedFor(true), high = ExecutionInstinctItemChecks.SeedFor(false);
            Time.captureDeltaTime = .0250001f;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(.4f);
            double start = Time.timeAsDouble;
            var ends = new[] { 10, 9, 0, 7, 7 };
            for (int stage = 0; stage < ends.Length; stage++)
            {
                var p = FieldMuzzle(owner) + Vector3.right * (stage == 4 ? 3.6f : 2.6f);
                EnemyController target;
                if (stage == 4)
                {
                    boss.gameObject.SetActive(true);
                    Call(arena, "RevealBossVisuals");
                    target = boss;
                    target.SetAiSuppressed(true);
                    p.y = biome.GetGroundHeight(p) + target.Config.heightOffset;
                    target.SetPositionFromExternalPattern(p);
                    target.transform.position = p;
                    target.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
                    target.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
                }
                else
                    target = Spawn(stage == 3 ? eliteRule : rules["Macrophage"], p);
                var mover = target.GetComponent<GasSacElitePattern>();
                if (mover != null)
                    mover.enabled = false;
                target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 100, true);
                int initial = stage == 0 ? 14 : 13;
                target.Stats.SetCurrentHealth(initial);
                Check(stage != 3 || target.IsElite, "elite authored rank");
                Physics.SyncTransforms();
                var gate = new Gate();
                gate.Callback = source =>
                {
                    if (gate.Hits.Count == 1)
                        UnityEngine.Random.InitState(stage == 1 ? high : low);
                };
                using (target.BindDamageGate(gate))
                {
                    for (int n = 0; n < 76; n++)
                    {
                        InputSystem.QueueStateEvent(keyboard, n == 14 ? new KeyboardState(Key.W) : new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (n % 2 != 0)
                            continue;
                        float hp =
                            target.IsDead || !target.gameObject.activeInHierarchy ? 0 : target.Stats.CurrentHealth;
                        report.frames.Add(new Frame { time = Time.timeAsDouble - start, stage = stage, hp = hp,
                                                      contacts = gate.Hits.Count });
                        var tex = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(dir, (report.frames.Count - 1).ToString("D3") + ".jpg"),
                                           tex.EncodeToJPG(90));
                        UnityEngine.Object.Destroy(tex);
                    }
                }
                var row = new Shot { stage = stage, before = initial, after = report.frames.Last().hp,
                                     damage = gate.Hits.Select(x => x.damage).ToList(),
                                     sources = gate.Hits.Select(x => x.source.EffectId).ToList() };
                report.shots.Add(row);
                if (target.gameObject.activeSelf)
                    target.gameObject.SetActive(false);
            }
            for (int n = 0; n < ends.Length; n++)
            {
                Equal(ends[n], report.shots[n].after, "field ending HP for stage " + n);
                Equal(n < 2 ? 1 : 2, report.shots[n].damage.Count,
                      "one base hit and expected 084 follow-up for stage " + n);
            }
        }
        finally
        {
            UnityEngine.Random.state = originalRandom;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
            cam.orthographicSize = zoom;
            Time.captureDeltaTime = step;
        }
    }
}
}
