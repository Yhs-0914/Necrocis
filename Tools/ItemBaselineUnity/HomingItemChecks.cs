using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class HomingItemChecks
    {
        private const string Id = "homing_cell";
        private static readonly Vector3 Z=Vector3.forward, X=Vector3.right;
        private static Report report;
        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores, splitTiers, beamTiers, penetrationTiers, reflectionTiers, coreLoadouts;
        }
        public static void Run()
        {
            report=new Report();
            HubItemPlayMode.Run("homing",report,Cases);
        }
        private static Projectile Launch(Vector3 heading) => Shot(Origin,heading,100);
        private static Vector3 Heading(Projectile p) => Get<Vector3>(p,"moveDirection");
        private static void Aim(Projectile p, Vector3 expected, string label, float dt=1f)
        {
            Call(p,"ApplyHoming",dt);
            Check(Vector3.Distance(Heading(p),expected.normalized)<.0003f,label+" dir="+Heading(p));
        }
        private static void BeamAim(Vector3 expected,string label,float range=8)
            => Check(Vector3.Distance(effects.ResolveBeamDirection(Origin,Z,range),expected.normalized)<.0003f,label);
        private static void Move(EnemyController e,Vector3 delta)
        {
            e.transform.position=Origin+delta;
            Physics.SyncTransforms();
        }
        private static void ProjectileRules()
        {
            Reset(Id);
            Equal(8,effects.GetHomingSearchRadius(),"8 m projectile radius");
            Equal(7,effects.GetHomingTurnRate(),"original turn coefficient");
            var p=Launch(Z); var target=Enemy(Origin+X*8);
            Aim(p,X,"8 m boundary included");
            Move(target,X*8.01f);Set(p,"moveDirection",Z);
            Aim(p,Z,"outside radius coasts");
            Move(target,X*5+Vector3.up*15);Aim(p,X,"range uses horizontal distance");
            Move(target,-Z*4);Set(p,"moveDirection",Z);
            Call(p,"ApplyHoming",.05f);
            Equal(0,Heading(p).y,"180-degree turn stays horizontal");
            Equal(63,Vector3.Angle(Z,Heading(p)),"7 per second interpolation on a 180-degree turn");
            Move(target,X*4);Set(p,"moveDirection",Z);
            Aim(p,Quaternion.Euler(0,31.5f,0)*Z,"7 per second interpolation on a 90-degree turn",.05f);
            var other=Enemy(Origin+Z*6);
            target.Stats.ApplyDamage(10000);
            Aim(p,Z,"dead target is replaced");
            Move(other,X*9); Set(p,"moveDirection",-Z);
            Aim(p,-Z,"no surviving in-range target retains heading");
            Move(other,X*2);Aim(p,X,"target entering range reacquired");
            other.gameObject.SetActive(false);Set(p,"moveDirection",Z);
            Aim(p,Z,"inactive target ignored");
        }

        private static void TieBreaks()
        {
            Reset(Id);
            var older=Enemy(Origin+new Vector3(3,0,4));
            var newer=Enemy(Origin+Z*5);
            var p=Launch(Z);
            Aim(p,Z,"equal range favors closer aim even for a newer enemy");
            BeamAim(Z,"beam shares angle tie-breaker");
            Move(newer,new Vector3(-3,0,4)); Set(p,"moveDirection",Z);
            Aim(p,new Vector3(3,0,4),"equal range and angle prefer earlier logical life");
            BeamAim(new Vector3(3,0,4),"beam selects same earlier life");
            Move(older,new Vector3(-3,0,4));Move(newer,new Vector3(3,0,4));Set(p,"moveDirection",Z);
            Aim(p,new Vector3(-3,0,4),"tie is independent of left or right");
            BeamAim(new Vector3(-3,0,4),"mirrored tie for beam");
            Move(newer,Z*4.99f);Set(p,"moveDirection",-X);
            Aim(p,Z,"strictly nearer wins before angular preference");
        }

        private static void Occlusion()
        {
            Reset(Id);
            Enemy(Origin+Z*3);
            var side=Enemy(Origin+new Vector3(4,0,4));
            var wall=Wall(Origin+Z*1.6f,new Vector3(.45f,3,.25f));
            var p=Launch(Z);var alt=side.transform.position-Origin;
            Aim(p,alt,"solid wall excludes nearer target");
            BeamAim(alt,"beam chooses visible alternative at cone edge");
            side.gameObject.SetActive(false);Set(p,"moveDirection",X);
            Aim(p,X,"all hidden: projectile coasts");
            BeamAim(Z,"all hidden: beam keeps input direction");
            Set(p,"moveDirection",X);wall.isTrigger=true;Physics.SyncTransforms();
            Aim(p,Z,"trigger is not a wall");
            wall.isTrigger=false;
            wall.transform.position=Origin;Physics.SyncTransforms();Set(p,"moveDirection",X);
            Aim(p,X,"query from inside a wall cannot see through it");
            wall.gameObject.SetActive(false);Set(p,"moveDirection",X);
            Aim(p,Z,"uncovered target is acquired next query");

            Reset(Id);var obj=new GameObject("Homing walkability test");var grid=obj.AddComponent<ReflectionGridFixture>();
            var active=typeof(BiomeManager).GetProperty("Active",BindingFlags.Public|BindingFlags.Static);
            var old=BiomeManager.Active;
            try
            {
                active.SetValue(null,grid);
                var src=Origin+new Vector3(.5f,0,.5f);
                grid.AddRuntimeBlockedCells(new[]{new Vector2Int(120,122)});
                Enemy(src+Z*4);
                p=Shot(src,X,100);
                Aim(p,X,"blocked biome tile hides target without physical wall");
                var expected=Quaternion.Euler(0,10,0)*Z;
                Check(Vector3.Distance(effects.ResolveBeamDirection(src,expected,8),expected)<.0001f,"beam shares blocked-grid rule");
            }
            finally{active.SetValue(null,old); UnityEngine.Object.Destroy(obj);}
        }

        private static void OwnershipAndPool()
        {
            Reset();Enemy(Origin+X*4);var before=Launch(Z);
            Acquire(Id);var after=Launch(Z);
            Aim(before,Z,"acquiring cannot retrofit airborne ordinary shot");Aim(after,X,"following shot homes");
            Check(!inv.TryAcquireItem(Id,out _),"045 is independent and nonrepeatable");
            Check(inv.RemoveItem(Id),"remove only homing item");
            Set(after,"moveDirection",Z);Aim(after,X,"after removing last item, already-launched shot keeps homing");
            var plain=Launch(Z);Aim(plain,Z,"next shot loses homing");
            after.gameObject.SetActive(false);after.gameObject.SetActive(true);
            after.Launch(Z,100,(LayerMask)(~0),60,effects);
            Aim(after,Z,"reused pooled component forgets previous homing");
            foreach(var sibling in new[]{"double_core","triple_core","piercing_mucus","beam_organ","split_tissue","vascular_reflection","reflux_organ"})
            foreach(var order in Orders(new[]{Id,sibling}))
            {
                Reset(order);
                Check(inv.ItemCount==2 && effects.HasHomingCell,"both effects owned "+string.Join("/",order));
                var shot=Launch(Z);Enemy(Origin+X*4);
                Aim(shot,X,"actual homing independent of acquisition order");
                Check(inv.RemoveItem(sibling) && effects.HasHomingCell,"removing sibling preserves 045");
                report.acquisitionOrders++;
            }
        }

        private static void Combinations()
        {
            foreach(var id in Piercing)
            {
                Reset(Id,id);var shot=Launch(Z);var first=Enemy(Origin+Z*2);var next=Enemy(Origin+X*3);
                Hit(shot,first);shot.transform.position=Origin+Z*1.9f;
                Aim(shot,next.transform.position-shot.transform.position,"penetration ignores already hit target "+id);
                Hit(shot,next);Equal(id==Piercing[2]?910:925,next.Stats.CurrentHealth,"second target falloff");
                report.penetrationTiers++;
            }
            foreach(var id in Splits)
            {
                Reset(Id,id);var shot=Launch(Z);var first=Enemy(Origin+Z*2);Enemy(Origin+X*4);
                Hit(shot,first);
                var children=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                    .Where(x=>Get<Projectile.SpawnKind>(x,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                Check(children.Length==2,"spawned split pair "+id);
                foreach(var child in children)
                {
                    var heading=Heading(child);child.transform.position=Origin;
                    Call(child,"Update");
                    Check(Vector3.Distance(Heading(child),heading)<.0001f && Get<float>(child,"homingRadius")==0,"split child stays straight");
                }
                report.splitTiers++;
            }
            foreach(var id in Walls)
            {
                Reset(Id,id);var p=Launch(Z);Wall(Origin+Z*2,new Vector3(6,5,.2f));
                Enemy(Origin+Z*4);var visible=Enemy(Origin+new Vector3(1,0,-3));
                Travel(p,2.2f);
                Check(Heading(p).z<-.99f,"wall changes heading on collision "+id);
                var wanted=visible.transform.position-p.transform.position;
                Aim(p,wanted,"next homing step reacquires visible target after bounce "+id);
                report.reflectionTiers++;
            }
            Reset(Id,"reflux_organ","piercing_mucus","vascular_reflection");
            var returning=Launch(Z);Enemy(Origin+X*2);
            var old=player.transform.position;player.transform.position=Origin-Z*7;
            try
            {
                Aim(returning,X,"outbound boomerang homes");
                Set(returning,"traveledDistance",effects.GetBoomerangReturnDistance(60));
                Call(returning,"Update");
                Check(Get<bool>(returning,"returning") && Heading(returning).z<-.999f,"return to owner takes precedence over target");
                Call(returning,"Update");
                Check(Heading(returning).z<-.999f,"return continues toward owner");
            }finally{player.transform.position=old;}
        }

        private static void VolleyAndBeams()
        {
            var body=player.transform.position;
            var prev=Get<Transform>(attack,"firePoint");
            var point=new GameObject("Homing beam test origin");
            point.transform.position=Origin;
            float range=Get<float>(attack,"projectileRange"),offset=Get<float>(attack,"projectileSpawnOffset");
            float height=Get<float>(attack,"projectileSpawnHeight"),extra=Get<float>(attack,"projectileSpawnExtraHeight"),beamHeight=Get<float>(attack,"beamHeightOffset");
            try
            {
                player.transform.position=Origin;Set(player,"lastMoveDirection",Z); Set(player,"movement",Vector3.zero);
                Set(attack,"firePoint",point.transform);Set(attack,"projectileRange",12f);
                Set(attack,"projectileSpawnOffset",0f);Set(attack,"projectileSpawnHeight",0f);Set(attack,"projectileSpawnExtraHeight",0f);Set(attack,"beamHeightOffset",.75f);
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,100);
                foreach(var ids in new[]{new[]{"double_core"},new[]{"triple_core"},new[]{"double_core","triple_core"}})
                {
                    Reset(ids.Concat(new[]{Id}).ToArray());Call(attack,"RangedAttack");
                    var shots=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
                    Check(shots.Length==(ids.Length==2?4:ids[0]=="double_core"?2:3),"correct multi-core count with homing");
                    // Put each launched bullet in its own lane; each must use its own current position for selection.
                    for(int i=0;i<shots.Length;i++)
                    {
                        var start=Origin+X*(i*18);shots[i].transform.position=start;
                        Enemy(start+(i%2==0?X:-X)*3);
                    }
                    for(int i=0;i<shots.Length;i++) Aim(shots[i],i%2==0?X:-X,"independent selection per core projectile");
                    report.coreLoadouts++;
                }
                foreach(var id in Beams)
                {
                    Reset(Id,id);
                    var edge=Enemy(Origin+new Vector3(4,0,4));var outside=Enemy(Origin+Quaternion.Euler(0,46,0)*Z*3);
                    BeamAim(new Vector3(1,0,1),"45 degrees included and 46 degrees excluded");
                    Move(edge,Quaternion.Euler(0,30,0)*Z*9);
                    BeamAim(Quaternion.Euler(0,30,0)*Z,"beam uses its own range, beyond projectile 8m",12);
                    Move(edge,Quaternion.Euler(0,30,0)*Z*13);BeamAim(Z,"out of beam range",12);
                    Move(outside,new Vector3(2,0,6));Enemy(Origin+new Vector3(-1,0,-1));
                    var probe=new Gate();
                    using(outside.BindDamageGate(probe))
                    {
                        Call(attack,"StopSustainedBeam",false);Set(attack,"lastAttackTime",float.NegativeInfinity);
                        Call(attack,"TickSustainedBeam",Time.timeAsDouble,.75f);
                        Check(probe.Hits.Count==1,"sustained pulse actually hits aim target "+id);
                        var lines=((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().ToArray();
                        var line=lines.Single().GetComponent<LineRenderer>();
                        var dir=(HubCombatFixture.BeamSegment(line)).normalized;
                        Check(Vector3.Distance(dir,new Vector3(2,0,6).normalized)<.0003f,"rendered line follows damage direction");
                        Equal(id==Beams[0]?20:id==Beams[1]?25:30,probe.Hits[0].damage,"beam damage coefficient");
                        Call(attack,"StopSustainedBeam",false);
                    }
                    Reset(Id,id);
                    var killed=Enemy(Origin+new Vector3(-2,0,4));
                    killed.Stats.SetCurrentHealth(1);
                    Enemy(Origin+new Vector3(3,0,6));
                    Call(attack,"StopSustainedBeam",false);Set(attack,"lastAttackTime",float.NegativeInfinity);
                    double now=Time.timeAsDouble;
                    Call(attack,"TickSustainedBeam",now,.75f);
                    var pulseLines=((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>();
                    var drawn=pulseLines.Single().GetComponent<LineRenderer>();
                    Vector3 Drawn() => (HubCombatFixture.BeamSegment(drawn)).normalized;
                    Check(killed.IsDead && Vector3.Distance(Drawn(),new Vector3(-2,0,4).normalized)<.0003f,"lethal homing pulse drawn toward the target it hit");
                    Call(attack,"TickSustainedBeam",now+.01,.75f);
                    Check(Vector3.Distance(Drawn(),new Vector3(3,0,6).normalized)<.0003f,"between pulses channel tracks the remaining target");
                    Call(attack,"StopSustainedBeam",false);
                    Reset(Id,id);
                    var hidden=Enemy(Origin+Z*5+X*.5f);
                    Wall(Origin+Z*2,new Vector3(3,4,1));
                    Call(attack,"RangedAttack");
                    Check(hidden.Stats.CurrentHealth<1000,"wall excludes aim assistance, existing straight-line beam hit still resolves");
                    report.beamTiers++;
                }
            }
            finally
            {
                Call(attack,"StopSustainedBeam",false);player.transform.position=body;Set(attack,"firePoint",prev);
                Set(attack,"projectileRange",range);Set(attack,"projectileSpawnOffset",offset);
                Set(attack,"projectileSpawnHeight",height);Set(attack,"projectileSpawnExtraHeight",extra);Set(attack,"beamHeightOffset",beamHeight);
                UnityEngine.Object.Destroy(point);
            }
        }

        private static void DiskRestores()
        {
            foreach(var order in new[]{new[]{Id},new[]{Id,"piercing_mucus","double_core"},new[]{"double_core","piercing_mucus",Id},new[]{"double_core"}})
            {
                Reset(order);var owned=inv.AcquiredItems.Select(i=>i.ItemId).ToArray();
                Check(SaveService.TrySaveActiveRun(out var error),"write real save "+error);
                if(!inv.ContainsItem(Id))Acquire(Id);
                var old=Launch(Z);
                inv.ClearAllItems();
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error)&&SaveService.TryRestorePendingSession(out _,out error),"continue real Normal slot "+error);
                Check(!old.gameObject.activeSelf && inv.AcquiredItems.Select(i=>i.ItemId).SequenceEqual(owned),"no previous homing flight or duplicate inventory");
                Enemy(Origin+X*3);var fresh=Launch(Z);
                Aim(fresh,order.Contains(Id)?X:Z,"first shot after restore "+string.Join("/",order));
                report.diskRestores++;
            }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);yield return null;
            ProjectileRules(); TieBreaks(); Occlusion(); OwnershipAndPool(); Combinations(); VolleyAndBeams(); DiskRestores();
            Reset();
        }
    }
}
