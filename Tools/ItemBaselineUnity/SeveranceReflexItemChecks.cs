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
    public static class SeveranceReflexItemChecks
    {
        private const string Id = "severance_reflex", Heat = "overheated_organ", Regen = "imperfect_regeneration",
            Shield = "platelet_membrane", Revive = "split_regeneration", Beam = "beam_organ", Repeat = "cell_proliferation";
        [Serializable] private class Report : HubItemReport
        {
            public int acquisitionOrders, slotRestores;
            public List<float> lateBeam = new List<float>();
        }
        private static Report r;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static double Now => Time.timeAsDouble;
        private static double Remaining => inv.CaptureSavedItems().Single(x => x.itemId == Id).severanceReflexSecondsRemaining;
        public static void Run() { r = new Report(); HubItemPlayMode.Run("severanceItem", r, Cases); }
        private static void Near(double wanted, double got, string label)
        {
            Check(Math.Abs(wanted-got)<.000015,label+" expected="+wanted+" actual="+got);
        }
        private static void Start(params string[] ids)
        {
            Call(attack,"StopSustainedBeam",false);
            Reset();
            player.Stats.ResetBaseStats(true);
            player.Stats.ResetStats();
            player.HealthComponent.ResetHealth();
            player.ReviveRuntimeStateAfterLoad();
            player.GetComponent<PlayerDamageCoordinator>().BeginLifetime();
            inv.SplitRegenerationUsedForRun=false;
            player.FaceDirection(PlayerController.Direction.Up);
            Stats.SetBaseStat(CharacterStatType.AttackPower,10);
            foreach(string id in ids) Acquire(id);
        }
        private static void Save()
        {
            Check(SaveService.TrySaveActiveRun(out var why),"write isolated Normal slot "+why);
        }
        private static void Restore()
        {
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),
                  "read and apply Normal slot "+why);
            r.slotRestores++;
        }
        private static DamageResult Take(float amount,EnemyController from=null)
        {
            Set(player.HealthComponent,"isInvincible",false);
            return player.TryTakeDamage(new EnemyDamageRequest(amount,from));
        }
        private static void Seed(double remaining)
        {
            var rows=inv.CaptureSavedItems();
            rows.Single(x=>x.itemId==Id).severanceReflexSecondsRemaining=remaining;
            inv.RestoreSavedItems(rows);
        }
        private static void Cost()
        {
            for(int i=0;i<9;i++)effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
            Call(attack,"RangedAttack");
        }
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static EnemyController Target(float distance=1.4f) => Enemy(player.transform.position+Vector3.forward*distance);
        private static void Pair(float damage, string label)
        {
            var e=Target();var gate=new Gate();
            foreach(var old in Shots())old.gameObject.SetActive(false);
            using(e.BindDamageGate(gate))
            {
                Call(attack,"MeleeAttack");
                Call(attack,"RangedAttack");
                HubCombatFixture.Hit(Shots().Single(),e);
            }
            Check(gate.Hits.Count==2,label+" two actual hit records");
            Near(damage,gate.Hits[0].damage,label+" Q"); Near(damage,gate.Hits[1].damage,label+" W");
            e.gameObject.SetActive(false);
        }
        private static IEnumerator TimingAndDisk()
        {
            Start(Id); Pair(10,"initial");Near(0,Remaining,"fresh");
            Stats.SetCurrentHealth(8);Near(0,Remaining,"setting lower health is not a hit");
            var enemy=Enemy(player.transform.position+Vector3.left*2);
            Take(1,enemy);double first=Now;Pair(13,"first hit");Near(3,Remaining,"full duration");
            while(Now+1e-8<first+1)yield return null;
            Take(1,enemy);Pair(13,"second hit");Near(3,Remaining,"restarted without stacking");
            while(Now+1e-8<first+3.875)yield return null;
            Pair(13,"before refreshed end");Near(.125,Remaining,"one clock step before end");
            while(Now+1e-8<first+4)yield return null;
            Pair(10,"exact refreshed end");Near(0,Remaining,"exactly expired");
            Save();Restore();Near(0,Remaining,"inactive low-HP restore stays inactive");
            enemy=Enemy(player.transform.position+Vector3.left*3);
            Take(1,enemy);double next=Now;
            while(Now+1e-8<next+1.75)yield return null;
            Near(1.25,Remaining,"pre-save remainder");Save();
            while(Now+1e-8<next+3.25)yield return null;
            Restore();double loaded=Now;Near(1.25,Remaining,"restored remainder");
            Time.timeScale=0;
            for(int i=0;i<8;i++)yield return null;
            Near(1.25,Remaining,"paused game time freezes remaining");
            Time.timeScale=1;
            while(Now+1e-8<loaded+1.125)yield return null;
            Pair(Stats.AttackPower+3,"restored still active");
            while(Now+1e-8<loaded+1.25)yield return null;
            Pair(Stats.AttackPower,"restored exact expiry");
            inv.RestoreSavedItems(new[]{JsonUtility.FromJson<SavedItemStateData>("{\"itemId\":\"severance_reflex\"}")});
            Near(0,Remaining,"old save defaults ready");Seed(double.NaN);Near(0,Remaining,"nonfinite cleared");
            Seed(-9);Near(0,Remaining,"negative cleared");Seed(99);Near(3,Remaining,"clamped to duration");
            Start(Id);bool captured=false;
            void OnHp(CharacterStats _,CharacterHealthChangedEventArgs ev)
            {
                if(captured || ev.CurrentValue>=ev.PreviousValue)return;
                captured=true;Save();
            }
            Stats.HealthChanged+=OnHp;try{Take(1);}finally{Stats.HealthChanged-=OnHp;}
            Check(captured,"saved inside hit callback");Restore();Near(3,Remaining,"HP and timer both committed in callback");
            inv.RemoveItem(Id);Acquire(Id);Near(0,Remaining,"F8-style internal removal clears buff");
            Take(1);effects.enabled=false;inv.RemoveItem(Id);Acquire(Id);Near(0,Remaining,"disabled cleanup also clears it");
        }
        private static void Defenses()
        {
            Start(Id,Shield);
            Check(Take(1).HpBlock==DamageBlockReason.Absorbed,"one HP shield absorbs hit");Near(0,Remaining,"fully shielded does not arm");
            Start(Id,Shield);Seed(1.25);Check(Take(1).HpBlock==DamageBlockReason.Absorbed,"shield blocks while buff active");Near(1.25,Remaining,"fully shielded does not refresh");
            Start(Id,Shield);Near(1,Take(2).HpApplied,"shield overflow");Near(3,Remaining,"overflow arms");
            Start(Id);Seed(1.25);player.HealthComponent.GrantTemporaryInvincibility(1f);
            Check(player.TryTakeDamage(new EnemyDamageRequest(3,null)).HpBlock==DamageBlockReason.Invincible,"invulnerability blocks hit");
            Near(1.25,Remaining,"invulnerable hit does not refresh");
            Start(Id);var enemy=Enemy(player.transform.position+Vector3.left*2);
            for(int i=0;i<3;i++){Take(.25f,enemy);Near(0,Remaining,"pending damage alone does not arm");}
            Near(1,Take(.25f,enemy).HpApplied,"fourth quarter commits HP");Near(3,Remaining,"real fractional loss arms");
            Start(Id,"exoskeleton");Near(1,Take(4).HpApplied,"armored damage commits");Near(3,Remaining,"armor with loss arms");
            Start(Id,Heat);Cost();Near(9,Stats.CurrentHealth,"052 cost paid");Near(0,Remaining,"cost does not arm");
            Seed(1.25);Cost();Near(1.25,Remaining,"cost does not refresh");
            foreach(double remaining in new[]{0d,1.25d})
            {
                Start(Id,Revive);Seed(remaining);Stats.SetCurrentHealth(6);
                Check(Take(30).Revived && Stats.CurrentHealth==4,"073 lethal hit counts as revival, even when HP decreases");
                Near(remaining,Remaining,"073 preserves old timer only");
                Start(Id,Revive,Heat);Seed(remaining);Stats.SetCurrentHealth(1);Cost();
                Check(inv.SplitRegenerationUsedForRun && Stats.CurrentHealth==4,"073 revives from 052");Near(remaining,Remaining,"revived 052 does not refresh");
            }
            Start(Id,Heat);Seed(1.25);Stats.SetCurrentHealth(1);Cost();Check(Stats.IsDead,"terminal cost");Near(0,Remaining,"death clears active state");
        }
        private static IEnumerator OrdersAndPartners()
        {
            foreach(var group in new[]{new[]{Id,Regen,Shield,Heat,Revive},new[]{Id,"double_core","triple_core",Beam,Repeat}})
            foreach(var order in Orders(group))
            {
                Start();
                foreach(var item in order)
                {
                    Acquire(item);
                    if(item==Id)player.GetComponent<PlayerDamageCoordinator>().ApplyBypassDamage(1,HealthEffectSource.ForOwner(player,"068-order"));
                }
                Near(3,Remaining,"preserved across other pickups");
                Save();Restore();
                Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order),"restored inventory order");
                Near(3,Remaining,"same remaining across order and disk");
                float basis=Stats.AttackPower+3;
                if(group.Contains(Beam))
                {
                    var e=Target(2.5f);var g=new Gate();
                    using(e.BindDamageGate(g))Call(attack,"RangedAttack");
                    Check(g.Hits.Count==4 && g.Hits.All(h=>Math.Abs(h.damage-basis*.125)<.00001),"four beam lines each get distributed base once");
                    e.gameObject.SetActive(false);
                }
                else Pair(basis,"combined health items");
                r.acquisitionOrders++;if(r.acquisitionOrders%8==0)yield return null;
            }
            Start(Id,Regen,"hyperplasia_heart","blood_pressure_burst");
            Stats.SetCurrentHealth(3);Take(1);double first=Now;
            Pair(15.25f,"at 2/8 with 064 and 068");
            Near(.75/1.4,attack.ReadBasicAttackDisplay().RangedInterval,"059 uses actual HP");
            while(Now+1e-8<first+2)yield return null;
            Near(3,Stats.CurrentHealth,"067 pays after 2s");Near(1,Remaining,"healing does not reset 068");
            Pair(14.875f,"064 health fraction recalculates while 068 stays active");
            while(Now+1e-8<first+3)yield return null;Pair(11.875f,"only 064 survives expiry");
            Start(Id,"split_tissue");Take(1);var recipient=Target();
            var gate=new Gate();using(recipient.BindDamageGate(gate))
            {
                Call(attack,"RangedAttack");HubCombatFixture.Hit(Shots().Single(),recipient);
                var child=Shots().First(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild);
                HubCombatFixture.Hit(child,recipient);
            }
            Near(13,gate.Hits[0].damage,"enhanced parent hit");Near(13*.35,gate.Hits[1].damage,"split receives scaled damage once");
        }
        private static void OtherSources()
        {
            Start(Id,Shield);
            var hazardObject=new GameObject("068 liver rain impact fixture");
            hazardObject.SetActive(false);fixtures.Add(hazardObject);
            var rain=hazardObject.AddComponent<LiverToxicRain>();
            var landing=player.HitCollider.bounds.center;
            Call(rain,"TryHit",player,landing);
            Near(10,Stats.CurrentHealth,"rain blocked by full shield");Near(0,Remaining,"blocked environmental damage");
            Set(rain,"nextHit",0f);Call(rain,"TryHit",player,landing);
            Near(9,Stats.CurrentHealth,"liver rain causes HP loss");Near(3,Remaining,"same surviving hit rule for environmental damage");
            Start(Id);
            var attacker=Enemy(player.transform.position+Vector3.left*2);
            var received=new Gate();
            using(attacker.BindDamageGate(received))Take(4,attacker);
            Check(received.Hits.Count==0,"068 alone deals no damage back to the attacker");
            Start(Id,"reflective_skin");attacker=Enemy(player.transform.position+Vector3.left*2);
            received=new Gate();using(attacker.BindDamageGate(received))Take(4,attacker);
            Near(3,received.Hits.Single().damage,"071 reflects 75 percent independently");Near(3,Remaining,"068 active alongside reflection");
            Start(Id,"rupture_muscle","decay_organ","unstable_core");
            var mixed=inv.CaptureSavedItems();
            var rupture=mixed.Single(x=>x.itemId=="rupture_muscle");rupture.ruptureMuscleAttacks=4;rupture.ruptureMuscleDecayRemaining=3;
            mixed.Single(x=>x.itemId=="decay_organ").decayOrganElapsedSeconds=180;
            var core=mixed.Single(x=>x.itemId=="unstable_core");core.hasUnstableCoreRoll=true;core.unstableCoreMultiplier=1.2f;core.unstableCoreSecondsRemaining=4;
            inv.RestoreSavedItems(mixed);Take(1);Pair(19.2f,"068 plus 066 and 065, then 057 multiplier");
            Start(Id,"organ_tentacle");Take(1);var target=Target();
            var gate=new Gate();using(target.BindDamageGate(gate))
            {
                var clock=Get<object>(Get<object>(effects,"timed"),"tentacleClock");Set(clock,"nextStrike",Now);
                Physics.SyncTransforms();Call(effects,"UpdateTentacleAutoAttack");
            }
            Near(3,gate.Hits.Single().damage,"054 independent strike uses 30 percent of attack power 10");
            Start(Id,Heat,"explosive_blood_cell");Take(1);target=Target();gate=new Gate();
            using(target.BindDamageGate(gate))Cost();
            Near(13*.7*1.5,gate.Hits.Single(h=>h.source.EffectId.EndsWith("/explosion")).damage,
                 "052 explosion inherits tenth W after 068 and 049");Near(3,Remaining,"self-cost did not rearm the buff");
            Start(Id);Stats.SetCurrentHealth(10);Acquire("forbidden_growth");Near(8,Stats.CurrentHealth,"061 clamps current HP");Near(0,Remaining,"capacity loss does not arm");
            Acquire("overclock_nerve");Near(0,Remaining,"second capacity loss does not arm");
            Seed(.875);Check(!inv.TryAcquireItem(Id,out _),"duplicate 068 refused");Near(.875,Remaining,"duplicate cannot refresh");
        }

        private static IEnumerator FlightAndRepeat()
        {
            float chance=Get<float>(effects,"cellProliferationChance");
            try
            {
                Set(effects,"cellProliferationChance",1f);
                foreach(bool beam in new[]{false,true})
                foreach(bool launchedActive in new[]{false,true})
                {
                    Start(Id,Repeat);if(beam)Acquire(Beam);
                    if(launchedActive)Seed(.25);
                    var e=beam?Target(2.5f):Enemy(player.transform.position+Vector3.left*3);
                    var g=new Gate();
                    using(e.BindDamageGate(g))
                    {
                        Call(attack,"RangedAttack");
                        if(!launchedActive)Take(1);
                        if(!beam)
                        {
                            var original=Shots().Single();double t=Now;while(Now+1e-8<t+.25)yield return null;
                            HubCombatFixture.Hit(original,e);
                        }
                        yield return new WaitForSeconds(.625f);
                        if(!beam && !g.Hits.Any(h=>h.source.EffectId.Contains(Repeat)))HubCombatFixture.Hit(Shots().Single(),e);
                    }
                    float damage=(launchedActive?13:10)*(beam?.25f:1);
                    Near(damage,g.Hits.First().damage,"original Q/W snapshot");
                    Near(damage*.7,g.Hits.Single(h=>h.source.EffectId.Contains(Repeat)).damage,"050 snapshot despite later hit/expiry");
                }
            }
            finally { Set(effects,"cellProliferationChance",chance); }
        }
        private static IEnumerator LateBeam()
        {
            Start(Id,Beam);
            var original=InputSystem.settings;var cfg=UnityEngine.Object.Instantiate(original);
            cfg.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            cfg.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=cfg;var keyboard=InputSystem.AddDevice<Keyboard>("068 beam timing");
            try
            {
                InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(.375f);
                var e=Target(2.5f);
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));yield return null;
                Check(Get<bool>(attack,"sustainedBeamActive"),"held W real channel");
                double now=Now;
                Set(attack,"lastSustainedPulseTime",now-.75);Set(attack,"lastBasicAttackEventTime",now-.75);
                Take(1);
                var g=new Gate();using(e.BindDamageGate(g))Call(attack,"TickSustainedBeam",now,.75f);
                r.lateBeam.AddRange(g.Hits.Select(h=>h.damage));
                Check(r.lateBeam.SequenceEqual(new[]{2.5f,2.5f,3.25f}),"only pulse at the actual hit time gains damage");
                Set(attack,"lastSustainedPulseTime",now+2.5);Set(attack,"lastBasicAttackEventTime",now+2.5);
                g=new Gate();using(e.BindDamageGate(g))Call(attack,"TickSustainedBeam",now+3.25,.75f);
                Check(g.Hits.Select(h=>h.damage).SequenceEqual(new[]{3.25f,2.5f,2.5f}),"before, at and after scheduled expiry");
                r.lateBeam.AddRange(g.Hits.Select(h=>h.damage));
                var timer=Get<object>(Get<object>(effects,"timed"),"severance");
                Call(timer,"Clear");Set(attack,"lastSustainedPulseTime",now-1.5);
                Call(timer,"OnHit",now-4,3d,(double?)(now-1.5));
                Call(timer,"OnHit",now-.5,3d,(double?)(now-1.5));
                inv.RemoveItem(Id);Near(0,effects.GetOutgoingBasicDamageFlatBonus(),"removed at current time");
                Set(attack,"lastBasicAttackEventTime",now-1.5);
                g=new Gate();using(e.BindDamageGate(g))Call(attack,"TickSustainedBeam",now,.75f);
                Check(g.Hits.Select(h=>h.damage).SequenceEqual(new[]{3.25f,2.5f,2.5f,3.25f,3.25f,2.5f}),
                    "expired gap and subsequent removal preserve only historical scheduled hits");
                r.lateBeam.AddRange(g.Hits.Select(h=>h.damage));
                Acquire(Id);Near(0,Remaining,"reacquisition starts fresh");
            }
            finally{InputSystem.RemoveDevice(keyboard);InputSystem.settings=original;UnityEngine.Object.Destroy(cfg);}
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);Time.captureDeltaTime=.125f;yield return null;
            foreach(var suite in new[]{TimingAndDisk(),OrdersAndPartners(),FlightAndRepeat(),LateBeam()})
                while(suite.MoveNext())yield return suite.Current;
            OtherSources();Defenses();Reset();
        }
    }
}
