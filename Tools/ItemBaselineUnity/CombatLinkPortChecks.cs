// Run only in a marked disposable project with HubItemPlayMode and HubCombatFixture.
// Checks the source effects independently of the planned item merges and new balance.
using System;
using System.Collections;
using System.Linq;
using System.IO;
using Necrocis;
using UnityEngine;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;
using Object = UnityEngine.Object;

namespace NecrocisEditor
{
    public static class CombatLinkPortChecks
    {
        private static readonly string[] Imported =
        {
            "compressed_alveolus", "suture_stinger", "orbit_vesicle", "distance_lens",
            "burst_valve", "opening_cartilage", "reflex_ganglion", "resonant_bone",
            "mana_reservoir", "differentiation_cell", "residual_muscle", "medulla_valve",
            "paired_nerve", "long_synapse"
        };

        private static HubItemReport report;
        public static void Run()
        {
            report = new HubItemReport();
            HubItemPlayMode.Run("combatLinks", report, Trial);
        }

        public static void RunContinue()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-combatLinksPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -combatLinksPriorReport");
            var prior = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (prior.status != "PASS") throw new InvalidOperationException("Port trial did not finish.");
            HubItemPlayMode.Run("combatLinksContinue", new HubItemReport(), Continue, continueFrom: prior.saveRoot);
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(Imported), "disk inventory order");
            Check(Row("orbit_vesicle").linkItemCount == 2 && Row("mana_reservoir").linkItemCount == 3,
                "094 and 103 counters restored from disk");
            Check(Row("suture_stinger").linkItemCooldownRemaining > 0, "093 saved cooldown restored");
            yield break;
        }

        private static SavedItemStateData Row(string id) => inv.CaptureSavedItems().Single(i => i.itemId == id);

        private static EnemyController Target(float distance = 1.25f, float x = 0)
        {
            var e = Enemy(Origin + new Vector3(x, 0, distance));
            e.SuppressExperienceReward = true;
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
            return e;
        }

        private static Projectile Shoot()
        {
            Call(attack, "RangedAttack");
            return Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
        }

        private static IEnumerator Trial(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Check(inv.ItemEntries.Count == 102 && ItemDefinitions.All.Count == 102, "campaign catalog unchanged");
            Check(!inv.ItemEntries.Any(e => Imported.Contains(e.ItemId)), "no work-in-progress reward entries");
            foreach (var id in new[] { "spiral_fiber", "spinal_hook", "impact_marrow", "clasping_tendon", "rehearsal_tissue", "retaliation_cortex" })
                Check(!inv.TryAcquireItem(id, out _), "excluded " + id);

            var panel = owner.GetComponent<PlayerItemTestPanel>();
            Call(panel, "ShowPanel");
            foreach (var id in Imported)
            {
                Get<InputField>(panel, "searchField").text = id;
                yield return null;
                var rows = Get<Transform>(panel, "catalogContent").GetComponentsInChildren<Button>();
                Check(rows.Length == 1, "F8 finds " + id);
                rows[0].onClick.Invoke();
                Call(panel, "AddSelectedCatalogItem");
                Check(inv.ContainsItem(id), "F8 grants " + id);
            }
            Call(panel, "HidePanel");
            Check(owner.GetComponents<CombatLinkItems>().Length == 1, "one link runtime per owner");
            var saved = inv.CaptureSavedItems();
            inv.RestoreSavedItems(saved);
            Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(Imported), "restore item identities and order");

            Reset();
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            owner.SpawnAt(Origin);
            body.position = Origin;
            DontStarveCamera.Instance.SnapToTarget();
            owner.FaceDirection(PlayerController.Direction.Up);
            Set(attack, "meleeTargetMask", (LayerMask)~0);
            Set(attack, "rangedTargetMask", (LayerMask)~0);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.Magic, 0);
            var skills = owner.GetComponent<PlayerClassSkillController>();
            skills.ApplyJob(JobType.Warrior);
            Set(skills, "enemyMask", (LayerMask)~0);
            Set(Get<object>(skills, "warriorSkill1"), "damage", 50f);

            Reset("compressed_alveolus");
            var e = Target();
            saved = inv.CaptureSavedItems();
            Check(saved[0].linkItemWindowRemaining > 2, "092 starts uncharged");
            saved[0].linkItemWindowRemaining = 0;
            inv.RestoreSavedItems(saved);
            Call(attack, "MeleeAttack");
            Equal(974, e.Stats.CurrentHealth, "092 charged arc and Q");
            Call(attack, "MeleeAttack");
            Equal(954, e.Stats.CurrentHealth, "092 cannot repeat immediately");

            Reset("suture_stinger");
            e = Target(3);
            var shot = Shoot();
            var muzzle = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .First(f => f.GetType().Name == "CombatImpactVfx" && Get<SpriteRenderer>(f, "muzzleBody") != null);
            Check(Vector3.Distance(shot.transform.position, muzzle.transform.position) < .0002f, "093 keeps mouth socket");
            Hit(shot, e);
            Equal(980, e.Stats.CurrentHealth, "093 direct shot");
            yield return new WaitForSeconds(.45f);
            Equal(975, e.Stats.CurrentHealth, "093 delayed payment");
            Reset("suture_stinger");
            e = Target(3);
            Hit(Shoot(), e);
            inv.RemoveItem("suture_stinger");
            Acquire("suture_stinger");
            yield return new WaitForSeconds(.45f);
            Equal(980, e.Stats.CurrentHealth, "093 previous acquisition cancelled");

            Reset("orbit_vesicle");
            for (int i = 0; i < 3; i++) Shoot().gameObject.SetActive(false);
            inv.RestoreSavedItems(inv.CaptureSavedItems());
            Check(Row("orbit_vesicle").linkItemCount == 3, "094 saved count");
            e = Target(3);
            Shoot().gameObject.SetActive(false);
            yield return new WaitForSeconds(.8f);
            Equal(992, e.Stats.CurrentHealth, "094 fourth volley launches independent orbit shot");

            Reset("distance_lens");
            e = Target(6);
            var gate = new Gate();
            using (e.BindDamageGate(gate)) Hit(Shoot(), e);
            Equal(23.6f, gate.Hits.Single().damage, "096 first distant hit");

            Reset("burst_valve");
            Call(attack, "MeleeAttack");
            e = Target();
            Shoot().gameObject.SetActive(false);
            Equal(993, e.Stats.CurrentHealth, "099 Q followed by W jet");

            Reset("opening_cartilage");
            Shoot().gameObject.SetActive(false);
            Check(Row("opening_cartilage").linkItemWindowRemaining > 0, "100 W reserves range");
            Call(attack, "MeleeAttack");
            Check(Row("opening_cartilage").linkItemCooldownRemaining > 0, "100 next Q consumes range");

            Reset("mana_reservoir", "orbit_vesicle", "beam_organ");
            Target(2.5f);
            Set(attack, "renderingSustainedPulse", true);
            double now = Time.timeAsDouble;
            for (int pulse = 0; pulse < 6; ++pulse)
                Call(attack, "PerformRangedAttack", pulse % 3 == 0, now + pulse * .25);
            Set(attack, "renderingSustainedPulse", false);
            Call(attack, "StopSustainedBeam", false);
            Check(Row("mana_reservoir").linkItemCount == 2 && Row("orbit_vesicle").linkItemCount == 2,
                "six beam damage pulses count as two W intervals");

            Reset("mana_reservoir", "triple_core");
            e = Target(3);
            Call(attack, "RangedAttack");
            var shots = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
            Check(shots.Length == 3, "triple core dispatched three primary shots");
            foreach (var p in shots) Hit(p, e);
            Check(Row("mana_reservoir").linkItemCount == 1, "one volley, one direct hit credit");

            Reset("reflex_ganglion");
            e = Target();
            using (e.BindDamageGate(new Gate { Block = DamageBlockReason.Absorbed }))
                Call(skills, "ExecuteWarriorSkill1Cleave");
            Check(Row("reflex_ganglion").linkItemWindowRemaining == 0, "101 no trigger on blocked skill");
            Call(skills, "ExecuteWarriorSkill1Cleave");
            gate = new Gate();
            using (e.BindDamageGate(gate))
            {
                Call(attack, "MeleeAttack");
                Call(attack, "MeleeAttack");
            }
            Equal(26, gate.Hits[0].damage, "101 first direct hit");
            Equal(20, gate.Hits[1].damage, "101 consumed once");

            Reset("resonant_bone");
            var group = new[] { Target(1.5f, -.5f), Target(), Target(1.5f, .5f) };
            Call(skills, "ExecuteWarriorSkill1Cleave");
            foreach (var target in group) Equal(941, target.Stats.CurrentHealth, "102 one pulse after three distinct hits");

            foreach (var order in Orders(new[] { "mana_reservoir", "heart_sniper", "compound_antigen", "frozen_fissure" }))
            {
                Reset(order);
                e = Target();
                for (int i = 0; i < 6; i++) Call(attack, "MeleeAttack");
                Check(Row("mana_reservoir").linkItemCount == 6, "103 six attacks charged");
                e.StatusEffects.ApplyBleed(4, 4, 1);
                e.StatusEffects.ApplyMoveSpeedSlow(.3f, 3);
                gate = new Gate();
                using (e.BindDamageGate(gate)) Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(gate.Hits.Count == 2, "103 preserves step 4 skill count");
                Equal(91.5f, gate.Hits[0].damage, "081 x 103 x 125");
                Equal(11f, gate.Hits[1].damage, "122 resolves once");
                Check(Row("mana_reservoir").linkItemCount == 0, "103 charge spent");
            }

            Reset("differentiation_cell");
            e = Target();
            Call(skills, "ExecuteWarriorSkill1Cleave");
            Equal(941, e.Stats.CurrentHealth, "105 warrior arc");
            skills.ApplyJob(JobType.Mage);
            Reset("differentiation_cell");
            e = Target(.9f);
            Call(skills, "ExecuteMageSkill1");
            float before = e.Stats.CurrentHealth;
            yield return new WaitForSeconds(.55f);
            Equal(before - 9, e.Stats.CurrentHealth, "105 delayed mage pulse");

            skills.ApplyJob(JobType.Archer);
            Reset("differentiation_cell");
            e = Target(2);
            Call(skills, "ExecuteArcherSkill1FanShot");
            foreach (var arrow in Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None))
                arrow.gameObject.SetActive(false);
            yield return new WaitForSeconds(.35f);
            Equal(991, e.Stats.CurrentHealth, "105 archer independent afterimage arrow");

            Reset("resonant_bone");
            group = new[] { Target(2, -.5f), Target(2), Target(2, .5f) };
            Call(skills, "ExecuteArcherSkill1FanShot");
            var arrows = Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None);
            Check(arrows.Length == 5, "102 tracks one archer cast across all arrows");
            for (int i = 0; i < group.Length; i++)
            {
                arrows[i].transform.position = group[i].transform.position;
                Physics.SyncTransforms();
                Call(arrows[i], "TryApplyHit", group[i].GetComponent<Collider>());
            }
            Check(Row("resonant_bone").linkItemCooldownRemaining == 0, "102 waits for outstanding projectiles");
            before = group[1].Stats.CurrentHealth;
            foreach (var arrow in arrows) arrow.gameObject.SetActive(false);
            Equal(before - 9, group[1].Stats.CurrentHealth, "102 last arrow resolves only one pulse");

            skills.ApplyJob(JobType.Mage);
            Reset("residual_muscle");
            e = Target();
            yield return (IEnumerator)Call(skills, "ExecuteMageSkill2", Target(4));
            Call(attack, "MeleeAttack");
            Equal(973, e.Stats.CurrentHealth, "106 R followed by Q");

            skills.ApplyJob(JobType.Warrior);
            Reset("medulla_valve");
            e = Target();
            e.Stats.SetCurrentHealth(1);
            Set(skills, "nextSkill2ReadyTime", Time.time + 6f);
            Call(skills, "ExecuteWarriorSkill1Cleave");
            Equal(5.3f, skills.GetRemainingCooldown(PlayerClassSkillController.SkillSlot.Skill2), "107 kill shortens R");

            skills.ApplyJob(JobType.Mage);
            Reset("paired_nerve");
            e = Target();
            Call(skills, "ExecuteMageSkill1");
            gate = new Gate();
            using (e.BindDamageGate(gate)) yield return (IEnumerator)Call(skills, "ExecuteMageSkill2", e);
            Equal(19.2f, gate.Hits.Single().damage, "108 same target E to R");
            Reset("long_synapse");
            e = Target(5);
            gate = new Gate();
            using (e.BindDamageGate(gate)) yield return (IEnumerator)Call(skills, "ExecuteMageSkill2", e);
            Equal(18.4f, gate.Hits.Single().damage, "110 distance recorded at cast");

            Reset(Imported);
            saved = inv.CaptureSavedItems();
            saved.Single(i => i.itemId == "orbit_vesicle").linkItemCount = 2;
            saved.Single(i => i.itemId == "mana_reservoir").linkItemCount = 3;
            saved.Single(i => i.itemId == "suture_stinger").linkItemCooldownRemaining = .8;
            inv.RestoreSavedItems(saved);
            Check(SaveService.TrySaveActiveRun(out string error), "isolated save with source items " + error);
        }
    }
}
