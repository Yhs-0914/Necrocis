using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class HypertrophyItemChecks
    {
        private const string Size = "hypertrophy_cell";
        private static Report report;
        [Serializable] private sealed class Report : HubItemReport
        {
            public int orders, restores, coreSets, pierceStages, splitStages, beamStages, reservedBeamCases;
            public List<string> turns = new List<string>();
        }
        public static void Run()
        {
            report=new Report();
            HubItemPlayMode.Run("sizeItem",report,Cases);
        }

        private static void Dimension(Projectile p,float scale,float budget)
        {
            Equal(scale,p.transform.localScale.x/Get<Vector3>(p,"defaultLocalScale").x,"projectile scale");
            Equal(.58f*scale,(float)Call(p,"GetScaledHitCheckRadius"),"full horizontal hit radius");
            Equal(budget,Get<float>(p,"pulseRangeBudget"),"travel budget");
            Equal(2.5f,Get<float>(p,"hitCheckVerticalHalfHeight"),"vertical half-height setting");
        }

        private static Projectile Launch(Vector3 heading)
        {
            var p=Shot(Origin,heading,100);
            p.Launch(heading,100,(LayerMask)(~0),8,effects);
            return p;
        }
        private static Projectile[] Shots(Projectile.SpawnKind kind) => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
            .Where(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==kind).ToArray();

        private static void Ownership()
        {
            Reset();
            var small=Launch(Vector3.right);Acquire(Size);
            Dimension(small,1,8);
            var large=Launch(Vector3.right);
            Check(!inv.TryAcquireItem(Size,out _),"duplicate rejected");
            inv.RemoveItem(Size);Dimension(large,1.45f,10);
            large.gameObject.SetActive(false);large.gameObject.SetActive(true);
            large.Launch(Vector3.right,100,(LayerMask)(~0),8,effects);Dimension(large,1,8);
            foreach(var id in new[]{"double_core","triple_core","homing_cell","piercing_mucus","split_tissue","reflux_organ","beam_organ"})
            foreach(var order in Orders(new[]{id,Size}))
            {
                Reset(order);var p=Launch(Vector3.forward);Dimension(p,1.45f,id=="reflux_organ"?20:10);
                Check(inv.ItemCount==2 && inv.RemoveItem(id) && inv.ContainsItem(Size),"independent ownership "+string.Join("/",order));
                Dimension(Launch(Vector3.forward),1.45f,10);
                report.orders++;
            }
            foreach(var ids in new[]{new[]{Size},new[]{Size,"split_tissue","double_core"},new[]{"double_core","split_tissue",Size},new[]{"double_core"}})
            {
                Reset(ids);
                Check(SaveService.TrySaveActiveRun(out var error),"save Normal slot "+error);
                if (!inv.ContainsItem(Size)) Acquire(Size);
                var previousFlight=Launch(Vector3.forward);
                inv.ClearAllItems();SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"restore Normal slot "+error);
                Check(inv.AcquiredItems.Select(r=>r.ItemId).SequenceEqual(ids),"exact inventory survived");
                bool big=ids.Contains(Size);Dimension(Launch(Vector3.forward),big?1.45f:1,big?10:8);
                report.restores++;
            }
        }
        private static void Volleys()
        {
            foreach(var ids in new[]{new[]{"double_core"},new[]{"triple_core"},new[]{"double_core","triple_core"}})
            {
                Reset(ids.Concat(new[]{Size,"homing_cell"}).ToArray());
                player.FaceDirection(PlayerController.Direction.Up);
                Call(attack,"RangedAttack");var shots=Shots(Projectile.SpawnKind.Normal);
                int count=ids.Length==2?4:ids[0]=="double_core"?2:3;
                Check(shots.Length==count,"multi count "+count);
                var expected=count==2?new[]{-3.5f,3.5f}:count==3?new[]{-11f,0,11f}:new[]{-16.5f,-5.5f,5.5f,16.5f};
                var angles=shots.Select(p=>Vector3.SignedAngle(Vector3.forward,Get<Vector3>(p,"moveDirection"),Vector3.up)).OrderBy(a=>a).ToArray();
                for(int i=0;i<count;i++)
                {
                    Equal(expected[i],angles[i],"unaltered spread");Dimension(shots[i],1.45f*1.3f,10);
                    Equal(count==2?70:50,Get<float>(shots[i],"damage"),"unaltered per-shot damage");
                    Equal(8,Get<float>(shots[i],"homingRadius"),"homing search radius");
                    var point=Origin+Vector3.right*(i*20);
                    shots[i].transform.position=point;
                    Enemy(point+Vector3.right*3);
                    Call(shots[i],"ApplyHoming",1f);
                    Check(Vector3.Distance(Get<Vector3>(shots[i],"moveDirection"),Vector3.right)<.0001f,"large original steers independently");
                }
                report.coreSets++;
            }
            foreach(var id in Piercing)
            {
                Reset(Size,id);var p=Launch(Vector3.forward);
                int cap=id==Piercing[0]?2:3;
                float retention=id==Piercing[2]?.9f:.75f;
                for(int i=0;i<cap;i++)
                {
                    var e=Enemy(Origin+Vector3.forward*(2+2*i));
                    var gate=new Gate();
                    using(e.BindDamageGate(gate)){Hit(p,e);Equal(100*Mathf.Pow(retention,i),gate.Hits.Single().damage,"piercing hit damage");}
                    Check(p.gameObject.activeSelf==(i+1<cap),"pierce cap");
                }
                report.pierceStages++;
            }
        }

        private static void Split()
        {
            foreach(var id in Splits)
            foreach(bool launchLarge in new[]{true,false})
            {
                Reset(launchLarge?new[]{Size,id}:new[]{id});
                var p=Launch(Vector3.forward);
                if(launchLarge)inv.RemoveItem(Size);else Acquire(Size);
                float budget=launchLarge?10:8;
                Set(p,"traveledDistance",2.5f);
                var e=Enemy(Origin+Vector3.forward*2.5f);
                Hit(p,e);
                var pair=Shots(Projectile.SpawnKind.SplitChild);
                Check(pair.Length==2,"split pair from original "+id);
                foreach(var child in pair)
                {
                    Dimension(child,launchLarge?1.45f:1,(budget-2.5f)*.65f);
                    Equal(100*(id==Splits[0]?.2f:id==Splits[1]?.35f:.45f),Get<float>(child,"damage"),"split damage");
                    Check(!Get<SplitAttackProfile>(child,"splitProfile").Enabled,"no recursive split");
                }
                report.splitStages++;
            }
        }
        private static IEnumerator Return()
        {
            foreach(bool big in new[]{false,true})
            {
                Reset(big?new[]{"reflux_organ",Size}:new[]{"reflux_organ"});
                float leg=big?10:8;
                var p=Launch(Vector3.right);
                // A stationary owner away from the diagnostic flight avoids early pickup before the apex.
                var anchor=new GameObject("Controlled return point");fixtures.Add(anchor);anchor.transform.position=Origin;
                Set(p,"ownerTransform",anchor.transform);
                bool turned=false;int limit=Time.frameCount+100;
                while(p.gameObject.activeSelf && Time.frameCount<limit)
                {
                    yield return null;
                    if(!p.gameObject.activeSelf) break;
                    float path=Get<float>(p,"traveledDistance");
                    bool inbound=Get<bool>(p,"returning");
                    float expected=inbound?2*leg-path:path;
                    Check(Mathf.Abs(p.transform.position.x-Origin.x-expected)<.002f,"turn spends residual frame distance on correct leg");
                    if(inbound){turned=true;Check(path+.0002f>=leg,"cannot turn early");}
                    else Check(path<leg+.0002f,"cannot overshoot outbound endpoint");
                }
                Check(turned && !p.gameObject.activeSelf,"boomerang returns to stationary owner");
                report.turns.Add("outbound "+leg+" m, total budget "+2*leg+" m");
            }
        }

        private static void BeamLine(LineRenderer line,float width,float length)
        {
            if (line.positionCount == 2) Equal(width,line.startWidth,"unattached line start width");
            Equal(width,line.endWidth,"rendered end width");
            Equal(length,HubCombatFixture.BeamSegment(line).magnitude,"rendered length");
        }
        private static EnemyController SideTarget(float gap)
        {
            var e=Enemy(Origin+Vector3.forward*4);
            float half=e.GetComponent<Collider>().bounds.extents.x;
            e.transform.position+=Vector3.right*(half+gap);
            Physics.SyncTransforms();
            return e;
        }
        private static IEnumerator BeamsAndReservations()
        {
            var muzzle=Get<Transform>(attack,"firePoint");var fixture=new GameObject("046 beam origin");fixture.transform.position=Origin;
            float offset=Get<float>(attack,"projectileSpawnOffset"),height=Get<float>(attack,"projectileSpawnHeight"),extra=Get<float>(attack,"projectileSpawnExtraHeight"),lift=Get<float>(attack,"beamHeightOffset");
            float chance=Get<float>(effects,"cellProliferationChance");
            try
            {
                Set(attack,"firePoint",fixture.transform);Set(attack,"projectileSpawnOffset",0f);Set(attack,"projectileSpawnHeight",0f);Set(attack,"projectileSpawnExtraHeight",0f);Set(attack,"beamHeightOffset",.75f);
                player.FaceDirection(PlayerController.Direction.Up);
                foreach(string id in Beams)
                {
                    Reset(id);double now=Time.timeAsDouble;
                    var edge=SideTarget(1.05f);var far=Enemy(Origin+Vector3.forward*9.75f);
                    var edgeProbe=new Gate();var farProbe=new Gate();
                    using(edge.BindDamageGate(edgeProbe))using(far.BindDamageGate(farProbe))
                    {
                        Call(attack,"StopSustainedBeam",false);Set(attack,"lastAttackTime",float.NegativeInfinity);
                        Call(attack,"TickSustainedBeam",now,.75f);
                        var line=((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().Single().GetComponent<LineRenderer>();
                        BeamLine(line,1.6f*1.15f,8f);
                        Check(edgeProbe.Hits.Count==0 && farProbe.Hits.Count==0,"base beam misses side and far targets");
                        Acquire(Size);Call(attack,"TickSustainedBeam",now+.25,.75f);
                        BeamLine(line,2.32f*1.15f,10f);Check(edgeProbe.Hits.Count==1 && farProbe.Hits.Count==1,"enlarged beam hits side and far targets");
                        inv.RemoveItem(Size);Call(attack,"TickSustainedBeam",now+.50,.75f);
                        BeamLine(line,1.6f*1.15f,8f);Check(edgeProbe.Hits.Count==1 && farProbe.Hits.Count==1,"live removal restores baseline beam");
                    }
                    Call(attack,"StopSustainedBeam",false);
                    report.beamStages++;
                }
                Reset(Size,"double_core","triple_core","homing_cell","piercing_mucus","reflux_organ",Beams[1],Splits[1]);
                var shared=Enemy(Origin+Vector3.forward*2);
                var direct=new Gate();
                using(shared.BindDamageGate(direct))
                {
                    Set(attack,"lastAttackTime",float.NegativeInfinity);
                    Call(attack,"TickSustainedBeam",Time.timeAsDouble,.75f);
                    var lines=((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().ToArray();
                    Check(lines.Length==4 && direct.Hits.Count==4,"four enlarged homing beams hit the shared recipient");
                    foreach(var hit in direct.Hits) Equal(17.5f,hit.damage,"piercing and return bonuses with two cores");
                    foreach(var l in lines) BeamLine(l.GetComponent<LineRenderer>(),2.32f*1.15f,10f);
                    var children=Shots(Projectile.SpawnKind.SplitChild);
                    Check(children.Length==8,"four enlarged beams create eight split children");
                    foreach(var child in children) Dimension(child,1.45f*1.3f,6.5f);
                }
                Call(attack,"StopSustainedBeam",false);
                Set(effects,"cellProliferationChance",1f);
                foreach(bool initiallyLarge in new[]{false,true})
                {
                    Reset(initiallyLarge?new[]{Beams[1],Splits[1],"cell_proliferation",Size}:new[]{Beams[1],Splits[1],"cell_proliferation"});
                    Call(attack,"RangedAttack");
                    if(initiallyLarge)inv.RemoveItem(Size);else Acquire(Size);
                    var center=Enemy(Origin+Vector3.forward*2);var edge=SideTarget(1.05f);var far=Enemy(Origin+Vector3.forward*9.75f);
                    // Retire each fixture collider once the beam reaches it, to inspect the new children in flight.
                    foreach(var recipient in new[]{center,edge,far})
                        recipient.DamageAccepted+=e=>e.GetComponent<Collider>().enabled=false;
                    var source=effects.GetItemHealthEffectSource("cell_proliferation","beam");
                    var probe=new Gate();var sideProbe=new Gate();var farProbe=new Gate();
                    using(center.BindDamageGate(probe))using(edge.BindDamageGate(sideProbe))using(far.BindDamageGate(farProbe))
                    {
                        int deadline=Time.frameCount+65;
                        while(probe.Ticks(source)==0 && Time.frameCount<deadline)yield return null;
                        Check(probe.Ticks(source)==1,"reserved attack fires once");
                        var line=UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None)
                            .Single(l=>l.enabled && l.GetComponent("PlayerBeamVisual")!=null);
                        BeamLine(line,(initiallyLarge?2.32f:1.6f)*1.15f,initiallyLarge?10:8);
                        Check(sideProbe.Ticks(source)==(initiallyLarge?1:0) && farProbe.Ticks(source)==(initiallyLarge?1:0),"reserved geometry governs real hits");
                        var children=Shots(Projectile.SpawnKind.SplitChild);Check(children.Length==2,"one reserved split pair");
                        foreach(var child in children) Dimension(child,(initiallyLarge?1.45f:1)*1.3f,(initiallyLarge?10:8)*.65f);
                    }
                    yield return new WaitForSeconds(.25f);report.reservedBeamCases++;
                }
            }
            finally
            {
                Set(effects,"cellProliferationChance",chance);Set(attack,"firePoint",muzzle);Set(attack,"projectileSpawnOffset",offset);
                Set(attack,"projectileSpawnHeight",height);Set(attack,"projectileSpawnExtraHeight",extra);Set(attack,"beamHeightOffset",lift);
                UnityEngine.Object.Destroy(fixture);
            }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);Reset();Ownership();
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,100);
            Volleys();Split();
            Time.captureDeltaTime=.07f;
            var turn=Return();while(turn.MoveNext())yield return turn.Current;
            Time.captureDeltaTime=1f/60;
            var beams=BeamsAndReservations();while(beams.MoveNext())yield return beams.Current;
            Reset();
        }
    }
}
