using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class BioGambleItemChecks
    {
        private const string Id="bio_gamble";
        private static readonly CharacterStatType[] StatsToTest={CharacterStatType.AttackPower,CharacterStatType.MaxHealth,
            CharacterStatType.AttackRange,CharacterStatType.AttackSpeed,CharacterStatType.MoveSpeed,CharacterStatType.Magic};
        [Serializable] private class Report : HubItemReport
        {
            public int orders, diskRestores, statCases;
            public int[] rolls = new int[3];
            public List<string> restoredOffers = new List<string>();
        }
        private static Report r;
        private static CharacterStats Stats=>player.Stats.RuntimeStats;
        private static LevelProgressionConfig Config=>DifficultyBalanceService.GetProgressionConfig();
        private static LevelUpStackChoiceUI ui;
        private static bool Open=>Get<GameObject>(ui,"stackChoicePanel").activeInHierarchy;
        public static void Run(){r=new Report();HubItemPlayMode.Run("gambleItem",r,Cases);}
        private static void Near(double expected,double actual,string label)
        {
            Check(Math.Abs(expected-actual)<.00003,label+" expected="+expected+" actual="+actual);
        }
        private static PlayerProgressSaveData Progress()
        {
            var state=new PlayerProgressSaveData();LevelUpManager.CaptureProgress(state);return state;
        }
        private static void Start(params string[] ids)
        {
            Reset();LevelUpManager.ResetProgress();player.Stats.ResetBaseStats(true);player.Stats.ResetStats();
            player.HealthComponent.ResetHealth();player.ReviveRuntimeStateAfterLoad();
            foreach(string id in ids)Acquire(id);
        }
        private static void Save()
        {
            Check(SaveService.TrySaveActiveRun(out var why),"save Normal slot "+why);
        }
        private static void Continue()
        {
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),
                "read actual Normal slot "+why);r.diskRestores++;
        }
        private static readonly Dictionary<int,UnityEngine.Random.State> ticketStates=new Dictionary<int,UnityEngine.Random.State>();
        private static readonly Dictionary<int,UnityEngine.Random.State> uiStates=new Dictionary<int,UnityEngine.Random.State>();
        private static void BuildSeeds()
        {
            for(int seed=1;ticketStates.Count<100;seed++)
            {
                UnityEngine.Random.InitState(seed);var state=UnityEngine.Random.state;
                ticketStates.TryAdd(UnityEngine.Random.Range(0,100),state);
            }
            for(int seed=1;uiStates.Count<3;seed++)
            {
                UnityEngine.Random.InitState(seed);var state=UnityEngine.Random.state;
                int result=Config.RollGrowthMultiplier();bool same=true;
                for(int i=0;i<4;i++)same &= result==Config.RollGrowthMultiplier();
                if(same)uiStates.TryAdd(result,state);
            }
        }
        private static void SetRoll(int value)
        {
            UnityEngine.Random.state=ticketStates[value==0?0:value==1?20:80];
        }
        private static void Resolve(CharacterStatType stat,int multiplier,LevelProgressionConfig config=null)
        {
            SetRoll(multiplier);
            var result=LevelUpChoiceService.ApplyChoice(player.Stats,inv,config??Config,stat,"069/"+stat);
            Check(inv.ContainsItem(Id)?result==multiplier:result==null,"single stat result "+stat+" x"+multiplier);
            LevelUpChoiceService.RecordSelection(stat);
        }
        private static void OddsAndStats()
        {
            foreach(var pair in ticketStates)
            {
                UnityEngine.Random.state=pair.Value;int roll=Config.RollGrowthMultiplier();
                Check(roll==(pair.Key<20?0:pair.Key<80?1:2),"percentage ticket "+pair.Key);
            }
            UnityEngine.Random.InitState(192069);
            for(int i=0;i<100000;i++)r.rolls[Config.RollGrowthMultiplier()]++;
            for(int i=0;i<3;i++)Check(Math.Abs(r.rolls[i]/100000d-(i==1?.6:.2))<.006,"100k observed bucket "+i);
            var hard=Resources.Load<LevelProgressionConfig>("Balance/Difficulty/HardLevelProgressionConfig");
            foreach(var config in new[]{Config,hard})
            foreach(var stat in StatsToTest)
            foreach(int roll in new[]{0,1,2})
            {
                Start(Id);float before=Stats.GetValue(stat);Stats.SetCurrentHealth(1);
                Check(config.TryGetLevelUpStatValue(stat,out var growth),"authored growth "+stat);
                SetRoll(roll);var initial=UnityEngine.Random.state;UnityEngine.Random.Range(0,100);
                string expectedState=JsonUtility.ToJson(UnityEngine.Random.state);UnityEngine.Random.state=initial;
                var result=LevelUpChoiceService.ApplyChoice(player.Stats,inv,config,stat,"069-stat");
                Check(result==roll && JsonUtility.ToJson(UnityEngine.Random.state)==expectedState,"exactly one roll per choice "+stat);
                var saved=Progress().levelUpModifiers.Single();
                float modifier=config.GetRuntimeModifierValue(growth)*roll;
                Near(modifier,saved.value,"resolved saved modifier");
                Near(before+(growth.mode==CharacterStatModifierMode.PercentAdd?before*modifier:modifier),Stats.GetValue(stat),"live stat");
                Near(1,Stats.CurrentHealth,"permanent growth preserves current HP");
                r.statCases++;
            }
            foreach(int roll in new[]{0,1,2})
            {
                Start(Id);SetRoll(roll);float speed=Stats.AttackSpeed,reach=Stats.AttackRange;
                player.Stats.ApplyLevelUpStatChoice(LevelUpStatChoice.AttackSpeedRangeUp);
                var mods=Progress().levelUpModifiers;
                Check(mods.Count==2,"legacy combined selection has two resolved values");
                foreach(var stat in new[]{CharacterStatType.AttackSpeed,CharacterStatType.AttackRange})
                {
                    Config.TryGetLevelUpStatValue(stat,out var setting);
                    Near((stat==CharacterStatType.AttackSpeed?speed:reach)*(1+roll*Config.GetRuntimeModifierValue(setting)),Stats.GetValue(stat),"legacy shares one roll "+stat);
                }
            }
        }
        private static void HpFloor()
        {
            foreach(bool legacy in new[]{true,false})
            foreach(int roll in new[]{0,1,2})
            {
                Start();Stats.SetBaseStat(CharacterStatType.MaxHealth,2,true);
                foreach(var id in new[]{"forbidden_growth","overclock_nerve","imperfect_regeneration","blood_contract",Id})Acquire(id);
                var rows=inv.CaptureSavedItems();var contract=rows.Single(x=>x.itemId=="blood_contract");
                contract.bloodContractHealthGainCount=2;contract.recordedCapacity=2;
                inv.RestoreSavedItems(rows);Stats.SetCurrentHealth(1);Near(3,Stats.MaxHealth,"floor plus 063 gives max 3");
                if(legacy){SetRoll(roll);player.Stats.ApplyLevelUpStatChoice(LevelUpStatChoice.HealthUp);}
                else Resolve(CharacterStatType.MaxHealth,roll);
                Near(3,Stats.MaxHealth,"clamped capacity after choice");
                Near(1,Stats.CurrentHealth,"capacity-only pick at the floor preserves current HP");
                SetRoll(roll);
                if(legacy) player.Stats.ApplyLevelUpStatChoice(LevelUpStatChoice.RestoreHealth);
                else LevelUpChoiceService.ApplyRewardTo(player.Stats,true,Config,LevelUpRewardType.RestoreHealth,"heal",LevelUpManager.RecordResolvedModifier);
                Near(roll==0?1:3,Stats.CurrentHealth,"separate heal is capped by current maximum");
                Near(3,Stats.MaxHealth,"heal never increases capacity");
            }
        }
        private static IEnumerator Orders()
        {
            foreach(var group in new[]{new[]{Id,"forbidden_growth","overclock_nerve","imperfect_regeneration","blood_contract"},
                new[]{Id,"mutant_eye","rampage_bloodflow","blood_pressure_burst","hyperplasia_heart"}})
            foreach(var order in HubCombatFixture.Orders(group))
            {
                Start();float power=Stats.AttackPower;
                Resolve(CharacterStatType.AttackPower,2);Near(power+1,Stats.AttackPower,"unowned choice unaffected");
                int chosen=r.orders%3;
                foreach(var id in order)
                {
                    Acquire(id);
                    if(id==Id)Resolve(CharacterStatType.AttackPower,chosen);
                }
                float expected=power+1+chosen+(group.Contains("forbidden_growth")?3:0);
                Near(expected,Stats.AttackPower,"resolved choice and independent gear");
                float max=Stats.MaxHealth,speed=Stats.MoveSpeed;
                Save();Continue();Near(expected,Stats.AttackPower,"resolved roll survives disk without reroll");
                Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order),"preserve exact inventory order");
                Near(max,Stats.MaxHealth,"max HP round trip");Near(speed,Stats.MoveSpeed,"walking round trip");
                var saved=Progress();Check(saved.levelUpModifiers.Count==2 && saved.selectionHistory.Count==2,"0x also consumes choice and persists");
                inv.RemoveItem(Id);Near(expected,Stats.AttackPower,"F8 removal does not remove already granted growth");
                Acquire(Id);Near(expected,Stats.AttackPower,"reacquiring does not reroll history");
                Check(!inv.TryAcquireItem(Id,out _),"unique item cannot double-roll");r.orders++;
                if(r.orders%10==0)yield return null;
            }
        }
        private static string[] Choices() => Get<IList>(ui,"currentChoices").Cast<object>().Select(x=>x.ToString()).ToArray();
        private static int Click(int roll)
        {
            var choices=Choices();int index=Array.IndexOf(choices,"AttackPower");
            if(index<0)index=Array.FindIndex(choices,x=>x!="MaxHealth" && x!="RestoreHealth");
            UnityEngine.Random.state=uiStates[roll];
            Get<Button[]>(ui,"statButtons")[index].onClick.Invoke();
            return index;
        }
        private static IEnumerator PendingSaves()
        {
            foreach(bool item in new[]{false,true})
            {
                Start(item?new[]{Id}:Array.Empty<string>());
                int exp=Config.GetRequiredExpForCurrentLevel(1)+Config.GetRequiredExpForCurrentLevel(2);
                LevelUpManager.AddResolvedEnemyKillExp(exp);
                Check(Open && LevelUpManager.GetCurrentLevel()==3 && Progress().pendingLevelUpChoices==1,"two earned choices, one on screen");
                var original=Choices();Check(original.Length==5,"five visible cards");
                // Another kill in the same frame earns one more level without replacing the open choice.
                LevelUpManager.AddResolvedEnemyKillExp(Config.GetRequiredExpForCurrentLevel(3));
                Check(Choices().SequenceEqual(original) && Progress().pendingLevelUpChoices==2,"new XP queues behind displayed offers");
                Save();Continue();yield return null;yield return null;
                Check(Open && Choices().SequenceEqual(original) && Progress().pendingLevelUpChoices==2,"disk restores all five offered stats in order and two pending");
                r.restoredOffers.Add(string.Join(",",Choices()));
                for(int i=0;i<3;i++)
                {
                    int clicked=Click(i);
                    if(item)
                    {
                        Check(Get<Text[]>(ui,"statValueTexts")[clicked].text=="x"+i,"actual multiplier in result badge");
                        Get<Button[]>(ui,"statButtons")[clicked].onClick.Invoke();
                    }
                    var state=Progress();
                    Check(state.selectionHistory.Count==i+1 && state.levelUpModifiers.Count==i+1 && !state.hasOpenLevelUpChoice,"confirmed once despite repeated button/result save");
                    var last=state.levelUpModifiers.Last();float current=Stats.GetValue(last.statType);
                    Save();Continue();yield return null;yield return null;
                    Near(current,Stats.GetValue(last.statType),"confirmed result persisted exactly");
                    Check(Open==(i<2) && Progress().selectionHistory.Count==i+1,"completed result never reoffered; queued choice opens once");
                }
                Check(Progress().pendingLevelUpChoices==0,"all three choices exhausted");
            }
            Start(Id);
            LevelUpManager.AddResolvedEnemyKillExp(240);
            Check(LevelUpManager.GetCurrentLevel()==Config.JobSelectionLevel && !Open,"job panel precedes queued stats");
            Save();Continue();yield return null;yield return null;
            Check(!Open && LevelUpManager.GetCurrentJob()==JobType.None,"restored pending job retains priority");
            var job=UnityEngine.Object.FindFirstObjectByType<ClassChoiceUI>();
            job.ChooseWarrior();yield return null;yield return null;
            Check(LevelUpManager.GetCurrentJob()==JobType.Warrior && Open && Progress().pendingLevelUpChoices==2,"job selection consumes only job slot, three stat choices remain");
            Start();var old=JsonUtility.FromJson<PlayerProgressSaveData>("{\"level\":3,\"experience\":4}");
            LevelUpManager.RestoreProgress(old);yield return null;Check(!Open&&!LevelUpManager.HasPendingLevelUp(),"older save does not grant invented choices");
        }
        private static IEnumerator ObserverSaves()
        {
            Start(Id);
            bool captured=false;
            void SaveAtThreshold(int amount)
            {
                if(amount<=0 || captured)return;
                captured=true;Save();
            }
            LevelUpManager.OnExpGained+=SaveAtThreshold;
            try{LevelUpManager.AddResolvedEnemyKillExp(LevelUpManager.GetExpRequired());}
            finally{LevelUpManager.OnExpGained-=SaveAtThreshold;}
            Check(captured,"save from XP event before opening panel");Continue();yield return null;yield return null;
            Check(Open && LevelUpManager.GetCurrentLevel()==2 && LevelUpManager.GetCurrentExp()==0 &&
                Progress().pendingLevelUpChoices==0,"threshold save preserves just-earned choice");

            int healthIndex=-1;
            for(int attempt=0;attempt<12 && healthIndex<0;attempt++)
            {
                Start(Id);UnityEngine.Random.InitState(attempt+1);
                LevelUpManager.AddResolvedEnemyKillExp(LevelUpManager.GetExpRequired());
                healthIndex=Array.IndexOf(Choices(),"MaxHealth");
            }
            Check(healthIndex>=0,"real choice offers HP");
            Stats.SetCurrentHealth(1);float maxBefore=Stats.MaxHealth;captured=false;
            void SaveFromStat(CharacterStats _,CharacterStatChangedEventArgs e)
            {
                if(captured || Stats.MaxHealth<=maxBefore)return;
                captured=true;
                Check(!Progress().hasOpenLevelUpChoice && Progress().levelUpModifiers.Count==1 && Progress().selectionHistory.Count==1,
                    "stat callback observes consumed choice and resolved award");
                Near(1,Stats.CurrentHealth,"capacity increase preserves current HP at stat notification");Save();
            }
            Stats.StatChanged+=SaveFromStat;
            try{UnityEngine.Random.state=uiStates[2];Get<Button[]>(ui,"statButtons")[healthIndex].onClick.Invoke();}
            finally{Stats.StatChanged-=SaveFromStat;}
            Check(captured,"saved inside actual 2x HP choice");Continue();yield return null;yield return null;
            Check(!Open && Stats.MaxHealth==maxBefore+4 && Stats.CurrentHealth==1,"reentrant save restores completed award and exact HP");
        }

        private static IEnumerator OpenStatAndJob()
        {
            Start(Id);LevelUpManager.AddResolvedEnemyKillExp(Config.GetRequiredExpForCurrentLevel(1));
            Check(Open,"stat panel opened first");var first=Choices();
            int reachJob=Enumerable.Range(2,Config.JobSelectionLevel-2).Sum(l=>Config.GetRequiredExpForCurrentLevel(l));
            LevelUpManager.AddResolvedEnemyKillExp(reachJob);Save();Continue();yield return null;yield return null;
            Check(!Open && LevelUpManager.GetCurrentJob()==JobType.None,"restored job shown ahead of outstanding stat offer");
            UnityEngine.Object.FindFirstObjectByType<ClassChoiceUI>().ChooseMage();yield return null;yield return null;
            Check(Open && Choices().SequenceEqual(first) && Progress().pendingLevelUpChoices==2,
                "same five offers return after the job without spending another pending stat");
        }

        private static IEnumerator LegacyOpenSave()
        {
            Start(Id);
            var legacy=Resources.FindObjectsOfTypeAll<LevelUpUI>().First(x=>x.gameObject.scene.IsValid() && x.gameObject.activeInHierarchy);
            bool wasEnabled=legacy.enabled;
            ui.enabled=false;legacy.enabled=true;
            try
            {
                yield return null;
                LevelUpManager.AddResolvedEnemyKillExp(LevelUpManager.GetExpRequired());
                var offers=Get<List<LevelUpStatChoice>>(legacy,"currentChoices").ToArray();
                Check(offers.Length==4 && Get<bool>(legacy,"isShowing"),"legacy four-option panel active");
                Save();Continue();yield return null;yield return null;
                Check(Get<bool>(legacy,"isShowing") && Get<List<LevelUpStatChoice>>(legacy,"currentChoices").SequenceEqual(offers),
                    "legacy panel restores four original options and order");
                UnityEngine.Random.state=uiStates[0];Call(legacy,"SelectChoice",offers[0]);
                var state=Progress();Check(!state.hasOpenLevelUpChoice && state.selectionHistory.Count==1 &&
                    state.levelUpModifiers.All(m=>m.value==0) && (offers[0]==LevelUpStatChoice.RestoreHealth || state.levelUpModifiers.Count>=1),"legacy zero roll consumed and saved");
            }
            finally{legacy.enabled=wasEnabled;ui.enabled=true;Start();}
        }

        private static void Experience()
        {
            foreach(bool owned in new[]{false,true})
            {
                Start(owned?new[]{Id}:Array.Empty<string>());
                var values=new List<int>();LevelUpManager.OnExpGained+=values.Add;
                try
                {
                    LevelUpManager.AddExp(2);LevelUpManager.AddEnemyKillExp(3,1);
                    LevelUpManager.AddResolvedEnemyKillExp(6);
                    var e=Enemy(player.transform.position+Vector3.right*3);Get<EnemySpawnRuleConfig>(e,"config").expReward=4;
                    e.Stats.SetCurrentHealth(1);e.TakeDamage(1);e.GrantExp();
                }
                finally{LevelUpManager.OnExpGained-=values.Add;}
                Check(values.SequenceEqual(new[]{4,3,6,4}) && LevelUpManager.GetCurrentExp()==17,"general XP, legacy kill, resolved kill and real enemy XP unchanged");
                Save();Continue();Check(LevelUpManager.GetCurrentExp()==17,"XP amount survives disk");
            }
            Start(Id);int before=LevelUpManager.GetCurrentExp();
            Check(SaveService.TryRewardRegionBoss(BiomeType.Intestine,7),"region clear grant");Near(before+7,LevelUpManager.GetCurrentExp(),"069 never changes region boss XP");
            Check(!SaveService.TryRewardRegionBoss(BiomeType.Intestine,7),"no duplicate clear payout");
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);ui=UnityEngine.Object.FindFirstObjectByType<LevelUpStackChoiceUI>();var previous=UnityEngine.Random.state;
            try
            {
                BuildSeeds();OddsAndStats();HpFloor();Experience();
                foreach(var suite in new[]{Orders(),PendingSaves(),ObserverSaves(),OpenStatAndJob(),LegacyOpenSave()})while(suite.MoveNext())yield return suite.Current;
            }
            finally{UnityEngine.Random.state=previous;Reset();}
        }
    }
}
