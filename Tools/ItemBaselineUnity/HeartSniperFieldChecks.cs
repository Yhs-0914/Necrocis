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
    public static class HeartSniperFieldChecks
    {
        private const string Heart = "heart_sniper", Buff = "macrophage";

        [Serializable]
        private sealed class Impact
        {
            public double time;
            public int stage, stacks;
            public float attack, hpBefore, hpAfter, damage;
        }
        [Serializable]
        private sealed class Frame
        {
            public double elapsed;
            public int stage, stacks, hits;
            public float hp, maxHP, attack, otherHP;
        }
        [Serializable]
        private sealed class Report : HubItemReport
        {
            public List<Impact> impacts = new List<Impact>();
            public List<Frame> frames = new List<Frame>();
        }
        public static void Run()
        {
            var r = new Report();
            HubItemPlayMode.Run("heartField", r, owner => Record(owner, r), allowGameView: true);
        }
        private static IEnumerator Record(PlayerController owner, Report r)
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
            var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -4, 7);
            foreach (var sp in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
                sp.enabled = false;
            foreach (var sp in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
                sp.enabled = false;
            foreach (var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
                h.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
                e.gameObject.SetActive(false);
            owner.SpawnAt(lane);
            owner.FaceDirection(PlayerController.Direction.Right);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 8);
            owner.HealthComponent.GrantTemporaryInvincibility(20);
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 4 });
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            foreach (var id in new[] { Heart, Buff })
            {
                for (int i = 0;
                     i < 120 && (Time.timeScale <= 0 || InputManager.Instance.Contexts.CanOpenAuxiliary != true); i++)
                    yield return null;
                Check(ui.RequestReward(new[] { id },
                                       _ =>
                                       {}),
                      "open real field reward " + id);
                Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Check(inv.ContainsItem(id) && !ui.IsOpen, "select field reward " + id);
            }
            var rules = AssetDatabase
                            .LoadAssetAtPath<EnemySpawnConfig>(
                                "Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                            .GetEnemySpawnRules()
                            .ToDictionary(rule => rule.name);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            Vector3 at = FieldMuzzle(owner) + Vector3.right * 2.45f;
            var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
            Directory.CreateDirectory(dir);
            DontStarveCamera.Instance.SnapToTarget();
            yield return new WaitForSeconds(.5f);
            float oldStep = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 32;
            int stage = 1;
            double start = Time.timeAsDouble;
            EnemyController target = null, comparison = null;
            var leases = new List<IDisposable>();
            int Stacks() => inv.CaptureSavedItems().Single(x => x.itemId == Buff).macrophageStacks;
            EnemyController Spawn(int hp, bool donor = false, Vector3 offset = default, bool retirePrevious = true)
            {
                if (retirePrevious && target != null && target.gameObject.activeSelf)
                    target.gameObject.SetActive(false);
                var rule = rules[donor ? "BCell" : "IntestineKnottedEel"];
                var pos = at + offset;
                pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
                target = new GameObject("081 " + rule.name).AddComponent<EnemyController>();
                target.Configure(null, rule, pos, pos,
                                 new MonsterBalanceRuntime(rule.monsterDefinition,
                                                           catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                                                           catalog.progression, 0));
                target.SuppressExperienceReward = true;
                target.SetAiSuppressed(true);
                target.GetComponent<EnemyContactDamage>().enabled = false;
                if (!donor)
                    target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 100, true);
                target.Stats.SetCurrentHealth(hp);
                var e = target;
                var gate = new Gate();
                gate.Callback =
                    _ =>
                {
                    var hit = gate.Hits.Last();
                    r.impacts.Add(new Impact { time = Time.timeAsDouble - start, stage = stage, stacks = Stacks(),
                                               attack = owner.Stats.AttackPower, hpBefore = e.Stats.CurrentHealth,
                                               damage = hit.damage, hpAfter = -1 });
                };
                e.DamageTaken += (enemy, _) =>
                {
                    if (r.impacts.Count > 0)
                        r.impacts.Last().hpAfter = enemy.Stats.CurrentHealth;
                };
                leases.Add(e.BindDamageGate(gate));
                return e;
            }
            try
            {
                for (int n = 0; n < 371; n++)
                {
                    if (n == 0)
                        Spawn(60);
                    if (n == 68)
                    {
                        stage = 2;
                        Spawn(66);
                    }
                    if (n >= 139 && n <= 223 && (n - 139) % 21 == 0)
                    {
                        stage = 3;
                        Spawn(1, true);
                    }
                    if (n == 251)
                    {
                        stage = 4;
                        Spawn(60);
                    }
                    if (n == 319)
                    {
                        stage = 5;
                        var high = Spawn(60, offset: Vector3.forward * .9f);
                        comparison = Spawn(59, offset: Vector3.back * .9f, retirePrevious: false);
                        target = high;
                    }
                    if (n == 345)
                    {
                        var skills = owner.GetComponent<PlayerClassSkillController>();
                        Call(skills, "ExecuteWarriorSkill1Cleave");
                    }
                    if (n == 14 || n == 45 || n == 83 || n == 114 || (n >= 147 && n <= 231 && (n - 147) % 21 == 0) ||
                        n == 265 || n == 296)
                        Call(attack, "RangedAttack");
                    yield return new WaitForEndOfFrame();
                    r.frames.Add(new Frame { elapsed = Time.timeAsDouble - start, stage = stage,
                                             hp = target.Stats.CurrentHealth, maxHP = target.Stats.MaxHealth,
                                             otherHP = comparison != null ? comparison.Stats.CurrentHealth : 0,
                                             stacks = Stacks(), hits = r.impacts.Count,
                                             attack = owner.Stats.AttackPower });
                    var screen = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, n.ToString("D3") + ".jpg"), screen.EncodeToJPG(92));
                    UnityEngine.Object.Destroy(screen);
                }
                foreach (var stageNum in new[] { 1, 2, 4 })
                {
                    var impacts = r.impacts.Where(x => x.stage == stageNum).ToArray();
                    Check(impacts.Length == 2, "two physical projectile contacts in stage " + stageNum);
                    float firstHP = stageNum == 2 ? 66 : 60, firstLoss = stageNum == 4 ? 11.25f : 10,
                          nextLoss = stageNum == 4 ? 9 : 8;
                    Equal(firstHP, impacts[0].hpBefore, "pre-hit threshold HP");
                    Equal(firstLoss, impacts[0].damage, "entire crossing hit receives one bonus");
                    Equal(firstHP - Mathf.Floor(firstLoss), impacts[0].hpAfter, "integer HP after first impact");
                    Equal(impacts[0].hpAfter, impacts[1].hpBefore, "next hit sees updated HP");
                    Equal(nextLoss, impacts[1].damage, "following low-HP hit unboosted");
                    Equal(impacts[1].hpBefore - nextLoss, impacts[1].hpAfter, "integer HP after following hit");
                }
                var skillHits = r.impacts.Where(x => x.stage == 5).OrderByDescending(x => x.hpBefore).ToArray();
                Check(skillHits.Length == 2 && skillHits[0].hpBefore == 60 && skillHits[1].hpBefore == 59,
                      "one Warrior E hit both threshold targets");
                Equal(skillHits[1].damage * 1.25f, skillHits[0].damage, "same E cast receives 25% only at 60/100");
                Check(r.impacts.Count(x => x.stage == 3) == 5 &&
                          r.impacts.Where(x => x.stage == 4).All(x => x.stacks == 5 && x.attack == 9),
                      "five real kills produce five 79 stacks for both last W shots");
            }
            finally
            {
                foreach (var lease in leases)
                    lease.Dispose();
                Time.captureDeltaTime = oldStep;
            }
        }
    }
}
