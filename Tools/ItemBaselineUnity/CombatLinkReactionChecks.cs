// Run inside the marked disposable project with HubItemPlayMode and HubCombatFixture.
using System;
using System.Collections;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;
using Object = UnityEngine.Object;
using Slot = Necrocis.PlayerClassSkillController.SkillSlot;

namespace NecrocisEditor
{
    public static class CombatLinkReactionChecks
    {
        private const string Reflex = "reflex_ganglion", Muscle = "residual_muscle", Valve = "medulla_valve";
        private static PlayerClassSkillController skills;
        private static Rigidbody body;
        private static HubItemReport report;

        public static void Run()
        {
            report = new HubItemReport();
            HubItemPlayMode.Run("linkReactions", report, Cases);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 20, job = JobType.Warrior });
            skills = owner.GetComponent<PlayerClassSkillController>();
            body = owner.GetComponent<Rigidbody>();
            Set(skills, "enemyMask", (LayerMask)~0);
            Set(attack, "meleeTargetMask", (LayerMask)~0);
            Set(attack, "rangedTargetMask", (LayerMask)~0);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.Magic, 0);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.SkillCooldownReduction, 0);
            yield return new WaitForSeconds(.55f);
            foreach (var scenario in new[] { ReflexCases(), ValveCases(), ReturnCases(), ReturnLimits() })
                while (scenario.MoveNext()) yield return scenario.Current;
            Reset();
        }

        private static void Setup(JobType job, params string[] items)
        {
            skills.ApplyJob(job);
            Reset(items);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
            Equal(20, player.Stats.AttackPower, "controlled AP");
            player.SpawnAt(Origin);
            player.FaceDirection(PlayerController.Direction.Up);
            Set(player, "lastMoveDirection", Vector3.forward);
            DontStarveCamera.Instance.SnapToTarget();
            Physics.SyncTransforms();
        }

        private static EnemyController Target(float z = 1.4f, float x = 0)
        {
            var e = Enemy(player.transform.position + new Vector3(x, 0, z));
            e.SuppressExperienceReward = true;
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
            e.Stats.SetCurrentHealth(1000);
            Equal(1000, e.Stats.CurrentHealth, "controlled target");
            return e;
        }

        private static SavedItemStateData Row(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
        private static Projectile[] Shots() => Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void Q() => Call(attack, "MeleeAttack");
        private static void W() => Call(attack, "RangedAttack");
        private static void E() => Call(skills, "TryUseSkill1");
        private static void R() => Call(skills, "TryUseSkill2");
        private static float Remaining(Slot slot) => skills.GetRemainingCooldown(slot);
        private static void Near(float expected, float actual, string tag, float tolerance = .002f)
            => Check(Math.Abs(expected - actual) < tolerance, tag + " expected=" + expected + " actual=" + actual);

        private static void Prime()
        {
            var target = Target();
            Call(skills, "ExecuteWarriorSkill1Cleave");
            target.gameObject.SetActive(false);
            Near(3, (float)Row(Reflex).linkItemWindowRemaining, "101 charge");
        }

        private static IEnumerator ReflexCases()
        {
            Setup(JobType.Warrior, Reflex);
            Prime();
            Q();
            var e = Target();
            Check(Row(Reflex).linkItemWindowRemaining == 0, "101 miss spends Q");
            Near(3, (float)Row(Reflex).linkItemCooldownRemaining, "101 cooldown on miss");
            W();
            Equal(20, Get<float>(Shots().Single(), "damage"), "101 standard W base damage");
            Hit(Shots().Single(), e);
            Equal(980, e.Stats.CurrentHealth, "101 missed Q then plain W");
            Call(skills, "ExecuteWarriorSkill1Cleave");
            Check(Row(Reflex).linkItemWindowRemaining == 0, "101 skill during internal cooldown");

            Setup(JobType.Warrior, Reflex);
            Prime();
            W();
            var fired = Shots().Single();
            Check(Row(Reflex).linkItemWindowRemaining == 0, "101 consumed at W launch");
            e = Target();
            Q();
            Equal(980, e.Stats.CurrentHealth, "101 Q while W is in flight");
            Hit(fired, e);
            Equal(952, e.Stats.CurrentHealth, "101 boosted W retains charge in flight");

            Setup(JobType.Warrior, Reflex);
            W();
            fired = Shots().Single();
            Prime();
            e = Target();
            Hit(fired, e);
            Equal(980, e.Stats.CurrentHealth, "101 preexisting W cannot steal new charge");
            Q();
            Equal(952, e.Stats.CurrentHealth, "101 Q owns post-launch charge");

            Setup(JobType.Warrior, Reflex);
            Prime();
            W();
            Shots().Single().gameObject.SetActive(false);
            e = Target();
            Q();
            Equal(980, e.Stats.CurrentHealth, "101 missed W then plain Q");

            Setup(JobType.Warrior, Reflex);
            Prime();
            var group = new[] { Target(1.4f, -.32f), Target(), Target(1.4f, .32f) };
            Q();
            foreach (var enemy in group) Equal(972, enemy.Stats.CurrentHealth, "101 whole melee arc");
            W();
            Hit(Shots().Single(), group[1]);
            Equal(952, group[1].Stats.CurrentHealth, "101 no carryover to W");

            Setup(JobType.Warrior, Reflex);
            Prime();
            W();
            fired = Shots().Single();
            inv.RemoveItem(Reflex);
            Acquire(Reflex);
            e = Target();
            Hit(fired, e);
            Equal(980, e.Stats.CurrentHealth, "101 old volley cannot use reacquired item");

            Setup(JobType.Warrior, Reflex);
            Prime();
            e = Target();
            using (e.BindDamageGate(new Gate { Block = DamageBlockReason.Absorbed })) Q();
            Q();
            Equal(980, e.Stats.CurrentHealth, "101 hitting a shield still spends the charge");

            Setup(JobType.Mage, Reflex);
            e = Target(2);
            R();
            yield return new WaitForSeconds(.85f);
            Check(Row(Reflex).linkItemWindowRemaining > 0, "101 R direct hit arms it");
            var rGate = new Gate();
            using (e.BindDamageGate(rGate)) { W(); Hit(Shots().Single(), e); }
            Check(rGate.Hits.Count == 1 && Row(Reflex).linkItemWindowRemaining == 0, "101 R then W");

            foreach (var order in Orders(new[] { Reflex, "distance_lens", "burst_valve" }))
            {
                Setup(JobType.Warrior, order);
                Q();
                Prime();
                var far = Target(5.8f);
                W();
                Hit(Shots().Single(), far);
                Equal(958, far.Stats.CurrentHealth, "096 x 099 x 101 " + string.Join("/", order));
            }

            Setup(JobType.Warrior, Reflex, "double_core", "triple_core");
            Prime();
            W();
            var volley = Shots();
            Check(volley.Length == 4, "101 four projectiles");
            foreach (var shot in volley)
            {
                e = Target(3);
                Hit(shot, e);
                Equal(986, e.Stats.CurrentHealth, "101 boosted pellet");
            }

            Setup(JobType.Warrior, Reflex, "beam_organ");
            Prime();
            e = Target(2);
            var gate = new Gate();
            Set(attack, "renderingSustainedPulse", true);
            using (e.BindDamageGate(gate))
                for (int i = 0; i < 3; i++) Call(attack, "PerformRangedAttack", i == 0, Time.timeAsDouble + .25 * i);
            Set(attack, "renderingSustainedPulse", false);
            Call(attack, "StopSustainedBeam", false);
            Check(gate.Hits.Count == 3, "101 three pulses");
            Near(gate.Hits[1].damage * 1.4f, gate.Hits[0].damage, "101 first pulse");
            Near(gate.Hits[1].damage, gate.Hits[2].damage, "101 later pulses");

            Setup(JobType.Warrior, Reflex);
            Prime();
            inv.RestoreSavedItems(inv.CaptureSavedItems());
            e = Target();
            Q();
            Equal(972, e.Stats.CurrentHealth, "101 restored charge");
            inv.RestoreSavedItems(inv.CaptureSavedItems());
            Q();
            Equal(952, e.Stats.CurrentHealth, "101 no new charge on reload");

            Setup(JobType.Warrior, Reflex);
            Prime();
            yield return new WaitForSeconds(3.05f);
            e = Target();
            Q();
            Equal(980, e.Stats.CurrentHealth, "101 expired");
        }

        private static IEnumerator ValveCases()
        {
            foreach (var job in new[] { JobType.Warrior, JobType.Archer, JobType.Mage })
            {
                Setup(job, Valve);
                Target(2);
                E();
                R();
                float e = skills.GetConfiguredCooldown(Slot.Skill1);
                float r = skills.GetConfiguredCooldown(Slot.Skill2);
                Check(skills.IsValveAccelerating, "107 active " + job + " E=" + Remaining(Slot.Skill1) + " R=" + Remaining(Slot.Skill2));
                float start = Time.time;
                yield return new WaitForSeconds(.8f);
                float elapsed = Time.time - start;
                Near(e - elapsed * 1.25f, Remaining(Slot.Skill1), "107 E accelerated " + job);
                Near(r - elapsed * 1.25f, Remaining(Slot.Skill2), "107 R accelerated " + job);
                Near(Remaining(Slot.Skill1), skills.GetCooldownSnapshot(Slot.Skill1).Remaining(Time.time), "107 snapshot");
                yield return new WaitForSeconds(e * .8f - elapsed + .05f);
                elapsed = Time.time - start;
                Check(!skills.IsValveAccelerating && Remaining(Slot.Skill1) == 0, "107 E ready " + job);
                Near(r - e * .2f, Remaining(Slot.Skill2) + elapsed, "107 overlap stops " + job);
                E();
                Check(skills.IsValveAccelerating, "107 second E overlaps R");
                float remain = Remaining(Slot.Skill2);
                inv.RemoveItem(Valve);
                yield return new WaitForSeconds(.3f);
                Near(remain - (Time.time - start - elapsed), Remaining(Slot.Skill2), "107 removed mid-overlap");
            }
            Setup(JobType.Archer, Valve);
            R();
            float castAt = Time.time;
            yield return new WaitForSeconds(1f);
            Near(10f, Remaining(Slot.Skill2) + Time.time - castAt, "107 no acceleration with one cooldown");
            E();
            float overlapAt = Time.time;
            yield return new WaitForSeconds(.55f);
            Near(10f - .25f * (Time.time - overlapAt), Remaining(Slot.Skill2) + Time.time - castAt,
                "107 only overlap after delayed E");
            inv.RemoveItem(Valve);
            float removed = Time.time;
            float locked = Remaining(Slot.Skill1);
            yield return new WaitForSeconds(.3f);
            Acquire(Valve);
            Near(locked, Remaining(Slot.Skill1) + Time.time - removed, "107 reacquisition has no retroactive bonus");
            Check(skills.IsValveAccelerating, "107 resumes on acquisition");

            foreach (int reduction in new[] { 30, 40, 70 })
            {
                Setup(JobType.Warrior, Valve);
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.SkillCooldownReduction, reduction);
                E();
                R();
                float start = Time.time;
                yield return new WaitForSeconds(2.9f);
                Near(3f, Remaining(Slot.Skill1) + Time.time - start, "107 cap E " + reduction);
                yield return new WaitForSeconds(.22f);
                Near(reduction == 30 ? 5.55f : 5.4f,
                    Remaining(Slot.Skill2) + (Time.time - start), "107 cap R " + reduction);
            }
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.SkillCooldownReduction, 0);
        }

        private static IEnumerator ReturnCases()
        {
            foreach (var job in new[] { JobType.Warrior, JobType.Archer, JobType.Mage })
            {
                Setup(job, Muscle, Valve);
                if (job == JobType.Mage) Target(2);
                Vector3 origin = body.position;
                var metrics = SaveService.BalanceMetrics;
                int uses = metrics.skill2Uses;
                float dashAt = Get<float>(player, "lastDashTime");
                R();
                Check(Remaining(Slot.Skill2) > 0, "106 R accepted " + job);
                float start = Time.time;
                yield return new WaitForSeconds(.1f);
                Check(!skills.CanReturnToMuscle, "106 action lock " + job);
                yield return new WaitForSeconds(1f);
                float displacement = Vector3.Distance(origin, body.position);
                if (job != JobType.Warrior) player.SpawnAt(origin + Vector3.right * 4);
                Physics.SyncTransforms();
                Check(skills.CanReturnToMuscle, "106 return available " + job + " at " + body.position + " from " + origin + " d=" + displacement);
                R();
                Check(player.MovementExecutions.BlocksOrdinaryInput && !player.IsDashInvincible, "106 no invulnerability");
                yield return new WaitForSeconds(.22f);
                Vector3 moved = body.position - origin;
                Near(0, new Vector2(moved.x, moved.z).magnitude, "106 arrived " + job, .04f);
                Check(!player.MovementExecutions.BlocksOrdinaryInput && !skills.CanReturnToMuscle, "106 gate released");
                Near(skills.GetConfiguredCooldown(Slot.Skill2), Remaining(Slot.Skill2) + Time.time - start, "106 cooldown unchanged");
                Check(metrics.skill2Uses == uses + 1, "106 only one R use");
                Check(Get<float>(player, "lastDashTime") == dashAt, "106 no ordinary dash");
            }
        }

        private sealed class Barrier : IPlayerWorldSurface
        {
            public float TileSize => 1;
            public float GetGroundHeight(Vector3 pos) => Origin.y + 2;
            public bool CanMove(Vector3 from, Vector3 to) => Mathf.Abs(to.x - Origin.x - 4) > .2f;
        }

        private static IEnumerator ReturnLimits()
        {
            Setup(JobType.Mage, Muscle);
            R();
            Check(Remaining(Slot.Skill2) == 0 && !skills.CanReturnToMuscle, "106 no target no anchor");

            Setup(JobType.Archer, Muscle);
            R();
            player.SpawnAt(Origin + 8 * Vector3.right);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(.58f);
            R();
            Check(!player.MovementExecutions.BlocksOrdinaryInput && !skills.CanReturnToMuscle,
                "106 0.25s post-action lock");
            yield return new WaitForSeconds(.28f);
            Check(skills.CanReturnToMuscle, "106 exactly 8m is valid");
            player.SpawnAt(Origin + 8.01f * Vector3.right);
            Physics.SyncTransforms();
            R();
            Check(!skills.CanReturnToMuscle && !player.MovementExecutions.BlocksOrdinaryInput, "106 over 8m rejected");

            player.SpawnAt(Origin + 8 * Vector3.right);
            var wall = Wall(Origin + Vector3.right * 4, new Vector3(.02f, 10, 3));
            R();
            Check(!skills.CanReturnToMuscle && !player.MovementExecutions.BlocksOrdinaryInput, "106 thin wall");
            wall.enabled = false;
            var surface = PlayerWorldBindings.ResolveSurface;
            try
            {
                var barrier = new Barrier();
                PlayerWorldBindings.ResolveSurface = () => barrier;
                R();
                Check(!skills.CanReturnToMuscle && !player.MovementExecutions.BlocksOrdinaryInput,
                    "106 unwalkable tile");
            }
            finally { PlayerWorldBindings.ResolveSurface = surface; }
            Near(8f, body.position.x - Origin.x, "106 no partial movement");
            Check(skills.CanReturnToMuscle, "106 valid retry after rejected input");
            R();
            yield return new WaitForSeconds(.18f);
            Near(0, body.position.x - Origin.x, "106 full distance");
            player.SpawnAt(Origin + 2 * Vector3.right);
            R();
            Check(!player.MovementExecutions.BlocksOrdinaryInput && !skills.CanReturnToMuscle, "106 single use");

            Setup(JobType.Archer, Muscle);
            R();
            player.SpawnAt(Origin + 3 * Vector3.right);
            yield return new WaitForSeconds(3.1f);
            R();
            Check(!player.MovementExecutions.BlocksOrdinaryInput && !skills.CanReturnToMuscle, "106 expired");
            Setup(JobType.Archer, Muscle, Valve);
            R();
            player.SpawnAt(Origin + 4 * Vector3.right);
            yield return new WaitForSeconds(.9f);
            var save = inv.CaptureSavedItems();
            Check(skills.CanReturnToMuscle, "106 active before restore");
            save.Single(x => x.itemId == Muscle).linkItemWindowRemaining = 3;
            save.Single(x => x.itemId == Valve).linkItemCooldownRemaining = 4;
            inv.RestoreSavedItems(save);
            Check(!skills.CanReturnToMuscle && Row(Muscle).linkItemWindowRemaining == 0
                && Row(Valve).linkItemCooldownRemaining == 0, "106 107 ignore obsolete timers and reset world position");
            Setup(JobType.Archer, Muscle);
            R();
            player.SpawnAt(Origin + 3 * Vector3.right);
            yield return new WaitForSeconds(.9f);
            R();
            Check(player.MovementExecutions.BlocksOrdinaryInput, "106 travelling");
            inv.RemoveItem(Muscle);
            Check(!player.MovementExecutions.BlocksOrdinaryInput, "106 removing item releases movement");
            Acquire(Muscle);
            Check(!skills.CanReturnToMuscle, "106 reacquisition cannot restore expired position");
        }
    }
}
