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
    public static class ReflectiveSkinFieldChecks
    {
        private const string Skin = "reflective_skin";
        [Serializable] private class Frame
        {
            public float playerHp, attackerHp, pending;
            public int reflections;
        }
        [Serializable] private class Trial
        {
            public float playerStart, enemyStart, attackPower;
            public List<Frame> frames = new List<Frame>();
        }
        [Serializable] private class Report : HubItemReport { public List<Trial> trials = new List<Trial>(); }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("skinField", report, Compare, allowGameView: true);
        }

        private static IEnumerator Compare(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for (int i = 0; i < 60; i++) yield return null;
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var start = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry));
            foreach (var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray()) e.gameObject.SetActive(false);
            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(r => r.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            float oldStep = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 32;
            try
            {
                foreach (bool equipped in new[] { false, true })
                {
                    owner.SpawnAt(start);
                    owner.FaceDirection(PlayerController.Direction.Left);
                    owner.HealthComponent.ResetHealth();
                    if (equipped)
                    {
                        Check(ui.RequestReward(new[]{Skin}, _ => {}), "offer 071 on terrain");
                        Get<Transform>(ui,"cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                        Check(inv.ContainsItem(Skin) && !ui.IsOpen, "select the actual skin reward");
                    }
                    Vector3 pos = start - Vector3.right * 3.5f;
                    pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
                    var obj = new GameObject("071 BCell projectile source");
                    var enemy = obj.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                    enemy.Configure(null, rule, pos, pos, balance);
                    enemy.SetAiSuppressed(true);
                    DontStarveCamera.Instance.SnapToTarget();
                    yield return new WaitForSeconds(.75f);

                    var trial = new Trial { playerStart = owner.Stats.CurrentHealth, enemyStart = enemy.Stats.CurrentHealth, attackPower = enemy.Stats.AttackPower };
                    report.trials.Add(trial);
                    Equal(1, trial.attackPower, "native opening BCell projectile power");
                    var source = effects.GetItemHealthEffectSource(Skin, "reflection");
                    var gate = new Gate();
                    string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "after" : "before");
                    Directory.CreateDirectory(dir);
                    using (enemy.BindDamageGate(gate))
                    {
                        for (int frame = 0; frame < 202; frame++)
                        {
                            if (frame >= 12 && frame <= 156 && (frame - 12) % 48 == 0)
                                Check(enemy.TryPerformAttack(10f), "BCell fires a real projectile");
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (frame % 2 != 0) continue;
                            trial.frames.Add(new Frame {
                                playerHp = owner.Stats.CurrentHealth, attackerHp = enemy.Stats.CurrentHealth,
                                pending = enemy.Stats.DamageRemainder(source), reflections = gate.Hits.Count
                            });
                            var screen = ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(dir, frame.ToString("D3") + ".jpg"), screen.EncodeToJPG(90));
                            UnityEngine.Object.Destroy(screen);
                        }
                    }
                    Equal(4, trial.playerStart - owner.Stats.CurrentHealth, "four projectiles cost four player HP");
                    Check(gate.Hits.Count == (equipped ? 4 : 0) && gate.Hits.All(h => h.source == source && h.damage == .75f), "only the equipped attacker receives four 0.75 reflections");
                    foreach (var frame in trial.frames)
                    {
                        float loss = trial.playerStart - frame.playerHp;
                        float sent = equipped ? loss * .75f : 0;
                        Equal(Mathf.Floor(sent), trial.enemyStart - frame.attackerHp, "whole reflected HP");
                        Equal(sent - Mathf.Floor(sent), frame.pending, "attacker fractional balance");
                    }
                    enemy.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(enemy.gameObject);
                }
            }
            finally { Time.captureDeltaTime = oldStep; }
        }
    }
}
