// Isolated Hub Play Mode checks for item effects at the stage 9 tuning boundaries.
using System;
using System.Collections;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;
using Object = UnityEngine.Object;

namespace NecrocisEditor
{
    public static class CombatLinkBalanceChecks
    {
        private const string Wave = "compressed_alveolus", Needle = "suture_stinger", Orbit = "orbit_vesicle";
        private const string Bone = "resonant_bone", Mana = "mana_reservoir", Cell = "differentiation_cell", Pair = "paired_nerve";
        private static PlayerClassSkillController skills;

        public static void Run() => HubItemPlayMode.Run("linkBalance", new HubItemReport(), Cases);

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            skills = owner.GetComponent<PlayerClassSkillController>();
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            owner.SpawnAt(Origin);
            body.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            Set(owner, "lastMoveDirection", Vector3.forward);
            DontStarveCamera.Instance.SnapToTarget();
            Set(skills, "enemyMask", (LayerMask)~0);
            Set(attack, "meleeTargetMask", (LayerMask)~0);
            Set(attack, "rangedTargetMask", (LayerMask)~0);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.Magic, 0);
            foreach (var suite in new[] { Basic(), Resonance(), Charges(), ClassAttacks() })
                while (suite.MoveNext()) yield return suite.Current;
            Reset();
        }

        private static void Setup(JobType job, params string[] ids)
        {
            skills.ApplyJob(job);
            Reset(ids);
            Power(20);
        }

        private static void Power(float power) => player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, power);
        private static SavedItemStateData Row(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
        private static EnemyController Target(float z, float x = 0)
        {
            var e = Enemy(Origin + new Vector3(x, 0, z));
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
            e.Stats.SetCurrentHealth(1000);
            e.SuppressExperienceReward = true;
            return e;
        }

        private static Projectile Shoot()
        {
            Call(attack, "RangedAttack");
            return Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
        }

        private static void W() => Shoot().gameObject.SetActive(false);

        // Use the real skill contact path to control contact order independently of physics.
        private static IDisposable Cast(bool isE) => (IDisposable)Call(skills, "BeginLinkedSkill", isE);
        private static void Contact(IDisposable cast, EnemyController e, float damage = 10)
            => Call(skills, "ResolveSkillContact", e, damage, HealthEffectSource.ForOwner(player, "skill/order"), cast);

        private static IEnumerator Basic()
        {
            Setup(JobType.Warrior, Wave);
            yield return new WaitForSeconds(1.2f);
            using (Cast(true)) { }
            Check(Row(Wave).linkItemWindowRemaining < 1, "092 E does not reset charging");
            yield return new WaitForSeconds(.85f);
            var group = Enumerable.Range(0, 6).Select(i => Target(1 + i * .2f)).ToArray();
            W();
            for (int i = 0; i < group.Length; i++) Equal(i < 5 ? 988 : 1000, group[i].Stats.CurrentHealth, "092 nearest five " + i);
            Equal(2, (float)Row(Wave).linkItemWindowRemaining, "092 spends charge once");
            foreach (int ap in new[] { 1, 5, 10, 20 })
            {
                Setup(JobType.Warrior, Wave);
                Power(ap);
                var save = inv.CaptureSavedItems();
                save.Single().linkItemWindowRemaining = 0;
                inv.RestoreSavedItems(save);
                var edge = Target(2.4f);
                var outside = Target(2.42f);
                var insideAngle = Target(1, 1.70f);
                var outsideAngle = Target(1, 1.78f);
                W();
                float hp = 1000 - Mathf.Max(1, ap * .6f);
                Equal(hp, edge.Stats.CurrentHealth, "092 radius and minimum " + ap);
                Equal(1000, outside.Stats.CurrentHealth, "092 outside radius");
                Equal(hp, insideAngle.Stats.CurrentHealth, "092 inside cone");
                Equal(1000, outsideAngle.Stats.CurrentHealth, "092 outside cone");
            }
            Setup(JobType.Warrior, Needle);
            Power(1);
            var first = Target(3);
            Hit(Shoot(), first);
            Equal(1.2f, (float)Row(Needle).linkItemCooldownRemaining, "093 cooldown");
            yield return new WaitForSeconds(.32f);
            Equal(999, first.Stats.CurrentHealth, "093 no early hit");
            yield return new WaitForSeconds(.14f);
            Equal(998, first.Stats.CurrentHealth, "093 minimum one");
            Hit(Shoot(), first);
            yield return new WaitForSeconds(.5f);
            Equal(997, first.Stats.CurrentHealth, "093 second shot in cooldown");
            yield return new WaitForSeconds(.31f);
            Hit(Shoot(), first);
            yield return new WaitForSeconds(.46f);
            Equal(995, first.Stats.CurrentHealth, "093 cooldown recovered");

            Setup(JobType.Warrior, "distance_lens", Needle, "double_core");
            var second = Target(6);
            var third = Target(6, .7f);
            var gate = new Gate();
            using (second.BindDamageGate(gate))
            {
                Call(attack, "RangedAttack");
                var shots = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
                Hit(shots[0], second);
                Hit(shots[1], third);
                yield return new WaitForSeconds(.45f);
            }
            Check(gate.Hits.Count == 2, "093 only first valid target");
            Equal(gate.Hits[0].damage * .35f, gate.Hits[1].damage, "093 takes resolved W once");
            Equal(984, third.Stats.CurrentHealth, "093 no second needle");

            Setup(JobType.Warrior, Orbit);
            W(); W(); W();
            var front = Target(1.2f);
            var side = Target(0, 1.2f);
            var rear = Target(-1.2f);
            W();
            yield return new WaitForSeconds(.27f);
            Equal(995, front.Stats.CurrentHealth, "094 first orbit contact once");
            Equal(995, side.Stats.CurrentHealth, "094 second orbit contact once");
            Equal(1000, rear.Stats.CurrentHealth, "094 rear not contacted yet");
            yield return new WaitForSeconds(.5f);
            Equal(995, front.Stats.CurrentHealth, "094 no repeat when the circle closes");
            Equal(995, side.Stats.CurrentHealth, "094 no second sweep on same victim");
            Equal(1000, rear.Stats.CurrentHealth, "094 two victims per turn");

            Setup(JobType.Warrior, Orbit);
            W(); W(); W();
            var left = Target(0, -1.2f);
            var far = Target(3.5f);
            W();
            yield return new WaitForSeconds(.36f);
            Equal(1000, left.Stats.CurrentHealth, "094 second half starts after .35s");
            yield return new WaitForSeconds(.22f);
            Equal(995, left.Stats.CurrentHealth, "094 left hit during second half");
            Check(GameObject.Find("094 회전 혈소낭") != null, "094 continues until end of turn");
            yield return new WaitForSeconds(.54f);
            Equal(1000, far.Stats.CurrentHealth, "094 no shot after completing the orbit");
            Check(GameObject.Find("094 회전 혈소낭") == null, "094 one full turn then disappears");
            Equal(0, Row(Orbit).linkItemCount, "094 next cycle starts at zero");
            Setup(JobType.Warrior, Orbit);
            W(); W(); W();
            front = Target(1.2f);
            side = Target(0, 1.2f);
            var last = Target(-.84f, .84f);
            W();
            yield return new WaitForSeconds(.45f);
            Equal(1000, last.Stats.CurrentHealth, "094 third orbit victim excluded");
        }

        private static IEnumerator Resonance()
        {
            foreach (var ap in new[] { 1, 20 })
            {
                Setup(JobType.Warrior, Bone);
                Power(ap);
                var a = Target(1, -3);
                var b = Target(1, -2.5f);
                var center = Target(2, 2);
                var others = Enumerable.Range(1, 5).Select(i => Target(2, 2 + i * .25f)).ToArray();
                using (var cast = Cast(true))
                {
                    Contact(cast, a); Contact(cast, a);
                    using (b.BindDamageGate(new Gate { Block = DamageBlockReason.Immune })) Contact(cast, b);
                    Contact(cast, b);
                    Equal(0, (float)Row(Bone).linkItemCooldownRemaining, "102 ignores repeats and immunity");
                    Contact(cast, center);
                    float hit = Mathf.Max(1, ap * .6f);
                    Equal(990 - hit, center.Stats.CurrentHealth, "102 third hit centre, immediate");
                    Equal(4, (float)Row(Bone).linkItemCooldownRemaining, "102 four seconds");
                    Contact(cast, a);
                    Equal(970, a.Stats.CurrentHealth, "102 no explosion at final contact");
                    for (int i = 0; i < 5; i++)
                        Equal(i < 4 ? 1000 - hit : 1000, others[i].Stats.CurrentHealth, "102 nearest five " + i);
                }
                var witness = Target(2, 2.1f);
                using (var cast = Cast(false)) { Contact(cast, a); Contact(cast, b); Contact(cast, center); }
                Equal(1000, witness.Stats.CurrentHealth, "102 cooldown across E and R");
            }
            yield return null;
        }

        private static IEnumerator Charges()
        {
            Setup(JobType.Warrior, Mana);
            var e = Target(1.4f);
            for (int i = 0; i < 7; i++)
            {
                Call(attack, "MeleeAttack");
                Check(Row(Mana).linkItemCount == Math.Min(i + 1, 6), "103 count " + i);
            }
            inv.RestoreSavedItems(inv.CaptureSavedItems());
            using (var cast = Cast(false)) Contact(cast, e);
            Equal(850, e.Stats.CurrentHealth, "103 R does not spend six");
            using (var cast = Cast(true)) { Contact(cast, e); Contact(cast, e); }
            Equal(824, e.Stats.CurrentHealth, "103 full E cast x1.30");
            Equal(0, Row(Mana).linkItemCount, "103 empty after E");
            using (var cast = Cast(true)) Contact(cast, e);
            Equal(814, e.Stats.CurrentHealth, "103 no carryover");

            Setup(JobType.Archer, Pair);
            var a = Target(1);
            var b = Target(2);
            var c = Target(3);
            using (var cast = Cast(true)) { Contact(cast, a); Contact(cast, b); }
            using (var cast = Cast(false))
            {
                Contact(cast, c);
                using (a.BindDamageGate(new Gate { Block = DamageBlockReason.Absorbed })) Contact(cast, a);
                Contact(cast, b);
                Contact(cast, a);
                Contact(cast, b);
            }
            Equal(990, c.Stats.CurrentHealth, "108 unmarked normal");
            Equal(980, a.Stats.CurrentHealth, "108 shield and one victim per R");
            Equal(967, b.Stats.CurrentHealth, "108 first eligible only");
            Equal(8, (float)Row(Pair).linkItemCooldownRemaining, "108 cooldown");
            using (var cast = Cast(false)) Contact(cast, a);
            Equal(970, a.Stats.CurrentHealth, "108 cooldown across casts");
            Setup(JobType.Archer, Pair);
            a = Target(1);
            using (var cast = Cast(true)) Contact(cast, a);
            yield return new WaitForSeconds(5.1f);
            using (var cast = Cast(false)) Contact(cast, a);
            Equal(980, a.Stats.CurrentHealth, "108 five second mark expires");
        }

        private static IEnumerator ClassAttacks()
        {
            Setup(JobType.Warrior, Cell, Bone, "reflex_ganglion");
            var victims = Enumerable.Range(0, 4).Select(i => Target(1.2f + i * .2f)).ToArray();
            var outside = Target(1, 1.25f);
            using (Cast(true)) { }
            for (int i = 0; i < victims.Length; i++)
                Equal(i < 3 ? 990 : 1000, victims[i].Stats.CurrentHealth, "105 warrior three " + i);
            Equal(1000, outside.Stats.CurrentHealth, "105 warrior 100 degrees");
            Check(Row(Bone).linkItemCooldownRemaining == 0 && Row("reflex_ganglion").linkItemWindowRemaining == 0,
                "105 secondary cannot trigger 101 or 102");
            Setup(JobType.Archer, Cell);
            var near = Target(1.2f);
            var far = Target(5.5f);
            var third = Target(5.9f);
            using (Cast(true)) { }
            yield return new WaitForSeconds(.64f);
            Equal(985, near.Stats.CurrentHealth, "105 arrow first once");
            Equal(985, far.Stats.CurrentHealth, "105 arrow pierces");
            Equal(1000, third.Stats.CurrentHealth, "105 arrow two targets");
            Setup(JobType.Archer, Cell);
            Wall(Origin + Vector3.forward * 2.5f, new Vector3(1, 6, .1f));
            near = Target(1.2f);
            far = Target(4);
            using (Cast(true)) { }
            yield return new WaitForSeconds(.5f);
            Equal(985, near.Stats.CurrentHealth, "105 arrow before wall");
            Equal(1000, far.Stats.CurrentHealth, "105 wall blocks piercing");
            Setup(JobType.Mage, Cell);
            victims = Enumerable.Range(0, 5).Select(i => Target(1.2f + i * .3f)).ToArray();
            using (Cast(true)) { }
            yield return new WaitForSeconds(.38f);
            Check(victims.All(x => x.Stats.CurrentHealth == 1000), "105 mage delay");
            yield return new WaitForSeconds(.12f);
            for (int i = 0; i < victims.Length; i++)
                Equal(i < 4 ? 992 : 1000, victims[i].Stats.CurrentHealth, "105 mage four " + i);
        }
    }
}
