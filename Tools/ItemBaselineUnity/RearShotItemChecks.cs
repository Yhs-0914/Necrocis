using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class RearShotItemChecks
    {
        private const string Rear = "laryngeal_nerve";
        private const string Homing = "homing_cell";
        private const string Double = "double_core";
        private const string Triple = "triple_core";
        private const string Size = "hypertrophy_cell";
        private const string Legacy = "reflux_organ";
        private const string Repeat = "cell_proliferation";

        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores, piercingStages, wallStages, splitStages, beamStages;
            public List<string> volleys = new List<string>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("rearItem", report, Cases);
        }

        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static bool FromRear(Projectile p) => Get<HealthEffectSource>(p, "damageSource").EffectId.Contains("item/" + Rear + "/");
        private static void ClearShots()
        {
            foreach (var p in Shots()) p.gameObject.SetActive(false);
        }
        private static void Fire()
        {
            Physics.SyncTransforms();
            Call(attack, "RangedAttack");
        }
        private static Projectile RearShot()
        {
            Fire();
            return Shots().Single(FromRear);
        }
        private static void Aim(Vector3 direction)
        {
            Set(player, "movement", Vector3.zero);
            Set(player, "lastMoveDirection", direction);
        }
        private static void SameHeading(Vector3 expected, Vector3 actual, string label)
            => Check(Vector3.Angle(expected, actual) < .15f, label + " direction " + actual);

        private static void CoresAndOwnership()
        {
            foreach (var cores in new[] { Array.Empty<string>(), new[] { Double }, new[] { Triple }, new[] { Double, Triple } })
            {
                foreach (var ids in Orders(cores.Concat(new[] { Rear }).ToArray()))
                {
                    Reset(ids);
                    int count = cores.Length == 2 ? 4 : cores.Contains(Double) ? 2 : cores.Contains(Triple) ? 3 : 1;
                    Aim(Vector3.forward);
                    var rear = RearShot();
                    var front = Shots().Where(p => !FromRear(p)).ToArray();
                    Check(front.Length == count, "one independent rear and correct front count");
                    var target = Enemy(Origin + Vector3.forward * 5);
                    var probe = new Gate();
                    using (target.BindDamageGate(probe))
                    {
                        foreach (var p in front) Hit(p, target);
                        Hit(rear, target);
                    }
                    float frontDamage = count == 1 ? 100 : count == 2 ? 70 : 50;
                    Check(probe.Hits.Count == count + 1 && probe.Hits.Take(count).All(hit => hit.damage == frontDamage)
                        && probe.Hits.Last().damage == 75, "direct hits " + count + " x " + frontDamage + " plus rear 75");
                    Check(!inv.TryAcquireItem(Rear, out _), "duplicate 048 rejected");
                    ClearShots();
                    var previous = RearShot();
                    Check(inv.RemoveItem(Rear), "remove 048 during flight");
                    target = Enemy(Origin - Vector3.forward * 5);
                    Hit(previous, target);
                    Equal(925, target.Stats.CurrentHealth, "in-flight rear still deals 75 after removal");
                    ClearShots(); Fire();
                    Check(Shots().Length == count && !Shots().Any(FromRear), "next W preserves front volley only");
                    report.acquisitionOrders++;
                }
                report.volleys.Add(cores.Length == 0 ? "1 x 100 + rear 75" : string.Join("+", cores));
            }
        }

        private static void ProjectileCombinations()
        {
            for (int tier = 0; tier < 3; tier++)
            {
                foreach (var order in Orders(new[] { Rear, Piercing[tier] }))
                {
                    Reset(order);
                    var p = RearShot();
                    int cap = tier == 0 ? 2 : 3;
                    for (int i = 0; i < cap; i++)
                    {
                        var target = Enemy(Origin + Vector3.back * (2 + i * 2));
                        var probe = new Gate();
                        using (target.BindDamageGate(probe)) Hit(p, target);
                        Equal(75 * Mathf.Pow(tier == 2 ? .9f : .75f, i), probe.Hits.Single().damage, "rear piercing direct damage");
                    }
                    Check(!p.gameObject.activeSelf, "rear piercing target cap"); report.acquisitionOrders++;
                }
                report.piercingStages++;
                foreach (var order in Orders(new[] { Rear, Splits[tier] }))
                {
                    Reset(order);
                    var p = RearShot();
                    Hit(p, Enemy(Origin + Vector3.back * 2));
                    var children = Shots().Where(v => Get<Projectile.SpawnKind>(v,"spawnKind") == Projectile.SpawnKind.SplitChild).ToArray();
                    Check(children.Length == 2 && Shots().Count(v => Get<Projectile.SpawnKind>(v,"spawnKind") == Projectile.SpawnKind.Normal) == 1, "only rear parent splits on contact");
                    foreach (var child in children)
                    {
                        Equal(75 * new[] { .2f,.35f,.45f }[tier], Get<float>(child,"damage"), "rear split damage");
                        Check(Get<Vector3>(child,"moveDirection").z < 0 && !Get<SplitAttackProfile>(child,"splitProfile").Enabled, "rearward children do not split again");
                    }
                    report.acquisitionOrders++;
                }
                report.splitStages++;
                foreach (var order in Orders(new[] { Rear, Walls[tier] }))
                {
                    Reset(order); var p = RearShot();
                    p.transform.position = Origin;
                    Wall(Origin + Vector3.back * 3, new Vector3(4,5,.2f));
                    Travel(p, 4);
                    Check(Get<Vector3>(p,"moveDirection").z > .99f, "rear shot bounces from wall");
                    Check(Get<int>(p,"remainingBounces") == new[] { 0,2,3 }[tier], "one reflection used");
                    var target = Enemy(p.transform.position + Vector3.forward * 2);
                    Travel(p,3); Equal(925,target.Stats.CurrentHealth,"wall-reflected rear damage");
                    report.acquisitionOrders++;
                }
                report.wallStages++;
            }
            foreach (var order in Orders(new[] { Rear, Size }))
            {
                Reset(order); var p = RearShot();
                Equal((.841f*1.3f),(float)Call(p,"GetScaledHitCheckRadius"),"048 enlarged radius");
                Equal(10,Get<float>(p,"pulseRangeBudget"),"048 enlarged range");
                inv.RemoveItem(Size); ClearShots(); p = RearShot();
                Equal(8,Get<float>(p,"pulseRangeBudget"),"removing 046 preserves rear, restores range");
                report.acquisitionOrders++;
            }
            foreach (var order in Orders(new[] { Rear, Homing }))
            {
                Reset(order); Aim(Vector3.forward); var p = RearShot();
                SameHeading(Vector3.back,Get<Vector3>(p,"moveDirection"),"rear initial direction with homing");
                p.transform.position = Origin;
                Enemy(Origin + Vector3.forward * 3);
                Call(p,"ApplyHoming",1f);
                SameHeading(Vector3.forward,Get<Vector3>(p,"moveDirection"),"rear projectile can pursue a closer forward target");
                report.acquisitionOrders++;
            }
            Reset(Rear, "mutant_eye"); Aim(Vector3.forward);
            bool sawDeflection = false;
            for (int i = 0; i < 12; i++)
            {
                ClearShots(); var p = RearShot();
                SameHeading(Vector3.back, Get<Vector3>(p,"moveDirection"), "accuracy does not alter rear launch");
                sawDeflection |= Vector3.Angle(Vector3.forward, Get<Vector3>(Shots().Single(v => !FromRear(v)),"moveDirection")) > 1f;
            }
            Check(sawDeflection,"front shots actually used accuracy penalty");
        }

        private static void MixedLoadouts()
        {
            foreach (bool reverse in new[] {false,true})
            {
                var ids = new[]{Rear,Beams[1],Homing,Size};
                Reset(reverse ? ids.Reverse().ToArray() : ids);
                Aim(Vector3.forward);
                var aim = Quaternion.Euler(0,26,0)*Vector3.forward;
                Enemy(Origin + aim*3);
                var far = Enemy(Origin - aim*9.7f);
                var probe = new Gate();
                using (far.BindDamageGate(probe))
                {
                    Set(attack,"lastAttackTime",float.NegativeInfinity);
                    Call(attack,"TickSustainedBeam",Time.timeAsDouble,.75f);
                    var lines = ((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>()
                        .Select(v => v.GetComponent<LineRenderer>()).ToArray();
                    Check(lines.Length==2,"one forward and one rear enlarged guided beam");
                    SameHeading(-aim,HubCombatFixture.BeamSegment(lines[1]),"guided rear follows actual opposite axis");
                    foreach(var line in lines)
                    {
                        Equal(10,HubCombatFixture.BeamSegment(line).magnitude,"actual enlarged line length");
                        Equal(2.32f*1.15f,line.endWidth,"actual enlarged line width");
                    }
                    Equal(18.75f,probe.Hits.Single().damage,"rear guided beam reaches beyond 8m");
                    Call(attack,"StopSustainedBeam",false);
                }
                report.acquisitionOrders++;
            }
            Reset(Rear,Legacy,Piercing[1],Splits[1],Walls[1]);
            Aim(Vector3.forward);
            var p = RearShot();
            var seen = Enemy(Origin+Vector3.back*3); var fresh = Enemy(Origin+Vector3.back*5);
            Hit(p,seen);
            Equal(910,seen.Stats.CurrentHealth,"legacy rear plus pierce outbound 90");
            Call(p,"BeginBoomerangReturn");
            Hit(p,seen); Hit(p,fresh);
            Equal(856,seen.Stats.CurrentHealth,"legacy rear repeated 54");
            Equal(910,fresh.Stats.CurrentHealth,"legacy rear return first contact 90");
            var splits = Shots().Where(v => Get<Projectile.SpawnKind>(v,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
            Check(splits.Length==2 && splits.All(v=>Mathf.Abs(Get<float>(v,"damage")-31.5f)<.0001f),"rear only splits once over both legs");
            Reset(Rear,"mutant_eye");
            for(int step=0; step<8; step++)
            {
                var direction=Quaternion.Euler(0,step*45,0)*Vector3.forward;
                Aim(direction);
                ClearShots();
                SameHeading(-direction,Get<Vector3>(RearShot(),"moveDirection"),"initial rear direction for facing "+step);
            }
        }

        private static void Disk()
        {
            foreach (var ids in new[] { new[]{Rear}, new[]{Size,Rear}, new[]{Rear,Size}, new[]{Rear,Piercing[2]}, new[]{Size}, new[]{Legacy,Rear}, new[]{Rear,Legacy} })
            {
                Reset(ids);
                Check(SaveService.TrySaveActiveRun(out var error),"write Normal slot " + error);
                if (!inv.ContainsItem(Rear)) Acquire(Rear);
                ClearShots();
                var stale = RearShot();
                inv.ClearAllItems();
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"read Normal slot " + error);
                Check(!stale.gameObject.activeSelf,"restore ends old rear flight");
                Check(inv.AcquiredItems.Select(i=>i.ItemId).SequenceEqual(ids),"exact owned IDs and order from disk");
                ClearShots(); Aim(Vector3.forward); player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,100);
                Fire();
                Check(Shots().Count(FromRear)==(ids.Contains(Rear)?1:0),"restored rear count");
                if (ids.Contains(Rear))
                {
                    var p = Shots().Single(FromRear);
                    SameHeading(Vector3.back, Get<Vector3>(p,"moveDirection"),"restored direction");
                    Equal(ids.Contains(Size)?10:ids.Contains(Legacy)?16:8,Get<float>(p,"pulseRangeBudget"),"restored rear travel budget");
                    var e = Enemy(Origin); Hit(p,e); Equal(925,e.Stats.CurrentHealth,"restored rear impact");
                }
                report.diskRestores++;
            }
        }

        private static void BeamHitsAndRemoval()
        {
            foreach (var tier in Beams)
            foreach (var order in Orders(new[]{Rear,tier}))
            {
                Reset(order);
                Aim(Vector3.forward);
                var front = Enemy(Origin + Vector3.forward * 3); var back = Enemy(Origin + Vector3.back * 3);
                var f = new Gate(); var b = new Gate();
                float basePulse = tier == Beams[0] ? 20 : tier == Beams[1] ? 25 : 30;
                using (front.BindDamageGate(f)) using (back.BindDamageGate(b))
                {
                    double now = Time.timeAsDouble;
                    Set(attack,"lastAttackTime",float.NegativeInfinity);
                    Call(attack,"TickSustainedBeam",now,.75f);
                    Equal(basePulse,f.Hits.Single().damage,"forward beam tick");
                    Equal(basePulse*.75f,b.Hits.Single().damage,"actual rear beam tick");
                    Check(Shots().Length == 0,"beam conversion emits no normal projectiles");
                    var lines = ((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().ToArray();
                    Check(lines.Length==2,"both maintained lines drawn");
                    var line = lines[1].GetComponent<LineRenderer>();
                    SameHeading(Vector3.back,HubCombatFixture.BeamSegment(line),"rear hit and visible line agree");
                    Check(inv.RemoveItem(Rear),"remove active rear beam");
                    Call(attack,"TickSustainedBeam",now+.25,.75f);
                    Check(f.Hits.Count==2 && b.Hits.Count==1,"next pulse only damages forward");
                    Check(((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().Count()==1,"rear line removed");
                    Call(attack,"StopSustainedBeam",false);
                }
                report.acquisitionOrders++;
                if (order[0]==Rear) report.beamStages++;
            }
        }

        private static Vector3[] MaintainedDirections()
        {
            var visuals = ((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>();
            return visuals.Select(v => v.GetComponent<LineRenderer>())
                .Select(l => (HubCombatFixture.BeamSegment(l)).normalized).ToArray();
        }

        private static void BeamDirections()
        {
            Vector3 aim = Quaternion.Euler(0,30,0) * Vector3.forward;
            foreach (bool homing in new[] {false,true})
            {
                Reset(homing ? new[] {Rear,Beams[1],Homing} : new[] {Rear,Beams[1],"mutant_eye"});
                Aim(Vector3.forward);
                Enemy(Origin + aim * 5);
                var rear = Enemy(Origin - (homing ? aim : Vector3.forward) * 5);
                Set(attack,"lastAttackTime",float.NegativeInfinity);
                var probe = new Gate();
                using (rear.BindDamageGate(probe))
                {
                    double now = Time.timeAsDouble;
                    Call(attack,"TickSustainedBeam",now,.75f);
                    var lines = MaintainedDirections();
                    Check(lines.Length == 2,"048 draws exactly one rear line");
                    if (homing) SameHeading(aim,lines[0],"actual guided forward axis");
                    SameHeading(homing ? -lines[0] : Vector3.back,lines[1],"rear beam direction on damage frame");
                    Check(probe.Hits.Count == 1, "rear target on specified line actually hit");
                    Equal((homing ? 100 : 102.5f)*.25f*.75f,probe.Hits.Single().damage,"rear beam amount");
                    Call(attack,"TickSustainedBeam",now+.01,.75f);
                    lines = MaintainedDirections();
                    SameHeading(homing ? -lines[0] : Vector3.back,lines[1],"rear beam direction between damage frames");
                    Check(probe.Hits.Count == 1,"visual-only update adds no damage");
                    Call(attack,"StopSustainedBeam",false);
                }
            }
        }

        private static IEnumerator Reservations()
        {
            float originalChance = Get<float>(effects,"cellProliferationChance");
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,100);
            Set(effects,"cellProliferationChance",1f);
            try
            {
                foreach (bool beam in new[] {false,true})
                foreach (bool acquireDuringDelay in new[]{true,false})
                {
                    var ids = new List<string>{Repeat};
                    if (beam) ids.Add(Beams[1]);
                    if (!acquireDuringDelay) ids.Add(Rear);
                    Reset(ids.ToArray());
                    Aim(Vector3.forward); Fire(); ClearShots();
                    if (acquireDuringDelay) Acquire(Rear);
                    else Check(inv.RemoveItem(Rear),"remove during reservation");
                    Aim(Vector3.right);
                    var back = Enemy(Origin + Vector3.back * 4);
                    var side = Enemy(Origin + Vector3.left * 4);
                    var b = new Gate(); var s = new Gate();
                    using (back.BindDamageGate(b)) using (side.BindDamageGate(s))
                    {
                        yield return new WaitForSeconds(.25f);
                        Check(Shots().Length==0 && b.Hits.Count==0,"no premature delayed hit");
                        yield return new WaitForSeconds(.30f);
                        if (beam)
                        {
                            Check(b.Hits.Count==(acquireDuringDelay ? 1 : 0) && s.Hits.Count==0,
                                "reserved beam uses original facing and execution-time rear ownership");
                            if (acquireDuringDelay) Equal(13.125f,b.Hits.Single().damage,"25 x 0.7 x 0.75 reserved rear");
                        }
                        else
                        {
                            var rears=Shots().Where(FromRear).ToArray();
                            Check(rears.Length==(acquireDuringDelay?1:0),"reserved projectile uses execution-time rear ownership");
                            if (acquireDuringDelay)
                            {
                                SameHeading(Vector3.back,Get<Vector3>(rears[0],"moveDirection"),"reserved rear projectile uses original W facing");
                                Hit(rears[0],back);
                                Equal(52.5f,b.Hits.Single().damage,"100 x 0.7 x 0.75 reserved rear");
                            }
                        }
                    }
                }
                // An auto-aimed original can reserve a non-homing rear beam if 045 is removed.
                Reset(Rear,Repeat,Beams[1],Homing); Aim(Vector3.forward);
                var aim=Quaternion.Euler(0,35,0)*Vector3.forward;
                Enemy(Origin+aim*5);
                Fire(); Check(inv.RemoveItem(Homing),"remove 045 after reservation"); Aim(Vector3.right);
                var backTarget=Enemy(Origin+Vector3.back*6);
                var oldAxisTarget=Enemy(Origin-aim*6);
                var backProbe=new Gate(); var oldProbe=new Gate();
                using(backTarget.BindDamageGate(backProbe)) using(oldAxisTarget.BindDamageGate(oldProbe))
                {
                    yield return new WaitForSeconds(.56f);
                    Equal(13.125f,backProbe.Hits.Single().damage,"raw W facing survived homing at reservation");
                    Check(oldProbe.Hits.Count==0,"old guided axis not substituted for W facing");
                }

                Reset(Rear,Repeat);
                Check(SaveService.TrySaveActiveRun(out var error),"save before reserved normal volley " + error);
                Fire();
                var oldRear=Shots().Single(FromRear);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"restore during normal reservation " + error);
                Check(!oldRear.gameObject.activeSelf,"old 048 retired on restore during delay");
                ClearShots();
                yield return new WaitForSeconds(.6f);
                Check(Shots().Length==0,"no projectile or rear addition from previous session's reservation");
                report.diskRestores++;
            }
            finally { Set(effects,"cellProliferationChance",originalChance); }
        }

        private static void RestoreSplitVolley()
        {
            Reset(Rear, Splits[0]);
            Check(SaveService.TrySaveActiveRun(out var error), "save split and rear " + error);
            Aim(Vector3.forward);
            Hit(RearShot(), Enemy(Origin + Vector3.back*4));
            var previous = Shots();
            Check(previous.Count(p => Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild)==2
                && previous.Length==3, "rear split children and forward projectile in flight before restore");
            var unrelated = Shot(Origin + Vector3.right*20, Vector3.right);
            unrelated.Launch(Vector3.right, 100, (LayerMask)(~0), 8, null);
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),
                "restore while split children are in flight " + error);
            Check(previous.All(p => !p.gameObject.activeSelf) && unrelated.gameObject.activeSelf,
                "restore clears only flights belonging to the restored player");
            report.diskRestores++;
        }

        private static void StatusAndRewards()
        {
            Reset(Rear,Poisons[0],Bleeds[0],"cooling_nerve","acid_leak");
            Aim(Vector3.forward); var p=RearShot();
            var target=Enemy(Origin + Vector3.back*3); Hit(p,target);
            Check(target.StatusEffects.IsPoisoned && target.StatusEffects.IsBleeding && target.StatusEffects.IsSlowed,
                "rear direct contact applies poison, bleed and slow");
            Check(UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None).Length==1,
                "rear direct contact produces one acid field");
            var ids=new[]{Rear,Legacy};
            Check(CampaignRewardRules.ChooseStarterOffers(ids,null,1).SequenceEqual(new[]{Rear})
                && CampaignRewardRules.ChooseOffers(ids,null,Legacy,1).SequenceEqual(new[]{Rear}),
                "048 available in a fresh reward pool, 047 remains retired");
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner); Reset();
            var anchor=new GameObject("048 controlled origin");
            anchor.transform.position=Origin;
            var oldPoint=Get<Transform>(attack,"firePoint");
            try
            {
                Set(attack,"firePoint",anchor.transform);
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,100);
                CoresAndOwnership();
                ProjectileCombinations();
                BeamHitsAndRemoval();
                BeamDirections();
                MixedLoadouts();
                StatusAndRewards();
                Disk();
                RestoreSplitVolley();
                var reservations = Reservations();
                while (reservations.MoveNext()) yield return reservations.Current;
            }
            finally
            {
                Set(attack,"firePoint",oldPoint);
                UnityEngine.Object.Destroy(anchor);
                Reset();
            }
            yield return null;
        }
    }
}
