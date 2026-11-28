using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class ProliferationItemChecks
    {
        private const string Cell="cell_proliferation", Rear="laryngeal_nerve", Blast="explosive_blood_cell";
        private static Report report;
        [Serializable] private sealed class Report : HubItemReport
        {
            public int probabilityDraws, successes, nativeVolleys, acquisitionOrders, diskRestores;
            public List<string> transitions = new List<string>();
        }
        public static void Run()
        {
            report=new Report();
            HubItemPlayMode.Run("proliferationItem",report,Cases);
        }
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void ClearShots(){foreach(var p in Shots())p.gameObject.SetActive(false);}
        private static void Power(float power=100)=>player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,power);
        private static void Fire(){Physics.SyncTransforms();Call(attack,"RangedAttack");}
        private static bool Repeat(HealthEffectSource s)=>s.EffectId.Contains(Cell);
        private static bool RearShot(Projectile p)=>Get<HealthEffectSource>(p,"damageSource").EffectId.Contains(Rear);
        private static void Observed(Gate g,string label,params float[] amounts)
        {
            Check(g.Hits.Count==amounts.Length,label+" hits "+g.Hits.Count);
            for(int i=0;i<amounts.Length;i++)Equal(amounts[i],g.Hits[i].damage,label+" hit "+i);
        }

        private static void Probability()
        {
            Reset(Cell);
            Equal(.25f,Get<float>(effects,"cellProliferationChance"),"actual Hub 25% chance");
            Equal(.7f,effects.CellProliferationDamageMultiplier,"actual Hub 70% damage");
            Equal(.5f,Get<float>(attack,"cellProliferationDelay"),"actual Hub half-second delay");
            Check(!inv.TryAcquireItem(Cell,out _),"duplicate 050 rejected");
            UnityEngine.Random.InitState(50383);
            var state=UnityEngine.Random.state;
            var expected=new bool[8192];
            for(int i=0;i<expected.Length;i++)expected[i]=UnityEngine.Random.value<.25f;
            UnityEngine.Random.state=state;
            var observed=new bool[expected.Length];
            for(int i=0;i<observed.Length;i++)observed[i]=effects.RollCellProliferation();
            Check(expected.SequenceEqual(observed),"rolls match native random draws against 25% threshold");
            report.probabilityDraws=observed.Length;report.successes=observed.Count(b=>b);
            Set(effects,"cellProliferationChance",0f);
            Check(!Enumerable.Range(0,100).Any(_=>effects.RollCellProliferation()),"zero never reserves");
            Set(effects,"cellProliferationChance",1f);
            Check(Enumerable.Range(0,100).All(_=>effects.RollCellProliferation()),"one always reserves with item");
            inv.RemoveItem(Cell);
            Check(!effects.RollCellProliferation(),"removed item never reserves");
        }

        private static IEnumerator SeededVolleys()
        {
            Set(effects,"cellProliferationChance",.25f);
            int accepted=0;
            for(int seed=1;seed<=32;seed++)
            {
                Reset(Cell,"double_core","triple_core",Rear);
                UnityEngine.Random.InitState(seed*731);
                var initial=UnityEngine.Random.state;
                bool proc=UnityEngine.Random.value<.25f;
                UnityEngine.Random.state=initial;
                Fire();Check(Shots().Length==5,"original four forward plus one rear");
                ClearShots();
                yield return new WaitForSeconds(.54f);
                var shots=Shots();
                Check(shots.Length==(proc?5:0),"seed "+seed+" gives one decision for all five shots");
                Check(shots.All(p=>Repeat(Get<HealthEffectSource>(p,"damageSource"))),"delayed volleys carry 050 source");
                if(proc)accepted++;
                report.nativeVolleys++;
            }
            Check(accepted>0 && accepted<report.nativeVolleys,"observed both selected and unselected W volleys");
            report.transitions.Add("32 actual five-shot volleys at 25%, "+accepted+" repeats");
            Set(effects,"cellProliferationChance",1f);
        }

        private static IEnumerator Partners()
        {
            var partners=new[]{"double_core","triple_core",Rear,"homing_cell","hypertrophy_cell",Blast}
                .Concat(Piercing).Concat(Splits).Concat(Walls).Concat(Beams);
            foreach(string id in partners)
            foreach(var order in Orders(new[]{Cell,id}))
            {
                Reset(order);Power();player.FaceDirection(PlayerController.Direction.Up);
                Fire();ClearShots();
                bool beam=Beams.Contains(id);
                var a=Enemy(Origin+Vector3.forward*4);
                var b=Enemy(a.transform.position+Vector3.right*1.8f);
                var ga=new Gate();var gb=new Gate();
                using(a.BindDamageGate(ga)) using(b.BindDamageGate(gb))
                {
                    yield return new WaitForSeconds(.25f);
                    Check(Shots().Length==0 && ga.Hits.Count==0,"no repeat before deadline "+id);
                    yield return new WaitForSeconds(.29f);
                    if(beam)
                    {
                        float expected=id==Beams[0]?14:id==Beams[1]?17.5f:21;
                        Observed(ga,"actual delayed beam "+id,expected);
                        Check(Repeat(ga.Hits.Single().source),"050 delayed beam source");
                    }
                    else
                    {
                        int count=id=="triple_core"?3:id=="double_core" || id==Rear?2:1;
                        var shots=Shots();
                        Check(shots.Length==count && shots.All(p=>Repeat(Get<HealthEffectSource>(p,"damageSource"))),"exact 050 volley composition "+id);
                        var p=shots.First(projectile=>!RearShot(projectile));
                        float amount=id=="double_core"||id==Blast?49:id=="triple_core"?35:70;
                        if(id==Rear)Equal(52.5f,Get<float>(shots.Single(RearShot),"damage"),"repeat rear 75% of 70");
                        if(id=="hypertrophy_cell")
                        {
                            Equal(10,Get<float>(p,"pulseRangeBudget"),"repeat enlarged range");
                            Equal((.841f*1.3f),(float)Call(p,"GetScaledHitCheckRadius"),"repeat enlarged contact radius");
                        }
                        if(id=="homing_cell")
                        {
                            p.transform.position=a.transform.position+Vector3.left*2;
                            Call(p,"ApplyHoming",1f);
                            Check(Get<Vector3>(p,"moveDirection").x>.99f,"repeat tracks visible target");
                        }
                        if(Walls.Contains(id))
                        {
                            p.transform.position=Origin-Vector3.forward*10;
                            Wall(p.transform.position+Vector3.forward*2,new Vector3(4,5,.2f));
                            Travel(p,2.4f);
                            Check(Get<Vector3>(p,"moveDirection").z<0 && Get<int>(p,"remainingBounces")==new[]{0,2,3}[Array.IndexOf(Walls,id)],"repeat actually bounces");
                        }
                        Hit(p,a);Observed(ga,"repeat direct "+id,amount);
                        if(id==Blast)Observed(gb,"repeat also explodes",49);
                        if(Piercing.Contains(id))
                        {
                            Hit(p,b);
                            Observed(gb,"repeat pierces",id==Piercing[2]?63:52.5f);
                        }
                        if(Splits.Contains(id))
                        {
                            var children=Shots().Where(child=>Get<Projectile.SpawnKind>(child,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                            Check(children.Length==2,"one split pair per repeated original");
                            foreach(var child in children)Equal(70*new[]{.2f,.35f,.45f}[Array.IndexOf(Splits,id)],Get<float>(child,"damage"),"repeat child basis");
                        }
                    }
                    ClearShots();
                    yield return new WaitForSeconds(.56f);
                    Check(Shots().Length==0 && (!beam || ga.Hits.Count==1),"no repeat from a repeated attack or split child");
                }
                report.acquisitionOrders++;
            }
        }

        private static IEnumerator ChangeDuringDelay()
        {
            foreach(bool add in new[]{false,true})
            {
                var mods=new[]{"double_core","triple_core",Rear,"homing_cell","hypertrophy_cell",Piercing[2],Splits[1],Walls[2]};
                Reset(add?new[]{Cell,Blast}:mods.Concat(new[]{Cell}).ToArray());
                Power();player.FaceDirection(PlayerController.Direction.Up);
                Fire();ClearShots();
                inv.RemoveItem(Cell);
                if(add) {inv.RemoveItem(Blast);foreach(var id in mods)Acquire(id);}
                else {foreach(var id in mods)inv.RemoveItem(id);Acquire(Blast);}
                Power(200);player.FaceDirection(PlayerController.Direction.Right);
                yield return new WaitForSeconds(.53f);
                var shots=Shots();
                Check(shots.Length==(add?5:1),"reservation survives removal, reads current cores and rear");
                var p=shots.First(q=>!RearShot(q));
                float expected=add?24.5f:70;
                Equal(expected,Get<float>(p,"damage"),"reserved power and 049, current per-shot multiplier");
                Check(Get<Vector3>(p,"moveDirection").z>.90f,"reserved original facing");
                Check(Get<float>(p,"homingRadius")==(add?8:0) && Get<int>(p,"remainingBounces")== (add?4:0),"actual delayed homing and wall loadout");
                Equal(add?10:8,Get<float>(p,"pulseRangeBudget"),"delayed range uses current 046");
                var a=Enemy(Origin);var b=Enemy(Origin+Vector3.right);
                var side=new Gate();
                using(b.BindDamageGate(side))
                {
                    Hit(p,a);
                    if(add)Observed(side,"reserved blast survives removal despite changed composition",expected);
                    else Observed(side,"added blast cannot arm old reservation");
                }
                if(add)
                {
                    Check(Shots().Count(c=>Get<Projectile.SpawnKind>(c,"spawnKind")==Projectile.SpawnKind.SplitChild)==2,"acquired split applies to new repeat");
                    Check(p.gameObject.activeSelf,"acquired pierce applies to new repeat");
                }
                else Check(!p.gameObject.activeSelf && Shots().Length==0,"removed pierce and split no longer apply");
                ClearShots();Fire();ClearShots();
                yield return new WaitForSeconds(.56f);
                Check(Shots().Length==0,"next W cannot repeat after 050 removal");
            }
            Power();player.FaceDirection(PlayerController.Direction.Up);
        }

        private static IEnumerator LiveBallistics()
        {
            float low=Get<float>(effects,"unstableCellMinProjectileSpeedMultiplier");
            float high=Get<float>(effects,"unstableCellMaxProjectileSpeedMultiplier");
            try
            {
                Set(effects,"unstableCellMinProjectileSpeedMultiplier",.55f);
                Set(effects,"unstableCellMaxProjectileSpeedMultiplier",.55f);
                foreach(bool gain in new[]{true,false})
                {
                    Reset(gain?new[]{Cell}:new[]{Cell,"unstable_cell","mutant_eye"});
                    Power();player.FaceDirection(PlayerController.Direction.Up);
                    Fire();ClearShots();
                    if(gain){Acquire("unstable_cell");Acquire("mutant_eye");}
                    else {inv.RemoveItem("unstable_cell");inv.RemoveItem("mutant_eye");}
                    yield return new WaitForSeconds(.54f);
                    var shot=Shots().Single();
                    Equal(Get<float>(shot,"speed")*(gain?.55f:1f),Get<float>(shot,"currentSpeed"),"execution-time speed roll");
                    float angle=Vector3.Angle(Get<Vector3>(shot,"moveDirection"),Vector3.forward);
                    Check(gain ? angle>.001f && angle<=20.01f : angle<.001f,"execution-time accuracy angle "+angle);
                    var enemy=Enemy(Origin);var g=new Gate();
                    using(enemy.BindDamageGate(g))Hit(shot,enemy);
                    // Mutant Eye's flat +2.5 belongs to the initial base. The slow bullet's 1.3 belongs to the new shot.
                    Observed(g,"reserved base and execution-time per-projectile damage",gain?91:71.75f);
                }
            }
            finally
            {
                Set(effects,"unstableCellMinProjectileSpeedMultiplier",low);
                Set(effects,"unstableCellMaxProjectileSpeedMultiplier",high);
            }
        }

        private static IEnumerator PulseDecision()
        {
            foreach(bool initiallyOwned in new[]{true,false})
            {
                Reset(initiallyOwned?new[]{Beams[1],Cell,"double_core",Rear}:new[]{Beams[1],"double_core",Rear});
                var a=Enemy(Origin+Vector3.forward*3);var b=Enemy(Origin+Vector3.back*3);
                var direct=new Gate();var rear=new Gate();bool changed=false;
                direct.Callback=source=>{
                    if(changed)return;
                    changed=true;
                    if(initiallyOwned)inv.RemoveItem(Cell);else Acquire(Cell);
                };
                using(a.BindDamageGate(direct)) using(b.BindDamageGate(rear))
                {
                    Fire();Check(changed && direct.Hits.Count==2 && rear.Hits.Count==1,"one original pulse is two front lines plus a rear line");
                    yield return new WaitForSeconds(.56f);
                    Check(direct.Hits.Count(h=>Repeat(h.source))==(initiallyOwned?2:0) &&
                        rear.Hits.Count(h=>Repeat(h.source))==(initiallyOwned?1:0),"050 determination precedes first damage callback");
                    if(initiallyOwned)
                    {
                        foreach(var hit in direct.Hits.Where(h=>Repeat(h.source)))Equal(12.25f,hit.damage,"delayed forward line damage");
                        Equal(13.125f,rear.Hits.Single(h=>Repeat(h.source)).damage,"delayed rear line damage");
                    }
                    int count=direct.Hits.Count+rear.Hits.Count;
                    yield return new WaitForSeconds(.6f);
                    Check(direct.Hits.Count+rear.Hits.Count==count,"multi-line repeat never rolls again");
                }
            }
        }

        private static IEnumerator DiskAndLifecycle()
        {
            foreach(var ids in new[]{new[]{Cell},new[]{Cell,Rear},new[]{Rear,Cell},new[]{Cell,Beams[1]},new[]{Beams[1],Cell},new[]{Blast,Cell},new[]{Blast}})
            {
                Reset(ids);Power();player.FaceDirection(PlayerController.Direction.Up);
                // If a live reservation exists while saving, only persistent items should survive.
                Fire();
                Check(SaveService.TrySaveActiveRun(out var error),"write actual Normal save "+error);
                if(!inv.ContainsItem(Cell)){Acquire(Cell);Fire();}
                inv.ClearAllItems();SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"continue Normal from disk "+error);
                Check(inv.AcquiredItems.Select(i=>i.ItemId).SequenceEqual(ids),"inventory and acquisition order restored");
                var a=Enemy(Origin+Vector3.forward*4);var g=new Gate();bool beam=ids.Contains(Beams[1]), owns=ids.Contains(Cell);
                using(a.BindDamageGate(g))
                {
                    yield return new WaitForSeconds(.6f);
                    Check(Shots().Length==0 && g.Hits.Count==0,"previous session's live and queued attacks expired");
                    Power();player.FaceDirection(PlayerController.Direction.Up);Fire();ClearShots();
                    yield return new WaitForSeconds(.54f);
                    if(beam)
                    {
                        Observed(g,"restored beam followed by one repeat",25,17.5f);
                        Check(Repeat(g.Hits.Last().source),"restored delayed beam source");
                    }
                    else
                    {
                        var shots=Shots();
                        Check(shots.Length==(owns?(ids.Contains(Rear)?2:1):0),"restored 050 controls delayed count");
                        if(owns)
                        {
                            var p=shots.First(q=>!RearShot(q));Hit(p,a);
                            Observed(g,"real projectile damage after continue",ids.Contains(Blast)?49:70);
                        }
                    }
                }
                report.diskRestores++;
            }
            Reset(Cell);Power();Fire();ClearShots();attack.enabled=false;attack.enabled=true;
            yield return new WaitForSeconds(.6f);
            Check(Shots().Length==0,"disable and re-enable cancels original projectile reservation");
            Reset(Cell);Fire();ClearShots();
            var original=SceneManager.GetActiveScene();var temp=SceneManager.CreateScene("050 transition fixture");
            SceneManager.SetActiveScene(temp);SceneManager.SetActiveScene(original);
            yield return new WaitForSeconds(.6f);
            Check(Shots().Length==0,"leave and return before deadline cannot revive reservation");
            yield return SceneManager.UnloadSceneAsync(temp);
        }

        private static IEnumerator BeamRollsAndLifetimes()
        {
            Set(effects,"cellProliferationChance",.25f);
            int selected=0;
            for(int seed=1;seed<=16;seed++)
            {
                Reset(Cell,Beams[1],"double_core","triple_core",Rear);
                var a=Enemy(Origin+Vector3.forward*2);var b=Enemy(Origin+Vector3.back*3);
                var f=new Gate();var r=new Gate();
                using(a.BindDamageGate(f)) using(b.BindDamageGate(r))
                {
                    UnityEngine.Random.InitState(seed*593);
                    var state=UnityEngine.Random.state;bool proc=UnityEngine.Random.value<.25f;UnityEngine.Random.state=state;
                    Set(attack,"lastAttackTime",float.NegativeInfinity);Call(attack,"TickSustainedBeam",Time.timeAsDouble,.75f);
                    Call(attack,"StopSustainedBeam",false);
                    Check(f.Hits.Count==4 && r.Hits.Count==1,"actual sustained pulse has five independent lines");
                    yield return new WaitForSeconds(.55f);
                    Check(f.Hits.Count(h=>Repeat(h.source))==(proc?4:0) && r.Hits.Count(h=>Repeat(h.source))==(proc?1:0),
                        "one real 25% decision for five maintained lines including rear, seed "+seed);
                    if(proc)selected++;
                }
            }
            Check(selected>0 && selected<16,"selected and unselected beam pulses observed");
            report.transitions.Add("16 actual five-line beam pulses at 25%, "+selected+" repeats");
            Set(effects,"cellProliferationChance",1f);
            foreach(bool startedAsBeam in new[]{true,false})
            {
                Reset(startedAsBeam?new[]{Cell,Beams[1]}:new[]{Cell});Power();player.FaceDirection(PlayerController.Direction.Up);
                string type=startedAsBeam?"beam":"projectile";
                var old=effects.GetItemHealthEffectSource(Cell,type);
                Fire();ClearShots();inv.RemoveItem(Cell);
                if(startedAsBeam)inv.RemoveItem(Beams[1]);else Acquire(Beams[1]);
                Acquire(Cell);var next=effects.GetItemHealthEffectSource(Cell,type);
                Check(old!=next,"reacquisition creates a new source");
                var a=Enemy(Origin+Vector3.forward*4);var g=new Gate();
                using(a.BindDamageGate(g))
                {
                    yield return new WaitForSeconds(.54f);
                    if(!startedAsBeam)Hit(Shots().Single(),a);
                    else Check(Shots().Length==0,"reserved beam stayed a beam");
                    Observed(g,"original attack form survives equipment swap",startedAsBeam?17.5f:70);
                    Check(g.Hits.Single().source==old,"reservation retains previous acquisition source");
                }
            }
            Reset(Cell);Fire();ClearShots();
            float speed=Time.timeScale;
            try
            {
                Time.timeScale=0;
                yield return new WaitForSecondsRealtime(.55f);
                Check(Shots().Length==0,"paused gameplay does not consume reservation time");
            }
            finally { Time.timeScale=speed; }
            yield return new WaitForSeconds(.54f);
            Check(Shots().Length==1,"unpause resolves reservation exactly once");
            Reset(Beams[1],Cell,"double_core",Rear);
            Check(SaveService.TrySaveActiveRun(out var error),"save a real held loadout "+error);
            var target=Enemy(Origin+Vector3.forward*3);var back=Enemy(Origin+Vector3.back*3);
            bool restored=false;
            target.DamageAccepted += recipient=>{
                if(restored)return;
                restored=true;
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),"restore during first channel hit "+why);
            };
            Set(attack,"lastAttackTime",float.NegativeInfinity);
            Call(attack,"TickSustainedBeam",Time.timeAsDouble,.75f);
            float hp=target.Stats.CurrentHealth;
            yield return new WaitForSeconds(.60f);
            Check(restored && !Get<bool>(player,"channelPose") && !Get<bool>(attack,"sustainedBeamActive")
                && target.Stats.CurrentHealth==hp && back.Stats.CurrentHealth==1000,"same-frame restore ends pose, later lines and already rolled reservation");
            report.diskRestores++;
            Power();player.FaceDirection(PlayerController.Direction.Up);
        }

        private static IEnumerator OtherAttacks()
        {
            Reset(Cell);Power();
            var skills=player.GetComponent<PlayerClassSkillController>();
            var e=Enemy(player.transform.position+Vector3.forward*1.2f);
            var g=new Gate();
            using(e.BindDamageGate(g))
            {
                Call(attack,"MeleeAttack");
                int q=g.Hits.Count;Check(q>0,"real Q hit");
                Call(skills,"ExecuteWarriorSkill1Cleave");
                Check(g.Hits.Count>q,"real E hit");
                var settings=Get<object>(skills,"mageSkill2");
                float old=Get<float>(settings,"detonationDelay");
                try
                {
                    Set(settings,"detonationDelay",.1f);
                    int before=g.Hits.Count;skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteMageSkill2",e));
                    yield return new WaitForSeconds(.22f);
                    Check(g.Hits.Count>before,"real R detonation");
                    yield return new WaitForSeconds(.56f);
                    Check(Shots().Length==0 && !g.Hits.Any(h=>Repeat(h.source)),"Q/E/R do not reserve a W repeat at 100% fixture chance");
                }
                finally{Set(settings,"detonationDelay",old);}
            }
        }

        private static void ChannelArtwork()
        {
            Reset(Beams[1],Rear);
            var body=Get<SpriteRenderer>(player,"spriteRenderer");var scale=body.transform.localScale;
            var method=typeof(RangedMuzzleSockets).GetMethod("TryGetWorldPosition",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            var directions=new HashSet<string>();
            Set(attack,"lastAttackTime",float.NegativeInfinity);
            Call(attack,"TickSustainedBeam",Time.timeAsDouble,.75f);
            Set(player,"channelPoseStarted",Time.time-.32f);
            for(int n=0;n<8;n++)
            {
                var facing=Quaternion.Euler(0,n*45f,0)*Vector3.forward;Set(player,"lastMoveDirection",facing);
                Call(player,"UpdateBeamChannelPose");Call(attack,"RefreshSustainedBeamVisuals");
                directions.Add(body.sprite.name);
                Check(body.sprite.name.StartsWith("Channel_") && body.sprite.texture.filterMode==FilterMode.Point,"direction has pixel-art channel pose");
                var args=new object[]{body,Vector3.zero};
                Check((bool)method.Invoke(null,args),"channel frame has authored mouth socket");
                var visuals=((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().Select(v=>v.GetComponent<LineRenderer>()).ToArray();
                Check(visuals.Length==2 && visuals.All(l=>l.positionCount==2 && l.GetComponentsInChildren<LineRenderer>(true).Length==1),"front and rear each use a single full-width line");
                Check(Vector3.Distance(visuals[0].GetPosition(0),(Vector3)args[1])<.0002f,"visible join attached to mouth");
                Check(Vector3.Dot(BeamSegment(visuals[0]).normalized,facing)>.999f && Vector3.Dot(BeamSegment(visuals[1]).normalized,-facing)>.999f,"physical front/rear segments follow facing");
                Equal(8,BeamSegment(visuals[0]).magnitude,"original damage segment length");
            }
            Check(directions.Count==8,"all eight channel directions distinct");
            Call(attack,"StopSustainedBeam",false);
            Check(!Get<bool>(player,"channelPose") && Vector3.Distance(scale,body.transform.localScale)<.0001f,"release restores sprite scale");
            Reset(Cell);player.FaceDirection(PlayerController.Direction.Right);Fire();
            Check(!body.sprite.name.StartsWith("Channel_"),"ordinary W still uses its authored projectile animation");
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);Reset();Power();player.FaceDirection(PlayerController.Direction.Up);
            float chance=Get<float>(effects,"cellProliferationChance");var rng=UnityEngine.Random.state;
            var oldPoint=Get<Transform>(attack,"firePoint");
            var fixture=new GameObject("050 controlled attack origin");fixture.transform.position=Origin;
            try
            {
                Set(attack,"firePoint",fixture.transform);
                Probability();
                foreach(var run in new[]{SeededVolleys(),Partners(),ChangeDuringDelay(),LiveBallistics(),PulseDecision(),DiskAndLifecycle(),BeamRollsAndLifetimes(),OtherAttacks()})
                    while(run.MoveNext())yield return run.Current;
                Set(attack,"firePoint",oldPoint);
                ChannelArtwork();
            }
            finally
            {
                Set(effects,"cellProliferationChance",chance);UnityEngine.Random.state=rng;
                Set(attack,"firePoint",oldPoint);UnityEngine.Object.Destroy(fixture);Reset();
            }
        }
    }
}
