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
    public static class RangedPowerItemChecks
    {
        private const string Size="hypertrophy_cell", Repeat="cell_proliferation", Back="laryngeal_nerve";
        private const string Core="unstable_core", Eye="mutant_eye", Flow="rampage_bloodflow", Blast="explosive_blood_cell";
        [Serializable] private class Report : HubItemReport { public int facings, restorations, reservationCases; }
        private static Report report;
        public static void Run(){report=new Report();HubItemPlayMode.Run("powerItem",report,Cases);}
        private static void Start(float power,params string[] items)
        {
            Call(attack,"StopSustainedBeam",false);Reset(items);player.FaceDirection(PlayerController.Direction.Right);
            Power(power);
        }
        private static void Power(float p)=>player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,p);
        private static void Fire(){Physics.SyncTransforms();Call(attack,"RangedAttack");}
        private static Projectile[] Shots()=>UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void ClearShots(){foreach(var p in Shots())p.gameObject.SetActive(false);}
        private static void Dimensions(Projectile p,float scale,float range,string why)
        {
            Equal(scale,Get<float>(p,"launchSize"),why+" size");
            Equal(.58f*scale,(float)Call(p,"GetScaledHitCheckRadius"),why+" real horizontal radius");
            Equal(range,Get<float>(p,"pulseRangeBudget"),why+" range");
        }
        private static void SetCore(float value)
        {
            var clock=Get<object>(Get<object>(effects,"timed"),"unstableCore");
            Call(clock,"Acquire",Time.timeAsDouble,.7f,1.5f,5f,new SavedItemStateData{itemId=Core,hasUnstableCoreRoll=true,
                unstableCoreMultiplier=value,unstableCoreSecondsRemaining=4.8});
        }
        private static Vector3 Mouth()
        {
            var method=typeof(RangedMuzzleSockets).GetMethod("TryGetWorldPosition",BindingFlags.NonPublic|BindingFlags.Static);
            var args=new object[]{Get<SpriteRenderer>(player,"spriteRenderer"),Vector3.zero};
            Check((bool)method.Invoke(null,args),"authored socket exists");return (Vector3)args[1];
        }
        private static LineRenderer[] Lines()=>((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().Select(c=>c.GetComponent<LineRenderer>()).ToArray();
        private static void Pulse(){Set(attack,"lastAttackTime",float.NegativeInfinity);Call(attack,"TickSustainedBeam",Time.timeAsDouble,.75f);}
        private static void Volleys()
        {
            foreach(var p in new[]{0,1,5,10,16,100})
            {
                Start(p);Fire();float m=p==0?.98f:p==1?1:p==5?1.08f:p==10?1.18f:1.30f;
                Dimensions(Shots().Single(),m,8,"ordinary W "+p);
            }
            foreach(bool reverse in new[]{false,true})
            {
                var ids=new[]{Size,"double_core","triple_core",Back,Splits[1],Blast};
                Start(10,reverse?ids.Reverse().ToArray():ids);Fire();
                var parents=Shots();Check(parents.Length==5,"four forward and one rear");
                foreach(var p in parents)Dimensions(p,1.711f,10,"full stack on every projectile");
                var front=parents.First(p=>!Get<HealthEffectSource>(p,"damageSource").EffectId.Contains(Back));
                Equal(3.5f,Get<float>(front,"damage"),"damage 70% then 50%, no shrink");
                Power(1);inv.RemoveItem(Size);
                Dimensions(front,1.711f,10,"original keeps launch settings");
                Hit(front,Enemy(Origin+Vector3.right*4));
                var children=Shots().Where(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                Check(children.Length==2,"split child pair");
                foreach(var child in children)Dimensions(child,1.711f,6.5f,"split inherits once even after removal");
                ClearShots();Fire();foreach(var p in Shots())Dimensions(p,1,8,"next volley / pooled object reset");
            }
            Start(10,Eye,Flow,Core);
            var flow=Get<object>(Get<object>(effects,"timed"),"rampage");Call(flow,"Advance",true,24d,8f,4f,3);
            SetCore(.7f);Fire();Dimensions(Shots().Single(),1+.02f*(13.25f*.7f-1),8,"053+055 before 057");
            ClearShots();SetCore(1.5f);Fire();Dimensions(Shots().Single(),1.30f,8,"057 high roll capped");
        }
        private static EnemyController Tiny(Vector3 center)
        {
            var e=Enemy(center);var box=e.GetComponent<BoxCollider>();box.center=Vector3.zero;box.size=Vector3.one*.1f;Physics.SyncTransforms();return e;
        }
        private static void HitEdges()
        {
            foreach(bool large in new[]{false,true})
            {
                Start(10,large?new[]{Size}:Array.Empty<string>());Fire();var p=Shots().Single();float radius=large?.99238f:.6844f;
                var center=p.transform.position;
                var outside=Tiny(center+Vector3.forward*(radius+.05f+.013f));var inside=Tiny(center+Vector3.forward*(radius+.05f-.013f));
                var outGate=new Gate();var inGate=new Gate();
                using(outside.BindDamageGate(outGate))using(inside.BindDamageGate(inGate))Call(p,"TryDetectHitByOverlap");
                Check(outGate.Hits.Count==0 && inGate.Hits.Count==1,"real projectile edge at "+radius);
                inside.gameObject.SetActive(false);outside.gameObject.SetActive(false);
            }
            foreach(string beam in Beams)
            foreach(bool large in new[]{false,true})
            {
                Start(10,large?new[]{beam,Size}:new[]{beam});
                Call(player,"UpdateBeamChannelPose");
                Vector3 mouth=Mouth();float radius=.872f*(large?1.45f:1);float reach=large?10:8;
                Vector3 x=Vector3.right,z=Vector3.forward;
                var offsets=new[]{x*.1f,x*4+z*(radius+.05f-.015f),x*4-z*(radius+.05f+.015f),
                    x*(reach+radius+.05f-.015f),x*(reach+radius+.05f+.015f),-x*(radius+.05f+.015f)};
                var gates=offsets.Select(v=>new Gate()).ToArray();var bindings=new List<IDisposable>();
                try
                {
                    for(int j=0;j<offsets.Length;j++)bindings.Add(Tiny(mouth+offsets[j]).BindDamageGate(gates[j]));
                    Pulse();var line=Lines().Single();
                    Check(Vector3.Distance(line.GetPosition(0),mouth)<.0002f && Vector3.Distance(line.GetPosition(1),mouth+x*reach)<.0002f,"physical segment from mouth");
                    Check(gates.Select(g=>g.Hits.Count).SequenceEqual(new[]{1,1,0,1,0,0}),"near mouth, side edge, range end and behind mouth");
                }
                finally{foreach(var b in bindings)b.Dispose();}
            }
        }
        private static void Channel()
        {
            foreach(PlayerController.Direction face in Enum.GetValues(typeof(PlayerController.Direction)))
            {
                Start(16,Beams[1],"double_core","triple_core",Back);
                player.FaceDirection(face);Pulse();var lines=Lines();Vector3 mouth=Mouth();
                Check(lines.Length==5,"native beam fan plus rear");
                foreach(var line in lines.Take(4))
                {
                    Check(Vector3.Distance(mouth,line.GetPosition(0))<.0003f && line.positionCount==2,"forward origin follows "+face);
                    Check(line.GetComponentsInChildren<LineRenderer>(true).Length==1,"no bridge child");
                    Equal(1.84f,line.startWidth,"full mouth diameter");
                    Equal(8,BeamSegment(line).magnitude,"actual forward length");
                }
                Check(Vector3.Distance(mouth,lines.Last().GetPosition(0))>.03f,"rear stays on rear emitter");
                report.facings++;
            }

            Start(10,"homing_cell",Beams[1],Back);
            Call(player,"UpdateBeamChannelPose");Vector3 socket=Mouth();
            var expected=Quaternion.Euler(0,35,0)*Vector3.right;
            var guided=Tiny(socket+expected*5);var guideHits=new Gate();
            using(guided.BindDamageGate(guideHits))Pulse();
            Check(guideHits.Hits.Count==1 && Vector3.Angle(BeamSegment(Lines()[0]),expected)<.05f,"target and guided axis measured from the socket");
            Check(Vector3.Angle(BeamSegment(Lines()[1]),-expected)<.05f,"rear remains opposite guided axis");
            Start(10,Core,Beams[1]);SetCore(.7f);Pulse();var line0=Lines().Single();
            Equal(1.6f*1.06f,line0.endWidth,"low 057 beam");
            SetCore(1.5f);Call(attack,"RefreshSustainedBeamVisuals");
            Equal(1.6f*1.06f,line0.endWidth,"retain width until pulse");
            Call(attack,"TickSustainedBeam",Time.timeAsDouble+.251d,.75f);
            Equal(1.6f*1.14f,line0.endWidth,"high 057 next pulse");
            Call(attack,"StopSustainedBeam",false);Check(!line0.gameObject.activeSelf,"release clears beam");
        }
        private static IEnumerator Copies()
        {
            float chance=Get<float>(effects,"cellProliferationChance");Set(effects,"cellProliferationChance",1f);
            try
            {
                foreach(bool beam in new[]{false,true})
                foreach(bool large in new[]{false,true})
                {
                    Start(10,Repeat,Splits[0]);if(beam)Acquire(Beams[1]);if(large)Acquire(Size);
                    Fire();ClearShots();
                    Vector3 mouth=Mouth(), local=player.transform.InverseTransformPoint(mouth);
                    if(large)inv.RemoveItem(Size);else Acquire(Size);
                    Power(100);inv.RemoveItem(Repeat);
                    player.FaceDirection(PlayerController.Direction.Left);
                    var target=beam?Tiny(player.transform.TransformPoint(local)+Vector3.right*4):null;var gate=new Gate();
                    if(beam)target.DamageAccepted+=e=>e.GetComponent<Collider>().enabled=false;
                    using(target?.BindDamageGate(gate))yield return new WaitForSeconds(.54f);
                    if(beam)
                    {
                        var line=UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Single(l=>l.GetComponent("PlayerBeamVisual")!=null);
                        Equal(1.6f*1.09f*(large?1.45f:1),line.endWidth,"reserved beam snapshots both width factors");
                        Check(Vector3.Distance(line.GetPosition(0),player.transform.TransformPoint(local))<.0003f,"reserved mouth pose under original W facing");
                        Check(gate.Hits.Count==1,"reserved line hits along original axis");
                        var split=Shots().Where(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                        Check(split.Length==2,"reserved beam splits");
                        foreach(var p in split)Dimensions(p,1.18f*(large?1.45f:1),(large?10:8)*.65f,"beam children use reserved projectile growth once");
                    }
                    else
                    {
                        var p=Shots().Single();Dimensions(p,1.18f*(large?1:1.45f),large?8:10,"reserved W keeps power, reads 046 at execution");
                        Equal(7,Get<float>(p,"damage"),"reserved W damage retained");
                    }
                    report.reservationCases++;
                }
            }
            finally{Set(effects,"cellProliferationChance",chance);}
        }
        private static void Restore()
        {
            foreach(var ids in new[]{new[]{Size,Eye},new[]{Eye,Size},new[]{Core,Size},Array.Empty<string>()})
            {
                Start(10,ids);if(ids.Contains(Core))SetCore(.7f);
                Check(SaveService.TrySaveActiveRun(out var why),"write Normal slot "+why);
                Fire();var stale=Shots().Single();inv.ClearAllItems();Power(100);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out why)&&SaveService.TryRestorePendingSession(out _,out why),"load Normal slot "+why);
                Check(!stale.gameObject.activeSelf && inv.AcquiredItems.Select(i=>i.ItemId).SequenceEqual(ids),"stale flight cleared and item order restored");
                Power(10);Fire();float factor=ids.Contains(Eye)?1.23f:ids.Contains(Core)?1.12f:1.18f;
                Dimensions(Shots().Single(),factor*(ids.Contains(Size)?1.45f:1),ids.Contains(Size)?10:8,"new shot computes fresh scale");
                report.restorations++;
            }
            Start(1,"dense_muscle",Size);
            Equal(2,player.Stats.AttackPower,"native base plus owned +1 attack power");
            Check(SaveService.TrySaveActiveRun(out var error),"write earned attack power to Normal "+error);
            inv.ClearAllItems();SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out error)&&SaveService.TryRestorePendingSession(out _,out error),"continue earned stats "+error);
            Equal(2,player.Stats.AttackPower,"actual restored attack stat");
            Fire();Dimensions(Shots().Single(),1.02f*1.45f,10,"restored stat and 046 with no stat override");
            report.restorations++;
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);yield return null;
            var savePosition=owner.transform.position;
            try
            {
                player.SpawnAt(Origin);Volleys();HitEdges();Channel();
                var copies=Copies();while(copies.MoveNext())yield return copies.Current;
                Restore();
            }
            finally {Reset();owner.SpawnAt(savePosition);}
        }
    }
}
