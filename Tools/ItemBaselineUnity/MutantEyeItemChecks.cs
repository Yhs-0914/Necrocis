using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class MutantEyeItemChecks
    {
        private const string Eye = "mutant_eye", Double = "double_core", Triple = "triple_core";
        private const string Homing = "homing_cell", Size = "hypertrophy_cell", Rear = "laryngeal_nerve";
        private const string Blast = "explosive_blood_cell", Repeat = "cell_proliferation", Heat = "overheated_organ";
        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores, sampledVolleys, overheatCallbacks, repeatTransitions;
            public float minAxis, maxAxis, widestPellet;
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("eyeItem", report, Cases);
        }
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void ClearShots() { foreach (var p in Shots()) p.gameObject.SetActive(false); }
        private static Vector3 Dir(Projectile p) => Get<Vector3>(p, "moveDirection");
        private static float Angle(Vector3 d) => Vector3.SignedAngle(Vector3.forward, d, Vector3.up);
        private static bool RearShot(Projectile p) => Get<HealthEffectSource>(p,"damageSource").EffectId.Contains(Rear);
        private static void Face() => player.FaceDirection(PlayerController.Direction.Up);
        private static void Fire() { Physics.SyncTransforms(); Call(attack, "RangedAttack"); }
        private static void Start(params string[] ids)
        {
            Reset(ids);
            Face();
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
        }
        private static void BasicAndCores()
        {
            foreach (var cores in new[]{Array.Empty<string>(), new[]{Double}, new[]{Triple}, new[]{Double,Triple}})
            foreach (var ids in Orders(cores.Concat(new[]{Eye}).ToArray()))
            {
                Start(ids);
                var count = cores.Length == 2 ? 4 : cores.Contains(Double) ? 2 : cores.Contains(Triple) ? 3 : 1;
                var fraction = count == 1 ? 1f : count == 2 ? .7f : .5f;
                var display = attack.ReadBasicAttackDisplay();
                Equal(12.5f,display.MeleeDamage,"Q readout");
                Check(!inv.TryAcquireItem(Eye,out _),"duplicate refused");
                var close = Enemy(player.transform.position + Vector3.forward * 1.2f);
                var melee = new Gate();
                using (close.BindDamageGate(melee)) Call(attack,"MeleeAttack");
                Equal(12.5f,melee.Hits.Single().damage,"Q direct damage");
                var victim = Enemy(Origin + Vector3.forward * 3);
                var gate = new Gate();
                int samples = cores.Length == 0 ? 256 : 24;
                for (int j=0;j<samples;j++)
                {
                    UnityEngine.Random.InitState(5300+j);
                    Fire();
                    var shots = Shots().OrderBy(p=>Angle(Dir(p))).ToArray();
                    Check(shots.Length == count,"one native forward bundle");
                    float center = shots.Average(p=>Angle(Dir(p)));
                    Check(Mathf.Abs(center)<=20.001f,"bundle center within ±20 degrees");
                    report.minAxis=Mathf.Min(report.minAxis,center);report.maxAxis=Mathf.Max(report.maxAxis,center);
                    for (int i=0;i<count;i++)
                    {
                        float angle=Angle(Dir(shots[i]));
                        Check(Mathf.Abs(angle-center-(i-(count-1)*.5f)*effects.GetSpreadAngleForCount(count))<.003f,"authored spread follows the shared axis");
                        Equal(12.5f*fraction,Get<float>(shots[i],"damage"),"bonus precedes division");
                        report.widestPellet=Mathf.Max(report.widestPellet,Mathf.Abs(angle));
                    }
                    if (j==0) using(victim.BindDamageGate(gate)) foreach(var p in shots) Hit(p,victim);
                    ClearShots(); report.sampledVolleys++;
                }
                Check(gate.Hits.Count==count && gate.Hits.All(h=>Mathf.Abs(h.damage-12.5f*fraction)<.0002f),"actual contact for every front shot");
                Fire();var old=Shots().First();
                float oldAngle=Angle(Dir(old));
                Check(inv.RemoveItem(Eye),"remove from inventory during flight");
                Equal(oldAngle,Angle(Dir(old)),"existing flight retains axis");
                using(victim.BindDamageGate(gate)) Hit(old,victim);
                Equal(12.5f*fraction,gate.Hits.Last().damage,"existing flight retains damage");
                ClearShots();Fire();
                Equal(10*fraction,Get<float>(Shots()[0],"damage"),"next bundle after removal");
                Check(Mathf.Abs(Shots().Average(p=>Angle(Dir(p))))<.001f,"next bundle centered on facing");
                report.acquisitionOrders++;
            }
            Check(report.minAxis < -19 && report.maxAxis > 19 && report.widestPellet > 20,"both deflections and outer shots beyond 20 degrees observed");
        }
        private static void Partners()
        {
            foreach(string other in Piercing.Concat(Walls).Concat(Splits).Concat(new[]{Rear,Size,Homing,Blast}))
            foreach(var ids in Orders(new[]{Eye,other}))
            {
                Start(ids); Fire();
                var shot=Shots().Single(p=>!RearShot(p));
                float expected=other==Blast ? 8.75f : 12.5f;
                var target=Enemy(Origin + (Walls.Contains(other) ? Vector3.right * 5 : Vector3.forward * 2));
                var probe=new Gate();
                if(other==Rear)
                {
                    var rear=Shots().Single(RearShot);
                    Check(Vector3.Angle(Dir(rear), Vector3.back)<.01f,"048 unaffected reverse facing");
                    using(target.BindDamageGate(probe)) Hit(rear,target);
                    Equal(9.375f,probe.Hits.Single().damage,"048 takes 75% of boosted base");
                }
                if(other==Size) { Equal((.841f*1.23f),(float)Call(shot,"GetScaledHitCheckRadius"),"046 hit radius"); Equal(10,Get<float>(shot,"pulseRangeBudget"),"046 range"); }
                if(other==Homing)
                {
                    shot.transform.position=Origin;Call(shot,"ApplyHoming",1f);
                    Check(Vector3.Angle(Vector3.forward,Dir(shot))<.02f,"045 tracks after scattered projectile launch");
                }
                if(Walls.Contains(other))
                {
                    var dir=Dir(shot);shot.transform.position=Origin;
                    Wall(Origin+Vector3.forward*2,new Vector3(7,5,.15f));Travel(shot,2.3f);
                    Check(Vector3.Dot(Dir(shot),Vector3.Reflect(dir,Vector3.back))>.999f,"actual reflected angle follows scattered heading");
                }
                var nearby=other==Blast?Enemy(target.transform.position+Vector3.right*1.2f):null;
                var surrounding=new Gate();
                using(nearby?.BindDamageGate(surrounding))
                using(target.BindDamageGate(probe)) Hit(shot,target);
                Equal(expected,probe.Hits.Last().damage,"direct W after partner effects");
                if(other==Blast) Equal(expected,surrounding.Hits.Single().damage,"049 adjacent enemy takes adjusted base once");
                if(Piercing.Contains(other))
                {
                    var second=Enemy(Origin+Vector3.forward*6);var g=new Gate();
                    using(second.BindDamageGate(g))Hit(shot,second);
                    Equal(expected*(other==Piercing[2]?.9f:.75f),g.Hits.Single().damage,"piercing attenuation");
                }
                if(Splits.Contains(other))
                {
                    var children=Shots().Where(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                    Check(children.Length==2,"two children from actual contact");
                    float fraction = new[]{.2f,.35f,.45f}[Array.IndexOf(Splits,other)];
                    foreach(var p in children) Equal(expected*fraction,Get<float>(p,"damage"),"split scales boosted parent once");
                }
                report.acquisitionOrders++;
            }
        }

        private static Vector3[] ChannelAxes() =>
            ((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>()
                .Select(v=>BeamSegment(v.GetComponent<LineRenderer>()).normalized).ToArray();
        private static void Pulse()
        {
            Set(attack,"lastAttackTime",float.NegativeInfinity);
            Set(attack,"lastBasicAttackEventTime",double.NegativeInfinity);
            Call(attack,"TickSustainedBeam",Time.timeAsDouble,.75f);
        }
        private static void BeamPriority()
        {
            foreach(string beam in Beams)
            foreach(var ids in Orders(new[]{Eye,Homing,beam}))
            {
                Start(ids); Acquire(Rear);
                var axis=Quaternion.Euler(0,33,0)*Vector3.forward;
                var front=Enemy(Origin+axis*5);var rear=Enemy(Origin-axis*5);
                var fg=new Gate();var rg=new Gate();
                using(front.BindDamageGate(fg))using(rear.BindDamageGate(rg))
                {
                    Pulse();
                    var lines=ChannelAxes();
                    Check(lines.Length==2 && Vector3.Angle(lines[0],axis)<.02f && Vector3.Angle(lines[1],-axis)<.02f,"045 target directs front and opposite rear");
                    float expected=12.5f*new[]{.2f,.25f,.3f}[Array.IndexOf(Beams,beam)];
                    Equal(expected,fg.Hits.Single().damage,"front beam landed");
                    Equal(expected*.75f,rg.Hits.Single().damage,"048 rear beam landed");
                    Vector3 firstPosition = front.transform.position;
                    front.transform.position = Origin + Vector3.right * 12;
                    Physics.SyncTransforms();
                    Call(attack,"RefreshSustainedBeamVisuals");
                    float sampled=Get<float>(attack,"sustainedAccuracyAngle");
                    Check(Mathf.Abs(Angle(ChannelAxes()[0])-sampled)<.005f,"target loss restores this pulse's scatter without reroll");
                    front.transform.position = firstPosition;
                    Physics.SyncTransforms();
                    Call(attack,"RefreshSustainedBeamVisuals");
                    Check(Vector3.Angle(ChannelAxes()[0],axis)<.02f && fg.Hits.Count==1,"visual reacquires between pulses without extra damage");
                    Call(attack,"StopSustainedBeam",false);
                }
                report.acquisitionOrders++;
            }
            Start(Eye,Homing,Beams[1]);
            var far=Enemy(Origin+Vector3.forward*5);
            Wall(Origin+Vector3.forward*2,new Vector3(3,10,.2f));
            UnityEngine.Random.InitState(530);Pulse();
            float offset=Angle(ChannelAxes().Single());
            Check(Mathf.Abs(offset)>1f && Mathf.Abs(offset)<=20.001f,"occluded target does not suppress scatter");
            Call(attack,"StopSustainedBeam",false);
            Start(Eye,Homing,Beams[1],Double,Triple);far=Enemy(Origin+Vector3.forward*6);
            Pulse();
            var angles=ChannelAxes().Select(Angle).OrderBy(x=>x).ToArray();
            Check(angles.Length==4 && Mathf.Abs(angles.Average())<.001f,"valid collinear target locks bundle center");
            for(int i=1;i<angles.Length;i++)Check(Mathf.Abs(angles[i]-angles[i-1]-effects.GetSpreadAngleForCount(4))<.003f,"guided core fan spacing");
            Call(attack,"StopSustainedBeam",false);
        }
        private static void HeatCallback()
        {
            foreach(bool owned in new[]{true,false})
            foreach(bool beam in new[]{true,false})
            {
                Start(Heat); if(owned)Acquire(Eye);if(beam)Acquire(Beams[1]);
                player.GetComponent<Health>().ResetHealth();
                var close=Enemy(player.transform.position+Vector3.right*1.7f);
                var gate=new Gate();bool callback=false;
                gate.Callback=source=>{
                    if(callback||!source.EffectId.Contains(Heat))return;
                    callback=true;
                    if(owned)Check(inv.RemoveItem(Eye),"remove 053 inside 052 hit");else Acquire(Eye);
                };
                for(int i=0;i<9;i++)effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
                UnityEngine.Random.InitState(530);
                using(close.BindDamageGate(gate)) { if(beam)Pulse();else Fire(); }
                Check(callback,"inventory changed during overheat explosion");
                Equal((owned?12.5f:10)*1.5f,gate.Hits.First().damage,"052 uses original attack's base");
                float angle = beam ? Angle(ChannelAxes().First()) : Angle(Dir(Shots().Single()));
                if(owned)Check(Mathf.Abs(angle)>1 && Mathf.Abs(angle)<=20.001f,"started with eye and kept scatter");else Equal(0,angle,"started without eye");
                if(beam)Call(attack,"StopSustainedBeam",false);
                else Equal(owned?12.5f:10,Get<float>(Shots().Single(),"damage"),"started W damage survives inventory change");
                report.overheatCallbacks++;
            }
        }
        private static void SaveAndRestore()
        {
            foreach(var ids in new[]{new[]{Eye},new[]{Eye,Double},new[]{Double,Eye},new[]{Eye,Rear,Blast},new[]{Homing,Beams[1],Eye},new[]{Eye,Beams[1],Homing}, new[]{Double},Array.Empty<string>()})
            {
                Start(ids);bool has=ids.Contains(Eye);
                Check(SaveService.TrySaveActiveRun(out var why),"save Normal "+why);
                if(has)inv.RemoveItem(Eye);else Acquire(Eye);
                Reset(Eye);Fire();var stale=Shots().Single();
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out why) && SaveService.TryRestorePendingSession(out _,out why),"load Normal "+why);
                Check(!stale.gameObject.activeSelf && inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(ids),"saved order and stale flight cleared");
                Face();player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
                Equal(has?2.5f:0f,effects.GetOutgoingBasicDamageFlatBonus(),"restored base bonus");
                Equal(has?20f:0f,effects.GetAccuracyPenaltyAngle(),"restored angular limit");
                if(ids.Any(Beams.Contains))
                {
                    var target=Enemy(Origin+Vector3.forward*4);var gate=new Gate();
                    using(target.BindDamageGate(gate))Pulse();
                    Equal(3.125f,gate.Hits.Single().damage,"restored 045+011 direct contact");
                    Check(Mathf.Abs(Angle(ChannelAxes().Single()))<.001f,"restored collinear target suppresses scatter");
                    Call(attack,"StopSustainedBeam",false);
                }
                else
                {
                    Fire();var front=Shots().Where(p=>!RearShot(p)).ToArray();
                    float expected=(has?12.5f:10)*(ids.Contains(Blast)?.7f:1)*(ids.Contains(Double)?.7f:1);
                    Equal(expected,Get<float>(front.First(),"damage"),"next projectile from disk state");
                    Check(front.Length==(ids.Contains(Double)?2:1),"restored count");
                }
                report.diskRestores++;
            }
        }
        private static void OtherRemovalAndGain()
        {
            Start(Double,Blast,Eye);
            Check(inv.RemoveItem(Double) && inv.RemoveItem(Blast), "remove other partners, retain eye");
            Fire();
            var projectile = Shots().Single();
            Equal(12.5f, Get<float>(projectile, "damage"), "removing 043/049 retains eye strength");
            Check(Mathf.Abs(Angle(Dir(projectile))) > .001f, "removing partners retains eye scatter");
            Start(); Fire();
            projectile = Shots().Single();
            Acquire(Eye);
            var target = Enemy(Origin + Vector3.right * 4);
            var gate = new Gate();
            using (target.BindDamageGate(gate)) Hit(projectile, target);
            Equal(10, gate.Hits.Single().damage, "equipping in flight does not increase old shot");
            Fire();
            Equal(12.5f, Get<float>(Shots().Single(), "damage"), "next shot gets the bonus");
            foreach (var ids in Orders(new[] { Eye, Heat }))
            {
                Start(ids);
                player.GetComponent<Health>().ResetHealth();
                var side = Enemy(player.transform.position + Vector3.right * 1.6f);
                gate = new Gate();
                for (int i=0;i<9;i++) effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
                using (side.BindDamageGate(gate)) Fire();
                Equal(18.75f, gate.Hits.Single().damage, "052 burst in both acquisition orders");
                Equal(12.5f, Get<float>(Shots().Single(),"damage"), "tenth W keeps boosted base");
                report.acquisitionOrders++;
            }
        }
        private static IEnumerator StatusDamage()
        {
            foreach (string partner in new[] { Poisons[0], Bleeds[0] })
            foreach (var ids in Orders(new[] { Eye, partner }))
            {
                Start(ids);
                var target = Enemy(Origin + Vector3.forward * 3);
                var gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    Fire(); Hit(Shots().Single(), target);
                    yield return new WaitForSeconds(1.09f);
                }
                Check(gate.Hits.Count == 2, "direct hit and first status tick");
                Equal(12.5f, gate.Hits[0].damage, "direct status carrier base");
                Equal(1.875f, gate.Hits[1].damage, "15% of boosted contact, no second eye bonus");
                report.acquisitionOrders++;
            }
        }

        private static IEnumerator Skills()
        {
            var skills=player.GetComponent<PlayerClassSkillController>();
            var cfg=Get<object>(skills,"mageSkill2");
            float duration=Get<float>(cfg,"detonationDelay");
            var baseline=new List<float>();
            try
            {
                Set(cfg,"detonationDelay",.1f);
                foreach(bool equip in new[]{false,true})
                {
                    Start(equip?new[]{Eye}:Array.Empty<string>());
                    var e=Enemy(player.transform.position+Vector3.forward*1.2f);var g=new Gate();
                    using(e.BindDamageGate(g))
                    {
                        Call(skills,"ExecuteWarriorSkill1Cleave");Check(g.Hits.Count==1,"actual warrior E hit");
                        skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteMageSkill2",e));
                        yield return new WaitForSeconds(.22f);
                    }
                    Check(g.Hits.Count==2,"actual mage R hit");
                    if(equip) Check(g.Hits.Select(v=>v.damage).SequenceEqual(baseline),"E and R direct damage unchanged");
                    else baseline.AddRange(g.Hits.Select(v=>v.damage));
                }
            }
            finally { Set(cfg,"detonationDelay",duration); }
        }
        private static IEnumerator Reservations()
        {
            float chance=Get<float>(effects,"cellProliferationChance");Set(effects,"cellProliferationChance",1f);
            try
            {
                foreach(bool gain in new[]{false,true})
                foreach(var ids in Orders(new[]{Eye,Repeat}))
                {
                    Start(ids);if(gain)inv.RemoveItem(Eye);Fire();ClearShots();
                    if(gain)Acquire(Eye);else inv.RemoveItem(Eye);
                    yield return new WaitForSeconds(.54f);
                    var shot=Shots().Single();
                    Equal((gain?10:12.5f)*.7f,Get<float>(shot,"damage"),"050 reserves original damage");
                    float angle=Angle(Dir(shot));
                    if(gain)Check(Mathf.Abs(angle)>.0001f && Mathf.Abs(angle)<=20.001f,"later 050 gains current scatter");else Equal(0,angle,"later 050 loses scatter");
                    report.repeatTransitions++;
                    if (!gain) report.acquisitionOrders++;
                }
                foreach(int condition in new[]{0,1,2})
                {
                    Start(Eye,Homing,Beams[1],Repeat);
                    var oldAxis=Quaternion.Euler(0,42f,0)*Vector3.forward;
                    var first=Enemy(Origin+oldAxis*5);
                    var firstGate=new Gate();
                    using(first.BindDamageGate(firstGate))Fire();
                    Equal(3.125f,firstGate.Hits.Single().damage,"reserved original aimed at first target");
                    first.gameObject.SetActive(false);player.FaceDirection(PlayerController.Direction.Right);
                    var newAxis=Quaternion.Euler(0,-37f,0)*Vector3.forward;
                    var next=condition==1?Enemy(Origin+newAxis*5):null;
                    if(condition==2)inv.RemoveItem(Eye);
                    var secondGate=new Gate();
                    using(next?.BindDamageGate(secondGate))yield return new WaitForSeconds(.54f);
                    var line=UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None)
                        .Single(l=>l.GetComponent("PlayerBeamVisual")!=null);
                    float angle=Angle(BeamSegment(line));
                    if(condition==1)
                    {
                        Check(Mathf.Abs(angle+37)<.01f,"050 re-queries relative to original W facing");
                        Equal(3.125f*.7f,secondGate.Hits.Single().damage,"new target hit at reserved damage");
                    }
                    else if(condition==2)Check(Mathf.Abs(angle)<.001f,"removed 053 and lost target point along original facing");
                    else Check(Mathf.Abs(angle)>.001f && Mathf.Abs(angle)<=20.001f,"lost guide falls back to original W and current scatter");
                }
            }
            finally { Set(effects,"cellProliferationChance",chance); }
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            var point=Get<Transform>(attack,"firePoint");
            var anchor=new GameObject("053 test beam origin");anchor.transform.position=Origin;
            var random=UnityEngine.Random.state;
            try
            {
                Set(attack,"firePoint",anchor.transform);BasicAndCores();Partners();BeamPriority();HeatCallback();OtherRemovalAndGain();SaveAndRestore();
                var status=StatusDamage();while(status.MoveNext())yield return status.Current;
                var skills=Skills();while(skills.MoveNext())yield return skills.Current;
                var repeats=Reservations();while(repeats.MoveNext())yield return repeats.Current;
            }
            finally
            {
                UnityEngine.Random.state=random;Set(attack,"firePoint",point);UnityEngine.Object.Destroy(anchor);Reset();
            }
        }
    }
}
