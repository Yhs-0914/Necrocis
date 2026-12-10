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
public static class MutationRampageFieldChecks
{
    const string Id = "mutation_rampage";
    [Serializable]
    sealed class Frame
    {
        public double time, activeLeft, nextLeft;
        public int choice, hits;
        public bool debuff;
        public float attack, move, w, hp;
    }
    [Serializable]
    sealed class Report : HubItemReport
    {
        public List<Frame> frames = new List<Frame>();
        public List<float> damage = new List<float>();
        public List<double> hits = new List<double>();
        public float walk;
        public bool reversed;
    }
    public static void Run()
    {
        var r = new Report { reversed = Environment.GetCommandLineArgs().Contains("-reverseRampageField") };
        HubItemPlayMode.Run("rampageField", r, p => Record(p, r), allowGameView: true);
    }
    // Pick demonstrative samples from the native polarity and stat draws.
    static int Seed(MutationRampageStat stat, bool debuff)
    {
        for (int i = 1; i < 100000; i++)
        {
            UnityEngine.Random.InitState(i);
            bool match = true;
            for (int j = 0; j < 3; j++)
            {
                bool weak = UnityEngine.Random.value >= .6f;
                int picked = UnityEngine.Random.Range(1, 4);
                match &= weak == debuff && picked == (int)stat;
            }
            if (match)
                return i;
        }
        throw new InvalidOperationException("No demonstration seed found");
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
        var target = new GameObject(rule.name).AddComponent<EnemyController>();
        target.ConfigureWithContext(null, rule, point, point,
                                    EnemySpawnContextFactory.CaptureForBiome(biome, rule, point));
        target.SetAiSuppressed(true);
        target.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
        target.GetComponent<EnemyContactDamage>().enabled = false;
        target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
        var ui = owner.GetComponent<PlayerItemInventoryUI>();
        while (!InputManager.Instance.Contexts.CanOpenAuxiliary || Time.timeScale <= 0)
            yield return null;
        var camera = DontStarveCamera.GetActiveCamera();
        float zoom = camera.orthographicSize, oldStep = Time.captureDeltaTime, oldFixed = Time.fixedDeltaTime;
        camera.orthographicSize = 5;
        DontStarveCamera.Instance.SnapToTarget();
        var orig = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(orig);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var board = InputSystem.AddDevice<Keyboard>("088 field keys");
        var rng = UnityEngine.Random.state;
        var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
        Directory.CreateDirectory(dir);
        int chooseAttack = Seed(MutationRampageStat.AttackPower, !r.reversed),
            chooseSpeed = Seed(MutationRampageStat.AttackSpeed, r.reversed),
            chooseWalk = Seed(MutationRampageStat.MoveSpeed, !r.reversed);
        float powerDuring = r.reversed ? 5f : 3.5f, rateDuring = r.reversed ? .75f : 1.5f,
              moveDuring = r.reversed ? 11f : 9.25f;
        var rb = owner.GetComponent<Rigidbody>();
        float X() => owner.GetComponent<CharacterController>() == null && rb != null ? rb.position.x
                                                                                     : owner.transform.position.x;
        try
        {
            Time.fixedDeltaTime = .025f;
            Time.captureDeltaTime = .0250001f;
            InputSystem.QueueStateEvent(board, new KeyboardState());
            yield return new WaitForSeconds(.3f);
            Set(attack, "lastAttackTime", double.NegativeInfinity);
            double start = Time.timeAsDouble, picked = 0, moveStart = 0;
            float from = 0;
            var gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                for (int n = 0; n < 1300; n++)
                {
                    if (n == 24)
                    {
                        Check(ui.RequestReward(new[] { Id },
                                               _ =>
                                               {}),
                              "open real 088 card");
                        var b = Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single();
                        UnityEngine.Random.InitState(chooseAttack);
                        b.onClick.Invoke();
                        picked = Time.timeAsDouble;
                        Check(inv.ContainsItem(Id) && !ui.IsOpen &&
                                  Math.Abs(owner.Stats.AttackPower - powerDuring) < .001,
                              "attack change applies on reward click");
                    }
                    double age = Time.timeAsDouble - picked;
                    if (picked > 0 && age > 14.9 && age < 15)
                        UnityEngine.Random.InitState(chooseSpeed);
                    if (picked > 0 && age > 29.9 && age < 30)
                        UnityEngine.Random.InitState(chooseWalk);
                    var keys = age > 30.1 && age < 30.8   ? new KeyboardState(Key.LeftArrow)
                               : age < 29.8 && n % 2 == 0 ? new KeyboardState(Key.W)
                                                          : new KeyboardState();
                    InputSystem.QueueStateEvent(board, keys);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    age = Time.timeAsDouble - picked;
                    if (picked > 0 && age >= 30.24 && moveStart == 0)
                    {
                        moveStart = Time.fixedTimeAsDouble;
                        from = X();
                    }
                    if (moveStart > 0 && age >= 30.64 && r.walk == 0)
                        r.walk = (from - X()) / (float)(Time.fixedTimeAsDouble - moveStart);
                    if (n % 2 != 0)
                        continue;
                    var row = inv.CaptureSavedItems().FirstOrDefault(x => x.itemId == Id);
                    r.frames.Add(new Frame { time = Time.timeAsDouble - start,
                                             choice = (int)(row?.mutationRampageStat ?? MutationRampageStat.None),
                                             debuff = row?.mutationRampageIsDebuff ?? false,
                                             nextLeft = row?.mutationRampageRollRemaining ?? 0,
                                             activeLeft = row?.mutationRampageEffectRemaining ?? 0,
                                             hits = gate.Hits.Count, hp = target.Stats.CurrentHealth,
                                             attack = owner.Stats.AttackPower, move = owner.MoveSpeed,
                                             w = attack.ReadBasicAttackDisplay().RangedInterval });
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, (r.frames.Count - 1).ToString("D3") + ".jpg"),
                                       tex.EncodeToJPG(88));
                    UnityEngine.Object.Destroy(tex);
                }
            }
            r.damage.AddRange(gate.Hits.Select(x => x.damage));
            r.hits.AddRange(gate.Hits.Select(x => x.time - picked));
            Check(r.damage.Any(x => x == powerDuring) && r.damage.Any(x => x == 4),
                  "registered both changed and base W damage");
            Check(r.frames.Any(x => x.choice == 3 && x.activeLeft > 0 && Math.Abs(x.w - .75 / rateDuring) < .001),
                  "native attack-speed window");
            Check(r.frames.Any(x => x.choice == 1 && x.activeLeft == 0 && x.attack == 4) &&
                      r.frames.Any(x => x.choice == 3 && x.activeLeft == 0 && Math.Abs(x.w - .75f) < .001),
                  "two real rest windows");
            Check(Math.Abs(r.walk - moveDuring) < .02, "actual walking speed in movement window " + r.walk);
        }
        finally
        {
            UnityEngine.Random.state = rng;
            InputSystem.RemoveDevice(board);
            InputSystem.settings = orig;
            UnityEngine.Object.Destroy(settings);
            Time.captureDeltaTime = oldStep;
            Time.fixedDeltaTime = oldFixed;
            camera.orthographicSize = zoom;
        }
    }
}
}
