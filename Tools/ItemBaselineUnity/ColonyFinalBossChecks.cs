using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class ColonyFinalBossChecks
    {
        [Serializable]
        private class Report : HubItemReport
        {
            public int pillarsBound;
            public List<float> alliedLosses = new List<float>();
            public float ordinaryPursuit, boundPursuit, pursuitRatio, stationaryHit, reflectedHit, detachmentHit,
                mobileHit;
            public List<float> pillarLoss = new List<float>();
            public bool mobileSlow, mobileVisual, mobileDefeated, mobileInfected;
        }
        private static Report r;
        private static void ResetBind()
        {
            Check(inv.RemoveItem("tentacle_colony"), "retire prior pulse");
            Acquire("tentacle_colony");
        }
        private static float BindAt(EnemyController e)
        {
            float hp = e.Stats.CurrentHealth;
            Call(effects, "ApplyTentacleBind");
            Check(e.StatusEffects.IsSlowed, "actual 076 slow on " + e.name);
            var art = e.transform.Find("TentacleColonyBind");
            Check(art != null && art.gameObject.activeInHierarchy, "live bind visual on " + e.name);
            return hp - e.Stats.CurrentHealth;
        }
        private static IEnumerator AlliedHit(EnemyController target)
        {
            var rule = AssetDatabase
                           .LoadAssetAtPath<EnemySpawnConfig>(
                               "Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                           .GetEnemySpawnRules()
                           .Single(x => x.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var pos = target.transform.position + Vector3.right * .65f;
            var donor = new GameObject("Final test BCell donor").AddComponent<EnemyController>();
            donor.Configure(null, rule, pos, pos,
                            new MonsterBalanceRuntime(rule.monsterDefinition,
                                                      catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                                                      catalog.progression, 0));
            donor.SetAiSuppressed(true);
            donor.SuppressExperienceReward = true;
            float hp = target.Stats.CurrentHealth;
            donor.TakeDamage(donor.Stats.CurrentHealth + 1, player.GetHealthEffectSource("basic/melee"));
            Check(UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None).Length == 1,
                  "one converted normal donor next to final target");
            double d = Time.timeAsDouble + .6;
            while (target.Stats.CurrentHealth == hp && Time.timeAsDouble < d)
                yield return null;
            float loss = hp - target.Stats.CurrentHealth;
            Equal(3, loss, "actual host strike on exposed final encounter target");
            r.alliedLosses.Add(loss);
            inv.RemoveItem("infected_host");
            Acquire("infected_host");
        }
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("finalColony", r, Cases, allowGameView: true);
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset("infected_host", "tentacle_colony");
            float previousStep = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 40;
            foreach (var biome in new[] { BiomeType.Intestine, BiomeType.Stomach, BiomeType.Liver, BiomeType.Lung })
                GameManager.Instance.CollectRelic(biome);
            Check(SceneLoader.Instance.LoadFinalBoss(), "enter real final encounter");
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_FINAL_BOSS || SceneLoader.Instance.IsLoading)
                yield return null;
            var one = UnityEngine.Object.FindFirstObjectByType<FinalBossPhaseOneController>();
            double readyBy = Time.realtimeSinceStartupAsDouble + 20;
            while (one == null && Time.realtimeSinceStartupAsDouble < readyBy)
            {
                yield return null;
                one = UnityEngine.Object.FindFirstObjectByType<FinalBossPhaseOneController>();
            }
            Check(one != null, "phase-one scene object");
            var arena = one.GetComponent<FinalBossArena>();
            var map = arena.GetComponent<ProceduralMap.MapGenerator>();
            while (!map.IsReady && Time.realtimeSinceStartupAsDouble < readyBy)
                yield return null;
            Check(map.IsReady, "arena map initialized");
            bool inside = false;
            for (int z = arena.RoomArea.yMin + 8; z < arena.RoomArea.yMax - 2 && !inside; z++)
                for (int x = arena.RoomArea.xMin + 2; x < arena.RoomArea.xMax - 2 && !inside; x++)
                {
                    var point = new Vector3(x + .5f, 0, z + .5f);
                    if (!arena.IsWalkable(point, new Vector2(.55f, .42f)))
                        continue;
                    point.y = arena.SpawnPosition.y;
                    owner.SpawnAt(point);
                    inside = true;
                }
            Check(inside, "placed player past encounter entry line");
            while (!one.IsEncounterStarted && Time.realtimeSinceStartupAsDouble < readyBy)
                yield return null;
            Check(one.IsEncounterStarted, "encounter initialized through the room entry trigger");
            one.PauseSpawningForTest();
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
            owner.HealthComponent.GrantTemporaryInvincibility(120);
            var priorChance = Get<float>(effects, "infectedHostChance");
            Set(effects, "infectedHostChance", 1f);
            bool NoHost() => !UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None)
                                  .Any(x => x.Kind == PlayerBioSummon.SummonKind.InfectedHost);
            try
            {
                foreach (var pillar in one.Pillars.ToArray())
                {
                    var e = pillar.DamageTarget;
                    Check(e != null && e.IsBossEncounter, "real pillar role");
                    owner.SpawnAt(e.transform.position + Vector3.right * 2);
                    ResetBind();
                    float lost = BindAt(e);
                    Equal(1, lost, "pillar receives bind damage");
                    r.pillarLoss.Add(lost);
                    var strike = AlliedHit(e);
                    while (strike.MoveNext())
                        yield return strike.Current;
                    e.TakeDamage(e.Stats.CurrentHealth + 1000, owner.GetHealthEffectSource("basic/melee"));
                    Check(NoHost(), "pillar never converted");
                    r.pillarsBound++;
                }
                FinalBossPhaseTwoController two = null;
                double deadline = Time.realtimeSinceStartupAsDouble + 20;
                while ((two == null || !two.IsActive || two.BossDamageTarget == null) &&
                       Time.realtimeSinceStartupAsDouble < deadline)
                {
                    yield return null;
                    two = one.GetComponent<FinalBossPhaseTwoController>();
                }
                Check(two != null && two.IsActive && two.BossDamageTarget != null,
                      "real pillar destruction starts phase two");
                two.StopAllCoroutines();
                var target = two.BossDamageTarget;
                owner.SpawnAt(target.transform.position + Vector3.right * 2);
                ResetBind();
                Set(two, "reflecting", false);
                r.stationaryHit = BindAt(target);
                Equal(1, r.stationaryHit, "phase two open");
                var p2 = AlliedHit(target);
                while (p2.MoveNext())
                    yield return p2.Current;
                ResetBind();
                Set(two, "reflecting", true);
                r.reflectedHit = BindAt(target);
                Equal(0, r.reflectedHit, "reflecting boss slows but blocks HP loss");
                Set(two, "reflecting", false);
                ResetBind();
                target.TakeDamage(target.Stats.MaxHealth * .7f, owner.GetHealthEffectSource("basic/melee"));
                var three = two.PhaseThree;
                Check(three != null && three.IsDetaching, "real HP threshold enters phase three");
                owner.SpawnAt(target.transform.position + Vector3.right * 2);
                r.detachmentHit = BindAt(target);
                Equal(0, r.detachmentHit, "detachment immunity honors slow priority");
                while (three.IsDetaching)
                    yield return null;
                three.StopAllCoroutines();
                Set(three, "attacking", false);
                ResetBind();
                // Exercise the actual pursuit Update on two adjacent frames of the same open path.
                void Measure(out float speed)
                {
                    var before = three.Position;
                    Call(three, "Update");
                    var delta = three.Position - before;
                    delta.y = 0;
                    speed = delta.magnitude / Time.deltaTime;
                }
                foreach (var direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    owner.SpawnAt(three.Position + direction * 5);
                    Measure(out r.ordinaryPursuit);
                    if (r.ordinaryPursuit > .1f)
                        break;
                }
                Check(r.ordinaryPursuit > .1f, "phase three walks on traversable floor");
                r.mobileHit = BindAt(target);
                Equal(1, r.mobileHit, "mobile exposed target loses one HP");
                r.mobileSlow = target.StatusEffects.IsSlowed;
                r.mobileVisual = target.transform.Find("TentacleColonyBind").gameObject.activeInHierarchy;
                Measure(out r.boundPursuit);
                r.pursuitRatio = r.boundPursuit / r.ordinaryPursuit;
                Check(Math.Abs(r.pursuitRatio - 1f) < .005f,
                      "confirmed final pursuit exception: same displacement under bind");
                owner.SpawnAt(target.transform.position + Vector3.right * 1.5f);
                var p3 = AlliedHit(target);
                while (p3.MoveNext())
                    yield return p3.Current;
                if (!Application.isBatchMode)
                {
                    owner.SpawnAt(target.transform.position + Vector3.right * 3);
                    yield return new WaitForSeconds(.32f);
                    yield return new WaitForEndOfFrame();
                    Check(target.StatusEffects.IsSlowed &&
                              target.transform.Find("TentacleColonyBind").gameObject.activeInHierarchy,
                          "capture during active final bind");
                    var image = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(
                        Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "final-phase-three.jpg"),
                        image.EncodeToJPG(92));
                    UnityEngine.Object.Destroy(image);
                }
                target.TakeDamage(target.Stats.CurrentHealth + 1000, owner.GetHealthEffectSource("basic/melee"));
                r.mobileDefeated = target == null || target.IsDead || !target.gameObject.activeInHierarchy;
                Check(r.mobileDefeated, "exposed mobile final boss defeated");
                r.mobileInfected = !NoHost();
                Check(!r.mobileInfected, "defeated final boss cannot become a host");
            }
            finally
            {
                Set(effects, "infectedHostChance", priorChance);
                Time.captureDeltaTime = previousStep;
            }
        }
    }
}
