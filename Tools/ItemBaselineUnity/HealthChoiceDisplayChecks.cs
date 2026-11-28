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
    public static class HealthChoiceDisplayChecks
    {
        private const string Gamble = "bio_gamble";
        [Serializable] private class Row
        {
            public string example, caption;
            public float hpBefore, maxBefore, hpAfter, maxAfter;
        }
        [Serializable] private class Report : HubItemReport
        {
            public List<Row> rows = new List<Row>();
        }
        private static Report r;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("healthChoice",r,Cases,allowGameView:true);
        }
        private static void Start(int hp, int maximum, params string[] ids)
        {
            Reset();LevelUpManager.ResetProgress();
            player.Stats.ResetBaseStats(true);player.Stats.ResetStats();player.HealthComponent.ResetHealth();
            Stats.SetBaseStat(CharacterStatType.MaxHealth,maximum,true);Stats.SetCurrentHealth(hp);
            foreach (string id in ids) Acquire(id);
        }
        private static Row Before(string name) => new Row {example=name,hpBefore=Stats.CurrentHealth,maxBefore=Stats.MaxHealth};
        private static void After(Row row,float hp,float max,string caption="")
        {
            row.hpAfter=Stats.CurrentHealth;row.maxAfter=Stats.MaxHealth;row.caption=caption;r.rows.Add(row);
            Check(row.hpAfter==hp && row.maxAfter==max,row.example+" expected "+hp+"/"+max+" actual "+row.hpAfter+"/"+row.maxAfter);
            var hud=UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();var hearts=Get<List<Image>>(hud,"heartImages");
            var full=Get<Sprite>(hud,"fullHeartSprite");var half=Get<Sprite>(hud,"halfHeartSprite");
            Check(hearts.Count==(int)Math.Ceiling(max/2d) && hearts.Sum(h=>h.sprite==half?1:h.sprite==full && h.color==Color.white?2:0)==(int)hp,
                row.example+" actual heart capacity and fill");
        }
        private static void Capture(Button a, Button b, string name)
        {
            var screen=ScreenCapture.CaptureScreenshotAsTexture();
            var camera=a.GetComponentInParent<Canvas>().rootCanvas;
            var points=new List<Vector2>();var corners=new Vector3[4];
            foreach(var button in new[]{a,b})
            {
                button.GetComponent<RectTransform>().GetWorldCorners(corners);
                points.AddRange(corners.Select(p=>RectTransformUtility.WorldToScreenPoint(camera.renderMode==RenderMode.ScreenSpaceOverlay?null:camera.worldCamera,p)));
            }
            int x=Math.Max(0,Mathf.FloorToInt(points.Min(p=>p.x))-4),y=Math.Max(0,Mathf.FloorToInt(points.Min(p=>p.y))+4);
            int w=Math.Min(screen.width,Mathf.CeilToInt(points.Max(p=>p.x))+4)-x,h=Math.Min(screen.height,Mathf.CeilToInt(points.Max(p=>p.y)))-y;
            var crop=new Texture2D(w,h,TextureFormat.RGB24,false);crop.SetPixels(screen.GetPixels(x,y,w,h));crop.Apply();
            var dir=Path.GetDirectoryName(HubItemPlayMode.ReportPath);
            File.WriteAllBytes(Path.Combine(dir,name+".png"),crop.EncodeToPNG());File.WriteAllBytes(Path.Combine(dir,name+"-screen.png"),screen.EncodeToPNG());
            UnityEngine.Object.Destroy(crop);UnityEngine.Object.Destroy(screen);
        }
        private static UnityEngine.Random.State[] ExampleRolls()
        {
            var rolls=new UnityEngine.Random.State[3];var found=new bool[3];var config=DifficultyBalanceService.GetProgressionConfig();
            for(int seed=1;!found.All(x=>x);seed++)
            {
                UnityEngine.Random.InitState(seed);var state=UnityEngine.Random.state;int n=config.RollGrowthMultiplier();
                bool same=true;for(int i=0;i<4;i++)same &= n==config.RollGrowthMultiplier();
                if(!found[n] && same){rolls[n]=state;found[n]=true;}
            }
            return rolls;
        }
        private static IEnumerator SavedPair(LevelUpStackChoiceUI ui, int seed)
        {
            Start(3,10);
            UnityEngine.Random.InitState(seed); LevelUpManager.AddResolvedEnemyKillExp(LevelUpManager.GetExpRequired());
            var offers=Get<List<LevelUpRewardType>>(ui,"currentChoices").ToArray();
            Check(offers.Contains(LevelUpRewardType.MaxHealth) && offers.Contains(LevelUpRewardType.RestoreHealth),"both distinct rewards offered before disk save");
            Check(SaveService.TrySaveActiveRun(out var why),"save both open health rewards "+why);
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out why) && SaveService.TryRestorePendingSession(out _,out why),"load both health rewards "+why);
            yield return null;yield return null;
            var restored=Get<List<LevelUpRewardType>>(ui,"currentChoices");
            Check(restored.SequenceEqual(offers),"new open-offer IDs and order round trip");
            Get<Button[]>(ui,"statButtons")[restored.IndexOf(LevelUpRewardType.RestoreHealth)].onClick.Invoke();
            Check(Stats.CurrentHealth==5 && Stats.MaxHealth==10,"restored recovery card heals only once");
            Check(SaveService.TrySaveActiveRun(out why),"save consumed recovery "+why);
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out why) && SaveService.TryRestorePendingSession(out _,out why),"restore consumed recovery "+why);
            yield return null;yield return null;
            var done=new PlayerProgressSaveData();LevelUpManager.CaptureProgress(done);
            Check(!done.hasOpenLevelUpChoice && done.pendingLevelUpChoices==0 && done.selectionHistory.SequenceEqual(new[]{LevelUpStatChoice.RestoreHealth})
                  && done.levelUpModifiers.Count==0 && Stats.CurrentHealth==5 && Stats.MaxHealth==10,"no duplicate recovery or permanent stat after continue");
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);var original=UnityEngine.Random.state;
            var ui=UnityEngine.Object.FindFirstObjectByType<LevelUpStackChoiceUI>();
            try
            {
                var seeds=ExampleRolls();
                var first=new List<LevelUpRewardType>();
                var buttons=Get<Button[]>(ui,"statButtons");
                int pairSeed=-1;
                foreach(bool full in new[]{false,true})
                foreach(int roll in new[]{-1,0,1,2})
                foreach(var reward in new[]{LevelUpRewardType.MaxHealth,LevelUpRewardType.RestoreHealth})
                {
                    int hp=full?10:3;
                    Start(hp,10);
                    if(roll>=0)Acquire(Gamble);
                    // Find one naturally drawn neighboring pair so both cards are visible at review size.
                    for(int seed=pairSeed<0?0:pairSeed;seed<1500;seed++)
                    {
                        LevelUpManager.ResetProgress();UnityEngine.Random.InitState(seed);
                        LevelUpManager.AddResolvedEnemyKillExp(LevelUpManager.GetExpRequired());
                        first=Get<List<LevelUpRewardType>>(ui,"currentChoices");
                        if(first[1]==LevelUpRewardType.MaxHealth && first[2]==LevelUpRewardType.RestoreHealth){pairSeed=seed;break;}
                    }
                    Check(first.Count==5 && first.Distinct().Count()==5 && first[1]==LevelUpRewardType.MaxHealth && first[2]==LevelUpRewardType.RestoreHealth,
                        "native five-card offer with the independent neighboring HP choices");
                    var shown=new[]{buttons[1],buttons[2]};
                    var labels=shown.Select(card=>card.transform.Find("RewardFace/Title/Text").GetComponent<Text>().text).ToArray();
                    Check(labels.SequenceEqual(new[]{"최대 HP 증가","HP 회복"}),"both exact health titles");
                    var legacy=owner.GetComponent<LevelUpUI>();
                    string suffix=roll>=0?"\n?":"";
                    Check((string)Call(legacy,"GetChoiceLabel",LevelUpStatChoice.HealthUp,1)==labels[0]+suffix &&
                          (string)Call(legacy,"GetChoiceLabel",LevelUpStatChoice.RestoreHealth,2)==labels[1]+suffix,
                          "legacy choices use the same second line");
                    foreach(var card in shown)
                    {
                        bool question=roll>=0;
                        var visible=card.GetComponentsInChildren<Text>().Where(x=>x.isActiveAndEnabled && !string.IsNullOrEmpty(x.text)).ToArray();
                        Check(visible.Length==(question?2:1) && (!question || visible.Any(x=>x.text=="?")),
                            "069 adds only a question mark to each health reward");
                        Check(card.transform.Find("DynamicStatValueBadge").gameObject.activeSelf==question,"health badge visibility");
                    }
                    Check(buttons.Where((b,i)=>b.gameObject.activeSelf && i!=1 && i!=2).All(b=>b.transform.Find("DynamicStatValueBadge").gameObject.activeSelf),
                        "non-health offers retain numeric badges after switching slots");
                    float? baseline=null;
                    for(int j=0;j<first.Count;j++)
                    {
                        var badge=buttons[j].transform.Find("DynamicStatValueBadge") as RectTransform;
                        if(!badge.gameObject.activeSelf)continue;
                        foreach(var text in buttons[j].GetComponentsInChildren<Text>().Where(t=>t.isActiveAndEnabled && t.text.Length>0))
                            Check(text.font.name.Contains("PFStardust"),"one pixel font across all card labels");
                        float y=badge.TransformPoint(badge.rect.center).y;
                        Check(!baseline.HasValue || Math.Abs(baseline.Value-y)<.01f,"card badge row aligned");
                        baseline=y;
                        if(roll<0 || first[j]==LevelUpRewardType.MaxHealth || first[j]==LevelUpRewardType.RestoreHealth)
                        {
                            var text=Get<Text[]>(ui,"statValueTexts")[j];var rect=text.rectTransform;
                            Check(text.alignByGeometry && Vector2.Distance(rect.TransformPoint(rect.rect.center),badge.TransformPoint(badge.rect.center))<.01f,
                                "single-line glyphs centered on the full badge");
                        }
                    }
                    if(full)Check(shown[1].interactable,"full HP recovery remains selectable");
                    yield return null;yield return new WaitForEndOfFrame();
                    if(reward==LevelUpRewardType.MaxHealth && (roll==-1 || roll==2 && !full))
                        Capture(shown[0],shown[1],full?"pair-full":roll==-1?"pair-normal":"pair-gamble");
                    bool cap=reward==LevelUpRewardType.MaxHealth;
                    var row=Before((roll<0?"standard":"069 x"+roll)+(full?" full ":" wounded ")+reward);
                    if(roll>=0)UnityEngine.Random.state=seeds[roll];
                    shown[cap?0:1].onClick.Invoke();
                    int amount=roll<0?2:2*roll;float max=cap?10+amount:10;
                    int current=cap?hp:Math.Min(10,hp+amount);
                    After(row,current,max);
                    var progress=new PlayerProgressSaveData();LevelUpManager.CaptureProgress(progress);
                    Check(progress.selectionHistory.Count==1 && !progress.hasOpenLevelUpChoice &&
                        progress.levelUpModifiers.Count==(cap?1:0),"choice consumed once; only capacity persisted as a modifier");
                    if(roll>=0)
                    {
                        Check(!Get<GameObject>(ui,"stackChoicePanel").activeInHierarchy,"health selection finishes without a numeric result reveal");
                    }
                }
                var disk=SavedPair(ui,pairSeed);while(disk.MoveNext())yield return disk.Current;
                // The six previous stat IDs occupy the same numbers in old open-choice saves.
                var old=JsonUtility.FromJson<PlayerProgressSaveData>(@"{""level"":2,""hasOpenLevelUpChoice"":true,""openStatChoices"":[0,2,4,5,6]}");
                LevelUpManager.RestoreProgress(old);yield return null;yield return null;
                Check(Get<List<LevelUpRewardType>>(ui,"currentChoices").SequenceEqual(new[]{LevelUpRewardType.MaxHealth,LevelUpRewardType.AttackPower,
                    LevelUpRewardType.AttackSpeed,LevelUpRewardType.AttackRange,LevelUpRewardType.Magic}),"old unfinished offers retain their stat IDs");
                foreach(var pair in new[]{("vital_cell",1),("vital_organ",2)})
                {
                    Start(3,10);var row=Before(pair.Item1);Acquire(pair.Item1);After(row,3+pair.Item2,10+pair.Item2);
                }
                Start(3,10,"blood_contract");
                var saved=inv.CaptureSavedItems();saved.Single(x=>x.itemId=="blood_contract").bloodContractKillProgress=19;inv.RestoreSavedItems(saved);Stats.SetCurrentHealth(3);
                var contract=Before("063 kill 20");var enemy=Enemy(owner.transform.position+Vector3.right*3);
                enemy.SuppressExperienceReward=true;enemy.Stats.SetCurrentHealth(1);enemy.TakeDamage(1);After(contract,4,11);
                foreach(var id in new[]{"regeneration_fragment","recovery_factor","regenerative_marrow"})
                {
                    Start(3,10,id);var row=Before(id);
                    Enemy(owner.transform.position+Vector3.left*2);effects.NotifyCombatInteraction();
                    var clock=Get<object>(Get<object>(effects,"timed"),"recoveryRuntime");var stage=clock.GetType().GetProperty("Stage").GetValue(clock);
                    Call(clock,"SetStage",stage,Time.timeAsDouble,new SavedItemStateData{itemId=id,recoveryFactorCooldownRemaining=0});
                    Call(effects,"SyncCombatRecovery");After(row,4,10);
                }
                foreach(var id in new[]{"forbidden_growth","overclock_nerve"})
                {
                    Start(3,10);var row=Before(id);Acquire(id);After(row,3,8);
                    Start(10,10);row=Before(id+" full");Acquire(id);After(row,8,8);
                }
                Start(3,10);var conditional=Before("059 and 064");Acquire("blood_pressure_burst");Acquire("hyperplasia_heart");After(conditional,3,10);
                Start(3,10,"overheated_organ");var cost=Before("052 cost");
                for(int i=0;i<10;i++)effects.NotifyBasicAttackPerformed(10,~0,8,Vector3.forward);
                After(cost,2,10);
                Start(3,10);var penalty=Before("067 acquire");Acquire("imperfect_regeneration");After(penalty,3,8);
                var foe=Enemy(owner.transform.position+Vector3.left*2);
                owner.TryTakeDamage(new EnemyDamageRequest(1,foe));var heal=Before("067 heal after hit");
                yield return new WaitForSeconds(2.1f);After(heal,3,8);
            }
            finally{LevelUpManager.ResetProgress();UnityEngine.Random.state=original;Reset();}
        }
    }
}
