using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static partial class BleedItemChecks
    {
        [Serializable] private sealed class Report : HubItemReport
        {
            public int tierOrders, mixedOrders, diskRestores, mixedSaves, boundaryCases;
            public List<string> timing = new List<string>();
        }

        private static Report report;
        private static readonly int[] Ticks = { 2, 4, 5 };
        private static readonly string[] OtherStages =
        {
            "binding_mucus", "focusing_organ", "radial_tissue", "layered_vessel", "concentrated_mucosa", "frost_ganglion"
        };
        private static bool Published => Environment.GetCommandLineArgs().Contains("-bleedPublished");
        private static HealthEffectSource Source(int tier) => effects.GetItemHealthEffectSource(Bleeds[tier], "bleed");

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("bleed", report, Cases);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            CheckInventory();
            var scenarios = new List<IEnumerator> { CheckTickSchedule(), CheckLifetimes(), CheckWarrior() };
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) scenarios.Add(CheckVisuals());
            foreach (var scenario in scenarios)
                while (scenario.MoveNext()) yield return scenario.Current;
            Reset();
        }

        private static void CheckInventory()
        {
            Check(inv.ItemEntries.Count == 105, "Hub contains 105 items");
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 96; seed++)
            {
                var offers = CampaignRewardRules.ChooseStarterOffers(Bleeds, null, seed);
                Check(offers.Count == 1, "bleed occupies one starter slot");
                seen.Add(offers[0]);
                var upgrade = CampaignRewardRules.ChooseOffers(Bleeds, new[]{Bleeds[1]}, null, seed);
                Check(Published ? upgrade.SequenceEqual(new[]{Bleeds[2]}) : upgrade.Count == 0, "029 offers only a published upgrade");
            }
            Check(seen.SetEquals(Published ? Bleeds : new[]{Bleeds[1]}), "all enabled stages are actually drawn");
            foreach (var order in Orders(Bleeds))
            {
                Reset();
                var enemy = Enemy(Origin);
                int highest = -1;
                foreach (string id in order)
                {
                    int tier = Array.IndexOf(Bleeds, id);
                    bool upgrade = tier > highest;
                    Check(inv.TryAcquireItem(id, out _) == upgrade, "only a higher tier is acquired");
                    if (upgrade) Check(!enemy.StatusEffects.IsBleeding, "upgrade retires previous effect");
                    highest = Math.Max(tier, highest);
                    Inflict(enemy, 20);
                    Equal(3, enemy.StatusEffects.GetBleedTickDamage(Source(highest)), "current stage owns the effect");
                }
                report.tierOrders++;
                var legacy = order.Concat(OtherStages).Select(id => new SavedItemStateData {itemId=id}).ToList();
                inv.RestoreSavedItems(legacy);
                Check(inv.ItemCount == 7 && inv.ContainsItem(Bleeds[2]), "mixed legacy save keeps only 030");
                report.mixedSaves++;
            }

            for (int tier = 0; tier < Bleeds.Length; tier++)
            {
                string id = Bleeds[tier];
                Check(inv.TryGetItemEntry(id, out var entry) && entry.Icon != null, "real Hub sprite " + id);
                string duration = new[]{"1.6","3.2","4"}[tier];
                Check(entry.Description.Contains(duration + "초간 0.8초마다") && entry.Description.Contains("15%"), "card numbers " + id);
                Check(CampaignRewardRules.Role(id) == CampaignRewardRole.Attack, "all stages retain original attack role");
                var group = OtherStages.Append(id).ToArray();
                for (int start = 0; start < group.Length; start++)
                {
                    var rotation = group.Skip(start).Concat(group.Take(start)).ToArray();
                    foreach (var order in new[]{rotation, rotation.Reverse().ToArray()})
                    {
                        Reset(order);
                        Check(inv.ItemCount == 7 && order.All(inv.ContainsItem), "seven families in both acquisition directions");
                        report.mixedOrders++;
                    }
                }
                var enemy = Enemy(Origin);
                var skill = HealthEffectSource.ForOwner(enemy, "unrelated-bleed");
                enemy.StatusEffects.ApplyBleed(6, 1, 2, skill);
                Inflict(enemy, 20);
                var old = Source(tier);
                Check(SaveService.TrySaveActiveRun(out var error), "write actual session " + error);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out error) && SaveService.TryRestorePendingSession(out _, out error), "continue file " + error);
                Check(group.All(inv.ContainsItem) && inv.ItemCount == 7, "restore all seven families");
                Equal(0, enemy.StatusEffects.GetBleedTickDamage(old), "old item source is retired");
                Equal(2, enemy.StatusEffects.GetBleedTickDamage(skill), "independent bleed survives in-place restore");
                Inflict(enemy, 20);
                Equal(3, enemy.StatusEffects.GetBleedTickDamage(Source(tier)), "restored item works on next hit");
                report.diskRestores++;
            }
        }

        private static IEnumerator CheckTickSchedule()
        {
            for (int tier=0; tier<Bleeds.Length; tier++)
            {
                Reset(Bleeds[tier]);
                var enemy = Enemy(Origin);
                var gate = new Gate();
                var source = Source(tier);
                using (enemy.BindDamageGate(gate))
                {
                    double start = Time.timeAsDouble;
                    Inflict(enemy, 20);
                    yield return new WaitForSeconds((float)(Ticks[tier] * .8 + .15));
                    var hits = gate.Hits.Where(h => h.source == source).ToArray();
                    Check(hits.Length == Ticks[tier], "complete single-hit tick count including expiry " + tier);
                    for (int i=0; i<hits.Length; i++)
                    {
                        Check(Math.Abs(hits[i].time-start-(i+1)*.8) < .035, "tick deadline");
                        Equal(3, hits[i].damage, "15 percent each period");
                    }
                    Equal(1000-20-3*Ticks[tier],enemy.Stats.CurrentHealth,"whole HP including final scheduled tick");
                    Check(!enemy.StatusEffects.IsBleeding,"natural expiry");
                    report.timing.Add(Bleeds[tier] + " single hit: " + string.Join(", ",hits.Select(h=>(h.time-start).ToString("0.000"))));
                }
                Reset(Bleeds[tier]); enemy=Enemy(Origin); gate=new Gate(); source=Source(tier);
                using (enemy.BindDamageGate(gate))
                {
                    double start = Time.timeAsDouble;
                    Inflict(enemy,20);
                    for (int i=0; i<54; i++) { Inflict(enemy,1); yield return null; }
                    Inflict(enemy,40);
                    double last = Time.timeAsDouble;
                    yield return new WaitForSeconds((float)(Ticks[tier]*.8-.10));
                    Check(enemy.StatusEffects.IsBleeding,"still active shortly before renewed deadline");
                    yield return new WaitForSeconds(.25f);
                    Check(!enemy.StatusEffects.IsBleeding,"expires after last hit plus stage duration");
                    var hits=gate.Hits.Where(h=>h.source==source).ToArray();
                    Check(hits.Length == Ticks[tier]+1,"no immediate rehit payout or extra tick after expiry");
                    for(int i=0;i<hits.Length;i++)
                    {
                        Check(Math.Abs(hits[i].time-start-(i+1)*.8)<.035,"rehits preserve phase");
                        Equal(i==0?3:6,hits[i].damage,"only a stronger rehit increases bleed");
                        Check(hits[i].time <= last+Ticks[tier]*.8+.035, "no overshoot");
                    }
                    report.timing.Add(Bleeds[tier] + " 54 weak hits, then a strong hit: " + string.Join(",",hits.Select(h=>h.damage)));
                }
            }

            Reset(Bleeds[2], "concentrated_mucosa", "frost_ganglion");
            var mixed = Enemy(Origin);
            var mixedGate = new Gate();
            var bleed = Source(2);
            var poison = effects.GetItemHealthEffectSource("concentrated_mucosa", "poison");
            using (mixed.BindDamageGate(mixedGate))
            {
                double start = Time.timeAsDouble;
                Inflict(mixed, 100);
                yield return new WaitForSeconds(4.12f);
                var blood = mixedGate.Hits.Where(h => h.source == bleed).ToArray();
                var toxin = mixedGate.Hits.Where(h => h.source == poison).ToArray();
                Check(blood.Length == 5 && toxin.Length == 4, "independent DOTs pay both final periods");
                Check(Math.Abs(blood.Last().time - start - 4) < .035 && Math.Abs(toxin.Last().time - start - 4) < .035,
                    "overlapping 4s deadline settles both sources");
                Equal(737, mixed.Stats.CurrentHealth, "100 direct + 5*15 bleed + 4*22 poison");
                Check(!mixed.StatusEffects.IsBleeding && !mixed.StatusEffects.IsSlowed && !mixed.StatusEffects.IsPoisoned,
                    "three sources finish without refreshing each other");
            }

            Reset(Bleeds[2]);
            var target=Enemy(Origin);
            var source3=Source(2);
            var probe=new Gate();
            using (target.BindDamageGate(probe))
            {
                Inflict(target,20);
                var state=Get<object>(target.StatusEffects,"bleed");
                var course=Get<IList>(state,"Courses")[0];
                Set(course,"Next",Time.timeAsDouble);
                Inflict(target,40);
                Equal(3,probe.Hits.Single(h=>h.source==source3).damage,"due tick settled before same-instant rehit");
                yield return new WaitForSeconds(.85f);
                Equal(6,probe.Hits.Last(h=>h.source==source3).damage,"new strength on next tick");
                Check(probe.Ticks(source3)==2,"exact-boundary refresh pays once");
                report.boundaryCases++;
            }
            Reset(Bleeds[0]); target=Enemy(Origin); probe=new Gate();
            using(target.BindDamageGate(probe))
            {
                foreach(var block in new[]{DamageBlockReason.Immune,DamageBlockReason.Reflected})
                {
                    probe.Block=block; Inflict(target,10);
                    Check(!target.StatusEffects.IsBleeding,"fully blocked hit " + block);
                }
                probe.Block=DamageBlockReason.None;
                Inflict(target,.1f);
                Equal(1000,target.Stats.CurrentHealth,"fractional direct hit accepted");
                Equal(.015f,target.StatusEffects.GetBleedTickDamage(Source(0)),"no minimum bleed damage");
                yield return new WaitForSeconds(1.69f);
                Equal(.03f,target.Stats.DamageRemainder(Source(0)),"both fractional ticks settled by item source");
            }
        }

        private static IEnumerator CheckLifetimes()
        {
            for(int mode=0;mode<3;mode++)
            {
                Reset(Bleeds[1], "toxic_mucosa", "freezing_nerve");
                var target=Enemy(Origin);
                var source=Source(1);
                var skill=HealthEffectSource.ForOwner(target,"independent-bleed");
                target.StatusEffects.ApplyBleed(5,1,.5f,skill);
                Inflict(target,1);
                yield return new WaitForSeconds(1.1f);
                Equal(.15f,target.Stats.DamageRemainder(source),"item fractional balance before suspension");
                Equal(.5f,target.Stats.DamageRemainder(skill),"independent skill balance");
                var saved=target.CaptureSuspension();
                var context=target.SpawnContext;
                target.ReleaseForSuspension(saved);
                if(mode==1) Acquire(Bleeds[2]);
                yield return new WaitForSeconds(.45f);
                var go=new GameObject("Bleed resume");go.SetActive(false);fixtures.Add(go);
                var resumed=go.AddComponent<EnemyController>();resumed.PrepareSuspendedRestore(null,saved,context);
                if(mode==2) inv.RemoveItem(Bleeds[1]);
                Check(resumed.PublishSuspendedRestore(),"publish suspended monster");
                var status=resumed.StatusEffects;
                Equal(mode==0?.15f:0,status.GetBleedTickDamage(source),"only current item bleed resumes");
                Equal(mode==0?.15f:0,resumed.Stats.DamageRemainder(source),"retirement while absent clears owned fraction");
                Equal(.5f,status.GetBleedTickDamage(skill),"skill bleed survives replacement");
                Check(status.IsSlowed && status.IsPoisoned,"poison and slow survive bleed changes");
                var gate=new Gate();
                using(resumed.BindDamageGate(gate))
                {
                    yield return new WaitForSeconds(.65f);
                    Check(gate.Ticks(source)==(mode==0?1:0),"pending item time preserved without phantom tick");
                    yield return new WaitForSeconds(.4f);
                    Check(gate.Ticks(skill)==1,"separate skill tick resumes");
                }
            }
            Reset(Bleeds[0]); var e=Enemy(Origin); Inflict(e,20);
            using(InputManager.Instance.Contexts.Register(new object(),10000,true))
            {
                var gate=new Gate();
                using(e.BindDamageGate(gate))
                {
                    float before=Time.time;
                    for(int i=0;i<8;i++)yield return null;
                    Equal(before,Time.time,"paused scaled clock");
                    Check(gate.Hits.Count==0 && e.StatusEffects.IsBleeding,"pause retains bleed without payouts");
                }
            }
            inv.RemoveItem(Bleeds[0]);Check(!e.StatusEffects.IsBleeding,"active removal clears tag immediately");
            Reset("piercing_mucus"); var shot=Shot(Origin,Vector3.forward);
            Acquire(Bleeds[0]); var first=Enemy(Origin+Vector3.forward*2);
            Hit(shot,first); Equal(15,first.StatusEffects.GetBleedTickDamage(Source(0)),"flying bullet uses live stage");
            inv.RemoveItem(Bleeds[0]);var next=Enemy(Origin+Vector3.forward*4);
            Hit(shot,next);Check(!next.StatusEffects.IsBleeding,"flying bullet after removal");
            Reset(Bleeds[0],"luminous_tissue","cell_proliferation");
            var muzzle=new GameObject("Bleed beam muzzle");fixtures.Add(muzzle);muzzle.transform.position=Origin;
            Set(attack,"firePoint",muzzle.transform);Set(attack,"rangedTargetMask",(LayerMask)(~0));Set(attack,"beamHeightOffset",.75f);
            Set(player,"lastMoveDirection",Vector3.forward);Set(effects,"cellProliferationChance",1f);
            var beamTarget=Enemy(Origin+Vector3.forward*4);Call(attack,"RangedAttack");
            Check(beamTarget.StatusEffects.GetBleedTickDamage(Source(0))>0,"first beam applies 028");
            Acquire(Bleeds[2]);yield return new WaitForSeconds(.65f);
            Check(beamTarget.StatusEffects.GetBleedTickDamage(Source(2))>0,"already reserved beam applies current 030");
        }

        private static IEnumerator CheckWarrior()
        {
            Reset(Bleeds[0]);
            var skills=player.GetComponent<PlayerClassSkillController>();
            player.transform.position=Origin; var rb=player.GetComponent<Rigidbody>(); rb.position=Origin;rb.constraints=RigidbodyConstraints.FreezeAll;
            Set(player,"lastMoveDirection",Vector3.forward);Set(skills,"enemyMask",(LayerMask)(~0));
            var skill=player.GetHealthEffectSource("skill/warrior/E").WithEffect("bleed");
            foreach (var reason in new[]{DamageBlockReason.Immune, DamageBlockReason.Reflected})
            {
                Reset(Bleeds[0]);
                var blocked = Enemy(Origin + Vector3.forward * 2);
                using (blocked.BindDamageGate(new Gate { Block = reason }))
                    Call(skills, "ExecuteWarriorSkill1Cleave");
                Equal(0, blocked.StatusEffects.GetBleedTickDamage(Source(0)), "blocked E excludes item bleed");
                Check(blocked.StatusEffects.GetBleedTickDamage(skill) > 0, "blocked E retains its approved innate bleed");
            }
            Reset(Bleeds[0]);
            var target=Enemy(Origin+Vector3.forward*2);
            var item=Source(0);var gate=new Gate();
            using(target.BindDamageGate(gate))
            {
                Call(skills,"ExecuteWarriorSkill1Cleave");
                Check(target.StatusEffects.GetBleedTickDamage(item)>0 && target.StatusEffects.GetBleedTickDamage(skill)>0,"warrior E applies two independent sources");
                yield return new WaitForSeconds(1.67f);
                Check(gate.Ticks(item)==2 && gate.Ticks(skill)==1,"both real skill sources pay at their own cadence");
                Check(target.StatusEffects.GetBleedTickDamage(item)==0 && target.StatusEffects.GetBleedTickDamage(skill)>0,"shorter 028 expires independently");
                Inflict(target,20); inv.RemoveItem(Bleeds[0]);
                yield return new WaitForSeconds(.9f);
                Check(gate.Ticks(item)==2 && gate.Ticks(skill)==2,"retiring 028 leaves only the skill clock");
            }
        }
    }
}
