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
    public static class ImperfectRegenItemChecks
    {
        private const string Id = "imperfect_regeneration", Heat = "overheated_organ", Shield = "platelet_membrane",
            Growth = "forbidden_growth", Nerve = "overclock_nerve", Pressure = "blood_pressure_burst",
            Contract = "blood_contract", Heart = "hyperplasia_heart", Revive = "split_regeneration";
        [Serializable] private class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores;
            public List<string> observations = new List<string>();
        }
        private static Report r;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static double Now => Time.timeAsDouble;
        public static void Run() { r = new Report(); HubItemPlayMode.Run("imperfectItem",r,Cases); }
        private static SavedItemStateData State() => inv.CaptureSavedItems().Single(s=>s.itemId==Id);
        private static void Near(double expected,double actual,string label)
        {
            Check(Math.Abs(expected-actual)<.00001, label+" expected="+expected+" actual="+actual);
        }
        private static void Start(params string[] ids)
        {
            Reset();
            player.Stats.ResetBaseStats(true);
            player.Stats.ResetStats();
            player.HealthComponent.ResetHealth();
            player.ReviveRuntimeStateAfterLoad();
            player.GetComponent<PlayerDamageCoordinator>().BeginLifetime();
            inv.SplitRegenerationUsedForRun = false;
            foreach (string id in ids) Acquire(id);
        }
        private static void Timer(double wait, double cd)
        {
            var state=State();
            Check(state.imperfectRegenHealPending==(wait>0),"one pending heal or none");
            Near(wait,state.imperfectRegenHealRemaining,"remaining heal delay");
            Near(cd,state.imperfectRegenCooldownRemaining,"remaining cooldown");
        }
        private static void Seed(bool pending, double wait, double cd)
        {
            var items=inv.CaptureSavedItems();
            var state=items.Single(s=>s.itemId==Id);
            state.imperfectRegenHealPending=pending;state.imperfectRegenHealRemaining=wait;state.imperfectRegenCooldownRemaining=cd;
            inv.RestoreSavedItems(items);
        }
        private static DamageResult Hit(float amount, EnemyController from=null)
        {
            Set(player.HealthComponent,"isInvincible",false);
            return player.TryTakeDamage(new EnemyDamageRequest(amount,from));
        }
        private static void Cost()
        {
            for(int i=0;i<9;i++) effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
            Call(attack,"RangedAttack");
        }
        private static void Save()
        {
            Check(SaveService.TrySaveActiveRun(out var why),"write Normal slot "+why);
        }
        private static void Continue()
        {
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),
                "read and restore Normal slot "+why);
            r.diskRestores++;
        }
        private static IEnumerator Timing()
        {
            Start(Id);
            Near(8,Stats.MaxHealth,"normal maximum after 067");
            double first=Now;
            Near(1,Hit(1).HpApplied,"first actual damage");Near(7,Stats.CurrentHealth,"first HP");Timer(2,0);
            while(Now+1e-8<first+1)yield return null;
            Near(1,Hit(1).HpApplied,"second actual damage");Near(6,Stats.CurrentHealth,"second HP");Timer(1,0);
            while(Now+1e-8<first+1.875)yield return null;
            Near(1.875,Now-first,"one step before scheduled heal");Near(6,Stats.CurrentHealth,"no early heal"); Timer(.125,0);
            while(Now+1e-8<first+2)yield return null;
            Near(7,Stats.CurrentHealth,"first hit sets both-hit recovery");Timer(0,15);
            Hit(1);Timer(0,15);
            while(Now+1e-8<first+16.875)yield return null;
            Hit(1);Timer(0,.125);
            while(Now+1e-8<first+17)yield return null;
            Hit(1);Timer(2,0);
            while(Now+1e-8<first+19)yield return null;
            Near(5,Stats.CurrentHealth,"second eligible heal after t=17");
            r.observations.Add("hits at 0/1, heal at 2, t=16.875 excluded, t=17 accepted, heal at 19");
            Start(Id);
            Hit(1);double now=Now;
            Stats.RestoreHealth(1);
            while(Now+1e-8<now+2)yield return null;
            Near(8,Stats.CurrentHealth,"full health consumes the attempt");Timer(0,15);
            Time.timeScale=0;for(int i=0;i<8;i++)yield return null;Timer(0,15);
            Time.timeScale=1;
        }
        private static void FloorAndDefence()
        {
            foreach (int baseMax in new[]{1,2,4,10})
            foreach(var order in Orders(new[]{Id,Growth,Nerve}))
            {
                Start();
                Stats.SetBaseStat(CharacterStatType.MaxHealth,baseMax,true);Stats.SetCurrentHealth(1);
                for(int i=0;i<order.Length;i++)
                {
                    Acquire(order[i]);
                    Near(Math.Max(1,baseMax-2*(i+1)),Stats.MaxHealth,"each individual capacity floor");
                    Check(Stats.CurrentHealth==1 && !Stats.IsDead,"half heart survives acquisition");
                }
                Timer(0,0);
            }
            Start(Id,Shield,"exoskeleton");
            var e=Enemy(player.transform.position+Vector3.right);
            Hit(.5f,e);Timer(0,0);
            player.HealthComponent.GrantTemporaryInvincibility(1);
            Check(player.TryTakeDamage(new EnemyDamageRequest(4,e)).HpBlock==DamageBlockReason.Invincible,"invincibility blocks hit");
            Timer(0,0);
            Start(Id);
            e=Enemy(player.transform.position+Vector3.right);
            for(int i=0;i<3;i++){Hit(.25f,e);Timer(0,0);}
            Hit(.25f,e);Timer(2,0);Near(7,Stats.CurrentHealth,"fourth fractional hit loses the first half heart");
            Start(Id,Contract);var contract=inv.CaptureSavedItems();contract.Single(x=>x.itemId==Contract).bloodContractHitProgress=3;
            inv.RestoreSavedItems(contract);Hit(1);Near(6,Stats.CurrentHealth,"063 fourth hit adds one");Timer(2,0);
        }
        private static void Priority()
        {
            Start(Id,Heat); Stats.SetCurrentHealth(2); Cost();Near(1,Stats.CurrentHealth,"052 costs exactly one");Timer(0,0);
            Seed(true,1.5,0); Stats.SetCurrentHealth(4); Cost();Near(3,Stats.CurrentHealth,"ordinary cost during pending heal");Timer(1.5,0);
            Seed(true,0,0);Stats.SetCurrentHealth(1);Cost();
            Check(!Stats.IsDead && Stats.CurrentHealth==1,"due heal before a fatal 052 cost");Timer(0,15);
            Start(Id);Seed(true,0,0);Stats.SetCurrentHealth(1);
            Hit(1);Near(1,Stats.CurrentHealth,"due heal before lethal enemy contact");Timer(0,15);
            Start(Id);Seed(true,0,0);Stats.SetCurrentHealth(1);player.HealthComponent.GrantTemporaryInvincibility(1);
            Check(player.TryTakeDamage(new EnemyDamageRequest(1,null)).HpBlock==DamageBlockReason.Invincible,"tie hit blocked by invulnerability");
            Near(2,Stats.CurrentHealth,"on-time heal even when hit is invulnerable");Timer(0,15);
            Start(Id,Shield);Seed(true,0,0);Stats.SetCurrentHealth(1);
            Check(Hit(1).HpBlock==DamageBlockReason.Absorbed,"tie hit absorbed by shield");
            Near(2,Stats.CurrentHealth,"on-time heal when shield absorbs hit");Timer(0,15);
            Start();Stats.SetBaseStat(CharacterStatType.MaxHealth,2,true);Acquire(Id);Acquire(Heat);
            Seed(true,0,0);Stats.SetCurrentHealth(1);Cost();Check(Stats.IsDead && Stats.MaxHealth==1,"full 1/1 cannot bank a due heal against 052");Timer(0,0);
            foreach(bool pending in new[]{false,true})
            foreach(bool cooldown in new[]{false,true})
            {
                if(pending && cooldown)continue;
                Start(Id,Revive); Seed(pending,pending?.625:0,cooldown?4:0);
                Stats.SetCurrentHealth(6); // Resurrecting at 4 loses two HP, but the lethal hit cannot arm 067.
                var hit=Hit(20);
                Check(hit.Revived && inv.SplitRegenerationUsedForRun && Stats.CurrentHealth==4,"073 rescues lethal hit without new 067");
                Timer(pending?.625:0,cooldown?4:0);
            }
            Start(Id,Heat,Revive);Seed(true,.5,0);Stats.SetCurrentHealth(1);Cost();
            Check(Stats.CurrentHealth==4 && inv.SplitRegenerationUsedForRun,"052 + 073 instant revival");Timer(.5,0);
            Start(Id,Heat);Seed(true,1,0);Stats.SetCurrentHealth(1);Cost();Check(Stats.IsDead,"052 fatal during pending");Timer(0,0);
            Start(Id);Seed(true,1,0);Hit(20);Check(Stats.IsDead,"actual enemy death during pending");Timer(0,0);
            Start(Id);Seed(true,.75,0);effects.enabled=false;inv.RemoveItem(Id);Acquire(Id);Timer(0,0);
            Start(Id); Seed(false,0,5); inv.RemoveItem(Id);Acquire(Id);Timer(0,0);
        }
        private static IEnumerator DiskAndOrder()
        {
            foreach(var group in new[]{new[]{Id,Pressure,Growth,Nerve,Contract},new[]{Id,Heat,Shield,Revive,Heart}})
            foreach(var order in Orders(group))
            {
                Start();
                foreach(string id in order)
                {
                    Acquire(id);
                    if(id==Id)player.GetComponent<PlayerDamageCoordinator>().ApplyBypassDamage(1,HealthEffectSource.ForOwner(player,"067-order"));
                }
                Stats.SetCurrentHealth(2);
                float max=Stats.MaxHealth, power=Stats.AttackPower, speed=Stats.MoveSpeed;
                Timer(2,0);
                Save();Continue();
                Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order),"acquisition order round-trips");
                Check(Stats.CurrentHealth==2 && Stats.MaxHealth==max && Stats.AttackPower==power && Stats.MoveSpeed==speed,"combined stats round-trip");
                Timer(2,0);
                r.acquisitionOrders++;if(r.acquisitionOrders%8==0)yield return null;
            }
            Start(Id);Stats.SetCurrentHealth(6); Hit(1);double hitAt=Now;
            while(Now+1e-8<hitAt+1.25)yield return null;
            Timer(.75,0);Save();double pause=Time.timeScale;Time.timeScale=0;for(int i=0;i<6;i++)yield return null;Timer(.75,0);Time.timeScale=(float)pause;
            while(Now+1e-8<hitAt+3)yield return null;Continue();Timer(.75,0);Near(5,Stats.CurrentHealth,"pending HP restored");
            double restored=Now;
            while(Now+1e-8<restored+.75)yield return null;
            Near(6,Stats.CurrentHealth,"restored heal fires once");Timer(0,15);
            while(Now+1e-8<restored+4.125)yield return null;
            Timer(0,11.625);Save();Continue();Timer(0,11.625);
            Hit(1);Timer(0,11.625);
            Seed(true,0,0); Stats.SetCurrentHealth(3);Save();Continue();Near(4,Stats.CurrentHealth,"save at deadline settles HP once");Timer(0,15);
            Start(Id);Stats.SetCurrentHealth(3);Save();Continue();Timer(0,0);
            inv.RestoreSavedItems(new[]{JsonUtility.FromJson<SavedItemStateData>("{\"itemId\":\"imperfect_regeneration\"}")});Timer(0,0);
            Seed(true,double.NaN,-4);Timer(0,0);Seed(false,0,999);Timer(0,15);
            Start(Id);bool captured=false;
            void OnHp(CharacterStats _,CharacterHealthChangedEventArgs e)
            {
                if(e.CurrentValue>=e.PreviousValue || captured)return;
                captured=true;Save();
            }
            Stats.HealthChanged+=OnHp;try{Hit(1);}finally{Stats.HealthChanged-=OnHp;}
            Check(captured,"disk snapshot from inside hit notification");Continue();Timer(2,0);
            captured=false;Seed(true,0,0);Stats.SetCurrentHealth(4);
            void OnHeal(CharacterStats _,CharacterHealthChangedEventArgs e)
            {
                if(captured || e.CurrentValue<=e.PreviousValue)return;
                captured=true;Save();
            }
            Stats.HealthChanged+=OnHeal;try{Call(effects,"SyncCombatRecovery");}finally{Stats.HealthChanged-=OnHeal;}
            Check(captured,"disk snapshot from inside heal notification");Continue();Near(5,Stats.CurrentHealth,"healed HP captured atomically with cooldown");Timer(0,15);
        }
        private static IEnumerator CombatPartners()
        {
            foreach(bool melee in new[]{true,false})
            {
                Start(Id,Heart,Pressure);Stats.SetBaseStat(CharacterStatType.AttackPower,10);Seed(true,0,0);Stats.SetCurrentHealth(2);
                var e=Enemy(player.transform.position+Vector3.forward*1.5f);player.FaceDirection(PlayerController.Direction.Up);var gate=new Gate();
                using(e.BindDamageGate(gate))
                {
                    if(melee)Call(attack,"MeleeAttack");
                    else
                    {
                        Call(attack,"RangedAttack");
                        var shot=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
                        HitProjectile(shot,e);
                    }
                    Near(11.875,gate.Hits.Single().damage,"064 actual Q/W uses healed 3/8");
                }
                Timer(0,15);Near(.625,attack.ReadBasicAttackDisplay().RangedInterval,"059 post-heal interval");
            }
            var original=InputSystem.settings;var cfg=UnityEngine.Object.Instantiate(original);
            cfg.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            cfg.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;InputSystem.settings=cfg;
            var keyboard=InputSystem.AddDevice<Keyboard>("067 input timing");
            try
            {
                foreach(bool melee in new[]{true,false})
                {
                    Start(Id,Pressure);Stats.SetCurrentHealth(2);InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
                    string stamp=melee?"lastMeleeTime":"lastAttackTime";Set(attack,stamp,Now);
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(melee?Key.Q:Key.W));yield return null;
                    Seed(true,0,0);Stats.SetCurrentHealth(2);
                    double previous=Now-(melee?.43:.58);
                    Set(attack,stamp,previous);
                    Call(attack,"HandleAttackInput");
                    Near(3,Stats.CurrentHealth,"input settles due 067");Near(previous,Get<double>(attack,stamp),"slower new 059 interval blocks input");
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
                }
            }
            finally{InputSystem.RemoveDevice(keyboard);InputSystem.settings=original;UnityEngine.Object.Destroy(cfg);}
        }
        private static void FloorSave()
        {
            var progress = new PlayerProgressSaveData();
            LevelUpManager.CaptureProgress(progress);
            try
            {
                foreach (int cap in new[] { 1, 2 })
                {
                    Start();
                    var reduced = new SavedStatModifierData { statType = CharacterStatType.MaxHealth,
                        value = cap - Stats.MaxHealth, mode = CharacterStatModifierMode.Flat };
                    LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level=1, levelUpModifiers=new List<SavedStatModifierData>{reduced} });
                    Stats.AddModifier(reduced.statType,reduced.value,reduced.mode,LevelUpManager.RestoredModifierSource);
                    Stats.SetCurrentHealth(1);
                    Acquire(Revive);Acquire(Id);Save();Continue();
                    var hud=UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
                    var heart=Get<List<UnityEngine.UI.Image>>(hud,"heartImages").Single();
                    Check(heart.sprite==Get<Sprite>(hud,"halfHeartSprite") && Stats.CurrentHealth==1 && Stats.MaxHealth==1
                        && !inv.SplitRegenerationUsedForRun, "067 alone preserves half heart on pickup and disk from max "+cap);
                    Acquire(Heat);Cost();
                    Check(Stats.CurrentHealth==1 && !Stats.IsDead && inv.SplitRegenerationUsedForRun,"previously unused revival rescues 052 at 1/1");
                    Timer(0,0);
                    LevelUpManager.RestoreProgress(progress);
                }
            }
            finally { Reset();LevelUpManager.RestoreProgress(progress);player.Stats.ResetBaseStats(true);player.Stats.ResetStats(); }
        }

        private static IEnumerator OtherPartners()
        {
            Start(Id,Revive);Stats.SetCurrentHealth(6);double firstHit=Now;Hit(1);
            while(Now+1e-8<firstHit+.5)yield return null;
            Check(Hit(20).Revived && Stats.CurrentHealth==4,"073 during real pending delay");Timer(1.5,0);
            while(Now+1e-8<firstHit+2)yield return null;
            Near(5,Stats.CurrentHealth,"old 067 heal actually paid into revived life");Timer(0,15);
            foreach(string id in new[]{"regeneration_fragment","recovery_factor","regenerative_marrow"})
            {
                foreach(var order in Orders(new[]{Id,id}))
                {
                    Start(order);
                    var e=Enemy(player.transform.position+Vector3.right*2);
                    effects.NotifyCombatInteraction();
                    var rows=inv.CaptureSavedItems();
                    var a=rows.Single(x=>x.itemId==Id);a.imperfectRegenHealPending=true;a.imperfectRegenHealRemaining=.25;
                    rows.Single(x=>x.itemId==id).recoveryFactorCooldownRemaining=.25f;
                    inv.RestoreSavedItems(rows);Stats.SetCurrentHealth(4);effects.NotifyCombatInteraction();
                    double start=Now;while(Now+1e-8<start+.25)yield return null;
                    Near(6,Stats.CurrentHealth,"two scheduled independent heals "+id);Timer(0,15);
                }
            }
            Start(Id,Contract);Stats.SetCurrentHealth(2);Hit(1);
            var saved=inv.CaptureSavedItems();saved.Single(x=>x.itemId==Contract).bloodContractKillProgress=19;
            inv.RestoreSavedItems(saved);Stats.SetCurrentHealth(1);var prey=Enemy(player.transform.position+Vector3.right*8);
            prey.SuppressExperienceReward=true;prey.Stats.SetCurrentHealth(1);prey.TakeDamage(1);
            Check(prey.IsDead && Stats.MaxHealth==9 && Stats.CurrentHealth==2,"063 twentieth kill heals and increases capacity");Timer(2,0);
            Start(Id,Heart);
            Stats.SetBaseStat(CharacterStatType.AttackPower,10);Seed(true,.25,0);Stats.SetCurrentHealth(2);
            player.FaceDirection(PlayerController.Direction.Up);
            var side=Enemy(player.transform.position+Vector3.right*4);
            var flightGate=new Gate();
            using(side.BindDamageGate(flightGate))
            {
                Call(attack,"RangedAttack");
                var flying=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
                double launched=Now;
                while(Now+1e-8<launched+.25)yield return null;
                Near(3,Stats.CurrentHealth,"067 pays while original W is still in flight");
                Check(flying.isActiveAndEnabled,"W still active before contact");
                HitProjectile(flying,side);
                Near(12.25,flightGate.Hits.Single().damage,"original projectile keeps pre-heal 064 damage at impact");
            }
            var chance=Get<float>(effects,"cellProliferationChance");
            try
            {
                Set(effects,"cellProliferationChance",1f);
                foreach(bool beam in new[]{false,true})
                {
                    Start(Id,Heart,"cell_proliferation");if(beam)Acquire("beam_organ");
                    Stats.SetBaseStat(CharacterStatType.AttackPower,10);
                    var enemy=Enemy(player.transform.position+Vector3.forward*2);
                    player.FaceDirection(PlayerController.Direction.Up);
                    Seed(true,.25,0);Stats.SetCurrentHealth(2);
                    var gate=new Gate();using(enemy.BindDamageGate(gate))
                    {
                        Call(attack,"RangedAttack");
                        if (!beam)
                        {
                            var original=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
                            HubCombatFixture.Hit(original,enemy);
                        }
                        yield return new WaitForSeconds(.625f);
                        if(!beam && !gate.Hits.Any(h=>h.source.EffectId.Contains("cell_proliferation")))
                            HitProjectile(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(),enemy);
                    }
                    var copy=gate.Hits.Single(h=>h.source.EffectId.Contains("cell_proliferation"));
                    Near(12.25*.7*(beam?.25:1),copy.damage,"050 reservation keeps pre-heal damage "+beam);
                    Near(3,Stats.CurrentHealth,"067 heals while 050 waits");
                }
            }
            finally{Set(effects,"cellProliferationChance",chance);}
        }

        private static void HitProjectile(Projectile shot,EnemyController e) => HubCombatFixture.Hit(shot,e);
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);Time.captureDeltaTime=.125f;yield return null;
            foreach(var suite in new[]{Timing(),DiskAndOrder(),CombatPartners(),OtherPartners()})
                while(suite.MoveNext())yield return suite.Current;
            FloorSave();FloorAndDefence();Priority();
            Start(Id,Heat);Seed(true,.125,0);Stats.SetCurrentHealth(1);double deadline=Now+.125;Cost();
            for(int i=0;i<3;i++)yield return null;
            Check(Now>=deadline && Stats.IsDead && Stats.CurrentHealth==0,"no recovery past original deadline after terminal 052 cost");
            Timer(0,0);
        }
    }
}
