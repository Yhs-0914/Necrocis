using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class RampageItemChecks
    {
        private const string Id="rampage_bloodflow", Eye="mutant_eye", Rear="laryngeal_nerve";
        private const string Heat="overheated_organ", Repeat="cell_proliferation", Blast="explosive_blood_cell", Tentacle="organ_tentacle";
        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores;
            public float nativeWalkBeforeSave, nativeWalkAfterLoad, secondsWalkedToNextStack;
            public List<string> movement = new List<string>(), boundaryHits = new List<string>();
        }
        private static Report report;
        private static object Meter => Get<object>(Get<object>(effects,"timed"),"rampage");
        private static SavedItemStateData Saved() => inv.CaptureSavedItems().Single(v=>v.itemId==Id);
        private static void SetMeter(int stacks, float walk=0, float rest=0)
            => Call(Meter,"Restore",new SavedItemStateData {itemId=Id,rampageStacks=stacks,rampageWalkSeconds=walk,rampageRestSeconds=rest},8f,4f,3);
        private static void Advance(bool walked,double seconds) => Call(Meter,"Advance",walked,seconds,8f,4f,3);
        private static void State(int stacks,float walk,float rest,string why)
        {
            var v=Saved();Check(v.rampageStacks==stacks,why+" stacks "+v.rampageStacks);
            Equal(walk,v.rampageWalkSeconds,why+" walk");Equal(rest,v.rampageRestSeconds,why+" rest");
        }
        private static void Start(params string[] ids)
        {
            Reset(ids);player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
            player.FaceDirection(PlayerController.Direction.Up);
        }
        private static void Fire(){ Physics.SyncTransforms();Call(attack,"RangedAttack"); }
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void ClearShots(){foreach(var p in Shots())p.gameObject.SetActive(false);}
        private static bool FromRear(Projectile p) => Get<HealthEffectSource>(p,"damageSource").EffectId.Contains(Rear);
        private static float MeleeDamage()
        {
            var e=Enemy(player.transform.position+Vector3.forward*1.25f);var gate=new Gate();
            Physics.SyncTransforms();using(e.BindDamageGate(gate))Call(attack,"MeleeAttack");
            e.gameObject.SetActive(false);return gate.Hits.Single().damage;
        }
        private static void Thresholds()
        {
            Start(Id);Check(!inv.TryAcquireItem(Id,out _),"unique 055");
            Advance(true,5);Advance(false,40);State(0,5,0,"partial at zero across long rest");
            Advance(true,2.9999);State(0,7.9999f,0,"just before level");Advance(true,.0001);State(1,0,0,"8.0000s");
            Advance(true,2);Advance(false,3.9999);State(1,2,3.9999f,"just before decay");
            Advance(true,.04);State(1,2.04f,0,"walking interrupts decay");
            Advance(false,4);State(0,2.04f,0,"exact four seconds drop one; partial walking retained");
            Advance(true,200);State(3,0,0,"cap does not bank extra walking");
            Advance(false,9.5);State(1,0,1.5f,"multi-interval decay");
            Advance(false,10);State(0,0,0,"zero cannot bank decay");
            for(int k=0;k<4;k++)
            {
                SetMeter(k);float expected=10+.25f*k;
                Equal(expected,MeleeDamage(),"actual Q at level "+k);
                Fire();var target=Enemy(Origin+Vector3.right*4);var g=new Gate();
                using(target.BindDamageGate(g))Hit(Shots().Single(),target);
                Equal(expected,g.Hits.Single().damage,"actual W at level "+k);
                Equal(expected,attack.ReadBasicAttackDisplay().RangedDamage,"HUD at level "+k);
            }
            SetMeter(2,5,3);Acquire(Eye);State(2,5,3,"unrelated pickup");inv.RemoveItem(Eye);State(2,5,3,"unrelated discard");
            effects.enabled=false;inv.RemoveItem(Id);Acquire(Id);State(0,0,0,"disabled removal and reacquisition");
        }
        private static void BallisticOrders()
        {
            var partners=Piercing.Concat(Walls).Concat(Splits).Concat(Beams).Concat(new[]{
                "double_core","triple_core",Rear,"hypertrophy_cell","homing_cell",Blast,Eye,"dense_muscle","hardened_muscle",Heat,Tentacle});
            foreach(string other in partners)
            foreach(var ids in Orders(new[]{Id,other}))
            {
                Start();foreach(string item in ids){Acquire(item);if(item==Id)SetMeter(3);}
                const float baseMax=10.75f;
                float basis=baseMax+(other==Eye?2.5f:other=="dense_muscle"?1:other=="hardened_muscle"?2:0);
                Equal(basis,MeleeDamage(),"max Q with "+other);
                if(Beams.Contains(other))
                {
                    var e=Enemy(Origin+Vector3.forward*3);var gate=new Gate();
                    using(e.BindDamageGate(gate))Fire();
                    Equal(basis*new[]{.2f,.25f,.3f}[Array.IndexOf(Beams,other)],gate.Hits.Single().damage,"beam pulse with 055");
                }
                else
                {
                    var target=Enemy(Origin+Vector3.right*2);
                    var adjacent=other==Blast?Enemy(target.transform.position+Vector3.right):null;
                    var g=new Gate();var splash=new Gate();
                    if(other==Heat)
                    {
                        // The Q above filled the first stack; bring the following W to the tenth.
                        for(int i=0;i<8;i++)effects.NotifyBasicAttackPerformed(basis,~0,8,Vector3.forward);
                        var near=Enemy(player.transform.position+Vector3.left*1.8f);var blastGate=new Gate();
                        using(near.BindDamageGate(blastGate))Fire();Equal(basis*1.5f,blastGate.Hits.Single().damage,"052 uses boosted 10th W");
                    }
                    else Fire();
                    var front=Shots().Where(p=>!FromRear(p)).ToArray();
                    Check(front.Length==(other=="double_core"?2:other=="triple_core"?3:1),"native volley count");
                    var p=front[0];
                    float expected=basis*(other=="double_core"||other==Blast?.7f:other=="triple_core"?.5f:1);
                    if(other=="hypertrophy_cell") Equal(10,Get<float>(p,"pulseRangeBudget"),"046 range");
                    if(other=="homing_cell") Equal(8,Get<float>(p,"homingRadius"),"045 targeting radius");
                    if(Walls.Contains(other))Check(Get<int>(p,"remainingBounces")==new[]{1,3,4}[Array.IndexOf(Walls,other)],"wall reflection charges independent");
                    using(adjacent?.BindDamageGate(splash))using(target.BindDamageGate(g))Hit(p,target);
                    Equal(expected,g.Hits.Single().damage,"direct contact "+other);
                    if(other==Blast)Equal(expected,splash.Hits.Single().damage,"049 splash inherits boosted W");
                    if(other==Rear)Equal(basis*.75f,Get<float>(Shots().Single(FromRear),"damage"),"rear share");
                    if(Piercing.Contains(other))
                    {
                        var e=Enemy(Origin+Vector3.right*6);var second=new Gate();using(e.BindDamageGate(second))Hit(p,e);
                        Equal(expected*(other==Piercing[2]?.9f:.75f),second.Hits.Single().damage,"piercing falloff");
                    }
                    if(Splits.Contains(other))
                    {
                        var children=Shots().Where(v=>Get<Projectile.SpawnKind>(v,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                        Check(children.Length==2,"actual split");foreach(var child in children) Equal(expected*new[]{.2f,.35f,.45f}[Array.IndexOf(Splits,other)],Get<float>(child,"damage"),"split inherited base");
                    }
                    if(other==Tentacle)
                    {
                        var clock=Get<object>(Get<object>(effects,"timed"),"tentacleClock");Set(clock,"nextStrike",Time.timeAsDouble);
                        var side=Enemy(player.transform.position+Vector3.left);var tg=new Gate();
                        using(side.BindDamageGate(tg))Call(effects,"UpdateTentacleAutoAttack");
                        Equal(3,tg.Hits.Single().damage,"054 uses actual attack stat, not 055");
                    }
                }
                Check(inv.RemoveItem(other),"discard partner");State(3,0,0,"retain meter");
                inv.RemoveItem(Id);ClearShots();Fire();Equal(10,Get<float>(Shots().Single(),"damage"),"next W after removal");
                report.acquisitionOrders++;
            }
            Start(Id,"double_core","triple_core",Rear);SetMeter(3);Fire();
            Check(Shots().Count(p=>!FromRear(p))==4 && Shots().Where(p=>!FromRear(p)).All(p=>Mathf.Abs(Get<float>(p,"damage")-5.375f)<.0001f),"4 x 5.375 plus rear");
            var old=Shots().First(p=>!FromRear(p));inv.RemoveItem(Id);var target2=Enemy(Origin);var g2=new Gate();
            using(target2.BindDamageGate(g2)) Hit(old,target2);Equal(5.375f,g2.Hits.Single().damage,"in-flight keeps launch base after removal");
        }
        private static IEnumerator Reserved()
        {
            float chance=Get<float>(effects,"cellProliferationChance");Set(effects,"cellProliferationChance",1f);
            try
            {
                foreach(bool beam in new[]{false,true})
                foreach(var ids in Orders(new[]{Id,Repeat}))
                {
                    Start(ids);if(beam)Acquire(Beams[1]);SetMeter(3);
                    var e=Enemy(Origin+Vector3.forward*4);var g=new Gate();
                    using(e.BindDamageGate(g))
                    {
                        Fire();ClearShots();inv.RemoveItem(Id);
                        yield return new WaitForSeconds(.54f);
                        if(beam)Equal(10.75f*.25f*.7f,g.Hits.Last().damage,"reserved beam base before removal");
                        else Equal(10.75f*.7f,Get<float>(Shots().Single(),"damage"),"reserved projectile base before removal");
                    }
                    report.acquisitionOrders++;
                }
                foreach(var other in new[]{Poisons[0],Bleeds[0]})
                foreach(var ids in Orders(new[]{Id,other}))
                {
                    Start(ids);SetMeter(3);var e=Enemy(Origin+Vector3.forward*2);var g=new Gate();
                    using(e.BindDamageGate(g)){Fire();Hit(Shots().Single(),e);yield return new WaitForSeconds(1.1f);}
                    Equal(10.75f,g.Hits[0].damage,"status carrier");Equal(10.75f*.15f,g.Hits[1].damage,"15% of boosted hit");report.acquisitionOrders++;
                }
            }
            finally {Set(effects,"cellProliferationChance",chance);}
        }
        private sealed class WalkSurface : IPlayerWorldSurface
        {
            internal bool blockX;
            public float TileSize=>1;
            public float GetGroundHeight(Vector3 p)=>0;
            public bool CanMove(Vector3 from,Vector3 to)=>!blockX || Mathf.Abs(from.x-to.x)<.00001f;
        }
        private static IEnumerator NativeMovement()
        {
            var original=InputSystem.settings;var settings=UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=settings;var keyboard=InputSystem.AddDevice<Keyboard>("055 movement verification");
            var oldSurface=PlayerWorldBindings.ResolveSurface;var surface=new WalkSurface();
            float delta=Time.captureDeltaTime;Time.captureDeltaTime=Time.fixedDeltaTime;
            try
            {
                PlayerWorldBindings.ResolveSurface=()=>surface;
                Start(Id);player.SpawnAt(Origin);player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MoveSpeed,4);
                yield return new WaitForSeconds(.6f);
                SetMeter(1,2,0);surface.blockX=true;Vector3 start=player.transform.position;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.RightArrow));
                yield return new WaitForSeconds(.48f);
                var blocked=Saved();
                Check(Mathf.Abs(player.transform.position.x-start.x)<.001f && player.IsMoving,"actual input held into obstructed axis");
                Equal(2,blocked.rampageWalkSeconds,"wall-pushing earns zero walking");Check(blocked.rampageRestSeconds>.44f,"wall counts as rest");
                report.movement.Add("wall: "+blocked.rampageRestSeconds);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.RightArrow,Key.UpArrow));
                yield return new WaitForSeconds(.4f);
                var slide=Saved();
                Check(player.transform.position.z>start.z+.5f && Mathf.Abs(player.transform.position.x-start.x)<.002f,"actual slide along free axis");
                Check(slide.rampageWalkSeconds>2.3f && slide.rampageRestSeconds==0,"sliding after collision is real walking");
                surface.blockX=false;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(.1f);
                var wall=Wall(player.transform.position+Vector3.right*1.2f,new Vector3(.6f,16f,5f));
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.RightArrow));
                yield return new WaitForSeconds(.8f);
                var atWall=player.transform.position;SetMeter(1,1,0);
                yield return new WaitForSeconds(.44f);
                var wallState=Saved();
                Check(Mathf.Abs(player.transform.position.x-atWall.x)<.002f && player.IsMoving,"pressing against solid physics wall");
                Check(wallState.rampageWalkSeconds<1.021f && wallState.rampageRestSeconds>.39f,"physical wall cannot farm movement");
                wall.gameObject.SetActive(false);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(.1f);
                // A real unsteered Space dash and an external knockback physically move the actor.
                SetMeter(2,3,3.92f);Set(player,"lastDashTime",float.NegativeInfinity);
                start=player.transform.position;InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Space));
                yield return null;InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(.21f);
                var dashed=Saved();Check(Vector3.Distance(player.transform.position,start)>.25f,"dash travelled");
                Check(dashed.rampageStacks==1 && dashed.rampageWalkSeconds==3 && dashed.rampageRestSeconds>0,"dash counts toward decay");
                report.movement.Add("dash: "+Vector3.Distance(player.transform.position,start));
                yield return new WaitForSeconds(.2f);SetMeter(2,4,3.93f);
                start=player.transform.position;Check(player.TryMoveByWorld(Vector3.right),"external displacement accepted");yield return new WaitForSeconds(.13f);
                Check(Vector3.Distance(player.transform.position,start)>.35f && Saved().rampageStacks==1 && Saved().rampageWalkSeconds==4,"knockback displacement counted as rest");
                SetMeter(2,4,1);Check(player.BeginBossDisplacement(),"boss grabbed player");
                player.SetBossDisplacementPosition(player.transform.position+Vector3.right*3);yield return new WaitForSeconds(.22f);player.EndBossDisplacement();
                Check(Saved().rampageWalkSeconds==4 && Saved().rampageRestSeconds>1.2f,"boss travel not ordinary walking");
                float rate=Time.timeScale;var waiting=Saved();try
                {Time.timeScale=0;for(int i=0;i<7;i++)yield return null;State(waiting.rampageStacks,waiting.rampageWalkSeconds,waiting.rampageRestSeconds,"paused state");}
                finally{Time.timeScale=rate;}
                foreach(bool gain in new[]{false,true})foreach(bool melee in new[]{false,true})
                {
                    Start(Id);player.SpawnAt(Origin);player.FaceDirection(PlayerController.Direction.Up);
                    InputSystem.QueueStateEvent(keyboard,gain?new KeyboardState(Key.UpArrow):new KeyboardState());
                    yield return new WaitForSeconds(.14f);
                    var target=Enemy(player.transform.position+Vector3.forward*1.35f);var gate=new Gate();
                    SetMeter(gain?0:1,gain?7.98f:0,gain?0:3.98f);
                    Set(attack,"lastMeleeTime",float.NegativeInfinity);Set(attack,"lastAttackTime",float.NegativeInfinity);
                    var key=melee?Key.Q:Key.W;
                    using(target.BindDamageGate(gate))
                    {
                        InputSystem.QueueStateEvent(keyboard,gain?new KeyboardState(Key.UpArrow,key):new KeyboardState(key));
                        yield return null;
                        float expected=gain?10.25f:10f;
                        if(melee)Equal(expected,gate.Hits.Single().damage,"Q same boundary");
                        else Equal(expected,Get<float>(Shots().Single(),"damage"),"W same boundary");
                        Check(Saved().rampageStacks==(gain?1:0),"threshold completed before native attack");
                        report.boundaryHits.Add((melee?"Q":"W")+" "+(gain?"gain ":"decay ")+expected);
                    }
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
                }
                Start(Id);player.SpawnAt(Origin);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.UpArrow));
                yield return new WaitForSeconds(3.10f);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(.15f);
                report.nativeWalkBeforeSave=Saved().rampageWalkSeconds;
                Check(report.nativeWalkBeforeSave>3 && report.nativeWalkBeforeSave<3.2f,"partial charge from native walking");
                Check(SaveService.TrySaveActiveRun(out var why),"save naturally accrued walking "+why);
                inv.RemoveItem(Id);Acquire(Id);State(0,0,0,"discard before disk continuation");
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out why) && SaveService.TryRestorePendingSession(out _,out why),"standalone real walking restore "+why);
                report.diskRestores++;
                report.nativeWalkAfterLoad=Saved().rampageWalkSeconds;
                Equal(report.nativeWalkBeforeSave,report.nativeWalkAfterLoad,"native walk progress restored");
                player.SpawnAt(Origin);yield return new WaitForSeconds(.10f);
                double startWalk=Time.timeAsDouble;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.RightArrow));
                while (Saved().rampageStacks==0 && Time.timeAsDouble-startWalk<5.4)
                    yield return null;
                report.secondsWalkedToNextStack=(float)(Time.timeAsDouble-startWalk);
                Check(Saved().rampageStacks==1 && Mathf.Abs(report.nativeWalkAfterLoad+report.secondsWalkedToNextStack-8)<.065f,
                    "real walking after slot continuation crosses original 8s boundary");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
            }
            finally
            {
                PlayerWorldBindings.ResolveSurface=oldSurface;InputSystem.RemoveDevice(keyboard);InputSystem.settings=original;
                UnityEngine.Object.Destroy(settings);Time.captureDeltaTime=delta;Reset();
            }
        }
        private static IEnumerator Disk()
        {
            var orders=new[]{new[]{Id},new[]{Id,Eye},new[]{Eye,Id},new[]{Blast,Id,Rear},new[]{Rear,Id,Blast},new[]{Id,Beams[1]},new[]{Eye},Array.Empty<string>()};
            int n=0;foreach(var ids in orders)
            {
                Start(ids);bool has=ids.Contains(Id);int stacks=n%4;float walk=stacks==3?0:5.5f,rest=stacks==0?0:3.5f;
                if(has)SetMeter(stacks,walk,rest);
                Check(SaveService.TrySaveActiveRun(out var why),"save Normal "+why);inv.ClearAllItems();Acquire(Id);SetMeter(3);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out why) && SaveService.TryRestorePendingSession(out _,out why),"continue Normal "+why);
                Check(inv.AcquiredItems.Select(v=>v.ItemId).SequenceEqual(ids),"actual saved IDs and order");
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
                if(has)
                {
                    State(stacks,walk,rest,"restored partials");float bonus=stacks*.25f+(ids.Contains(Eye)?2.5f:0);
                    Equal(10+bonus,attack.ReadBasicAttackDisplay().MeleeDamage,"restored Q damage");
                    if(stacks>0){yield return new WaitForSeconds(.60f);Check(Saved().rampageStacks==stacks-1,"restored 3.5s rest decays on real clock");}
                    else {Advance(true,2.5);State(1,0,0,"restored 5.5s walking accrues on continuation");}
                }
                else Check(!inv.ContainsItem(Id) && effects.GetOutgoingBasicDamageFlatBonus()==(ids.Contains(Eye)?2.5f:0),"removed 055 not resurrected");
                report.diskRestores++;n++;
            }
            Start(Id);SetMeter(3);inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Id}});State(0,0,0,"older save missing state");
        }
        public static void Run(){report=new Report();HubItemPlayMode.Run("bloodItem",report,Cases);}
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);var point=Get<Transform>(attack,"firePoint");var anchor=new GameObject("055 beam test origin");anchor.transform.position=Origin;
            var pos=owner.transform.position;
            try
            {
                Set(attack,"firePoint",anchor.transform);Thresholds();BallisticOrders();
                var reservations=Reserved();while(reservations.MoveNext())yield return reservations.Current;
                var movement=NativeMovement();while(movement.MoveNext())yield return movement.Current;
                var disk=Disk();while(disk.MoveNext())yield return disk.Current;
            }
            finally {Reset();Set(attack,"firePoint",point);UnityEngine.Object.Destroy(anchor);player.SpawnAt(pos);}
        }
    }
}
