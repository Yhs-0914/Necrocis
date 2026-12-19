// Run with HubItemPlayMode and HubCombatFixture in a marked disposable project.
// Exercise skill timing, feedback and R contacts against the actual Hub projectile.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;
using Object = UnityEngine.Object;
using Rand = UnityEngine.Random;

namespace NecrocisEditor
{
    public static class SkillVisibilityChecks
    {
        [Serializable] private sealed class Report : HubItemReport
        {
            public List<string> victims = new List<string>();
            public List<float> nextRoll = new List<float>();
            public float configuredRadius, scaledColliderRadius, padding, travelSpeed, lifeTime, forwardReach;
        }
        private static Report report;
        private static PlayerClassSkillController skills;
        private static EnemyController Target(float forward, float lateral = 0)
        {
            var e = Enemy(Origin + new Vector3(lateral, 0, forward));
            e.SuppressExperienceReward = true;
            return e;
        }
        private static void Setup(JobType job, params string[] items)
        {
            Reset(items);
            skills.ApplyJob(job);
            player.SpawnAt(Origin);
            player.GetComponent<Rigidbody>().position = Origin;
            player.FaceDirection(PlayerController.Direction.Up);
            Set(player, "lastMoveDirection", Vector3.forward);
            Set(player, "movement", Vector3.zero);
            DontStarveCamera.Instance.SnapToTarget();
            Physics.SyncTransforms();
        }
        private static void Record(string id, EnemyController[] group, float[] hp)
        {
            var losses = group.Select((e, i) => hp[i] - e.Stats.CurrentHealth).ToArray();
            report.victims.Add(id + " " + string.Join(",", losses.Select(x => x.ToString("R"))));
        }
        private static void E() => Call(skills, "ExecuteWarriorSkill1Cleave");
        private static SkillProjectile R()
        {
            var cast = (IDisposable)Call(skills, "BeginLinkedSkill", false);
            using (cast) Call(skills, "FireArcherSkill2Projectile", Vector3.forward, cast);
            return Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).Single();
        }

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("skillVisibility", report, Cases);
        }
        private static MonoBehaviour[] Bursts() => Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .Where(component => component.GetType().Name == "CombatImpactVfx").ToArray();

        private static void CheckFeedback()
        {
            Setup(JobType.Warrior);
            var sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Images/enemy/B세포 IDLE (1).png")
                .OfType<Sprite>().First();
            var enemy = VisualTarget(DontStarveCamera.GetActiveCamera(), sprite);
            enemy.transform.position = player.transform.position + Vector3.right * 2;
            Physics.SyncTransforms();
            foreach (var old in Bursts()) RuntimePool.Release(old.gameObject);
            var original = Rand.state;
            try
            {
                Rand.InitState(1010);
                // Route both sides through the same damage and hit-audio path.
                enemy.TakeDamage(1, player.GetHealthEffectSource("basic/melee"));
                float expected = Rand.value;
                Check(Bursts().Length == 1, "ordinary hit feedback remains available");
                foreach (var old in Bursts()) RuntimePool.Release(old.gameObject);
                foreach (string id in new[] { "skill/warrior/E", "skill/archer/R", "skill/archer/R/virus-explosion" })
                {
                    Rand.InitState(1010);
                    float hp = enemy.Stats.CurrentHealth;
                    enemy.TakeDamage(1, player.GetHealthEffectSource(id));
                    Equal(1, hp - enemy.Stats.CurrentHealth, "HP loss " + id);
                    Equal(expected, Rand.value, "shared random sequence " + id);
                    Check(Bursts().Length == 0, "no duplicate impact " + id);
                    Check(enemy.GetComponents<MonoBehaviour>().Any(c => c.GetType().Name == "CombatHitFlash"
                        && Get<bool>(c, "flashing")), "body tint " + id);
                }
                enemy.TakeDamage(enemy.Stats.CurrentHealth + 1, player.GetHealthEffectSource("skill/warrior/E"));
                Check(Bursts().Length > 0, "lethal skill retains death effect");
            }
            finally { Rand.state = original; }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            skills = owner.GetComponent<PlayerClassSkillController>();
            owner.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.Magic, 0);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
            var w = Get<object>(skills, "warriorSkill1");
            Equal(4.125f, Get<float>(w, "range"), "warrior range");
            Equal(140f, Get<float>(w, "forwardAngle"), "warrior arc");
            Equal(8, Get<int>(w, "maxTargets"), "warrior cap");
            Equal(5, Get<float>(w, "damage"), "warrior attack");
            var a = Get<object>(skills, "archerSkill2");
            Equal(.5f, Get<float>(a, "aimDuration"), "archer aim");
            Equal(8, Get<float>(a, "projectileDamage"), "archer attack");
            Equal(6, Get<float>(a, "virusExplosionDamage"), "virus damage");
            Equal(1.8f, Get<float>(a, "virusExplosionRadius"), "virus radius");
            Equal(.55f, Get<float>(a, "projectileHitRadius"), "configured radius");
            var fallback = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Art/Generated/FinalBoss/FinalBossPlayerFallback.prefab")
                .GetComponent<PlayerClassSkillController>();
            foreach (var controller in new[] { skills, fallback })
            {
                Equal(.28f, Get<float>(Get<object>(controller, "warriorSkill1"), "hitEffectLifetime"), "E art lifetime");
                Check(!Get<bool>(Get<object>(controller, "archerSkill2"), "enableAfterImage"), "R ghost disabled");
            }
            CheckFeedback();
            for (int pass = 0; pass < 2; pass++)
            {
                Setup(JobType.Warrior);
                var crowd = Enumerable.Range(0, 11).Select(n => Target(.9f + n * .25f)).ToArray();
                var hp = crowd.Select(e => e.Stats.CurrentHealth).ToArray();
                Rand.InitState(452);
                E();
                report.nextRoll.Add(Rand.value);
                var blade = Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)
                    .First(x => x.name.Contains("Warrior_E_Cleave"));
                Equal(.7f, blade.color.a, "initial alpha on every E cast");
                Check(blade.sortingOrder < SpriteYSort.WorldDynamicMinSortingOrder, "E rendered below actors");
                Record("crowd" + pass, crowd, hp);
                for (int n = 0; n < crowd.Length; n++)
                {
                    Equal(n < 8 ? 5 : 0, hp[n] - crowd[n].Stats.CurrentHealth, "E target " + n);
                    Check(crowd[n].StatusEffects.IsBleeding == (n < 8), "E bleed " + n);
                }
                yield return new WaitForSeconds(.45f);
                Setup(JobType.Warrior);
                var edges = new[] { Target(4.1f), Target(5.5f), Target(1.2f, 3), Target(1.2f, -3),
                    Target(-1.1f, 3f), Target(-1.1f, -3f), Target(-2), Target(2, 7f) };
                hp = edges.Select(e => e.Stats.CurrentHealth).ToArray();
                E();
                Record("arc" + pass, edges, hp);
                for (int n = 0; n < edges.Length; n++)
                    Equal(n == 0 || n == 2 || n == 3 ? 5 : 0, hp[n] - edges[n].Stats.CurrentHealth, "arc edge " + n);
                yield return new WaitForSeconds(.45f);

                Setup(JobType.Archer);
                var line = new[] { Target(2), Target(5), Target(8), Target(12), Target(15), Target(25),
                    Target(5, .5f), Target(5, 1.5f), Target(5, 3), Target(5, 5), Target(5, 6.5f), Target(5, 9), Target(-2), Target(-4, 1), Target(20) };
                hp = line.Select(e => e.Stats.CurrentHealth).ToArray();
                Rand.InitState(829);
                var shot = R();
                report.configuredRadius = Get<float>(shot, "hitCheckRadius");
                report.scaledColliderRadius = PlayerAttackGeometry.ColliderRadius(shot.GetComponent<Collider>());
                report.forwardReach = Get<float>(shot, "forwardReach");
                Equal(0, report.scaledColliderRadius, "no length-sized trigger");
                Equal(.55f, report.configuredRadius, "solid spear half width");
                Check(Mathf.Abs(report.forwardReach - 5.4f) < .02f, "bright tip at 5.4m from pivot");
                report.padding = PlayerAttackGeometry.Padding;
                report.travelSpeed = Get<float>(shot, "speed");
                report.lifeTime = Get<float>(shot, "lifeTime");
                Check(shot.GetComponentInChildren<SpriteRenderer>().sortingOrder < SpriteYSort.WorldDynamicMinSortingOrder,
                    "R rendered below actors");
                Equal(24, report.travelSpeed, "travel speed");
                Equal(.65f, report.lifeTime, "flight time");
                Call(shot, "OnTriggerEnter", line[9].GetComponent<Collider>());
                Equal(hp[9], line[9].Stats.CurrentHealth, "a stray trigger cannot authorize a spear hit");
                yield return new WaitForSeconds(.9f);
                Record("pierce" + pass, line, hp);
                report.nextRoll.Add(Rand.value);
                Check(!shot.gameObject.activeInHierarchy, "R returned to pool");
                for (int n = 0; n < line.Length; n++)
                {
                    float loss = hp[n] - line[n].Stats.CurrentHealth;
                    Check(loss == 8 || loss == 0, "one R hit at most per target " + n);
                    Equal(n < 5 || n == 6 || n == 14 ? 8 : 0, loss, "R travel and lateral boundaries " + n);
                }
                Setup(JobType.Archer);
                var infected = new[] { Target(3), Target(4), Target(8), Target(3, 1.5f), Target(3, 3f) };
                infected[0].StatusEffects.ApplyPoison(4, 3, 1);
                infected[3].StatusEffects.ApplyPoison(4, 3, 1);
                hp = infected.Select(e => e.Stats.CurrentHealth).ToArray();
                R();
                yield return new WaitForSeconds(.85f);
                Record("virus" + pass, infected, hp);
                Equal(14, hp[0] - infected[0].Stats.CurrentHealth, "poisoned 8 + 6");
                Equal(14, hp[1] - infected[1].Stats.CurrentHealth, "neighbour 8 + 6");
                Equal(8, hp[2] - infected[2].Stats.CurrentHealth, "distant 8");
                Equal(6, hp[3] - infected[3].Stats.CurrentHealth, "off-axis poisoned target only receives splash");
                Equal(0, hp[4] - infected[4].Stats.CurrentHealth, "splash does not seed a second explosion");
                yield return new WaitForSeconds(.6f);

                // Spawn farthest first. Even if all three touch on frame one,
                // the boss stops the spear after it pierces the nearer enemy.
                Setup(JobType.Archer);
                var behind = Target(5.5f);
                var boss = Target(3.8f);
                boss.gameObject.AddComponent<IntestineBossPattern>().enabled = false;
                var front = Target(2);
                var targets = new[] { front, boss, behind };
                hp = targets.Select(e => e.Stats.CurrentHealth).ToArray();
                shot = R();
                yield return new WaitForSeconds(.25f);
                Record("boss" + pass, targets, hp);
                Equal(8, hp[0] - front.Stats.CurrentHealth, "pierce before boss");
                Equal(8, hp[1] - boss.Stats.CurrentHealth, "boss takes one hit");
                Equal(0, hp[2] - behind.Stats.CurrentHealth, "boss blocks further travel");
                Check(!shot.gameObject.activeInHierarchy, "boss returns spear to pool");

                Setup(JobType.Archer);
                var probe = Target(2);
                float edge = probe.GetComponent<Collider>().bounds.extents.x + report.configuredRadius + report.padding;
                var grazing = new[] { Target(4, edge - .03f), Target(6, edge + .03f),
                    Target(8, -edge + .03f), Target(10, -edge - .03f) };
                hp = grazing.Select(e => e.Stats.CurrentHealth).ToArray();
                R();
                yield return new WaitForSeconds(.85f);
                Record("edge" + pass, grazing, hp);
                for (int n = 0; n < grazing.Length; n++)
                    Equal(n % 2 == 0 ? 8 : 0, hp[n] - grazing[n].Stats.CurrentHealth, "lateral edge " + n);
            }
            Reset();
        }
    }
}
