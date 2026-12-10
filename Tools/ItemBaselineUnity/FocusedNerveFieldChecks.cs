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
public static class FocusedNerveFieldChecks
{
    [Serializable]
    private sealed class Frame
    {
        public double time;
        public string key;
        public int enemies, hits;
        public float hp, damage;
    }

    [Serializable]
    private sealed class Report : HubItemReport
    {
        public List<Frame> frames = new List<Frame>();
        public List<float> hitDamage = new List<float>();
    }

    public static void Run()
    {
        var report = new Report();
        HubItemPlayMode.Run("focusField", report, owner => Combat(owner, report), allowGameView: true);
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
        if (arena != null)
            arena.enabled = false;
        foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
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
        const string id = "focused_nerve";
        Check(ui.RequestReward(new[] { id },
                               _ =>
                               {}),
              "opened real 083 field reward");
        Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
        Check(inv.ContainsItem(id) && !ui.IsOpen, "native reward acquired");

        var rules =
            AssetDatabase
                .LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules()
                .ToDictionary(x => x.name);
        EnemyController Spawn(string kind, Vector3 p)
        {
            var rule = rules[kind];
            p.y = biome.GetGroundHeight(p) + rule.heightOffset;
            var e = new GameObject(rule.name).AddComponent<EnemyController>();
            e.ConfigureWithContext(null, rule, p, p, EnemySpawnContextFactory.CaptureForBiome(biome, rule, p));
            e.SetAiSuppressed(true);
            e.SuppressExperienceReward = true;
            e.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            e.GetComponent<EnemyContactDamage>().enabled = false;
            return e;
        }
        var target = Spawn("Macrophage", FieldMuzzle(owner) + Vector3.right * 1.0f);
        target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
        var extras = new List<EnemyController>();
        var cam = DontStarveCamera.GetActiveCamera();
        float zoom = cam.orthographicSize, step = Time.captureDeltaTime;
        cam.orthographicSize = 5f;
        DontStarveCamera.Instance.SnapToTarget();

        var original = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(original);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var keyboard = InputSystem.AddDevice<Keyboard>("083 combat keys");
        var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
        Directory.CreateDirectory(dir);
        var gate = new Gate();
        try
        {
            Time.captureDeltaTime = .0250001f;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(.4f);
            Set(attack, "lastAttackTime", double.NegativeInfinity);
            Set(attack, "lastMeleeTime", double.NegativeInfinity);
            double start = Time.timeAsDouble;
            using (target.BindDamageGate(gate))
            {
                for (int n = 0; n < 440; n++)
                {
                    if (n == 128)
                    {
                        extras.Add(Spawn("BCell", lane + new Vector3(-2.0f, 0, 1.45f)));
                        extras.Add(Spawn("Macrophage", lane + new Vector3(-2.3f, 0, -1.15f)));
                    }
                    if (n == 256)
                        extras.Add(Spawn("BCell", lane + new Vector3(.8f, 0, 2.3f)));
                    if (n == 384)
                        foreach (var e in extras)
                            e.gameObject.SetActive(false);
                    bool melee = n >= 384;
                    bool press = melee ? n == 396 || n == 420 : n % 32 == 12;
                    var key = melee ? Key.Q : Key.W;
                    InputSystem.QueueStateEvent(keyboard, press ? new KeyboardState(key) : new KeyboardState());
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (n % 2 != 0)
                        continue;
                    var view = attack.ReadBasicAttackDisplay();
                    report.frames.Add(new Frame { time = Time.timeAsDouble - start, key = melee ? "Q" : "W",
                                                  enemies = 1 + extras.Count(e => e.gameObject.activeInHierarchy),
                                                  hits = gate.Hits.Count, hp = target.Stats.CurrentHealth,
                                                  damage = melee ? view.MeleeDamage : view.RangedDamage });
                    var frame = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, (report.frames.Count - 1).ToString("D3") + ".jpg"),
                                       frame.EncodeToJPG(90));
                    UnityEngine.Object.Destroy(frame);
                }
            }
            report.hitDamage.AddRange(gate.Hits.Select(hit => hit.damage));
            Check(report.hitDamage.SequenceEqual(Enumerable.Repeat(4.5f, 4)
                                                     .Concat(Enumerable.Repeat(4.25f, 4))
                                                     .Concat(Enumerable.Repeat(4f, 4))
                                                     .Concat(Enumerable.Repeat(4.5f, 2))),
                  "four W hits at each tier and two solo Q hits");
            Equal(940f, target.Stats.CurrentHealth, "fractional contributions committed to real integer HP");
            // Once the recording is complete, compare allied and hostile summons without advancing the simulation.
            Acquire("infected_host");
            Acquire("spore_colony");
            float hostChance = Get<float>(effects, "infectedHostChance");
            try
            {
                Set(effects, "infectedHostChance", 1f);
                var donor = Spawn("BCell", lane + Vector3.left * 2);
                donor.TakeDamage(donor.Stats.CurrentHealth + 1, owner.GetHealthEffectSource("basic/melee"));
                Call(effects, "SpawnSporeSummon");
                var allies = UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None);
                Check(allies.Any(x => x.Kind == PlayerBioSummon.SummonKind.InfectedHost) &&
                          allies.Any(x => x.Kind == PlayerBioSummon.SummonKind.Spore),
                      "live allied host and spore");
                Equal(4.5f, attack.ReadBasicAttackDisplay().RangedDamage, "two allied summons do not count");
            }
            finally
            {
                Set(effects, "infectedHostChance", hostChance);
            }

            var boss = Get<EnemyController>(arena, "activeBoss");
            var pattern = boss.GetComponent<IntestineBossPattern>();
            Set(pattern, "parasiteMinCount", 1);
            Set(pattern, "parasiteMaxCount", 1);
            pattern.SpawnParasites(lane + Vector3.left * 3);
            Equal(4.25f, attack.ReadBasicAttackDisplay().RangedDamage,
                  "an enemy summoned by the intestine boss counts");
            pattern.SpawnParasites(lane + Vector3.left * 3);
            pattern.SpawnParasites(lane + Vector3.left * 3);
            Equal(4f, attack.ReadBasicAttackDisplay().RangedDamage,
                  "three boss parasites and one target end the bonus");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
            cam.orthographicSize = zoom;
            Time.captureDeltaTime = step;
        }
    }
}
}
