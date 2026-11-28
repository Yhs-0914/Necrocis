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
    public static class MuscleSpasmItemChecks
    {
        private const string Id="muscle_spasm", Heat="overheated_organ", Flow="rampage_bloodflow", Eye="mutant_eye";
        private const string Repeat="cell_proliferation", Rear="laryngeal_nerve", Blast="explosive_blood_cell", Tentacle="organ_tentacle";
        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores, testedFacings;
            public List<string> accepted = new List<string>();
        }
        private static Report report;
        private static Keyboard keyboard;
        private static void Keys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void ClearShots(){foreach(var p in Shots())p.gameObject.SetActive(false);}
        private static void Start(params string[] ids)
        {
            Call(attack,"StopSustainedBeam",false);Reset(ids);player.FaceDirection(PlayerController.Direction.Up);
            var stats=player.Stats.RuntimeStats;
            stats.SetBaseStat(CharacterStatType.AttackPower,10);stats.SetBaseStat(CharacterStatType.AttackRange,1);
            stats.SetBaseStat(CharacterStatType.AttackSpeed,1);
        }
        private static void Face(Vector3 dir)
        {
            Set(player,"movement",Vector3.zero);Set(player,"lastMoveDirection",dir);
        }
        // Place the near surface (not the transform pivot) at the requested distance along the test axis.
        private static EnemyController Surface(Vector3 axis,float distance,Vector3 along)
        {
            Vector3 start=player.transform.position+along;
            var enemy=Enemy(start+axis*distance);
            var box=CombatHitGeometry.EnemyBodyBounds(enemy);
            float extent=Mathf.Abs(axis.x)*box.extents.x+Mathf.Abs(axis.z)*box.extents.z;
            enemy.transform.position+=start+axis*(distance+extent)-box.center;
            Physics.SyncTransforms();return enemy;
        }
        private static int Strike(EnemyController target,out float damage)
        {
            var gate=new Gate();
            Physics.SyncTransforms();using(target.BindDamageGate(gate))Call(attack,"MeleeAttack");
            damage=gate.Hits.Sum(h=>h.damage);return gate.Hits.Count;
        }
        private static void Edge(Vector3 axis,float distance,Vector3 along,bool hit,string label)
        {
            var victim=Surface(axis,distance,along);
            Check(Strike(victim,out float damage)==(hit?1:0),label+" near-face "+distance);
            Equal(hit?10:0,damage,"HP damage "+label);victim.gameObject.SetActive(false);
        }
        private static void Geometry()
        {
            foreach(bool equipped in new[]{false,true})
            {
                Start(equipped?new[]{Id}:Array.Empty<string>());float k=equipped?1.7f:1;
                foreach(int degrees in Enumerable.Range(0,8).Select(i=>45*i))
                {
                    var dir=Quaternion.Euler(0,degrees,0)*Vector3.forward;var side=Quaternion.Euler(0,90,0)*dir;
                    Face(dir);
                    foreach(float delta in new[]{-.007f,.007f})
                    {
                        Edge(dir,2.03f*k+delta,Vector3.zero,delta<0,"front "+degrees);
                        Edge(side,1.03f*k+delta,dir*k,delta<0,"side "+degrees);
                        Edge(-dir,.03f*k+delta,Vector3.zero,delta<0,"rear edge "+degrees);
                    }
                    report.testedFacings++;
                }
            }
            Face(Vector3.forward);Start(Id);
            var spr=Get<Sprite>(attack,"meleeSlashSprite");
            try
            {
                Set(attack,"meleeSlashSprite",null);Set(attack,"meleeSlashSpriteLoadAttempted",true);
                Edge(Vector3.forward,3.53f,Vector3.zero,true,"sprite fallback configured rectangle at 3.536");
                Edge(Vector3.forward,3.55f,Vector3.zero,false,"sprite fallback outside");
                Edge(Vector3.right,.989f,Vector3.forward*1.7f,false,"fallback configured width");
            }
            finally {Set(attack,"meleeSlashSprite",spr);}
        }
        private static void Period(float q,float w,string label)
        {
            var view=attack.ReadBasicAttackDisplay();
            Equal(q,view.MeleeInterval,label+" Q readout");Equal(w,view.RangedInterval,label+" W readout");
        }
        private static void Fire(){Physics.SyncTransforms();Call(attack,"RangedAttack");}
        private static void OrdersAndPartners()
        {
            var partners=Beams.Concat(Piercing).Concat(Splits).Concat(Walls).Concat(new[]{"swift_cell","elastic_fiber","elongated_fiber",
                Eye,Flow,Heat,Tentacle,Repeat,Rear,Blast,"homing_cell","hypertrophy_cell","double_core","triple_core"});
            foreach(string partner in partners)
            foreach(var ids in Orders(new[]{Id,partner}))
            {
                Start(ids);Check(!inv.TryAcquireItem(Id,out _),"unique 056");
                if(partner==Flow)
                {
                    var meter=Get<object>(Get<object>(effects,"timed"),"rampage");
                    Call(meter,"Advance",true,24d,8f,4f,3);
                }
                if(partner==Heat)
                    for(int i=0;i<4;i++) effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
                float speed=player.Stats.AttackSpeed*(partner==Heat?1.24f:1);
                bool beam=Beams.Contains(partner);
                float w=.75f/speed/(beam?3:1);
                Period(.55f/speed/.8f,w,"acquire "+string.Join("+",ids));
                float range=player.Stats.AttackRange;
                float forward=(1.95f*range+.08f)*1.7f;
                var victim=Surface(Vector3.forward,forward-.012f,Vector3.zero);
                float basis=partner==Eye?12.5f:partner==Flow?10.75f:10;
                Check(Strike(victim,out var dealt)==1,"expanded Q with partner");Equal(basis,dealt,"direct Q "+partner);
                victim.gameObject.SetActive(false);
                var further=Surface(Vector3.forward,forward+.012f,Vector3.zero);
                Check(Strike(further,out _)==0,"out of enlarged range "+partner);further.gameObject.SetActive(false);
                if(partner==Heat)Period(.55f/1.36f/.8f,.75f/1.36f,"056 times live +36% heat speed");
                if(partner==Tentacle)
                {
                    var clock=Get<object>(Get<object>(effects,"timed"),"tentacleClock");Set(clock,"nextStrike",Time.timeAsDouble);
                    var e=Enemy(player.transform.position+Vector3.left*3);var g=new Gate();
                    using(e.BindDamageGate(g)) Call(effects,"UpdateTentacleAutoAttack");
                    Equal(3,g.Hits.Single().damage,"054 automatic strike");
                }
                if(beam)
                {
                    var beamTarget=Enemy(Origin+Vector3.forward*3);var g=new Gate();
                    using(beamTarget.BindDamageGate(g))Fire();
                    Equal(10*new[]{.2f,.25f,.3f}[Array.IndexOf(Beams,partner)],g.Hits.Single().damage,"beam damage");
                }
                else
                {
                    Fire();var shots=Shots();
                    int expected=partner==Rear||partner=="double_core"?2:partner=="triple_core"?3:1;
                    Check(shots.Length==expected,"actual W volley count");
                    var p=shots.First(a=>!Get<HealthEffectSource>(a,"damageSource").EffectId.Contains(Rear));
                    float ratio=partner==Blast||partner=="double_core"?.7f:partner=="triple_core"?.5f:1;
                    Equal(basis*ratio,Get<float>(p,"damage"),"W damage with 056");
                    Equal(8*range*(partner=="hypertrophy_cell"?1.25f:1),Get<float>(p,"pulseRangeBudget"),"W center range unaffected by 056");
                    if(Splits.Contains(partner))
                    {
                        Hit(p,Enemy(Origin+Vector3.right*4));Check(Shots().Count(c=>Get<Projectile.SpawnKind>(c,"spawnKind")==Projectile.SpawnKind.SplitChild)==2,"actual splitting");
                    }
                }
                Check(inv.RemoveItem(partner),"discard partner");Period(.6875f,.75f,"056 alone after partner discard");
                Check(inv.RemoveItem(Id),"discard 056");Period(.55f,.75f,"discarded");
                var e2=Surface(Vector3.forward,3.42f,Vector3.zero);Check(Strike(e2,out _)==0,"next Q shrinks after 056 removal");
                report.acquisitionOrders++;
            }
            Start(Id,"swift_cell","elastic_fiber","elongated_fiber","elongated_fiber");
            float attackSpeed=player.Stats.AttackSpeed;Period(.55f/attackSpeed/.8f,.75f/attackSpeed,"two repeated stat types");
            Equal(1.2f,player.Stats.AttackRange,"two repeatable range pickups");
            Edge(Vector3.forward,(1.95f*1.2f+.08f)*1.7f-.012f,Vector3.zero,true,"stacked range stat then 056");
        }
        private static void VoidChildren()
        {
            const string cell = "void_cell";
            float chance = Get<float>(effects,"voidCellChance");
            Set(effects,"voidCellChance",1f);
            try
            {
                foreach(var ids in Orders(new[]{Id,cell}))
                {
                    Start(ids);
                    var e=Surface(Vector3.forward,3.42f,Vector3.zero);
                    Check(Strike(e,out float direct)==1,"056 direct Q reaches rim with 060");
                    Equal(10,direct,"056+060 direct damage");
                    var child=Shots().Single();
                    Check(Get<Projectile.SpawnKind>(child,"spawnKind")==Projectile.SpawnKind.VoidCellChild,"actual 060 projectile from Q");
                    Equal(1.17f,Get<float>(child,"pulseRangeBudget"),"Q-triggered 060 has base reach");
                    Equal(7,Get<float>(child,"damage"),"060 damage unchanged");
                    ClearShots();inv.RemoveItem(Id);
                    Check(Strike(e,out _)==0,"removal shrinks only Q");
                    Equal(1.17f,Get<float>(Shots().Single(),"pulseRangeBudget"),"060 same reach without 056");
                    ClearShots();Acquire(Id);Acquire("elongated_fiber");
                    Strike(e,out _);
                    Equal(1.17f*1.1f,Get<float>(Shots().Single(),"pulseRangeBudget"),"general range stat still applies to Q-derived child");
                    ClearShots();Fire();
                    var fromW=Shots().Single(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.VoidCellChild);
                    Equal(8f*1.1f*.6f,Get<float>(fromW,"pulseRangeBudget"),"W-derived 060 retains its own reach");
                    report.acquisitionOrders++;
                }
            }
            finally {Set(effects,"voidCellChance",chance);}
        }
        private static IEnumerator StatusAndSkills()
        {
            foreach(var status in new[]{Poisons[0],Bleeds[0],"cooling_nerve","acid_leak"})
            foreach(var ids in Orders(new[]{Id,status}))
            {
                Start(ids);
                var e=Surface(Vector3.forward,3.42f,Vector3.zero);var g=new Gate();
                using(e.BindDamageGate(g))
                {
                    Call(attack,"MeleeAttack");
                    Equal(10,g.Hits.Single().damage,"Q contact at new rim");
                    if(status=="cooling_nerve")Check(e.StatusEffects.IsSlowed,"slow from expanded direct hit");
                    else if(status=="acid_leak")Check(UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None).Length>0,"acid from expanded direct hit");
                    else {yield return new WaitForSeconds(1.08f);Equal(1.5f,g.Hits[1].damage,"status scales from direct hit");}
                }
                report.acquisitionOrders++;
            }
            float chance=Get<float>(effects,"cellProliferationChance");
            try
            {
                Start(Id,Repeat);Set(effects,"cellProliferationChance",1f);
                var e=Surface(Vector3.forward,3.42f,Vector3.zero);Check(Strike(e,out _)==1,"extended Q hits with 050");
                yield return new WaitForSeconds(.54f);
                Check(Shots().Length==0,"expanded Q never schedules 050");
                Fire();ClearShots();inv.RemoveItem(Id);yield return new WaitForSeconds(.54f);
                var repeat=Shots().Single();
                Equal(7,Get<float>(repeat,"damage"),"050 repeat unchanged by 056 removal");
                Equal(8,Get<float>(repeat,"pulseRangeBudget"),"050 repeat keeps W range");
            }
            finally {Set(effects,"cellProliferationChance",chance);}
            var skills=player.GetComponent<PlayerClassSkillController>();var cfg=Get<object>(skills,"mageSkill2");float delay=Get<float>(cfg,"detonationDelay");
            List<float> reference=null;
            try
            {
                Set(cfg,"detonationDelay",.1f);
                foreach(bool equipped in new[]{false,true})
                {
                    Start(equipped?new[]{Id}:Array.Empty<string>());
                    var near=Surface(Vector3.forward,.8f,Vector3.zero);var far=Surface(Vector3.forward,5.7f,Vector3.zero);
                    var g=new Gate();var f=new Gate();
                    using(near.BindDamageGate(g))using(far.BindDamageGate(f))
                    {
                        Call(skills,"ExecuteWarriorSkill1Cleave");
                        Check(g.Hits.Count==1 && f.Hits.Count==0,"actual warrior E hit mask");
                        skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteMageSkill2",near));
                        yield return new WaitForSeconds(.22f);
                    }
                    Check(g.Hits.Count==2 && f.Hits.Count==0,"actual mage R direct hit");
                    var rows=g.Hits.Select(h=>h.damage).ToList();
                    if(equipped)Check(rows.SequenceEqual(reference),"E/R damage independent of 056");else reference=rows;
                }
            }
            finally{Set(cfg,"detonationDelay",delay);}
        }
        private static IEnumerator Inputs()
        {
            var original=InputSystem.settings;var settings=UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=settings;keyboard=InputSystem.AddDevice<Keyboard>("056 real input");
            float oldDelta=Time.captureDeltaTime;Time.captureDeltaTime=1f/160;
            try
            {
                yield return new WaitForSeconds(.6f);
                foreach(bool equipped in new[]{false,true})
                foreach(bool melee in new[]{true,false})
                {
                    Start(equipped?new[]{Id}:Array.Empty<string>());Keys();yield return null;
                    Set(attack,"lastMeleeTime",double.NegativeInfinity);Set(attack,"lastAttackTime",float.NegativeInfinity);
                    double previous=double.NegativeInfinity;
                    var timestamps=new List<double>();
                    for(int i=0;i<520;i++)
                    {
                        if(i%2==0)Keys(melee?Key.Q:Key.W);else Keys();
                        yield return null;
                        double stamp=melee?Get<double>(attack,"lastMeleeTime"):Get<double>(attack,"lastAttackTime");
                        if(stamp!=previous){previous=stamp;timestamps.Add(Time.timeAsDouble);}
                    }
                    float expected=melee?(equipped?.6875f:.55f):.75f;
                    Check(timestamps.Count>=4,"four native attacks recorded");
                    for(int i=1;i<timestamps.Count;i++)
                    {
                        double gap=timestamps[i]-timestamps[i-1];
                        Check(Math.Abs(gap-expected)<(melee?.0001:.0126),"actual "+(melee?"Q":"W")+" gap="+gap.ToString("F4"));
                    }
                    report.accepted.Add((equipped?"on ":"off ")+(melee?"Q ":"W ")+string.Join(", ",timestamps.Zip(timestamps.Skip(1),(a,b)=>(b-a).ToString("F4"))));
                }
                foreach(bool heat in new[]{false,true})
                {
                    Start(heat?new[]{Id,Heat}:new[]{Id});Keys();yield return null;
                    Set(attack,"lastMeleeTime",double.NegativeInfinity);Keys(Key.Q);yield return null;
                    double first=Get<double>(attack,"lastMeleeTime");
                    if(heat)for(int i=0;i<3;i++)effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
                    Period(heat?.6875f/1.24f:.6875f,heat?.75f/1.24f:.75f,"between Q inputs");
                    Keys();yield return new WaitForSeconds(.57f);
                    Keys(Key.Q);yield return null;
                    Check((Get<double>(attack,"lastMeleeTime")>first)==heat,"real attempt passes only with four heat stacks");
                    Keys();yield return null;
                }
                foreach(bool acquire in new[]{false,true})
                {
                    Start(acquire?Array.Empty<string>():new[]{Id});Keys();yield return null;
                    Set(attack,"lastMeleeTime",double.NegativeInfinity);Keys(Key.Q);yield return null;
                    double first=Get<double>(attack,"lastMeleeTime");Keys();yield return new WaitForSeconds(.58f);
                    if(acquire)Acquire(Id);else inv.RemoveItem(Id);
                    Keys(Key.Q);yield return null;
                    double next=Get<double>(attack,"lastMeleeTime");
                    Check(acquire?next==first:next>first && next-first<.6875,"mid-wait "+(acquire?"gain extends":"removal shortens")+" at "+(Time.timeAsDouble-first));
                    Keys();yield return null;
                }
                foreach(bool equip in new[]{false,true})
                {
                    Start(equip?new[]{Id}:Array.Empty<string>());Keys();yield return null;
                    Set(attack,"lastMeleeTime",double.NegativeInfinity);Set(attack,"lastAttackTime",float.NegativeInfinity);
                    Keys(Key.Q,Key.W);yield return null;double q=Get<double>(attack,"lastMeleeTime");
                    Check(double.IsFinite(q) && Shots().Length==0,"available Q wins simultaneous input");
                    Keys();yield return null;Keys(Key.Q,Key.W);yield return null;
                    Check(q==Get<double>(attack,"lastMeleeTime") && Shots().Length==1,"cooling-down Q permits eligible W");
                    Keys();yield return null;
                }
                Start(Id,Beams[1]);Keys();yield return null;
                Set(attack,"lastAttackTime",float.NegativeInfinity);Set(attack,"lastMeleeTime",Time.timeAsDouble);
                Keys(Key.Q,Key.W);yield return null;
                Check(Get<bool>(attack,"sustainedBeamActive"),"cooling-down Q permits initial beam");
                var visuals=(IEnumerable)Get<object>(attack,"sustainedVisuals");
                int firstLine=visuals.Cast<Component>().Single().GetInstanceID();
                double pulse=Get<double>(attack,"lastSustainedPulseTime");
                Keys(Key.W);yield return new WaitForSeconds(.20f);Keys(Key.Q,Key.W);yield return null;
                Check(Get<bool>(attack,"sustainedBeamActive") && visuals.Cast<Component>().Single().GetInstanceID()==firstLine,"rejected Q preserves live beam");
                Keys(Key.W);yield return new WaitForSeconds(.08f);
                Check(Math.Abs(Get<double>(attack,"lastSustainedPulseTime")-pulse-.25)<.001,"beam cadence survives rejected Q");
                yield return new WaitForSeconds(.46f);Keys(Key.Q,Key.W);yield return null;
                Check(!Get<bool>(attack,"sustainedBeamActive"),"available Q interrupts channel");Keys();yield return null;
            }
            finally {InputSystem.RemoveDevice(keyboard);InputSystem.settings=original;UnityEngine.Object.Destroy(settings);Time.captureDeltaTime=oldDelta;}
        }
        private static void Disk()
        {
            foreach(var ids in new[]{new[]{Id},new[]{Id,"swift_cell"},new[]{"swift_cell",Id},new[]{Id,"elongated_fiber"},
                new[]{"elongated_fiber",Id},new[]{Eye,Flow,Id},new[]{Beams[1],Id},new[]{"swift_cell"},Array.Empty<string>()})
            {
                Start(ids);bool owns=ids.Contains(Id);
                if(ids.Contains(Flow)) Call(Get<object>(Get<object>(effects,"timed"),"rampage"),"Advance",true,24d,8f,4f,3);
                Check(SaveService.TrySaveActiveRun(out var why),"write Normal "+why);inv.ClearAllItems();if(!owns)Acquire(Id);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out why) && SaveService.TryRestorePendingSession(out _,out why),"load Normal "+why);
                Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(ids),"exact owned order");
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);player.FaceDirection(PlayerController.Direction.Up);
                float speed=player.Stats.AttackSpeed;
                Period(.55f/speed*(owns?1.25f:1),.75f/speed/(ids.Contains(Beams[1])?3:1),"restored live intervals");
                var rim=Surface(Vector3.forward,3.42f,Vector3.zero);Check(Strike(rim,out var damage)==(owns?1:0),"next actual Q after restore");
                if(owns) Equal(ids.Contains(Flow)?13.25f:10,damage,"actual restored damage");
                report.diskRestores++;
            }
        }
        public static void Run(){report=new Report();HubItemPlayMode.Run("spasmItem",report,Cases);}
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);var anchor=new GameObject("056 beam origin");anchor.transform.position=Origin;
            var oldPoint=Get<Transform>(attack,"firePoint");
            try
            {
                Set(attack,"firePoint",anchor.transform);Geometry();OrdersAndPartners();VoidChildren();
                var statuses=StatusAndSkills();while(statuses.MoveNext())yield return statuses.Current;
                var inputs=Inputs();while(inputs.MoveNext())yield return inputs.Current;
                Disk();
            }
            finally{Reset();Set(attack,"firePoint",oldPoint);UnityEngine.Object.Destroy(anchor);}
        }
    }
}
