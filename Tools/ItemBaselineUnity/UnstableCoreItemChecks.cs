using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class UnstableCoreItemChecks
    {
        private const string Core="unstable_core", Repeat="cell_proliferation", Heat="overheated_organ", Eye="mutant_eye";
        private const string Flow="rampage_bloodflow", Spasm="muscle_spasm", Tentacle="organ_tentacle", Rear="laryngeal_nerve", Blast="explosive_blood_cell";
        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores, sampledWindows;
            public int[] histogram = new int[8];
            public float min=2, max, mean, savedMultiplier, restoredMultiplier;
            public double savedRemaining, untilRealReroll;
            public List<float> nextAfterRestoringSameSlot = new List<float>();
            public List<float> overdueBeamDamage = new List<float>();
        }
        private static Report report;
        private static object State => Get<object>(Get<object>(effects,"timed"),"unstableCore");
        private static float At(double time) => effects.GetUnstableCoreMultiplierAt(time);
        private static float Current => At(Time.timeAsDouble);
        private static SavedItemStateData Saved() => inv.CaptureSavedItems().Single(s=>s.itemId==Core);
        private static void Start(params string[] ids)
        {
            Call(attack,"StopSustainedBeam",false);Reset(ids);player.FaceDirection(PlayerController.Direction.Up);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10f);
        }
        private static void RestoreWindow(double at, float value, double remaining)
            => Call(State,"Acquire",at,.7f,1.5f,5f,new SavedItemStateData{itemId=Core,hasUnstableCoreRoll=true,
                unstableCoreMultiplier=value,unstableCoreSecondsRemaining=remaining});
        private static void Fire(){Physics.SyncTransforms();Call(attack,"RangedAttack");}
        private static Projectile[] Shots()=>UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void ClearShots(){foreach(var shot in Shots())shot.gameObject.SetActive(false);}
        private static bool RearShot(Projectile p)=>Get<HealthEffectSource>(p,"damageSource").EffectId.Contains(Rear);
        private static float Q()
        {
            var e=Enemy(player.transform.position+Vector3.forward*1.25f);var g=new Gate();
            Physics.SyncTransforms();using(e.BindDamageGate(g))Call(attack,"MeleeAttack");e.gameObject.SetActive(false);
            return g.Hits.Where(h=>h.source.EffectId.Contains("basic/melee")).Sum(h=>h.damage);
        }
        private static void Timeline()
        {
            UnityEngine.Random.InitState(5701);Start(Core);double now=Time.timeAsDouble;
            var saved=Saved();Check(saved.hasUnstableCoreRoll,"first draw before any attack or renderer");
            Equal(5,(float)saved.unstableCoreSecondsRemaining,"first window starts at acquisition");
            Check(!inv.TryAcquireItem(Core,out _),"unique item");
            float first=Current, next=At(now+5);
            Check(first>=.7f && first<=1.5f && next!=first,"first and second valid rolls");
            Equal(first,At(now+4.999999),"one microsecond before transition");
            Equal(next,At(now+5),"boundary uses new roll");
            Equal(first,At(now+1),"historical lookup after later read");
            var global=UnityEngine.Random.state;
            double sum=0;
            for(int i=0;i<8192;i++)
            {
                double start=now+i*5d;float v=At(start);
                if (v < .7f || v > 1.5f || At(start+4.9999)!=v) throw new InvalidOperationException("bad roll in window "+i);
                report.histogram[Math.Min(7,(int)((v-.7f)/.1f))]++;sum+=v;
                report.min=Mathf.Min(report.min,v);report.max=Mathf.Max(report.max,v);
            }
            report.sampledWindows=8192; report.mean=(float)(sum/report.sampledWindows);
            Check(Mathf.Abs(report.mean-1.1f)<.015f && report.min<.702f && report.max>1.498f
                && report.histogram.All(n=>n>855 && n<1195),"fixed-seed histogram covers all eight equal-width bins");
            for(int i=0;i<30;i++){effects.ReadBasicAttackSummary();attack.ReadBasicAttackDisplay();Saved();}
            Check(global.Equals(UnityEngine.Random.state),"reads, idle intervals, HUD and saves leave global RNG untouched");
            Equal(first,Current,"future probes never advance the current window");
            foreach(float basePower in new[]{0f,.05f,10f,40f})
            {
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,basePower);
                Equal(basePower*first,Q(),"Q scales new attack stat, same roll");
                Fire();Equal(basePower*first,Get<float>(Shots().Single(),"damage"),"W uses same ratio");ClearShots();
            }
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
            Acquire(Eye);Equal(first,Current,"unrelated pickup keeps roll");inv.RemoveItem(Eye);Equal(first,Current,"unrelated removal keeps roll");
            Fire();var old=Shots().Single();Check(inv.RemoveItem(Core),"remove 057");
            var victim=Enemy(Origin+Vector3.right*3);var gate=new Gate();using(victim.BindDamageGate(gate))Hit(old,victim);
            Equal(10*first,gate.Hits.Single().damage,"in-flight damage survives disposal");
            Equal(10,Q(),"neutral next Q");ClearShots();Fire();Equal(10,Get<float>(Shots().Single(),"damage"),"neutral next W");
            Acquire(Core);Check(Current!=first && Math.Abs(Saved().unstableCoreSecondsRemaining-5d)<1e-9,"new acquisition has fresh roll and clock");
            effects.enabled=false;inv.RemoveItem(Core);Acquire(Core);Check(effects.ReadBasicAttackSummary().RandomMultiplierInitialized && Math.Abs(Saved().unstableCoreSecondsRemaining-5d)<1e-9,"disabled removal and fresh acquisition");
        }
        private static void Partners()
        {
            var partners=Beams.Concat(Splits).Concat(Piercing).Concat(Walls).Concat(new[]{"double_core","triple_core",
                Rear,Blast,Eye,Flow,Heat,Spasm,Tentacle,"dense_muscle","hardened_muscle","homing_cell","hypertrophy_cell"});
            foreach(string other in partners)
            foreach(var ids in Orders(new[]{Core,other}))
            {
                Start(ids);float r=Current;
                if(other==Flow)Call(Get<object>(Get<object>(effects,"timed"),"rampage"),"Advance",true,24d,8f,4f,3);
                float basis=other==Flow?10.75f:other==Eye?12.5f:other=="dense_muscle"?11f:other=="hardened_muscle"?12f:10f;
                Equal(basis*r,Q(),"Q flat bonuses before 057 "+other);
                Equal(basis*r,attack.ReadBasicAttackDisplay().MeleeDamage,"HUD Q in composite loadout");
                if(other==Spasm)Equal(.6875f,attack.ReadBasicAttackDisplay().MeleeInterval,"056 only changes Q rate/range");
                if(other==Heat)
                {
                    for(int i=0;i<8;i++)effects.NotifyBasicAttackPerformed(basis*r,~0,8,Vector3.forward);
                    player.GetComponent<Health>().ResetHealth();
                    var enemy=Enemy(player.transform.position+Vector3.left*1.65f);var g=new Gate();
                    using(enemy.BindDamageGate(g))Fire();
                    Equal(1.5f*basis*r,g.Hits.Single().damage,"052 scales original not twice");
                }
                else if(other==Tentacle)
                {
                    var clock=Get<object>(Get<object>(effects,"timed"),"tentacleClock");Set(clock,"nextStrike",Time.timeAsDouble);
                    var e=Enemy(player.transform.position+Vector3.left*1.5f);var g=new Gate();
                    using(e.BindDamageGate(g))Call(effects,"UpdateTentacleAutoAttack");
                    Equal(3,g.Hits.Single().damage,"054 uses attack power directly");Fire();
                }
                else if(Beams.Contains(other))
                {
                    var e=Enemy(Origin+Vector3.forward*4);var g=new Gate();using(e.BindDamageGate(g))Fire();
                    Equal(basis*r*new[]{.2f,.25f,.3f}[Array.IndexOf(Beams,other)],g.Hits.Single().damage,"beam damage scales one time");
                }
                else Fire();
                if(!Beams.Contains(other))
                {
                    var shots=Shots();int count=other=="double_core"||other==Rear?2:other=="triple_core"?3:1;
                    Check(shots.Length==count,"forward and rear count "+other);
                    float expected=basis*r*(other==Blast||other=="double_core"?.7f:other=="triple_core"?.5f:1);
                    var p=shots.First(s=>!RearShot(s));
                    Check(shots.Where(v=>!RearShot(v)).All(v=>Mathf.Abs(Get<float>(v,"damage")-expected)<.0002f),"shared roll for every front shot");
                    if(other==Rear)Equal(basis*r*.75f,Get<float>(shots.Single(RearShot),"damage"),"rear damage same roll");
                    if(other=="hypertrophy_cell")Equal(10,Get<float>(p,"pulseRangeBudget"),"046 range unaffected");
                    if(other=="homing_cell")Equal(8,Get<float>(p,"homingRadius"),"045 radius unaffected");
                    if(Walls.Contains(other))Check(Get<int>(p,"remainingBounces")==new[]{1,3,4}[Array.IndexOf(Walls,other)],"reflection budget");
                    var e=Enemy(Origin+Vector3.right*2);var g=new Gate();
                    var side=other==Blast?Enemy(e.transform.position+Vector3.right):null;var splash=new Gate();
                    using(side?.BindDamageGate(splash))using(e.BindDamageGate(g))Hit(p,e);Equal(expected,g.Hits.Single().damage,"direct impact");
                    if(other==Blast)Equal(expected,splash.Hits.Single().damage,"049 splash copies scaled contact");
                    if(Piercing.Contains(other))
                    {
                        var e2=Enemy(Origin+Vector3.right*6);var g2=new Gate();using(e2.BindDamageGate(g2))Hit(p,e2);
                        Equal(expected*(other==Piercing[2]?.9f:.75f),g2.Hits.Single().damage,"pierce falloff");
                    }
                    if(Splits.Contains(other))
                    {
                        var children=Shots().Where(v=>Get<Projectile.SpawnKind>(v,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                        Check(children.Length==2,"split once");
                        foreach(var child in children)Equal(expected*new[]{.2f,.35f,.45f}[Array.IndexOf(Splits,other)],Get<float>(child,"damage"),"split inherits hit ratio");
                    }
                }
                Check(inv.RemoveItem(other),"remove partner");Equal(r,Current,"057 unchanged after partner discard");
                ClearShots();Fire();Equal(10*r,Get<float>(Shots().Single(),"damage"),"W after partner discard");report.acquisitionOrders++;
            }
        }
        private static void OverheatCallback()
        {
            foreach(bool owned in new[]{false,true})
            foreach(bool beam in new[]{false,true})
            {
                Start(Heat);
                if(owned) {Acquire(Core);RestoreWindow(Time.timeAsDouble,1.4f,4.8);}
                if(beam) Acquire(Beams[1]);
                player.GetComponent<Health>().ResetHealth();
                for(int i=0;i<9;i++)effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
                var side=Enemy(player.transform.position+Vector3.left*1.6f);var active=Enemy(Origin+Vector3.forward*4);
                var overheat=new Gate();var hit=new Gate();bool changed=false;
                overheat.Callback=source=>{
                    if(changed || !source.EffectId.Contains(Heat))return;
                    changed=true;if(owned)inv.RemoveItem(Core);else Acquire(Core);
                };
                using(side.BindDamageGate(overheat))using(active.BindDamageGate(hit))Fire();
                Check(changed,"057 changed during actual 052 proc");
                Equal((owned?14:10)*1.5f,overheat.Hits.Single().damage,"overheat sampled ratio before callbacks");
                if(beam) Equal((owned?14:10)*.25f,hit.Hits.Single().damage,"same beam retains attack-start roll");
                else Equal(owned?14:10,Get<float>(Shots().Single(),"damage"),"same W retains attack-start roll");
            }
        }
        private static void CatchUp()
        {
            foreach(bool retire in new[]{false,true})
            {
                Start(Beams[1],Core);double now=Time.timeAsDouble;
                var e=Enemy(Origin+Vector3.forward*4);Set(attack,"lastAttackTime",float.NegativeInfinity);
                Call(attack,"TickSustainedBeam",now,.75f);
                RestoreWindow(now-2,.72f,1.8); // First new roll at now-.20.
                float newer=At(now);
                Set(attack,"lastSustainedPulseTime",now-.6);Set(attack,"lastBasicAttackEventTime",now-.6);
                if(retire){inv.RemoveItem(Core);Acquire(Core);}
                var g=new Gate();
                using(e.BindDamageGate(g)) Call(attack,"TickSustainedBeam",now,.75f);
                Check(g.Hits.Count==2,"two overdue pulses in one call");
                Equal(2.5f*.72f,g.Hits[0].damage,"first pulse reads older five-second window");
                Equal(2.5f*newer,g.Hits[1].damage,"second pulse reads next window");
                report.overdueBeamDamage.AddRange(g.Hits.Select(h=>h.damage));
                Call(attack,"StopSustainedBeam",false);
            }
            Start(Beams[1]);var victim=Enemy(Origin+Vector3.forward*4);double t=Time.timeAsDouble;
            Set(attack,"lastAttackTime",float.NegativeInfinity);Call(attack,"TickSustainedBeam",t,.75f);
            Set(attack,"lastSustainedPulseTime",t-.6);Set(attack,"lastBasicAttackEventTime",t-.6);
            Acquire(Core);
            var neutral=new Gate();using(victim.BindDamageGate(neutral))Call(attack,"TickSustainedBeam",t,.75f);
            Check(neutral.Hits.Count==2 && neutral.Hits.All(h=>Mathf.Abs(h.damage-2.5f)<.0001f),"old pulses before pickup get no 057 bonus");
            Call(attack,"StopSustainedBeam",false);
        }
        private static IEnumerator ReservationsAndSkills()
        {
            float chance=Get<float>(effects,"cellProliferationChance");Set(effects,"cellProliferationChance",1f);
            try
            {
                foreach(bool beam in new[]{false,true})
                foreach(var ids in Orders(new[]{Core,Repeat}))
                {
                    Start(ids);if(beam)Acquire(Beams[1]);RestoreWindow(Time.timeAsDouble,.73f,.25);
                    var e=Enemy(Origin+Vector3.forward*4);var g=new Gate();
                    using(e.BindDamageGate(g))
                    {
                        Fire();ClearShots();yield return new WaitForSeconds(.32f);Check(Current!=.73f,"new active roll during delay");
                        if(ids[0]==Core)inv.RemoveItem(Core);
                        yield return new WaitForSeconds(.23f);
                        if(beam)Equal(10*.73f*.25f*.7f,g.Hits.Last().damage,"reserved 050 beam retains old ratio");
                        else Equal(10*.73f*.7f,Get<float>(Shots().Single(),"damage"),"reserved 050 W retains old ratio");
                    }
                    report.acquisitionOrders++;
                }
                foreach(string id in new[]{Poisons[0],Bleeds[0]})
                foreach(var ids in Orders(new[]{id,Core}))
                {
                    Start(ids);RestoreWindow(Time.timeAsDouble,1.42f,.3);
                    var e=Enemy(Origin+Vector3.forward*3);var g=new Gate();
                    using(e.BindDamageGate(g)){Fire();Hit(Shots().Single(),e);yield return new WaitForSeconds(1.1f);}
                    Equal(14.2f,g.Hits.First().damage,"status carrier");Equal(14.2f*.15f,g.Hits[1].damage,"scheduled status tick retains original boosted hit");
                    report.acquisitionOrders++;
                }
            }
            finally{Set(effects,"cellProliferationChance",chance);}
            var skills=player.GetComponent<PlayerClassSkillController>();var cfg=Get<object>(skills,"mageSkill2");float delay=Get<float>(cfg,"detonationDelay");
            float[] previous=null;
            try
            {
                Set(cfg,"detonationDelay",.1f);
                foreach(bool owned in new[]{false,true})
                {
                    Start(owned?new[]{Core}:Array.Empty<string>());if(owned)RestoreWindow(Time.timeAsDouble,1.43f,4);
                    var e=Enemy(player.transform.position+Vector3.forward*1.2f);var g=new Gate();
                    using(e.BindDamageGate(g)){Call(skills,"ExecuteWarriorSkill1Cleave");skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteMageSkill2",e));yield return new WaitForSeconds(.22f);}
                    Check(g.Hits.Count==2,"two actual E/R hits");
                    if(owned)Check(g.Hits.Select(h=>h.damage).SequenceEqual(previous),"E/R unaffected");
                    else previous=g.Hits.Select(h=>h.damage).ToArray();
                }
            }
            finally{Set(cfg,"detonationDelay",delay);}
        }
        private static void Continue()
        {
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out var why)&&SaveService.TryRestorePendingSession(out _,out why),"load actual Normal slot "+why);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);player.FaceDirection(PlayerController.Direction.Up);
        }
        private static IEnumerator Disk()
        {
            foreach(var ids in new[]{new[]{Core},new[]{Core,Eye},new[]{Eye,Core},new[]{Core,Blast,Rear},new[]{Rear,Blast,Core},new[]{Beams[1],Core},new[]{Eye},Array.Empty<string>()})
            {
                Start(ids);bool owned=ids.Contains(Core);float original=Current;
                yield return new WaitForSeconds(.35f);
                double left=owned?Saved().unstableCoreSecondsRemaining:0;
                Check(SaveService.TrySaveActiveRun(out var reason),"save "+reason);Reset(Core);Continue();
                Check(inv.AcquiredItems.Select(a=>a.ItemId).SequenceEqual(ids),"restored owned order");
                if(owned)
                {
                    Equal(original,Current,"exact saved ratio");Check(Math.Abs(Saved().unstableCoreSecondsRemaining-left)<.00001,"exact saved remaining time");
                    Equal((10+(ids.Contains(Eye)?2.5f:0))*original,Q(),"actual restored Q");
                    if(ids.Contains(Beams[1]))
                    {
                        var e=Enemy(Origin+Vector3.forward*4);var g=new Gate();using(e.BindDamageGate(g))Fire();
                        Equal(2.5f*original,g.Hits.Single().damage,"restored beam");
                    }
                    else
                    {
                        Fire();var front=Shots().First(v=>!RearShot(v));Equal((10+(ids.Contains(Eye)?2.5f:0))*original*(ids.Contains(Blast)?.7f:1),Get<float>(front,"damage"),"restored W");
                    }
                }
                else {Check(!inv.ContainsItem(Core) && !effects.ReadBasicAttackSummary().HasRandomMultiplier,"absent in slot");Equal(1,Current,"neutral restored ratio");}
                report.diskRestores++;
            }
            Start(Core);yield return new WaitForSeconds(2.1f);
            var saved=Saved();report.savedMultiplier=saved.unstableCoreMultiplier;report.savedRemaining=saved.unstableCoreSecondsRemaining;
            Check(SaveService.TrySaveActiveRun(out var error),"save partly elapsed window "+error);
            for(int i=0;i<3;i++)
            {
                Continue();report.diskRestores++;report.restoredMultiplier=Current;
                Equal(report.savedMultiplier,Current,"same saved roll at every continue");
                Check(Math.Abs(Saved().unstableCoreSecondsRemaining-report.savedRemaining)<.000001,"same saved remaining time");
                report.nextAfterRestoringSameSlot.Add(At(Time.timeAsDouble+report.savedRemaining+.0001));
            }
            Check(report.nextAfterRestoringSameSlot.Distinct().Count()==3,"future draws not replayed from slot");
            double begin=Time.timeAsDouble;float last=Current;float scale=Time.timeScale;
            try {Time.timeScale=0;for(int i=0;i<7;i++)yield return null;Check(Current==last && Math.Abs(Saved().unstableCoreSecondsRemaining-report.savedRemaining)<.00001,"pause freezes value and remaining period");}
            finally {Time.timeScale=scale;}
            while(Current==last && Time.timeAsDouble-begin<5.5)yield return null;
            report.untilRealReroll=Time.timeAsDouble-begin;
            Check(Math.Abs(report.untilRealReroll-report.savedRemaining)<.022,"real-time expiry after continue");
            Equal(report.nextAfterRestoringSameSlot.Last(),Current,"actual new roll at saved expiry");
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Core}});Check(Saved().hasUnstableCoreRoll && Math.Abs(Saved().unstableCoreSecondsRemaining-5d)<1e-9,"old slot without state starts full window");
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Core,hasUnstableCoreRoll=true,unstableCoreMultiplier=float.NaN,unstableCoreSecondsRemaining=-1}});
            Check(float.IsFinite(Current) && Math.Abs(Saved().unstableCoreSecondsRemaining-5d)<1e-9,"invalid slot resets safely");
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Core,hasUnstableCoreRoll=true,unstableCoreMultiplier=1.3f,unstableCoreSecondsRemaining=0}});
            var due=Saved();
            Check(Math.Abs(due.unstableCoreSecondsRemaining-5d)<1e-9 && Current==due.unstableCoreMultiplier && Current!=1.3f,"saved zero remaining rolls once immediately");
            Start(Core);RestoreWindow(Time.timeAsDouble,1.25f,3);
            Call(effects,"UpdateUnstableCoreOverlay");
            var overlay=Get<SpriteRenderer>(effects,"unstableCoreOverlay");Check(overlay.enabled,"body tint active");
            effects.enabled=false;Check(!overlay.enabled,"disabled visual cleared");
            inv.RemoveItem(Core);Check(!overlay.enabled && Current==1f,"discard while disabled clears tint and damage");
            Acquire(Core);RestoreWindow(Time.timeAsDouble,1.25f,3);
            var ui=player.GetComponent<StatUI>();Call(ui,"Show");Check(Get<UnityEngine.UI.Text>(ui,"contentText").text.Contains("125.0%"),"actual stat panel shows current roll");Call(ui,"Hide");
        }
        public static void Run(){report=new Report();HubItemPlayMode.Run("unstableItem",report,Cases);}
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);var point=Get<Transform>(attack,"firePoint");var anchor=new GameObject("057 test beam origin");anchor.transform.position=Origin;
            var random=UnityEngine.Random.state;
            try
            {
                Set(attack,"firePoint",anchor.transform);Timeline();Partners();OverheatCallback();CatchUp();
                var reserve=ReservationsAndSkills();while(reserve.MoveNext())yield return reserve.Current;
                var disk=Disk();while(disk.MoveNext())yield return disk.Current;
            }
            finally {Set(attack,"firePoint",point);UnityEngine.Object.Destroy(anchor);Reset();UnityEngine.Random.state=random;}
        }
    }
}
