using System;
using System.Collections;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static partial class HeartSniperItemChecks
    {
        private static SkillProjectile[] SkillProjectiles() =>
            UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None);
        private static void ClearArrows()
        {
            foreach (var shot in SkillProjectiles())
                shot.gameObject.SetActive(false);
        }
        internal static void ConfigureSkill(PlayerClassSkillController skills, string group, string key, object value)
        {
            var cfg = Get<object>(skills, group);
            Set(cfg, key, value);
            Set(skills, group, cfg);
        }
        private static void ArrowImpact(SkillProjectile arrow, EnemyController e)
        {
            arrow.transform.position = e.transform.position;
            Physics.SyncTransforms();
            Call(arrow, "TryApplyHit", e.GetComponent<Collider>());
        }

        internal static IEnumerator Cast(PlayerClassSkillController skills, string key, EnemyController target)
        {
            switch (key)
            {
            case "warrior/E":
                Call(skills, "ExecuteWarriorSkill1Cleave");
                break;
            case "warrior/R":
                skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteWarriorSkill2Dash"));
                break;
            case "mage/E":
                // Compare the same authored random roll with and without the conditional multiplier.
                var previousRandom = UnityEngine.Random.state;
                try
                {
                    UnityEngine.Random.InitState(81079);
                    Call(skills, "ExecuteMageSkill1");
                }
                finally
                {
                    UnityEngine.Random.state = previousRandom;
                }
                break;
            case "mage/R":
                skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteMageSkill2", target));
                break;
            case "archer/E":
                Call(skills, "ExecuteArcherSkill1FanShot");
                ArrowImpact(SkillProjectiles().First(), target);
                ClearArrows();
                break;
            case "archer/R":
                skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteArcherSkill2"));
                double end = Now + 3;
                while (SkillProjectiles().Length == 0 && Now < end)
                    yield return null;
                Check(SkillProjectiles().Length > 0, "native R arrow launched");
                ArrowImpact(SkillProjectiles().First(), target);
                ClearArrows();
                break;
            }
            yield return new WaitForSeconds(.22f);
        }
        private static IEnumerator SkillCases(PlayerController owner)
        {
            var skills = owner.GetComponent<PlayerClassSkillController>();
            Set(skills, "enemyMask", (LayerMask)(~0));
            Set(attack, "meleeTargetMask", (LayerMask)(~0));
            var rb = owner.GetComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeAll;
            owner.SpawnAt(Origin);
            rb.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            ConfigureSkill(skills, "warriorSkill1", "range", 10f);
            ConfigureSkill(skills, "warriorSkill2", "searchRange", .01f);
            ConfigureSkill(skills, "mageSkill1", "radius", 10f);
            ConfigureSkill(skills, "mageSkill2", "detonationDelay", .1f);
            ConfigureSkill(skills, "archerSkill2", "aimDuration", 0f);

            foreach (string key in new[] { "warrior/E", "warrior/R", "mage/E", "mage/R", "archer/E", "archer/R" })
            {
                var row = new SkillRow { skill = key };
                for (int trial = 0; trial < 4; trial++)
                {
                    Reset();
                    ClearArrows();
                    owner.SpawnAt(Origin);
                    rb.position = Origin;
                    owner.FaceDirection(PlayerController.Direction.Up);
                    if (trial != 0)
                        Acquire(Heart);
                    if (trial == 3)
                    {
                        Acquire(Buff);
                        Prime(5);
                    }
                    float hp = trial == 2 ? 59 : 60;
                    var target = Foe(hp, 100, Vector3.forward * 2);
                    var gate = new Gate();
                    using (target.BindDamageGate(gate))
                    {
                        var cast = Cast(skills, key, target);
                        while (cast.MoveNext())
                            yield return cast.Current;
                        Check(gate.Hits.Count > 0, "actual skill impacted " + key);
                        var first = gate.Hits[0];
                        Check(first.source.EffectId.EndsWith(key, StringComparison.Ordinal),
                              "primary source " + first.source.EffectId);
                        switch (trial)
                        {
                        case 0:
                            row.control = first.damage;
                            break;
                        case 1:
                            row.exact = first.damage;
                            break;
                        case 2:
                            row.below = first.damage;
                            break;
                        case 3:
                            row.stacked = first.damage;
                            break;
                        }
                        if (trial <= 1 && (key == "warrior/E" || key == "archer/E"))
                        {
                            string effect = key == "warrior/E" ? "bleed" : "poison";
                            var nativeDot = first.source.WithEffect(effect);
                            var wait = Until(Now + 1.25);
                            while (wait.MoveNext())
                                yield return wait.Current;
                            var ticks = gate.Hits.Where(h => h.source == nativeDot).ToArray();
                            Check(ticks.Length > 0, "natural " + key + " " + effect + " tick");
                            if (trial == 0)
                                row.controlTick = ticks[0].damage;
                            else
                                row.heartTick = ticks[0].damage;
                        }
                    }
                }
                Near(row.control * 1.25, row.exact, "one 25% multiplier on actual " + key + " at exactly 60%");
                Near(row.control, row.below, "actual " + key + " below threshold unboosted");
                Near(row.exact, row.stacked,
                     "79 basic attack stacks cannot inflate magic-based " + key + " a second time");
                Near(row.controlTick, row.heartTick, "native ongoing damage unchanged " + key);
                report.skills.Add(row);
            }

            Reset(Heart, "toxic_mucosa");
            var coated = Foe(60, 100, Vector3.forward * 2);
            var poisonSource = effects.GetItemHealthEffectSource("toxic_mucosa", "poison");
            var coating = new Gate();
            using (coated.BindDamageGate(coating))
            {
                Call(skills, "ExecuteWarriorSkill1Cleave");
                float expectedTick = coating.Hits.First().damage * .15f;
                Near(expectedTick, coated.StatusEffects.GetPoisonTickDamage(poisonSource),
                     "item poison uses its existing fraction of effective direct E hit");
                coated.Stats.SetCurrentHealth(90);
                yield return new WaitForSeconds(1.25f);
                Near(expectedTick, coating.Hits.First(h => h.source == poisonSource).damage,
                     "no second heart multiplier on the item poison tick even above 60%");
            }

            Reset(Heart);
            var melee = Foe(60, 100,
                            Vector3.forward * PlayerCombatCalculator.GetBasicAttackRange(
                                                  Get<float>(attack, "meleeAttackOffset"), owner.Stats));
            var q = new Gate();
            using (melee.BindDamageGate(q))
            {
                Call(attack, "MeleeAttack");
                Call(attack, "MeleeAttack");
            }
            Check(q.Hits.Count == 2, "two actual Q strikes");
            Near(q.Hits[1].damage * 1.25, q.Hits[0].damage, "only first Q starts at threshold");

            // A single continuous archer R must use each target's current HP, even when the targets are far apart.
            Reset();
            ClearArrows();
            owner.SpawnAt(Origin);
            owner.FaceDirection(PlayerController.Direction.Up);
            Call(skills, "FireArcherSkill2Projectile", Vector3.forward, Call(skills, "BeginDirectSkillItemCast"));
            var arrow = SkillProjectiles().Single();
            var high = Foe(60, 100, Vector3.forward * 2);
            var low = Foe(59, 100, Vector3.forward * 4);
            var ga = new Gate();
            var gb = new Gate();
            Acquire(Heart);
            using (high.BindDamageGate(ga)) using (low.BindDamageGate(gb))
            {
                ArrowImpact(arrow, high);
                ArrowImpact(arrow, low);
            }
            Near(report.skills.Last().exact, ga.Hits.Single().damage, "R acquires 81 while in flight");
            Near(report.skills.Last().control, gb.Hits.Single().damage, "piercing R reads next target independently");
            ClearArrows();

            Reset(Heart);
            var marked = Foe(60, 100, Vector3.forward * 2);
            var detonate = new Gate();
            ConfigureSkill(skills, "mageSkill2", "detonationDelay", .25f);
            using (marked.BindDamageGate(detonate))
            {
                skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteMageSkill2", marked));
                marked.Stats.SetCurrentHealth(59);
                yield return new WaitForSeconds(.4f);
            }
            Near(report.skills.Single(x => x.skill == "mage/R").control, detonate.Hits.Single().damage,
                 "mage mark uses HP at detonation, not at placement");

            float unbuffedExplosion = 0;
            foreach (bool heart in new[] { false, true })
            {
                Reset();
                ClearArrows();
                if (heart)
                    Acquire(Heart);
                var primary = Foe(90, 100, Vector3.forward * 2);
                var side = Foe(90, 100, Vector3.forward * 2 + Vector3.right * 2);
                primary.StatusEffects.ApplyPoison(4, 1, .5f, owner.GetHealthEffectSource("test/previous-poison"));
                var splash = new Gate();
                using (side.BindDamageGate(splash))
                {
                    Call(skills, "FireArcherSkill2Projectile", Vector3.forward, Call(skills, "BeginDirectSkillItemCast"));
                    ArrowImpact(SkillProjectiles().Single(), primary);
                }
                float value =
                    splash.Hits.Single(h => h.source.EffectId.EndsWith("virus-explosion", StringComparison.Ordinal))
                        .damage;
                if (heart)
                    Near(unbuffedExplosion, value, "secondary virus explosion gets no 81 multiplier");
                else
                    unbuffedExplosion = value;
            }
            ClearArrows();
        }
    }
}
