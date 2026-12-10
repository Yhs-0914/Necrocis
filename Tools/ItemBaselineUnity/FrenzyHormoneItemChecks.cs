using System;
using System.Collections;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class FrenzyHormoneItemChecks
    {
        const string Id = "frenzy_hormone", Armor = "exoskeleton", Shield = "platelet_membrane",
            Reflex = "severance_reflex", Revive = "split_regeneration", Heat = "overheated_organ",
            Macro = "macrophage", Mutation = "mutation_rampage", Fiber = "active_fiber";
        static readonly CharacterStatType[] Stats = { CharacterStatType.AttackPower, CharacterStatType.MoveSpeed, CharacterStatType.AttackSpeed };
        [Serializable] sealed class Report : HubItemReport
        {
            public int orders, restores, offensiveOrders, explosionOrders, pairedTimers, rolls, boundaries, revivalCases;
            public int[] statRolls = new int[3];
            public double savedActive, savedCooldown, coldActive, coldCooldown;
            public string caseName, selectedStat;
        }
        static Report r;
        static SavedItemStateData Row(string id = Id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
        static Vector3 Values => new Vector3(player.Stats.AttackPower, player.MoveSpeed, player.Stats.AttackSpeed);
        static void Near(double expected, double got, string label) => Check(Math.Abs(expected-got)<.002, label+" expected="+expected+" actual="+got);
        static void Start(params string[] ids)
        {
            Reset();
            player.Stats.ResetBaseStats(true); player.Stats.ResetStats();
            player.HealthComponent.ResetHealth(); player.ReviveRuntimeStateAfterLoad();
            player.GetComponent<PlayerDamageCoordinator>().BeginLifetime();
            inv.SplitRegenerationUsedForRun=false;
            foreach (var id in ids) Acquire(id);
        }
        static DamageResult Hit(float amount, EnemyController source=null)
        {
            Set(player.HealthComponent,"isInvincible",false);
            return player.TryTakeDamage(new EnemyDamageRequest(amount,source));
        }
        static void Pick(int i)
        {
            for(int seed=1;;seed++)
            {
                UnityEngine.Random.InitState(seed);
                if(!Enumerable.Range(0,6).All(_=>UnityEngine.Random.Range(0,3)==i))continue;
                UnityEngine.Random.InitState(seed);
                return;
            }
        }
        static void State(double active, double cooldown)
        {
            var row=Row();
            Near(active,row.frenzyHormoneEffectRemaining,"remaining effect");
            Near(cooldown,row.frenzyHormoneCooldownRemaining,"remaining cooldown");
        }
        static void Bonus(Vector3 before,int picked,bool armored=false)
        {
            var delta=Values-before;
            Near(picked==0?.5:0,delta.x,"attack contribution");
            Near(picked==1?(armored?.6:1):0,delta.y,"move contribution");
            Near(picked==2?.2:0,delta.z,"attack-speed contribution");
        }
        static void Save() => Check(SaveService.TrySaveActiveRun(out var why),"write Normal slot "+why);
        static void Load()
        {
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),"restore Normal slot "+why);
        }
        static string Arg(string flag,string fallback)
        {
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,flag);
            return i<0?fallback:args[i+1];
        }
        public static void Run(){r=new Report();HubItemPlayMode.Run("frenzyItem",r,Cases);}
        public static void Slot(){r=new Report{caseName=Arg("-frenzyCase","attack")};HubItemPlayMode.Run("frenzySlot",r,Setup);}
        public static void Continue(){r=new Report{caseName=Arg("-frenzyCase","attack")};HubItemPlayMode.Run("frenzyCold",r,Cold,continueFrom:Arg("-frenzySave",""));}
        static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);float previousStep=Time.captureDeltaTime;Time.captureDeltaTime=.125f;
            var random=UnityEngine.Random.state;
            try
            {
                foreach(var order in Orders(new[]{Id,Armor,Shield,Reflex}))
                {
                    Start(order);var before=Values;
                    Check(Hit(4).HpBlock==DamageBlockReason.Absorbed,"shield absorbs armored hit");State(0,0);
                    int pick=r.orders%3;Pick(pick);Near(1,Hit(4).HpApplied,"shield overflow");State(3,8);Bonus(before,pick,true);
                    Near(3,Row(Reflex).severanceReflexSecondsRemaining,"68 and 90 arm on same hit");
                    Check(Row().frenzyHormoneStat==Stats[pick],"selected stat");
                    yield return new WaitForSeconds(.5f);
                    var row=Row();Save();
                    for(int i=0;i<2;i++)
                    {
                        Load();State(row.frenzyHormoneEffectRemaining,row.frenzyHormoneCooldownRemaining);
                        Check(Row().frenzyHormoneStat==Stats[pick] && inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order),"disk order and stat");
                        Bonus(before,pick,true);r.restores++;
                    }
                    r.orders++;
                }
                foreach(var order in Orders(new[]{Id,Macro,Mutation,Fiber}))
                {
                    Start(order);
                    var enemy=Enemy(Origin);enemy.SuppressExperienceReward=true;
                    enemy.TakeDamage(enemy.Stats.CurrentHealth+1,player.GetHealthEffectSource("basic/melee"));
                    int pick=r.offensiveOrders%3;var before=Values;Pick(pick);Hit(1);Bonus(before,pick);
                    Near(1,Row(Macro).macrophageStacks,"one independent attack stack");
                    Check(inv.RemoveItem(Id),"remove active hormone");Near(0,(Values-before).magnitude,"only 90 retires");
                    Acquire(Id);State(0,0);r.offensiveOrders++;
                }
                foreach (var order in Orders(new[] { Id, Macro, "parasitic_bomb" }))
                {
                    Start(order);
                    float chance = Get<float>(effects, "parasiticBombChance");
                    try
                    {
                        Set(effects, "parasiticBombChance", 1f);
                        float basePower = Values.x;
                        Pick(0); Hit(1);
                        var primary = Enemy(Origin);
                        var witness = Enemy(Origin + Vector3.right * 2f);
                        primary.SuppressExperienceReward = true;
                        var gate = new Gate();
                        using (witness.BindDamageGate(gate))
                            primary.TakeDamage(primary.Stats.CurrentHealth + 1, player.GetHealthEffectSource("basic/melee"));
                        var blast = gate.Hits.Single(x => x.source.EffectId.Contains("parasitic_bomb"));
                        Near(basePower + .5f + .2f, blast.damage, "89 snapshots both the injured player's 90 and the fresh 79");
                        State(3, 8);
                        r.explosionOrders++;
                    }
                    finally { Set(effects, "parasiticBombChance", chance); }
                }
                foreach (var order in Orders(new[] { Id, Mutation }))
                {
                    Start();
                    float basePower = Values.x;
                    foreach (string item in order)
                    {
                        if (item == Mutation)
                        {
                            for (int seed = 1; ; seed++)
                            {
                                UnityEngine.Random.InitState(seed);
                                bool buff = UnityEngine.Random.value < .6f;
                                if (!buff || UnityEngine.Random.Range(1, 4) != (int)MutationRampageStat.AttackPower) continue;
                                UnityEngine.Random.InitState(seed);
                                break;
                            }
                        }
                        Acquire(item);
                    }
                    Near(basePower+1, Values.x, "88 attack buff");
                    Pick(0); Hit(1);
                    yield return null;
                    var m = Row(Mutation); var f = Row();
                    Save(); Load();
                    State(f.frenzyHormoneEffectRemaining, f.frenzyHormoneCooldownRemaining);
                    Near(m.mutationRampageEffectRemaining, Row(Mutation).mutationRampageEffectRemaining, "88 effect timer kept");
                    Near(m.mutationRampageRollRemaining, Row(Mutation).mutationRampageRollRemaining, "88 roll timer kept");
                    Near(basePower+1.5, Values.x, "both attack buffs restored once");
                    double due = Time.timeAsDouble + f.frenzyHormoneEffectRemaining;
                    while (Time.timeAsDouble < due-.000001) yield return null;
                    State(0, 5);
                    Near(basePower+1, Values.x, "88 remains after 90 expires");
                    r.pairedTimers++;
                }
                for(int seed=1;seed<=384;seed++)
                {
                    Start(Id);var before=Values;UnityEngine.Random.InitState(seed);
                    Hit(1);int pick=Array.IndexOf(Stats,Row().frenzyHormoneStat);
                    Check(pick>=0,"one of the three stats on a real hit");Bonus(before,pick);
                    r.statRolls[pick]++;r.rolls++;
                    if(seed%32==0)yield return null;
                }

                Check(r.statRolls.All(n=>n>85 && n<170),"all three random results across 384 seeds");
                Start(Id);player.HealthComponent.GrantTemporaryInvincibility(1);
                Check(player.TryTakeDamage(new EnemyDamageRequest(3,null)).HpBlock==DamageBlockReason.Invincible,"invulnerability");State(0,0);
                var source=Enemy(Origin);for(int i=0;i<3;i++){Near(0,Hit(.25f,source).HpApplied,"pending fraction");State(0,0);}
                Near(1,Hit(.25f,source).HpApplied,"fourth quarter settles");State(3,8);
                Start(Id,Heat);
                for(int i=0;i<9;i++)effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
                Call(attack,"RangedAttack");Near(9,player.Stats.RuntimeStats.CurrentHealth,"052 cost paid");State(0,0);
                foreach(bool armed in new[]{false,true})
                foreach(float hp in new[]{1f,4f,10f})
                {
                    Start(Revive,Id);if(armed){Pick(0);Hit(1);yield return null;}
                    player.Stats.RuntimeStats.SetCurrentHealth(hp);
                    var prior=Row();Check(Hit(20).Revived,"073 takes priority");Near(4,player.Stats.RuntimeStats.CurrentHealth,"revival HP");
                    State(prior.frenzyHormoneEffectRemaining,prior.frenzyHormoneCooldownRemaining);
                    Check(Row().frenzyHormoneStat==prior.frenzyHormoneStat,"revival preserves chosen stat");r.revivalCases++;
                }
                Start(Id);var natural=Values;Pick(0);Hit(1);double start=Time.timeAsDouble;
                while(Time.timeAsDouble<start+2.875-.000001)yield return null;
                State(.125,5.125);Hit(1);State(.125,5.125);Bonus(natural,0);
                float scale=Time.timeScale;try{Time.timeScale=0;for(int i=0;i<4;i++)yield return null;State(.125,5.125);}finally{Time.timeScale=scale;}
                yield return null;State(0,5);Near(0,(Values-natural).magnitude,"exactly three seconds");
                while(Time.timeAsDouble<start+7.875-.000001)yield return null;
                Hit(1);State(0,.125);yield return null;Pick(2);Hit(1);State(3,8);Bonus(natural,2);r.boundaries++;
            }
            finally{UnityEngine.Random.state=random;Time.captureDeltaTime=previousStep;}
        }
        static int ExpectedStat()=>r.caseName=="move"?1:r.caseName=="speed"?2:0;
        static IEnumerator Setup(PlayerController owner)
        {
            Begin(owner);Time.captureDeltaTime=.125f;Start(Fiber,Id);
            Pick(ExpectedStat());Hit(1);double start=Time.timeAsDouble;
            double wait=r.caseName=="cooldown"?4.375:1.125;
            while(Time.timeAsDouble<start+wait-.000001)yield return null;
            var row=Row();r.savedActive=row.frenzyHormoneEffectRemaining;r.savedCooldown=row.frenzyHormoneCooldownRemaining;
            r.selectedStat=row.frenzyHormoneStat.ToString();State(Math.Max(0,3-wait),8-wait);Save();
        }
        static IEnumerator Cold(PlayerController owner)
        {
            Begin(owner);Time.captureDeltaTime=.0625f;
            Check(inv.ContainsItem(Id),"cold inventory owns 90");
            var row=Row();r.coldActive=row.frenzyHormoneEffectRemaining;r.coldCooldown=row.frenzyHormoneCooldownRemaining;
            r.selectedStat=r.coldCooldown>0?row.frenzyHormoneStat.ToString():"None";
            var restored=Values;
            if(r.caseName=="legacy"){State(0,0);Pick(0);Hit(1);State(3,8);Bonus(restored,0);yield break;}
            Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(new[]{Fiber,Id}),"cold inventory order");
            bool active=r.caseName!="cooldown";
            Check(r.coldCooldown> (active?6.65:3.4) && r.coldCooldown<= (active?6.876:3.626),"only saved cooldown left");
            if(active)
            {
                Check(row.frenzyHormoneStat==Stats[ExpectedStat()] && r.coldActive>1.65 && r.coldActive<=1.876,"cold stat and active timer");
                Near(5,r.coldCooldown-r.coldActive,"clock gap");
            }
            else
            {
                Near(0,r.coldActive,"cooldown alone");
                Check(row.frenzyHormoneStat==Stats[ExpectedStat()],"remember previous choice during cooldown without reapplying it");
            }
            Hit(1);State(r.coldActive,r.coldCooldown);
            double now=Time.timeAsDouble;
            while(Time.timeAsDouble<now+r.coldActive+.07)yield return null;
            var after=Values;
            if(active){var delta=restored-after;Near(ExpectedStat()==0?.5:0,delta.x,"cold attack expires");Near(ExpectedStat()==1?1:0,delta.y,"cold move expires");Near(ExpectedStat()==2?.2:0,delta.z,"cold rate expires");}
            else Near(0,(restored-after).magnitude,"no stale buff");
            while(Time.timeAsDouble<now+r.coldCooldown+.001)yield return null;
            Pick(2);Hit(1);State(3,8);Bonus(after,2);
        }
    }
}
