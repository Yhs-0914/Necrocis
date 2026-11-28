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
    public static class BioResonanceItemChecks
    {
        private const string Id="bio_resonance", Heat="overheated_organ", Tentacle="organ_tentacle", Repeat="cell_proliferation";
        private const string Blast="explosive_blood_cell", Eye="mutant_eye", Flow="rampage_bloodflow", Core="unstable_core";
        [Serializable] private class Report : HubItemReport
        {
            public int acquisitionOrders,diskRestores;
            public List<float> phaseDamage=new List<float>();
            public List<string> boundaries=new List<string>();
        }
        private static Report report;
        private static void Start(params string[] ids)
        {
            Call(attack,"StopSustainedBeam",false);Reset(ids);player.FaceDirection(PlayerController.Direction.Up);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
        }
        private static EnemyController At(float x,float z) => Enemy(Origin+new Vector3(x,0,z));
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void ClearShots(){foreach(var p in Shots())p.gameObject.SetActive(false);}
        private static void Fire(){Physics.SyncTransforms();Call(attack,"RangedAttack");}
        private static float Impact(EnemyController e,float power=10,Projectile.SpawnKind kind=Projectile.SpawnKind.Normal)
        {
            var g=new Gate();using(e.BindDamageGate(g))Hit(Shot(e.transform.position,Vector3.forward,power,kind),e);
            return g.Hits.Single().damage;
        }
        private static float Preview(EnemyController e,float power=10)=>effects.ApplyPerTargetDamageModifiers(e,power);
        private static void ChainAndGates()
        {
            Start(Id);var a=At(0,3);var b=At(4,3);
            foreach(float expected in new[]{10,11,12,13,13})Equal(expected,Impact(a),"direct streak");
            for(int i=0;i<5;i++)Equal(10,Preview(b),"inspection of different enemy is pure");
            Equal(13,Impact(a),"inspection did not switch target");
            var gate=new Gate{Block=DamageBlockReason.Immune};
            using(b.BindDamageGate(gate))Hit(Shot(b.transform.position,Vector3.forward,10),b);
            Equal(13,Impact(a),"blocked contact on B leaves A");
            Equal(10,Impact(b),"new direct enemy");Equal(10,Impact(a),"A after B restarts");
            inv.RemoveItem(Id);Acquire(Id);
            float hp=a.Stats.CurrentHealth;Equal(.2f,Impact(a,.2f),"valid fractional first hit");
            Equal(hp,a.Stats.CurrentHealth,"zero whole HP lost");
            Equal(.22f,Impact(a,.2f),"fractional contact confirmed");Equal(12,Impact(a),"fractional record retained");
            foreach(var kind in new[]{Projectile.SpawnKind.SplitChild,Projectile.SpawnKind.VoidCellChild})
            {
                inv.RemoveItem(Id);Acquire(Id);Equal(10,Impact(b,10,kind),"no focus from auxiliary");
                Equal(10,Impact(b,10,kind),"auxiliary cannot seed even when repeated");
                Equal(10,Impact(a),"fresh primary");Equal(10,Impact(b,10,kind),"auxiliary on B base only");
                Equal(11,Impact(a,10,kind),"same-focus auxiliary advances");Equal(12,Impact(a),"primary sees auxiliary commit");
            }
            inv.RemoveItem(Id);Acquire(Id);
            var integerTarget=At(-4,4);
            for(int i=0;i<3;i++)Impact(integerTarget);
            float before=integerTarget.Stats.CurrentHealth;
            Equal(117,Impact(integerTarget,90),"exact decimal 30% on 90");
            Equal(117,before-integerTarget.Stats.CurrentHealth,"117 whole HP rather than a rounded-down ledger entry");
            // Confirm before synchronous health listeners. A rejected outer hit must not undo a nested accepted hit.
            inv.RemoveItem(Id);Acquire(Id);float nested=0;bool entered=false;
            void OnHealth(CharacterStats _,CharacterHealthChangedEventArgs delta)
            {
                if(entered)return;entered=true;
                // Inspect the exact next amount during HP dispatch, without replacing the recipient's damage gate.
                nested=Preview(a);
            }
            a.Stats.HealthChanged+=OnHealth;
            try{Equal(10,Impact(a),"outer hit");}finally{a.Stats.HealthChanged-=OnHealth;}
            Equal(11,nested,"committed before HP listeners");
            var veto=new Gate{Block=DamageBlockReason.Reflected};veto.Callback=_=>Impact(b);
            using(a.BindDamageGate(veto))Hit(Shot(a.transform.position,Vector3.forward,10),a);
            Equal(11,Impact(b),"reflected outer cannot reverse nested successful B");
            veto.Callback=_=>{inv.RemoveItem(Id);Acquire(Id);};veto.Block=DamageBlockReason.None;
            using(b.BindDamageGate(veto))Hit(Shot(b.transform.position,Vector3.forward,10),b);
            Equal(10,Impact(b),"old item ticket cannot attach to reacquisition");
        }
        private static IEnumerator TimeAndLife()
        {
            Start(Id);var a=At(0,3);float old=Time.captureDeltaTime;Time.captureDeltaTime=.125f;yield return null;
            try
            {
                Equal(10,Impact(a),"first timing hit");double t=Time.timeAsDouble;
                for(int i=0;i<24;i++)yield return null;
                Check(Math.Abs(Time.timeAsDouble-t-3)<.000001,"exact 3.000s in engine");Equal(11,Impact(a),"inclusive deadline");
                for(int i=0;i<25;i++)yield return null;
                Equal(10,Impact(a),"3.125s expires");
                var g=new Gate{Block=DamageBlockReason.Immune};for(int i=0;i<19;i++)yield return null;
                using(a.BindDamageGate(g))Hit(Shot(a.transform.position,Vector3.forward,10),a);
                for(int i=0;i<7;i++)yield return null;
                Equal(10,Impact(a),"immune contact did not extend last successful timestamp");
                var speed=Time.timeScale;try{Time.timeScale=0;for(int i=0;i<4;i++)yield return null;Equal(11,Preview(a),"pause holds time");}finally{Time.timeScale=speed;}
                for(int i=0;i<20;i++)yield return null;
                Equal(11,Impact(a,10,Projectile.SpawnKind.SplitChild),"matching auxiliary refresh at +2.5s");
                for(int i=0;i<16;i++)yield return null;
                Equal(12,Impact(a),"active chain at +4.5s from original thanks to auxiliary");
                inv.RemoveItem(Id);Acquire(Id);Equal(10,Impact(a),"fresh focus for suspension");
                var saved=a.CaptureSuspension();var life=a.LogicalLife;a.ReleaseForSuspension(saved);
                for(int i=0;i<34;i++)yield return null;
                var resumed=EnemyController.Acquire(null,"058 resumed enemy",5800);fixtures.Add(resumed.gameObject);
                resumed.PrepareSuspendedRestore(null,saved,new EnemySpawnContext(null,null));
                Check(resumed.PublishSuspendedRestore() && ReferenceEquals(life,resumed.LogicalLife),"native suspension restored identical logical enemy");
                Equal(11,Impact(resumed),"4.25s suspended does not consume active lifetime");
                // The same native handle now represents a different enemy.
                resumed.ConfigureWithContext(null,new EnemySpawnRuleConfig{name="058 replacement",maxHealth=1000,attackDamage=0,moveSpeed=0,enableContactDamage=false},
                    Origin,Origin,new EnemySpawnContext(null,null));
                Check(!ReferenceEquals(resumed.LogicalLife,life),"pool handle rebound to new logical enemy");
                Equal(10,Impact(resumed),"pooled replacement starts at base damage");
                report.boundaries.Add("3.000 accepted; 3.125 expired; 4.25 suspended preserved");
            }
            finally{Time.captureDeltaTime=old;}
        }
        private static void DirectGroups()
        {
            foreach(var ids in Orders(new[]{Id,Piercing[1]}))
            {
                Start(ids);var a=At(0,2);var b=At(0,4);var c=At(0,6);
                Fire();var p=Shots().Single();var ga=new Gate();var gb=new Gate();
                using(a.BindDamageGate(ga))using(b.BindDamageGate(gb)){Hit(p,a);Hit(p,b);}
                Equal(10,ga.Hits.Single().damage,"first pierced enemy becomes focus");Equal(7.5f,gb.Hits.Single().damage,"second pierced enemy is auxiliary");
                Equal(11,Impact(a),"piercing B did not displace A");ClearShots();Fire();p=Shots().Single();
                var blocked=new Gate{Block=DamageBlockReason.Immune};var gc=new Gate();
                using(a.BindDamageGate(blocked))using(c.BindDamageGate(gc)){Hit(p,a);Hit(p,c);}
                Equal(7.5f,gc.Hits.Single().damage,"second contact is first unblocked one");
                Equal(11,Impact(c),"first valid pierced recipient set focus");report.acquisitionOrders++;
            }
            foreach(string id in Beams)foreach(var ids in Orders(new[]{id,Id}))
            {
                Start(ids);var a=At(0,2.5f);var b=At(0,5);var first=new List<EnemyController>();
                var ga=new Gate();var gb=new Gate();ga.Callback=_=>first.Add(a);gb.Callback=_=>first.Add(b);
                using(a.BindDamageGate(ga))using(b.BindDamageGate(gb))Fire();
                Check(first.Count==2 && first.Distinct().Count()==2,"beam contacts two distinct enemies");
                Equal(11,Preview(first[0]),"beam first physical recipient focused");Equal(10,Preview(first[1]),"beam second recipient auxiliary");
                using(a.BindDamageGate(ga))using(b.BindDamageGate(gb))Fire();
                var logs=first[0]==a?ga.Hits:gb.Hits;Equal(logs[0].damage*1.1f,logs[1].damage,"second line pulse on first enemy");
                report.acquisitionOrders++;
            }
            Start(Id);var pos=player.transform.position;var one=Enemy(pos+new Vector3(.35f,0,1));var two=Enemy(pos+new Vector3(-.35f,0,1));
            var order=new List<EnemyController>();var g1=new Gate();var g2=new Gate();g1.Callback=_=>order.Add(one);g2.Callback=_=>order.Add(two);
            using(one.BindDamageGate(g1))using(two.BindDamageGate(g2))Call(attack,"MeleeAttack");
            Check(order.Count==2,"Q strikes both");Equal(11,Preview(order[0]),"Q first target");Equal(10,Preview(order[1]),"Q other hit preserves first focus");
            foreach(string id in new[]{"double_core","triple_core","laryngeal_nerve","homing_cell","hypertrophy_cell",Walls[1],Eye,Flow,Core,"muscle_spasm","heart_sniper"})
            foreach(var ids in Orders(new[]{Id,id}))
            {
                Start(ids);var e=At(0,3);
                if(id==Flow)Call(Get<object>(Get<object>(effects,"timed"),"rampage"),"Advance",true,24d,8f,4f,3);
                float basis=id==Eye?12.5f:id==Flow?10.75f:id==Core?10*effects.GetUnstableCoreMultiplierAt(Time.timeAsDouble):10f;
                Fire();var shots=Shots().OrderBy(p=>Get<HealthEffectSource>(p,"damageSource").EffectId.Contains("laryngeal_nerve")?1:0).ToArray();
                var gate=new Gate();using(e.BindDamageGate(gate))foreach(var p in shots)Hit(p,e);
                Check(gate.Hits.Count==shots.Length,"per projectile accepted");
                for(int j=0;j<shots.Length;j++)
                {
                    float frac=id=="double_core"?.7f:id=="triple_core"?.5f:id=="laryngeal_nerve"&&j==1?.75f:1;
                    Equal(basis*frac*(id=="heart_sniper"?1.25f:1f)*(1+.1f*Math.Min(3,j)),gate.Hits[j].damage,"actual combination "+id+" #"+j);
                }
                inv.RemoveItem(id);Equal(10*(1+.1f*Math.Min(3,shots.Length)),Preview(e),"remove partner keeps 058");
                inv.RemoveItem(Id);Acquire(Id);Equal(10,Impact(e),"discard and reacquire clears streak");
                report.acquisitionOrders++;
            }
            Start(Id,"double_core","triple_core");var multi=At(0,3);Fire();var gp=new Gate();using(multi.BindDamageGate(gp))foreach(var p in Shots())Hit(p,multi);
            Check(gp.Hits.Count==4,"four simultaneous direct pellets");for(int i=0;i<4;i++)Equal(5*(1+i*.1f),gp.Hits[i].damage,"actual four-pellet order");
        }
        private static void AreaAndSplit()
        {
            foreach(var ids in Orders(new[]{Id,Blast}))
            {
                Start(ids);var a=At(0,2);var b=At(1,2);Fire();var ga=new Gate();var gb=new Gate();
                using(a.BindDamageGate(ga))using(b.BindDamageGate(gb))Hit(Shots().Single(),a);
                Equal(7,ga.Hits.Single().damage,"049 direct");Equal(7,gb.Hits.Single().damage,"049 on unfocused B");
                Equal(11,Preview(a),"blast did not steal focus");Equal(10,Preview(b),"blast did not establish B");
                var blocked=new Gate{Block=DamageBlockReason.Immune};Fire();
                using(b.BindDamageGate(blocked))using(a.BindDamageGate(ga))Hit(Shots().Single(),b);
                Equal(7.7f,ga.Hits.Last().damage,"blast on current A advances even from blocked B");Equal(12,Preview(a),"only eligible splash advanced");
                report.acquisitionOrders++;
            }
            foreach(string id in Splits)foreach(var ids in Orders(new[]{Id,id}))
            {
                Start(ids);var a=At(0,2);var b=At(2,4);Fire();Hit(Shots().Single(),a);
                var pair=Shots().Where(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                var ga=new Gate();var gb=new Gate();using(b.BindDamageGate(gb))Hit(pair[0],b);using(a.BindDamageGate(ga))Hit(pair[1],a);
                float amt=10*new[]{.2f,.35f,.45f}[Array.IndexOf(Splits,id)];
                Equal(amt,gb.Hits.Single().damage,"actual split other target");Equal(amt*1.1f,ga.Hits.Single().damage,"actual split on focus");
                Equal(12,Preview(a),"first child did not steal focus");report.acquisitionOrders++;
            }
            foreach(var ids in Orders(new[]{Id,Tentacle}))
            {
                Start(ids);var p=player.transform.position;var a=Enemy(p+Vector3.left);var b=Enemy(p+Vector3.right*2);
                var clock=Get<object>(Get<object>(effects,"timed"),"tentacleClock");
                for(int i=0;i<2;i++){Set(clock,"nextStrike",Time.timeAsDouble);Call(effects,"UpdateTentacleAutoAttack");}
                Equal(12,Preview(a),"054 closer target counted twice");Equal(10,Preview(b),"054 other target did not switch");
                report.acquisitionOrders++;
            }
            foreach(var ids in Orders(new[]{Id,Heat}))
            {
                Start(ids);player.GetComponent<Health>().ResetHealth();
                var a=Enemy(player.transform.position+Vector3.left);var b=Enemy(player.transform.position+Vector3.right);
                var sequence=new List<EnemyController>();var ga=new Gate();var gb=new Gate();
                ga.Callback=_=>sequence.Add(a);gb.Callback=_=>sequence.Add(b);
                using(a.BindDamageGate(ga))using(b.BindDamageGate(gb))
                    for(int n=0;n<10;n++)effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
                Check(sequence.Count==2,"real 052 burst resolves both");Equal(11,Preview(sequence.First()),"052 first target established");Equal(10,Preview(sequence.Last()),"052 others auxiliary");report.acquisitionOrders++;
            }
        }
        private static void RearFocus()
        {
            foreach(bool beam in new[]{false,true})
            foreach(var ids in Orders(new[]{Id,"laryngeal_nerve"}))
            {
                Start(ids);if(beam)Acquire(Beams[1]);
                var a=At(0,4);var b=At(0,-4);var ga=new Gate();var gb=new Gate();
                for(int i=0;i<2;i++)
                {
                    using(a.BindDamageGate(ga))using(b.BindDamageGate(gb))
                    {
                        Fire();
                        if(!beam)
                        {
                            var shots=Shots();
                            var back=shots.Single(p=>Get<HealthEffectSource>(p,"damageSource").EffectId.Contains("laryngeal_nerve"));
                            Hit(back,b);Hit(shots.Single(p=>p!=back),a);
                        }
                    }
                }
                Equal(beam?2.75f:11f,ga.Hits[1].damage,"front A continues across rear B");
                Check(gb.Hits.Count==2 && gb.Hits.All(h=>Mathf.Abs(h.damage-(beam?1.875f:7.5f))<.0001f),"048 behind cannot start or switch focus");
                Equal(12,Preview(a),"048 leaves front streak");Equal(10,Preview(b),"048 does not build on B");
                report.acquisitionOrders++;
            }
        }
        private static void VoidAndBlockedFocus()
        {
            float chance=Get<float>(effects,"voidCellChance");Set(effects,"voidCellChance",1f);
            try
            {
                foreach(var ids in Orders(new[]{Id,"void_cell"}))
                {
                    Start(ids);
                    var a=Enemy(player.transform.position+Vector3.left*4);var b=Enemy(player.transform.position+Vector3.right*4);
                    Call(attack,"MeleeAttack");
                    var child=Shots().Single();Check(Get<Projectile.SpawnKind>(child,"spawnKind")==Projectile.SpawnKind.VoidCellChild,"real 060 created by Q");
                    var g=new Gate();using(b.BindDamageGate(g))Hit(child,b);
                    Equal(7,g.Hits.Single().damage,"060 on empty chain");
                    Equal(10,Preview(b),"060 cannot establish initial focus");Equal(10,Impact(a),"new focus");
                    Call(attack,"MeleeAttack");g=new Gate();using(a.BindDamageGate(g))Hit(Shots().Single(),a);
                    Equal(7.7f,g.Hits.Single().damage,"060 on focused A");
                    Equal(12,Preview(a),"matching 060 refreshes chain");
                    var immune=new Gate{Block=DamageBlockReason.Immune};using(b.BindDamageGate(immune))Hit(Shot(b.transform.position,Vector3.forward,10),b);
                    Equal(12,Impact(a),"blocked direct B failed to switch from A");report.acquisitionOrders++;
                }
            }
            finally{Set(effects,"voidCellChance",chance);}
        }
        private static IEnumerator Delayed()
        {
            float chance=Get<float>(effects,"cellProliferationChance");Set(effects,"cellProliferationChance",1f);
            try
            {
                foreach(bool beam in new[]{false,true})foreach(var ids in Orders(new[]{Id,Repeat}))
                {
                    Start(ids);if(beam)Acquire(Beams[1]);
                    var a=At(0,3);var b=At(3,3);
                    Fire();
                    if(!beam)Hit(Shots().Single(),a);
                    Equal(11,Preview(a),"initial 050 attack established A");
                    var gb=new Gate();
                    if(beam){a.gameObject.SetActive(false);b.transform.position=Origin+Vector3.forward*4;Physics.SyncTransforms();}
                    using(b.BindDamageGate(gb))
                    {
                        yield return new WaitForSeconds(.54f);
                        if(!beam)Hit(Shots().Single(),b);
                    }
                    Equal(beam?1.75f:7f,gb.Hits.Single().damage,"050 extra on nonfocus is base");
                    Equal(10,Preview(b),"050 did not replace first target");
                    report.acquisitionOrders++;
                }
                foreach(bool beam in new[]{false,true})
                {
                    Start(Id,Repeat);if(beam)Acquire(Beams[1]);
                    var a=At(0,3);var g=new Gate();
                    using(a.BindDamageGate(g))
                    {
                        Fire();if(!beam)Hit(Shots().Single(),a);
                        yield return new WaitForSeconds(.54f);if(!beam)Hit(Shots().Single(),a);
                    }
                    Equal((beam?1.75f:7f)*1.1f,g.Hits[1].damage,"matching 050 echo advances focus");
                    Equal(12,Preview(a),"next direct hit sees 050 increment");
                }
            }
            finally{Set(effects,"cellProliferationChance",chance);}
            foreach(string other in new[]{Poisons[0],Bleeds[0],"acid_leak"})
            foreach(var ids in Orders(new[]{Id,other}))
            {
                Start(ids);var a=At(0,3);Impact(a);Impact(a);var g=new Gate();
                using(a.BindDamageGate(g))yield return new WaitForSeconds(1.12f);
                Check(g.Hits.Count>0,"real periodic damage "+other);
                if(other!="acid_leak")Equal(11*.15f,g.Hits[0].damage,"status inherits modified accepted hit");
                Equal(12,Preview(a),"ticks do not add another stack");report.acquisitionOrders++;
            }
            Start(Id);var skills=player.GetComponent<PlayerClassSkillController>();var cfg=Get<object>(skills,"mageSkill2");float delay=Get<float>(cfg,"detonationDelay");
            try
            {
                Set(cfg,"detonationDelay",.1f);var a=At(0,3);Impact(a);var target=Enemy(player.transform.position+Vector3.forward);var g=new Gate();
                using(target.BindDamageGate(g)){Call(skills,"ExecuteWarriorSkill1Cleave");skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteMageSkill2",target));yield return new WaitForSeconds(.22f);}
                Check(g.Hits.Count>=2,"E and R landed");Equal(11,Preview(a),"E/R on other enemy cannot switch focus");Equal(10,Preview(target),"skill did not establish focus");
            }
            finally{Set(cfg,"detonationDelay",delay);}
        }
        private static void LateBeam()
        {
            Start(Id,Beams[1]);var e=At(0,4);var g=new Gate();double now=Time.timeAsDouble;
            using(e.BindDamageGate(g))
            {
                Set(attack,"lastAttackTime",float.NegativeInfinity);Call(attack,"TickSustainedBeam",now,.75f);
                Set(attack,"lastSustainedPulseTime",now-3.5);Set(attack,"lastBasicAttackEventTime",now-3.5);
                Call(attack,"TickSustainedBeam",now,.75f);
            }
            Check(g.Hits.Count==15,"fourteen overdue pulses");Equal(2.75f,g.Hits[1].damage,"old scheduled pulse counts from actual accepted processing time");Equal(3.25f,g.Hits.Last().damage,"same frame hits stop at cap");Call(attack,"StopSustainedBeam",false);
        }
        private static void Disk()
        {
            foreach(var ids in new[]{new[]{Id},new[]{Eye,Id},new[]{Id,Eye},new[]{Blast,Id,Piercing[1]},new[]{Beams[1],Id},new[]{Eye},Array.Empty<string>()})
            {
                Start(ids);var a=At(0,3);
                for(int i=0;i<3;i++)Impact(a);
                Check(SaveService.TrySaveActiveRun(out string why),"save Normal slot "+why);inv.ClearAllItems();Acquire(Id);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out why)&&SaveService.TryRestorePendingSession(out _,out why),"disk restore "+why);
                Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(ids),"restored item order");
                // This held test recipient survives an in-place continue; it must not retain the previous session's streak.
                Equal(10,Impact(a),"first accepted hit after continue");Equal(ids.Contains(Id)?11:10,Impact(a),"second post-restore hit");
                report.diskRestores++;
            }
        }
        private static IEnumerator Boss(PlayerController owner)
        {
            Start(Id);
            foreach(var biome in new[]{BiomeType.Intestine,BiomeType.Stomach,BiomeType.Liver,BiomeType.Lung})GameManager.Instance.CollectRelic(biome);
            Check(SceneLoader.Instance.LoadFinalBoss(),"enter actual FinalBoss scene");
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_FINAL_BOSS||SceneLoader.Instance.IsLoading)yield return null;
            for(int i=0;i<65;i++)yield return null;
            var one=UnityEngine.Object.FindFirstObjectByType<FinalBossPhaseOneController>();
            Call(one,"BeginPhaseTwo");
            var two=one.GetComponent<FinalBossPhaseTwoController>();var boss=Get<EnemyController>(two,"bossDamageTarget");
            Check(boss!=null && boss.LogicalLife!=null,"real phase-two receiving actor");
            var source=owner.GetHealthEffectSource("basic/melee");
            float Land()
            {
                var prepared=effects.PrepareTargetHit(boss,10,true);
                var result=(DamageResult)Call(boss,"TakeItemHit",prepared,source,false);
                Check(result.IsUnblockedHit,"unblocked native boss damage");return prepared.Damage;
            }
            report.phaseDamage.Add(Land());report.phaseDamage.Add(Land());
            uint phase=boss.LogicalLife.CombatPhase;
            Call(two,"BeginPhaseThree");
            var three=one.GetComponent<FinalBossPhaseThreeController>();
            Check(three.IsActive && boss.LogicalLife.CombatPhase!=phase && ReferenceEquals(boss,Get<EnemyController>(three,"damageTarget")),"same receiving actor at actual phase transition");
            Equal(10,Preview(boss),"phase change clears streak immediately");
            var blocked=(DamageResult)Call(boss,"TakeItemHit",effects.PrepareTargetHit(boss,10,true),source,false);
            Check(blocked.HpBlock==DamageBlockReason.Immune && Preview(boss)==10,"phase detachment is immune and cannot prime streak");
            while(three.IsDetaching)yield return null;
            report.phaseDamage.Add(Land());Check(report.phaseDamage.SequenceEqual(new[]{10f,11f,10f}),"actual phase-two / phase-three damage");
            SceneLoader.Instance.ReturnToHub();while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_HUB||SceneLoader.Instance.IsLoading)yield return null;
        }
        public static void Run(){report=new Report();HubItemPlayMode.Run("resItem",report,Cases);}
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);var point=Get<Transform>(attack,"firePoint");var anchor=new GameObject("058 beam fixture");anchor.transform.position=Origin;
            try
            {
                Set(attack,"firePoint",anchor.transform);ChainAndGates();
                var time=TimeAndLife();while(time.MoveNext())yield return time.Current;
                DirectGroups();AreaAndSplit();RearFocus();VoidAndBlockedFocus();LateBeam();
                var delayed=Delayed();while(delayed.MoveNext())yield return delayed.Current;
                Disk();
            }
            finally {Reset();Set(attack,"firePoint",point);UnityEngine.Object.Destroy(anchor);}
            var boss=Boss(owner);while(boss.MoveNext())yield return boss.Current;
        }
    }
}
