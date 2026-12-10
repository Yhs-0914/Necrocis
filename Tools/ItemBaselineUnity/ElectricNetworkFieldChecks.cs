using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class ElectricNetworkFieldChecks
    {
        private const string Chain = "electric_neural_network";

        [Serializable]
        private sealed class Frame
        {
            public double elapsed, cooldown;
            public int links, kills, arcMask, sparkMask;
            public float[] hp;
        }

        [Serializable]
        private sealed class Report : HubItemReport
        {
            public List<Frame> frames = new List<Frame>();
            public List<double> primaryKillTimes = new List<double>();
            public List<double> arcOnsets = new List<double>();
            public List<double> impactOnsets = new List<double>();
            public List<double> dischargeTimes = new List<double>();
            public string[] targetSpecies;
            public float[] initialHP;
            public Vector2[] screenPositions;
            public float power;
        }

        public static void Run()
        {
            var report = new Report();
            HubItemPlayMode.Run("electricField", report, owner => Record(report, owner), allowGameView: true);
        }

        private static IEnumerator Record(Report report, PlayerController owner)
        {
            Begin(owner);
            Reset();
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for (int i = 0; i < 45; i++) yield return null;
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -5, 7);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);

            owner.SpawnAt(lane);
            owner.FaceDirection(PlayerController.Direction.Right);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
            owner.HealthComponent.GrantTemporaryInvincibility(15);
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 4 });
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Chain }, _ => { }), "show 077 reward in the biome");
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Chain) && !ui.IsOpen, "selected actual 077 reward");

            var spawn = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rules = spawn.GetEnemySpawnRules().ToDictionary(rule => rule.name);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            EnemyController Create(string name, Vector3 position)
            {
                var rule = rules[name];
                position.y = biome.GetGroundHeight(position) + rule.heightOffset;
                var enemy = new GameObject("077 " + name).AddComponent<EnemyController>();
                enemy.Configure(null, rule, position, position, new MonsterBalanceRuntime(rule.monsterDefinition,
                    catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0));
                enemy.SetAiSuppressed(true);
                enemy.GetComponent<EnemyContactDamage>().enabled = false;
                return enemy;
            }
            Vector3 victimPosition = FieldMuzzle(owner) + Vector3.right * 1.85f;
            report.targetSpecies = new[] { "IntestineKnottedEel", "Macrophage", "IntestineVillusHand", "NKCell" };
            Vector3[] offsets = { new Vector3(2.8f,0,1.35f), new Vector3(.3f,0,2.05f), new Vector3(-2.1f,0,1.3f), new Vector3(-4.4f,0,-.85f) };
            var targets = offsets.Select((offset,i) => Create(report.targetSpecies[i], lane + offset)).ToArray();
            report.initialHP = targets.Select(e => e.Stats.CurrentHealth).ToArray();
            report.power = owner.Stats.AttackPower;
            DontStarveCamera.Instance.SnapToTarget();
            yield return new WaitForSeconds(.75f);
            var camera = DontStarveCamera.GetActiveCamera();
            report.screenPositions = targets.Select(e => {
                var pos = camera.WorldToScreenPoint(e.transform.position + Vector3.up * .45f);
                return new Vector2(pos.x, Screen.height - pos.y);
            }).ToArray();
            var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
            Directory.CreateDirectory(dir);
            float previousStep = Time.captureDeltaTime;
            var observations = targets.Select(e => new Gate()).ToArray();
            var leases = targets.Select((e,i) => e.BindDamageGate(observations[i])).ToArray();
            try
            {
                Time.captureDeltaTime = 1f/64;
                double start = Time.timeAsDouble;
                int lastHits = 0, previousArcs = 0, previousSparks = 0;
                for (int n = 0; n < 444; n++)
                {
                    if (n == 2 || n == 132 || n == 362)
                    {
                        var victim = Create("BCell", victimPosition);
                        victim.Defeated += e => report.primaryKillTimes.Add(Time.timeAsDouble - start);
                    }
                    if (n == 28 || n == 156 || n == 388) Call(attack, "RangedAttack");
                    yield return new WaitForEndOfFrame();
                    int hits = observations.Sum(g => g.Hits.Count);
                    if (hits > lastHits) report.dischargeTimes.Add(Time.timeAsDouble - start);
                    lastHits = hits;
                    double now = Time.timeAsDouble - start;
                    ObserveMeshes(out int arcs, out int sparks, out int visible);
                    for (int hop = 0; hop < 3; hop++)
                    {
                        int bit = 1 << hop;
                        if ((arcs & bit) != 0 && (previousArcs & bit) == 0)
                        {
                            Check(hop == report.arcOnsets.Count % 3, "rendered next arc in path order");
                            report.arcOnsets.Add(now);
                        }
                        if ((sparks & bit) != 0 && (previousSparks & bit) == 0)
                        {
                            Check(hop == report.impactOnsets.Count % 3, "rendered next impact in path order");
                            report.impactOnsets.Add(now);
                        }
                    }
                    previousArcs = arcs; previousSparks = sparks;
                    if (n % 2 != 0) continue;
                    var frame = new Frame {
                        elapsed = Time.timeAsDouble - start, kills = report.primaryKillTimes.Count,
                        hp = targets.Select(e => e.Stats.CurrentHealth).ToArray(),
                        links = visible, arcMask = arcs, sparkMask = sparks,
                        cooldown = inv.CaptureSavedItems().Single(x => x.itemId == Chain).electricChainCooldownRemaining
                    };
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, report.frames.Count.ToString("D3") + ".jpg"), shot.EncodeToJPG(92));
                    UnityEngine.Object.Destroy(shot);
                    report.frames.Add(frame);
                }
                Check(report.primaryKillTimes.Count == 3 && report.dischargeTimes.Count == 2, "three real ranged kills, two actual discharges");
                for (int i = 0; i < 4; i++)
                {
                    int expected = i < 3 ? 2 : 0;
                    Check(observations[i].Hits.Count == expected && observations[i].Hits.All(h => h.damage == 1 && h.source.EffectId.Contains(Chain)),
                        "chain-only item hits on " + report.targetSpecies[i]);
                    Equal(report.initialHP[i] - expected, targets[i].Stats.CurrentHealth, "native HP after two discharges");
                }
                Check(report.arcOnsets.Count == 6 && report.impactOnsets.Count == 6, "three rendered arcs and impacts per discharge");
                for (int i = 0; i < 6; i++)
                {
                    double t = report.dischargeTimes[i / 3] + .065 + (i % 3) * .071;
                    Check(Math.Abs(report.arcOnsets[i] - t) <= 1.0/64 + .002, "arc onset within one rendered frame");
                    Check(Math.Abs(report.impactOnsets[i] - t - .022) <= 1.0/64 + .002, "impact onset within one rendered frame");
                }
                Check(report.frames.Where(f => f.kills == 2).All(f => f.links == 0), "no flash at middle kill during cooldown");
                Check(report.frames.Last().links == 0, "last impact has cleared");
                for (int i = 0; i < targets.Length; i++) targets[i].gameObject.SetActive(false);
                // A pending hop retains its hit position if its enemy object is recycled.
                Check(inv.RemoveItem(Chain), "clear the previous acquisition");
                Acquire(Chain);
                var source = Create("BCell", lane);
                var moving = Create("Macrophage", lane + Vector3.right * 2);
                Vector3 hitAt = moving.transform.position;
                source.TakeDamage(source.Stats.CurrentHealth + 1, owner.GetHealthEffectSource("basic/melee"));
                uint oldGeneration = moving.SpawnGeneration;
                Vector3 reusedAt = hitAt + Vector3.right * 30f;
                var rule = rules["Macrophage"];
                moving.Configure(null, rule, reusedAt, reusedAt, new MonsterBalanceRuntime(rule.monsterDefinition,
                    catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0));
                moving.SetAiSuppressed(true);
                Check(oldGeneration != moving.SpawnGeneration, "target now represents a different spawn");
                yield return new WaitForSeconds(.095f);
                yield return new WaitForEndOfFrame();
                var filter = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)
                    .Single(f => f.name == "ElectricChainFlash" && f.GetComponent<MeshRenderer>().enabled);
                var vertexColors = filter.sharedMesh.colors32;
                var points = filter.sharedMesh.vertices;
                Check(points.Where((v,i) => vertexColors[i].r == 221 && v.sqrMagnitude > .35f)
                    .Any(v => Vector3.Distance(filter.transform.TransformPoint(v), hitAt) < 2f),
                    "spark appears at original contact after target is recycled");
                Check(points.All(v => Vector3.Distance(filter.transform.TransformPoint(v), reusedAt) > 20f),
                    "no geometry follows the recycled target");
                float scale = Time.timeScale;
                try
                {
                    Time.timeScale = 0f;
                    for (int i = 0; i < 5; i++) yield return new WaitForEndOfFrame();
                    Check(filter.GetComponent<MeshRenderer>().enabled && points.SequenceEqual(filter.sharedMesh.vertices),
                        "pause holds the exact bolt geometry");
                }
                finally { Time.timeScale = scale; }
                Check(inv.RemoveItem(Chain), "retire the active discharge");
                yield return null;
                yield return new WaitForEndOfFrame();
                Check(!filter.gameObject.activeInHierarchy, "removal clears the in-flight flash");

            }
            finally
            {
                foreach (var lease in leases) lease.Dispose();
                Time.captureDeltaTime = previousStep;
            }
        }
        // Inspect submitted geometry, distinguishing the bolt's blue outline from the spark tips at the receiving end.
        private static void ObserveMeshes(out int arcs, out int sparks, out int visible)
        {
            arcs = sparks = visible = 0;
            foreach (var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if (filter.name != "ElectricChainFlash" || !filter.GetComponent<MeshRenderer>().enabled) continue;
                var mesh = filter.sharedMesh;
                int bit = 1 << Get<int>(filter.GetComponent("ElectricChainFlash"), "hop");
                var colors = mesh.colors32;
                var points = mesh.vertices;
                for (int i = 0; i < colors.Length; i++)
                {
                    if (colors[i].a == 0) continue;
                    if (colors[i].r == 64 && colors[i].g == 118) arcs |= bit;
                    if (colors[i].r == 221 && colors[i].g == 252 && points[i].sqrMagnitude > .35f) sparks |= bit;
                }
                visible++;
            }
        }
    }
}
