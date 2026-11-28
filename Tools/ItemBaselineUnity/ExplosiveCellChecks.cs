using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Necrocis;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class ExplosiveCellChecks
    {
        private const string Blast = "explosive_blood_cell", Rear = "laryngeal_nerve", Repeat = "cell_proliferation";
        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores, reservationCases;
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("explosiveItem", report, Cases);
        }

        private static void Fire()
        {
            Physics.SyncTransforms();
            Call(attack, "RangedAttack");
        }
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static Projectile SingleShot() { Fire(); return Shots().Single(); }
        private static void ClearShots() { foreach (var p in Shots()) p.gameObject.SetActive(false); }
        private static void Power(float value = 100) => player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, value);

        // Centred 1m boxes make the nearest receiving surface independent of the test enemy's default pivot.
        private static EnemyController Box(Vector3 p)
        {
            var e = Enemy(p);
            var box = e.GetComponent<BoxCollider>();
            box.size = Vector3.one;
            box.center = Vector3.zero;
            Physics.SyncTransforms();
            return e;
        }
        private static void Hits(Gate gate, string label, params float[] expected)
        {
            Check(gate.Hits.Count == expected.Length, label + " hit count " + gate.Hits.Count);
            for (int i = 0; i < expected.Length; i++) Equal(expected[i], gate.Hits[i].damage, label + " hit " + i);
        }
        private static void BoundsAndOrdering()
        {
            foreach (bool beam in new[]{false,true})
            {
                Reset(beam ? new[]{Blast, Beams[1]} : new[]{Blast});
                var center = Origin + Vector3.forward*4;
                var primary = Box(center);
                var edge = Box(center + Vector3.right*2.5f);
                var outside = Box(center - Vector3.right*2.504f);
                // Both colliders belong to the same life.
                edge.gameObject.AddComponent<BoxCollider>().size = Vector3.one;
                var d=new Gate();var e=new Gate();var f=new Gate();
                using(primary.BindDamageGate(d)) using(edge.BindDamageGate(e)) using(outside.BindDamageGate(f))
                {
                    if (beam) Fire();
                    else
                    {
                        var p = SingleShot();
                        p.transform.position = center - Vector3.right*.8f;
                        Physics.SyncTransforms();
                        Call(p,"HandleHit",primary.GetComponent<BoxCollider>());
                    }
                    float nominal=beam?17.5f:70;
                    Hits(d,"primary excluded from own blast",nominal);
                    Hits(e,"edge collider hit exactly once",nominal);
                    Hits(f,"outside receiving surface");
                    Check(e.Hits[0].source.EffectId.Contains(Blast) && !d.Hits[0].source.EffectId.Contains(Blast),"separate direct/splash damage sources");
                }
            }

            foreach (var id in Piercing.Concat(Beams))
            foreach (var ids in Orders(new[]{Blast,id}))
            {
                Reset(ids);
                bool beam=Beams.Contains(id);
                var a=Box(Origin+Vector3.forward*3);
                var b=Box(Origin+Vector3.forward*4.4f);
                var c=Box(Origin+Vector3.forward*3.7f+Vector3.right*1.7f);
                var ga=new Gate();var gb=new Gate();var gc=new Gate();
                using(a.BindDamageGate(ga)) using(b.BindDamageGate(gb)) using(c.BindDamageGate(gc))
                {
                    if(beam)Fire();
                    else { var p=SingleShot(); Hit(p,a); Hit(p,b); }
                    float first=beam ? (id==Beams[0]?14:id==Beams[1]?17.5f:21) : 70;
                    float second=beam ? first : id==Piercing[2]?63:52.5f;
                    foreach (var g in new[]{ga,gb})
                        Check(g.Hits.Count==2 && g.Hits.Count(h=>h.source.EffectId.Contains(Blast))==1,"primary gets one direct and one other explosion");
                    Equal(first,ga.Hits.Single(h=>!h.source.EffectId.Contains(Blast)).damage,"first direct");
                    Equal(second,gb.Hits.Single(h=>!h.source.EffectId.Contains(Blast)).damage,"second direct");
                    Equal(second,ga.Hits.Single(h=>h.source.EffectId.Contains(Blast)).damage,"other center hits first");
                    Equal(first,gb.Hits.Single(h=>h.source.EffectId.Contains(Blast)).damage,"first center hits second");
                    Hits(gc,"two explosions on shared bystander",first,second);
                }
                report.acquisitionOrders++;
            }
        }

        private static void DamageAndEffects()
        {
            foreach(var reason in new[]{DamageBlockReason.None,DamageBlockReason.Immune,DamageBlockReason.Reflected})
            {
                Reset(Blast, Poisons[0], Bleeds[0], "cooling_nerve", "acid_leak");
                Power(1);
                var a=Box(Origin);var b=Box(Origin+Vector3.right*1.5f);
                var ga=new Gate{Block=reason};var gb=new Gate();
                using(a.BindDamageGate(ga)) using(b.BindDamageGate(gb))
                {
                    Hit(SingleShot(),a); Hits(ga,"direct contact even when blocked",.7f); Hits(gb,"fractional splash",.7f);
                    Equal(1000,b.Stats.CurrentHealth,"first fractional hit banked");
                    Equal(.7f,b.Stats.DamageRemainder(gb.Hits[0].source),"exact pending splash");
                    Hit(SingleShot(),a);
                    Equal(999,b.Stats.CurrentHealth,"second fractional blast commits 1 HP");
                    Equal(.4f,b.Stats.DamageRemainder(gb.Hits[0].source),"fractional remainder after repeat");
                    Check(!b.StatusEffects.IsPoisoned && !b.StatusEffects.IsBleeding && !b.StatusEffects.IsSlowed,"splash applies no item poison, bleed or slow");
                    Check(a.StatusEffects.IsPoisoned==(reason==DamageBlockReason.None),"valid direct statuses retain own block rules");
                    var puddles=UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None);
                    Check(puddles.All(p=>Mathf.Abs(p.transform.position.x-Origin.x)<.05f),"no acid field from splash-only target");
                }
            }
            Power();
            foreach(bool weakPrimary in new[]{false,true})
            {
                Reset(Blast,"heart_sniper");var a=Box(Origin);var b=Box(Origin+Vector3.right*1.5f);
                (weakPrimary?a:b).Stats.SetCurrentHealth(300);
                var ga=new Gate();var gb=new Gate();
                using(a.BindDamageGate(ga)) using(b.BindDamageGate(gb))
                {
                    Hit(SingleShot(),a);
                    Hits(ga,"direct gets own heart sniper factor",weakPrimary?70:87.5f);
                    Hits(gb,"splash gets own heart sniper factor",weakPrimary?87.5f:70);
                }
            }
            Reset(Blast);
            var dying=Box(Origin); dying.Stats.SetCurrentHealth(1);
            var survivor=Box(Origin+Vector3.right*1.5f);
            Hit(SingleShot(),dying); Equal(930,survivor.Stats.CurrentHealth,"lethal direct contact still explodes");
        }

        private static void ProjectilePartners()
        {
            foreach(var id in Splits)
            foreach(var ids in Orders(new[]{Blast,id}))
            {
                Reset(ids);Hit(SingleShot(),Box(Origin));
                var children=Shots().Where(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                Check(children.Length==2,"one split pair on original contact");
                float childDamage=70*(id==Splits[0]?.20f:id==Splits[1]?.35f:.45f);
                var target=Box(Origin+Vector3.forward*6);var adjacent=Box(target.transform.position+Vector3.right);
                var direct=new Gate();var side=new Gate();
                using(target.BindDamageGate(direct)) using(adjacent.BindDamageGate(side))
                {
                    Hit(children[0],target);Hits(direct,"split inherits reduced nominal damage",childDamage);
                    Hits(side,"split child does not explode");
                }
                report.acquisitionOrders++;
            }
            foreach(string id in new[]{"double_core","triple_core",Rear,"homing_cell","hypertrophy_cell"}.Concat(Walls))
            foreach(var ids in Orders(new[]{Blast,id}))
            {
                Reset(ids);Fire();var shots=Shots();
                int count=id=="double_core" || id==Rear?2:id=="triple_core"?3:1;
                Check(shots.Length==count,"composition "+id);
                foreach(var p in shots)
                {
                    bool rear=Get<Vector3>(p,"moveDirection").z < 0;
                    float damage=id=="double_core"?49:id=="triple_core"?35:rear?52.5f:70;
                    var a=Box(Origin+Vector3.forward*(fixtures.Count*4+6));var b=Box(a.transform.position+Vector3.right);
                    if(id=="hypertrophy_cell")
                    {
                        Equal(10,Get<float>(p,"pulseRangeBudget"),"enlarged parent range");
                        b.transform.position=a.transform.position+Vector3.right*2.6f;Physics.SyncTransforms();
                    }
                    if(id=="homing_cell")
                    {
                        p.transform.position=a.transform.position+Vector3.left*3;
                        Call(p,"ApplyHoming",1f);Check(Get<Vector3>(p,"moveDirection").x>.99f,"homing original tracks target");
                    }
                    if(Walls.Contains(id))
                    {
                        p.transform.position=a.transform.position-Vector3.forward*10;
                        Wall(p.transform.position+Vector3.forward*2,new Vector3(4,5,.2f));
                        Travel(p,2.5f);Check(Get<Vector3>(p,"moveDirection").z<0,"original reflected before enemy contact");
                    }
                    var ga=new Gate();var gb=new Gate();
                    using(a.BindDamageGate(ga)) using(b.BindDamageGate(gb))
                    {
                        Hit(p,a);Hits(ga,"modified direct "+id,damage);
                        if(id=="hypertrophy_cell")Hits(gb,"046 does not enlarge 049 radius");else Hits(gb,"modified explosion "+id,damage);
                    }
                }
                report.acquisitionOrders++;
            }
        }

        private static void RemovalAndRestore()
        {
            foreach (bool initiallyEquipped in new[]{true,false})
            {
                Reset(initiallyEquipped ? new[]{Blast} : Array.Empty<string>());
                var p=SingleShot();
                if(initiallyEquipped)Check(inv.RemoveItem(Blast),"remove while in flight");else Acquire(Blast);
                var a=Box(Origin);var b=Box(Origin+Vector3.right*1.5f);
                var ga=new Gate();var gb=new Gate();
                using(a.BindDamageGate(ga)) using(b.BindDamageGate(gb))
                {
                    Hit(p,a);Hits(ga,"existing shot preserves direct ratio",initiallyEquipped?70:100);
                    if(initiallyEquipped)Hits(gb,"existing shot explodes after removal",70);else Hits(gb,"existing shot stays plain after acquisition");
                    Hit(SingleShot(),a);
                    Hits(ga,"new attack reflects equipment",initiallyEquipped?70:100,initiallyEquipped?100:70);
                    Hits(gb,"one actual blast in two shots",70);
                }
            }

            foreach (var ids in new[]{new[]{Blast},new[]{Blast,Rear},new[]{Rear,Blast},new[]{Blast,Splits[0]},new[]{Beams[1],Blast},new[]{Rear}})
            {
                Reset(ids);
                Check(SaveService.TrySaveActiveRun(out var error),"save Normal slot "+error);
                Reset(Blast);var stale=SingleShot();
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"restore Normal slot "+error);
                Check(!stale.gameObject.activeSelf && inv.AcquiredItems.Select(row=>row.ItemId).SequenceEqual(ids),"old flight retired and exact acquisition order restored");
                Power();player.FaceDirection(PlayerController.Direction.Up);
                var a=Box(Origin+Vector3.forward*4);var b=Box(a.transform.position+Vector3.right*1.8f);
                var direct=new Gate();var splash=new Gate();
                using(a.BindDamageGate(direct)) using(b.BindDamageGate(splash))
                {
                    Fire();
                    if(!ids.Contains(Beams[1])) Hit(Shots().Single(p=>Get<Vector3>(p,"moveDirection").z>.99f),a);
                    float amount=ids.Contains(Beams[1])?17.5f:ids.Contains(Blast)?70:100;
                    Hits(direct,"restored direct damage",amount);
                    if(ids.Contains(Blast))Hits(splash,"restored splash",amount);else Hits(splash,"restored inventory without 049");
                }
                report.diskRestores++;
            }
        }

        private static void CrowdsAndCallbacks()
        {
            Reset(Blast);
            var center=Box(Origin);
            var victims=Enumerable.Range(0,40).Select(i => Box(Origin + Quaternion.Euler(0,i*9,0)*Vector3.right*1.5f)).ToArray();
            Hit(SingleShot(),center);
            Check(victims.All(e => e.Stats.CurrentHealth==930), "all forty surrounding colliders hit once");

            foreach(bool equippedAtPulse in new[]{false,true})
            {
                Reset(equippedAtPulse ? new[]{Beams[1],Blast} : new[]{Beams[1]});
                var a=Box(Origin+Vector3.forward*3);
                var b=Box(Origin+Vector3.forward*4.4f);
                var c=Box(Origin+Vector3.forward*3.7f+Vector3.right*1.7f);
                var ga=new Gate();var gb=new Gate();var gc=new Gate();
                bool switched=false;
                Action<HealthEffectSource> changeOnFirstDirect = source =>
                {
                    if(switched || source.EffectId.Contains(Blast))return;
                    switched=true;
                    if(equippedAtPulse) inv.RemoveItem(Blast); else Acquire(Blast);
                };
                ga.Callback=gb.Callback=changeOnFirstDirect;
                using(a.BindDamageGate(ga)) using(b.BindDamageGate(gb)) using(c.BindDamageGate(gc))
                {
                    Fire();Check(switched,"equipment changed within actual beam hit callback");
                    if(equippedAtPulse)Hits(gc,"all centers retain original pulse profile",17.5f,17.5f);
                    else Hits(gc,"later centers cannot arm mid-pulse");
                }
            }
            Reset(Blast,Beams[1],"double_core",Rear);
            Check(SaveService.TrySaveActiveRun(out var error),"write before same-frame restore "+error);
            var first=Box(Origin+Vector3.forward*3);var nearby=Box(first.transform.position+Vector3.right*1.8f);
            var behind=Box(Origin+Vector3.back*4);
            bool restored=false;
            first.DamageAccepted += hitEnemy =>
            {
                if(restored)return;
                restored=true;
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),"restore in direct hit callback "+why);
            };
            Fire();
            Check(restored && nearby.Stats.CurrentHealth==1000 && behind.Stats.CurrentHealth==1000,"restored session receives no old splash or rear line");
            report.diskRestores++;
            Power();player.FaceDirection(PlayerController.Direction.Up);
        }

        private static void MixedVolleys()
        {
            foreach(bool reverse in new[]{false,true})
            {
                var ids=new[]{Blast,Beams[1],Piercing[1],Rear,"double_core","triple_core",Splits[1]};
                Reset(reverse ? ids.Reverse().ToArray() : ids);
                var front=Box(Origin+Vector3.forward*2);
                var back=Box(Origin+Vector3.back*3);
                var side=Box(front.transform.position+Vector3.right*2.45f);
                var backSide=Box(back.transform.position+Vector3.right*1.8f);
                var f=new Gate();var b=new Gate();var s=new Gate();var bs=new Gate();
                using(front.BindDamageGate(f)) using(back.BindDamageGate(b)) using(side.BindDamageGate(s)) using(backSide.BindDamageGate(bs))
                {
                    Fire();
                    Hits(f,"four forward direct beam lines",10.5f,10.5f,10.5f,10.5f);
                    Hits(s,"independent blast per forward line",10.5f,10.5f,10.5f,10.5f);
                    Hits(b,"one rear beam line",15.75f);
                    Hits(bs,"independent rear beam explosion",15.75f);
                    var children=Shots().Where(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                    Check(children.Length==10,"only five direct lines split once each");
                }
                report.acquisitionOrders++;
            }
        }

        private static void Channel()
        {
            Reset(Beams[1]);
            var a=Box(Origin+Vector3.forward*4);var b=Box(a.transform.position+Vector3.right*1.8f);
            var ga=new Gate();var gb=new Gate();
            using(a.BindDamageGate(ga)) using(b.BindDamageGate(gb))
            {
                double now=Time.timeAsDouble;Set(attack,"lastAttackTime",float.NegativeInfinity);
                Call(attack,"TickSustainedBeam",now,.75f);Acquire(Blast);
                Check(!inv.TryAcquireItem(Blast,out _),"no duplicate 049");
                Call(attack,"TickSustainedBeam",now+.25,.75f);inv.RemoveItem(Blast);
                Call(attack,"TickSustainedBeam",now+.50,.75f);
                Hits(ga,"held W updates at each pulse",25,17.5f,25);
                Hits(gb,"one explosive pulse during channel",17.5f);
                Call(attack,"StopSustainedBeam",false);
            }
        }

        private static IEnumerator Reservations()
        {
            var previous=Get<float>(effects,"cellProliferationChance");
            Set(effects,"cellProliferationChance",1f);
            try
            {
                foreach(bool beam in new[]{true,false})
                foreach(bool startWithBlast in new[]{true,false})
                {
                    var ids=new List<string>{Repeat};
                    if(beam)ids.Add(Beams[1]);
                    if(startWithBlast)ids.Add(Blast);
                    Reset(ids.ToArray());Power();
                    Fire();ClearShots();
                    if(startWithBlast)inv.RemoveItem(Blast);else Acquire(Blast);
                    var a=Box(Origin+Vector3.forward*4);var b=Box(a.transform.position+Vector3.right*1.8f);
                    var ga=new Gate();var gb=new Gate();
                    using(a.BindDamageGate(ga)) using(b.BindDamageGate(gb))
                    {
                        yield return new WaitForSeconds(.25f);
                        Check(Shots().Length==0 && ga.Hits.Count==0 && gb.Hits.Count==0,"no early repeat");
                        yield return new WaitForSeconds(.30f);
                        if(!beam)Hit(Shots().Single(),a);
                        float expected=beam?(startWithBlast?12.25f:17.5f):(startWithBlast?49:70);
                        Hits(ga,"reserved direct ratio",expected);
                        if(startWithBlast)Hits(gb,"reserved explosion survives removal",expected);
                        else Hits(gb,"acquisition does not arm old reservation");
                    }
                    report.reservationCases++;
                }
                foreach(bool beam in new[]{true,false})
                {
                    Reset(beam?new[]{Blast,Repeat,Beams[1]}:new[]{Blast,Repeat});Power();
                    Check(SaveService.TrySaveActiveRun(out var error),"save before reservation "+error);
                    Fire();
                    SaveService.UseStorageRootForTests(report.saveRoot);
                    Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"restore before repeat "+error);
                    var a=Box(Origin+Vector3.forward*4);var b=Box(a.transform.position+Vector3.right*1.8f);
                    yield return new WaitForSeconds(.65f);
                    Check(Shots().Length==0 && a.Stats.CurrentHealth==1000 && b.Stats.CurrentHealth==1000,"restore cancels old explosive attack");
                    report.diskRestores++;
                }
            }
            finally {Set(effects,"cellProliferationChance",previous);}
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);Reset();Power();player.FaceDirection(PlayerController.Direction.Up);
            var original=Get<Transform>(attack,"firePoint");var anchor=new GameObject("049 controlled muzzle");
            anchor.transform.position=Origin;
            try
            {
                Set(attack,"firePoint",anchor.transform);
                BoundsAndOrdering();DamageAndEffects();ProjectilePartners();RemovalAndRestore();Channel();CrowdsAndCallbacks();MixedVolleys();
                var reservations=Reservations();
                while(reservations.MoveNext())yield return reservations.Current;
            }
            finally
            {
                Reset();Set(attack,"firePoint",original);UnityEngine.Object.Destroy(anchor);
            }
        }
    }
}
