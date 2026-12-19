// Requires the marked, disposable HubItemPlayMode project.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class PairedBurstChecks
    {
        [Serializable]
        private sealed class Report : HubItemReport
        {
            public List<string> detonations = new List<string>();
        }

        private static Report report;

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("pairedBurst", report, Cases);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 20, job = JobType.Mage });
            var skills = owner.GetComponent<PlayerClassSkillController>();
            skills.ApplyJob(JobType.Mage);
            Set(skills, "enemyMask", (LayerMask)~0);
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            owner.SpawnAt(Origin);
            body.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            Set(owner, "lastMoveDirection", Vector3.forward);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.Magic, 0);
            Time.captureDeltaTime = 1f / 20f;
            yield return new WaitForSeconds(.6f);

            foreach (var ids in new[] { new[] { "paired_nerve" }, new[] { "paired_nerve", "compound_antigen" } })
            {
                Reset(ids);
                var primary = Enemy(Origin + Vector3.forward * 2);
                var adjacent = Enemy(Origin + Vector3.forward * 2.65f + Vector3.right * 1.1f);
                var gate = new Gate();
                var otherGate = new Gate();
                float sum = 0;
                using (primary.BindDamageGate(gate))
                using (adjacent.BindDamageGate(otherGate))
                {
                    for (int i = 0; i < 5; ++i)
                    {
                        if (i != 0) yield return new WaitForSeconds(11.5f);
                        Call(skills, "TryUseSkill1");
                        yield return new WaitForSeconds(.15f);
                        float hp = primary.Stats.CurrentHealth, other = adjacent.Stats.CurrentHealth;
                        int count = gate.Hits.Count, count2 = otherGate.Hits.Count;
                        Call(skills, "TryUseSkill2");
                        yield return new WaitForSeconds(.55f);
                        Equal(hp, primary.Stats.CurrentHealth, "no damage before detonation");
                        yield return new WaitForSeconds(.35f);
                        Check(gate.Hits.Count == count + 1, "one R damage event");
                        var hit = gate.Hits.Last();
                        Check(hit.source.EffectId == "skill/mage/R", "mage R damage source");
                        Equal(20.8f, hit.damage, "marked R");
                        Equal(other, adjacent.Stats.CurrentHealth, "no R splash");
                        Check(otherGate.Hits.Count == count2, "adjacent target receives no R");
                        float applied = hp - primary.Stats.CurrentHealth;
                        sum += applied;
                        float carry = primary.Stats.DamageRemainder(hit.source);
                        report.detonations.Add($"{ids.Length} items, R {i+1}, applied {applied}, total {sum}, remainder {carry:R}");
                        Equal(i == 0 ? 20 : 21, applied, "108 whole damage including prior R carry");
                        Equal((4 - i) / 5f, carry, "108 remaining fraction");
                    }
                }
                Equal(104, sum, "five marked mage detonations");
                yield return new WaitForSeconds(11.5f);
            }
            // Exercise the 125 multiplier as well as its untriggered path above.
            Reset("compound_antigen", "paired_nerve", "distance_lens");
            var marked = Enemy(Origin + Vector3.forward * 3.2f);
            Call(skills, "TryUseSkill1");
            marked.StatusEffects.ApplyBleed(4f, 4f, 1f);
            marked.StatusEffects.ApplyMoveSpeedSlow(.3f, 3f);
            var combo = new Gate();
            float before = marked.Stats.CurrentHealth;
            using (marked.BindDamageGate(combo))
            {
                Call(skills, "TryUseSkill2");
                yield return new WaitForSeconds(.9f);
            }
            Check(combo.Hits.Count == 1, "one combined direct R hit");
            var combined = combo.Hits.Single();
            const double expected = 16d * 1.30d * 1.10d * 1.22d;
            Equal((float)expected, combined.damage, "108 x 096 x 125");
            Equal((float)Math.Floor(expected), before - marked.Stats.CurrentHealth, "combined whole HP");
            Equal((float)(expected % 1), marked.Stats.DamageRemainder(combined.source), "combined R carry");
            Reset();
        }
    }
}
