using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class PlayerHealthCapChecks
    {
        private const string Organ="vital_organ", Cell="vital_cell", Contract="blood_contract", Penalty="forbidden_growth";
        [Serializable] private class Report:HubItemReport { public int restores; }
        private static Report r;
        private static CharacterStats Stats=>player.Stats.RuntimeStats;
        public static void Run(){r=new Report();HubItemPlayMode.Run("hpCap",r,Cases);}
        private static void Start(int cap=10,int hp=5)
        {
            Reset();LevelUpManager.ResetProgress();player.Stats.ResetBaseStats(true);player.Stats.ResetStats();player.HealthComponent.ResetHealth();
            float bonus=cap-Stats.MaxHealth;
            if(bonus!=0)
            {
                Stats.AddModifier(CharacterStatType.MaxHealth,bonus,CharacterStatModifierMode.Flat,LevelUpManager.RestoredModifierSource);
                LevelUpManager.RecordResolvedModifier(CharacterStatType.MaxHealth,bonus,CharacterStatModifierMode.Flat);
            }
            Stats.SetCurrentHealth(hp);
        }
        private static void Hp(int hp,int max,string label)
        {
            Check(Stats.CurrentHealth==hp && Stats.MaxHealth==max && Stats.GetValue(CharacterStatType.MaxHealth)==max,
                label+" expected "+hp+"/"+max+", actual "+Stats.CurrentHealth+"/"+Stats.MaxHealth);
        }
        private static void RoundTrip()
        {
            Check(SaveService.TrySaveActiveRun(out var why),"real Normal save "+why);SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out why)&&SaveService.TryRestorePendingSession(out _,out why),"real Normal continue "+why);
            r.restores++;
        }
        private static void Kill()
        {
            var enemy=Enemy(player.transform.position+Vector3.left*2);enemy.SuppressExperienceReward=true;enemy.Stats.SetCurrentHealth(1);enemy.TakeDamage(1);
            Check(enemy.IsDead,"credited player kill");enemy.gameObject.SetActive(false);
        }
        private static void PickLevel(bool legacy,bool gamble=false)
        {
            if(gamble)
            {
                Acquire("bio_gamble");
                for(int seed=0;seed<100;seed++)
                {
                    UnityEngine.Random.InitState(seed);var state=UnityEngine.Random.state;
                    if(DifficultyBalanceService.GetProgressionConfig().RollGrowthMultiplier()==2){UnityEngine.Random.state=state;break;}
                }
            }
            if(legacy)player.Stats.ApplyLevelUpStatChoice(LevelUpStatChoice.HealthUp);
            else LevelUpChoiceService.ApplyChoice(player.Stats,inv,DifficultyBalanceService.GetProgressionConfig(),CharacterStatType.MaxHealth,"cap-level");
            LevelUpManager.RecordSelection(LevelUpStatChoice.HealthUp);
        }
        private static void CapacitySources()
        {
            foreach(bool legacy in new[]{false,true})
            foreach(bool gamble in new[]{false,true})
            {
                Start(19,12);PickLevel(legacy,gamble);Hp(12,20,"level gain clips to room; no heal");
                var state=new PlayerProgressSaveData();LevelUpManager.CaptureProgress(state);
                Check(state.levelUpModifiers.Last().value==1,"only one awarded capacity unit saved for level");
                RoundTrip();Acquire(Penalty);Hp(12,18,"overflow discarded across disk then penalty");
                Start(20,12);PickLevel(legacy,gamble);Acquire(Penalty);Hp(12,18,"cap level never banks capacity");
            }
            foreach(string item in new[]{Cell,Organ})
            {
                Start(19,12);Acquire(item);Hp(13,20,"item heals only actual one HP gain");
                Acquire(item);Hp(13,20,"next capacity item heals zero");
                var states=inv.CaptureSavedItems().Where(x=>x.itemId==item).ToArray();
                Check(states.All(x=>x.hasRecordedCapacity) && states.Select(x=>x.recordedCapacity).SequenceEqual(new[]{1f,0f}),"each acquisition stores its own grant");
                RoundTrip();Hp(13,20,"repeatable restore does not heal");
                Acquire(Penalty);Hp(13,18,"repeatable overflow discarded");
                inv.RemoveItem(item);Hp(13,17,"remove first partially granted item");
                inv.RemoveItem(item);Hp(13,17,"remove ungranted duplicate");
            }
            Start();for(int i=0;i<5;i++)Acquire(Organ);Acquire(Penalty);PickLevel(false);
            Hp(15,20,"level earned after penalty");RoundTrip();Hp(15,20,"applying saved levels before gear preserves ownership order");
            inv.RemoveItem(Penalty);Hp(15,20,"removing negative cannot exceed 20");
            Acquire("overclock_nerve");Hp(15,18,"uncovered overflow not banked after internal removal");
            Start(20,15);Acquire(Contract);
            for(int i=1;i<=80;i++){Kill();if(i%20==0)Hp(15,20,"contract milestone at cap, kill "+i);}
            var contract=inv.CaptureSavedItems().Single(x=>x.itemId==Contract);
            Check(contract.bloodContractHealthGainCount==4 && contract.recordedCapacity==0 && contract.bloodContractHitProgress==0,
                "contract completed and penalty cleared even though no HP gained");
            RoundTrip();Acquire(Penalty);Hp(15,18,"completed contract has no hidden gain");
            Start(19,15);Acquire(Contract);for(int i=0;i<40;i++)Kill();Hp(16,20,"first contract milestone gains and heals one, second zero");
            RoundTrip();Acquire(Penalty);Hp(16,18,"partial contract progress preserved");
        }
        private static void OldSaves()
        {
            Start();
            // Old snapshots stored nominal values, including gains that today would exceed the cap.
            inv.RestoreSavedItems(Enumerable.Range(0,8).Select(i=>new SavedItemStateData{itemId=Organ}).ToArray());
            Check(inv.CaptureSavedItems().Sum(s=>s.recordedCapacity)==10 && Stats.MaxHealth==20,"legacy eight organs normalized to ten granted HP");
            RoundTrip();Acquire(Penalty);Hp(5,18,"old repeatables cannot hide excess health");
            Start();Stats.AddModifier(CharacterStatType.MaxHealth,20,CharacterStatModifierMode.Flat,"old levels");
            LevelUpManager.RecordResolvedModifier(CharacterStatType.MaxHealth,20,CharacterStatModifierMode.Flat);
            RoundTrip();var saved=new PlayerProgressSaveData();LevelUpManager.CaptureProgress(saved);
            Check(saved.levelUpModifiers.Sum(s=>s.value)==10 && Stats.ExcessMaximumHealth==0,"old level grants permanently normalized");
            Acquire(Penalty);Hp(5,18,"old level-only slot responds to next penalty");RoundTrip();Hp(5,18,"migration is idempotent");
            Start(18,10);inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Contract,bloodContractHealthGainCount=4}});
            Hp(10,20,"old contract capped without replay healing");
            Check(inv.CaptureSavedItems().Single().recordedCapacity==2,"old completed contract records effective two HP");
            RoundTrip();Acquire(Penalty);Hp(10,18,"old contract never banks excess");
            Start();var foe=Enemy(player.transform.position+Vector3.right*2);
            foe.Stats.SetBaseStat(CharacterStatType.MaxHealth,500,true);
            Check(foe.Stats.CurrentHealth==500 && foe.Stats.MaxHealth==500,"enemy health stays independent from player cap");
        }
        private static void HistoricalDiskSlot()
        {
            Start();
            Check(SaveService.TrySaveActiveRun(out var why),"create isolated Normal fixture "+why);
            string path=Path.Combine(r.saveRoot,"Saves","normal.json");
            var old=JsonUtility.FromJson<RunSaveData>(File.ReadAllText(path));
            old.player.currentHealth=38;
            old.player.levelUpModifiers.Add(new SavedStatModifierData {statType=CharacterStatType.MaxHealth,mode=CharacterStatModifierMode.Flat,value=30});
            old.player.items.Add(new SavedItemStateData{itemId=Organ});
            old.player.items.Add(new SavedItemStateData{itemId=Contract,bloodContractHealthGainCount=4});
            File.WriteAllText(path,JsonUtility.ToJson(old,true)); // Test slot only; source grants use old-format defaults.
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out why)&&SaveService.TryRestorePendingSession(out _,out why),"continue pre-cap high-HP file "+why);
            r.restores++;Hp(20,20,"legacy 38-current high-cap slot clamps both HP values");
            Check(Stats.ExcessMaximumHealth==0,"no latent capacity after migrating real file");
            Acquire(Penalty);Hp(18,18,"first penalty after old 38-HP slot");
            RoundTrip();Hp(18,18,"normalized slot stays 18/18");
        }

        private static void SaveDuringPickup()
        {
            Start(19,12);bool captured=false;
            void OnHP(CharacterStats _,CharacterHealthChangedEventArgs args)
            {
                if(captured || Stats.MaxHealth!=20)return;
                captured=true;
                Hp(13,20,"item change observers see capacity and actual heal together");
                Check(inv.CaptureSavedItems().Single(x=>x.itemId==Organ).recordedCapacity==1,"observer sees accepted one HP");
                Check(SaveService.TrySaveActiveRun(out var why),"snapshot inside acquisition "+why);
            }
            Stats.HealthChanged+=OnHP;
            try{Acquire(Organ);}finally{Stats.HealthChanged-=OnHP;}
            Check(captured,"synchronous HP save observed");
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out var error)&&SaveService.TryRestorePendingSession(out _,out error),"restore callback save "+error);
            r.restores++;Hp(13,20,"no missed or repeated heal");Acquire(Penalty);Hp(13,18,"callback save keeps clipped gain");
        }

        private static IEnumerator CardAtCap()
        {
            var ui=UnityEngine.Object.FindFirstObjectByType<LevelUpStackChoiceUI>();
            foreach(int initial in new[]{19,20})
            {
                Start(initial,15);
                int index=-1;
                for(int seed=0;seed<100 && index<0;seed++)
                {
                    var progress=new PlayerProgressSaveData();LevelUpManager.CaptureProgress(progress);
                    progress.hasOpenLevelUpChoice=false;progress.pendingLevelUpChoices=0;progress.level=1;
                    LevelUpManager.RestoreProgress(progress);UnityEngine.Random.InitState(seed);
                    LevelUpManager.AddResolvedEnemyKillExp(LevelUpManager.GetExpRequired());
                    index=Get<List<LevelUpRewardType>>(ui,"currentChoices").IndexOf(LevelUpRewardType.MaxHealth);
                }
                Check(index>=0,"capacity card still available at "+initial);
                var button=Get<Button[]>(ui,"statButtons")[index];
                Check(button.transform.Find("RewardFace/Title/Text").GetComponent<Text>().text=="최대 HP 증가" &&
                    !button.transform.Find("DynamicStatValueBadge").gameObject.activeSelf,"selectable capacity card shows its name alone");
                button.onClick.Invoke();Hp(15,20,"actual capacity card");
                var done=new PlayerProgressSaveData();LevelUpManager.CaptureProgress(done);
                Check(!done.hasOpenLevelUpChoice && done.selectionHistory.Last()==LevelUpStatChoice.HealthUp,"choice consumed at limit");
                yield return null;
            }
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);var random=UnityEngine.Random.state;
            try{CapacitySources();OldSaves();HistoricalDiskSlot();SaveDuringPickup();var ui=CardAtCap();while(ui.MoveNext())yield return ui.Current;}
            finally{UnityEngine.Random.state=random;Reset();LevelUpManager.ResetProgress();}
        }
    }
}

