// Run in a marked HubItemPlayMode project. Deliberately uses the real inventory and attack paths.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;
using Object = UnityEngine.Object;

namespace NecrocisEditor
{
    public static class CombatLinkMergeChecks
    {
        private const string Lens = "distance_lens", Valve = "burst_valve";
        private const string OldLens = "long_synapse", OldValve = "opening_cartilage";
        private const string Box = "merged-reward";
        private static HubItemReport report;
        private static readonly string[] Early = { "compressed_alveolus", "suture_stinger", "orbit_vesicle", Lens, Valve };
        private static readonly string[] FromE = { "reflex_ganglion", "resonant_bone", "mana_reservoir", "differentiation_cell", "frozen_fissure", "compound_antigen" };
        private static readonly string[] FromR = { "residual_muscle", "medulla_valve", "paired_nerve" };
        private static readonly string[] Setup = { "toxic_mucosa", "hemorrhage_organ" };

        public static void Run()
        {
            report = new HubItemReport();
            HubItemPlayMode.Run("linkMerge", report, Cases);
        }

        public static void RunContinue()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-linkMergePriorReport");
            if (i < 0 || i + 1 >= args.Length) throw new ArgumentException("Missing prior report.");
            var prior = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[i + 1]));
            if (prior.status != "PASS") throw new InvalidOperationException("The isolated migration fixture failed.");
            report = new HubItemReport();
            HubItemPlayMode.Run("linkMergeContinue", report, Continue, continueFrom: Path.Combine(prior.saveRoot, "legacy"));
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(new[] { Valve, "dense_muscle", Lens, "dense_muscle" }),
                "disk migration retains slot order and both repeatable items");
            var reward = SaveService.FindWorldReward(Box);
            Check(reward != null && reward.itemChoices.SequenceEqual(new[] { Lens, Valve }), "disk migration collapses obsolete reward choices");
            Check(SaveService.TrySaveActiveRun(out var error), "resave migrated run " + error);
            var json = File.ReadAllText(Path.Combine(report.saveRoot, "Saves", "normal.json"));
            Check(!json.Contains(OldLens) && !json.Contains(OldValve) && !json.Contains("impact_marrow")
                && !json.Contains("spiral_fiber"), "obsolete IDs removed on resave");
            yield break;
        }

        private static EnemyController Target(float z)
        {
            var e = Enemy(Origin + Vector3.forward * z);
            e.SuppressExperienceReward = true;
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
            e.Stats.SetCurrentHealth(1000);
            return e;
        }

        private static Projectile Shoot()
        {
            Call(attack, "RangedAttack");
            return Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
        }

        private static void CheckOffers()
        {
            foreach (int level in new[] { 1, 4, 5, 9, 10 })
            foreach (string id in Early.Concat(FromE).Concat(FromR).Concat(new[] { OldLens, OldValve }))
            {
                bool expected = Early.Contains(id) || level >= 5 && FromE.Contains(id) || level >= 10 && FromR.Contains(id);
                string[] catalog = { id };
                string tag = id + " at level " + level;
                Check(CampaignRewardRules.ChooseStarterOffers(catalog, Setup, 1, JobType.Mage, level).Contains(id) == expected, "starter " + tag);
                Check(CampaignRewardRules.ChooseOffers(catalog, Setup, id, 1, JobType.Mage, level).Contains(id) == expected, "preferred " + tag);
                Check(CampaignRewardRules.RefreshOffers(catalog, catalog, Setup, null, 1, JobType.Mage, level).Contains(id) == expected, "refresh " + tag);
            }
            string[] antigen = { "compound_antigen" };
            Check(CampaignRewardRules.ChooseOffers(antigen, null, null, 1, JobType.Mage, 10).Count == 0, "125 still requires setup");
            Check(CampaignRewardRules.RefreshOffers(new[] { "mana_reservoir", Lens, "paired_nerve" }, Early.Concat(FromE).Concat(FromR),
                Setup, null, 8, JobType.Mage, 4).All(Early.Contains), "saved draft replaces locked skills");
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            CheckOffers();
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            foreach (int level in new[] { 4, 5, 9, 10 })
            {
                LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = level, job = level < 5 ? JobType.None : JobType.Warrior });
                Check(ui.RequestReward(new[] { Lens, "mana_reservoir", "paired_nerve" }, null), "open mixed offer " + level);
                var offers = Get<List<string>>(ui, "rewardOptions");
                Check(offers.Contains(Lens) && offers.Contains("mana_reservoir") == (level >= 5)
                    && offers.Contains("paired_nerve") == (level >= 10), "UI respects unlocks " + level);
                ui.SetOpen(false);
                yield return null;
            }
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            owner.SpawnAt(Origin);
            body.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            Set(attack, "meleeTargetMask", (LayerMask)~0);
            Set(attack, "rangedTargetMask", (LayerMask)~0);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.Magic, 0);

            Reset(Lens);
            foreach (var test in new[] { (2.99f, 20f), (3f, 22f), (4.99f, 22f), (5f, 24f) })
            {
                var e = Target(test.Item1);
                var gate = new Gate();
                using (e.BindDamageGate(gate)) Hit(Shoot(), e);
                Equal(test.Item2, gate.Hits.Single().damage, "W boundary " + test.Item1);
            }

            Reset(Lens);
            var moving = Target(1);
            var shot = Shoot();
            moving.transform.position = Origin + new Vector3(0, .3f, 5);
            body.position = Origin + Vector3.forward * 3;
            var probe = new Gate();
            using (moving.BindDamageGate(probe)) Hit(shot, moving);
            Equal(24, probe.Hits.Single().damage, "W uses original caster and live target position");
            body.position = Origin;

            Reset(Lens);
            moving = Target(6);
            shot = Shoot();
            inv.RemoveItem(Lens);
            Acquire(Lens);
            probe = new Gate();
            using (moving.BindDamageGate(probe)) Hit(shot, moving);
            Equal(20, probe.Hits.Single().damage, "fresh acquisition cannot affect an old shot");

            Reset(Lens, "dilute_mucus");
            var near = Target(2);
            var far = Target(6);
            shot = Shoot();
            var front = new Gate();
            var back = new Gate();
            using (near.BindDamageGate(front)) Hit(shot, near);
            using (far.BindDamageGate(back)) Hit(shot, far);
            Equal(20, front.Hits.Single().damage, "first W target");
            Equal(18, back.Hits.Single().damage, "second target uses piercing falloff and its own distance");

            Reset(Lens);
            var skills = owner.GetComponent<PlayerClassSkillController>();
            Set(skills, "enemyMask", (LayerMask)~0);
            Set(Get<object>(skills, "warriorSkill1"), "range", 7f);
            Set(Get<object>(skills, "warriorSkill1"), "damage", 50f);
            var targets = new[] { Target(2), Target(3), Target(5) };
            Call(skills, "ExecuteWarriorSkill1Cleave");
            for (int i = 0; i < targets.Length; i++)
                Equal(950 - i * 5, targets[i].Stats.CurrentHealth, "E independent distance " + i);

            Reset(Lens);
            skills.ApplyJob(JobType.Mage);
            moving = Target(6);
            var cast = (IEnumerator)Call(skills, "ExecuteMageSkill2", moving);
            Check(cast.MoveNext(), "R starts a delayed detonation");
            moving.transform.position = Origin + Vector3.forward * 2;
            probe = new Gate();
            using (moving.BindDamageGate(probe))
            {
                yield return cast.Current;
                yield return cast;
            }
            Equal(16, probe.Hits.Single().damage, "R reevaluates the moving target at impact");

            foreach (var order in Orders(new[] { Lens, Valve }))
            {
                Reset(order);
                Call(attack, "MeleeAttack");
                far = Target(6);
                shot = Shoot();
                Equal(Get<float>(shot, "speed") * 1.3f, Get<float>(shot, "currentSpeed"), "cross W speed " + order[0]);
                probe = new Gate();
                using (far.BindDamageGate(probe)) Hit(shot, far);
                Equal(30, probe.Hits.Single().damage, "096 + 099 distant shot " + order[0]);
                shot = Shoot();
                Equal(Get<float>(shot, "speed"), Get<float>(shot, "currentSpeed"), "W repeat has normal speed");
                probe = new Gate();
                using (far.BindDamageGate(probe)) Hit(shot, far);
                Equal(24, probe.Hits.Single().damage, "W repeat has no cross bonus");
                inv.RestoreSavedItems(inv.CaptureSavedItems());
                near = Target(1.25f);
                Call(attack, "MeleeAttack");
                Equal(977, near.Stats.CurrentHealth, "W to Q after restore");
                Call(attack, "MeleeAttack");
                Equal(957, near.Stats.CurrentHealth, "Q repeat");
            }

            Reset(Valve, "triple_core");
            Call(attack, "MeleeAttack");
            Call(attack, "RangedAttack");
            var volley = Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
            Check(volley.Length == 3, "three direct projectiles");
            foreach (var p in volley)
            {
                Equal(Get<float>(p, "speed") * 1.3f, Get<float>(p, "currentSpeed"), "every primary W has speed bonus");
                near = Target(2);
                probe = new Gate();
                using (near.BindDamageGate(probe)) Hit(p, near);
                Equal(12.5f, probe.Hits.Single().damage, "cross multiplier on every multishot target");
            }

            Reset(Valve, Lens, "beam_organ");
            Call(attack, "MeleeAttack");
            far = Target(5.5f);
            probe = new Gate();
            Set(attack, "renderingSustainedPulse", true);
            double now = Time.timeAsDouble;
            using (far.BindDamageGate(probe))
                for (int i = 0; i < 6; i++) Call(attack, "PerformRangedAttack", i % 3 == 0, now + .25 * i);
            Set(attack, "renderingSustainedPulse", false);
            Call(attack, "StopSustainedBeam", false);
            Check(probe.Hits.Count == 6, "beam pulse count");
            for (int i = 0; i < 6; i++)
                Equal(i < 3 ? 7.5f : 6, probe.Hits[i].damage, "beam impact " + i);

            Reset(Valve);
            near = Target(1.2f);
            Shoot().gameObject.SetActive(false);
            yield return new WaitForSeconds(1.55f);
            Call(attack, "MeleeAttack");
            Equal(980, near.Stats.CurrentHealth, "cross expired");
            foreach (bool spasm in new[] { false, true })
            {
                Reset(spasm ? new[] { Valve, "muscle_spasm" } : new[] { Valve });
                Shoot().gameObject.SetActive(false);
                var context = Call(owner.GetComponent<CombatLinkItems>(), "BeginBasic", false,
                    Vector3.forward, (LayerMask)~0, Time.timeAsDouble);
                var area = ((float offset, Vector3 halfExtents, float slashScale, float baseReach))
                    Call(attack, "GetMeleeArea", owner.Stats, null, context);
                Equal(spasm ? 2f : 1.35f, area.offset, "Q reach and cap " + spasm);
            }

            Reset();
            Check(SaveService.TrySaveActiveRun(out string error), "isolated disk save " + error);
            string path = Path.Combine(report.saveRoot, "Saves", "normal.json");
            var old = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(path));
            old.player.items = new[] { OldValve, "dense_muscle", OldLens.ToUpperInvariant(), Valve, "dense_muscle", "impact_marrow" }
                .Select(id => new SavedItemStateData { itemId = id, linkItemWindowRemaining = .7, linkItemCooldownRemaining = 1 }).ToList();
            old.world.rewards.Add(new WorldRewardSaveData
            {
                id = Box, itemChoices = new List<string> { OldLens, OldValve, Lens, Valve, "spiral_fiber" }
            });
            inv.RestoreSavedItems(old.player.items);
            Check(inv.ItemCount == 4 && inv.ContainsItem(Lens) && inv.ContainsItem(Valve), "direct restore collapses both pairs");
            var restored = inv.CaptureSavedItems().Single(x => x.itemId == Valve);
            Check(restored.linkItemLastAttack == LinkAttackKind.None && restored.linkItemWindowRemaining == 0
                && restored.linkItemCooldownRemaining == 0, "old windows do not arm 099");
            // Quit saves the current world again. Keep the migration fixture outside that active slot.
            string fixture = Path.Combine(report.saveRoot, "legacy", "Saves");
            Directory.CreateDirectory(fixture);
            File.WriteAllText(Path.Combine(fixture, "normal.json"), JsonUtility.ToJson(old));
        }
    }
}
