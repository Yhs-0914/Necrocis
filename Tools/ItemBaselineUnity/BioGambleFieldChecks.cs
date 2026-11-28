using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class BioGambleFieldChecks
    {
        private const string Id = "bio_gamble";
        [Serializable] private class Frame
        {
            public int trial, level, xp, required;
            public string phase;
        }
        [Serializable] private class Trial
        {
            public int outcome, nativeExperience, awardedExperience, level, selectedIndex;
            public string stat, badge, range;
            public float before, after, configured, expected;
            public int cardX, cardY, cardWidth, cardHeight;
        }
        [Serializable] private class Report : HubItemReport
        {
            public string[] coldOffers;
            public List<Trial> trials = new List<Trial>();
            public List<Frame> frames = new List<Frame>();
        }
        private static Report r;
        public static void Run()
        {
            r=new Report();
            HubItemPlayMode.Run("gambleField",r,Cases,allowGameView:true);
        }
        private static void FrameOnScreen(int trial,string phase,string folder)
        {
            int index=r.frames.Count;
            r.frames.Add(new Frame {trial=trial,phase=phase,level=LevelUpManager.GetCurrentLevel(),
                xp=LevelUpManager.GetCurrentExp(),required=LevelUpManager.GetExpRequired()});
            var texture=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder,index.ToString("D3")+".jpg"),texture.EncodeToJPG(93));
            UnityEngine.Object.Destroy(texture);
        }
        private static void ChooseExample(int result)
        {
            var config=DifficultyBalanceService.GetProgressionConfig();
            for(int seed=1;seed<250000;seed++)
            {
                UnityEngine.Random.InitState(seed);
                var state=UnityEngine.Random.state;
                // Audio variation may draw from the same RNG before the real button applies growth.
                bool matches=true;
                for(int i=0;i<5;i++) if(config.RollGrowthMultiplier()!=result){matches=false;break;}
                if(!matches)continue;
                UnityEngine.Random.state=state;
                return;
            }
            throw new InvalidOperationException("no sample for requested multiplier");
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);Reset();Time.captureDeltaTime=1f/30;
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)yield return null;
            for(int i=0;i<45;i++)yield return null;
            var biome=BiomeManager.Active;var entry=owner.transform.position;
            var ground=FindFlatFieldLane(biome,entry,entry.y-biome.GetGroundHeight(entry));
            foreach(var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))s.enabled=false;
            foreach(var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))s.enabled=false;
            foreach(var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))h.enabled=false;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray())if(e!=null)e.gameObject.SetActive(false);
            owner.SpawnAt(ground);owner.FaceDirection(PlayerController.Direction.Right);DontStarveCamera.Instance.SnapToTarget();
            var ui=owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[]{Id},_=>{}),"present 069 on actual terrain");
            Get<Transform>(ui,"cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Id)&& !ui.IsOpen,"native 069 reward selected");
            var levelUI=UnityEngine.Object.FindFirstObjectByType<LevelUpStackChoiceUI>();
            var panel=Get<GameObject>(levelUI,"stackChoicePanel");
            var rule=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(x=>x.name=="BCell");
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");Directory.CreateDirectory(folder);
            var savedRandom=UnityEngine.Random.state;
            var prior=InputSystem.settings;var settings=UnityEngine.Object.Instantiate(prior);
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=settings;var keyboard=InputSystem.AddDevice<Keyboard>("069 game input");
            var stats=owner.Stats.RuntimeStats;
            try
            {
                for(int trial=0;trial<3;trial++)
                {
                    var resolved=new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0);
                    var pos=FieldMuzzle(owner)+Vector3.right*3;pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
                    var target=new GameObject("069 field BCell");fixtures.Add(target);
                    var enemy=target.AddComponent<EnemyController>();enemy.Configure(null,rule,pos,pos,resolved);
                    enemy.SetAiSuppressed(true);enemy.Stats.SetCurrentHealth(1);
                    int reward=resolved.Current.Experience;
                    int needed=LevelUpManager.GetExpRequired()-LevelUpManager.GetCurrentExp()-reward;
                    Check(reward>0 && needed>=0,"ordinary BCell and remaining experience");
                    if(needed>0)LevelUpManager.AddResolvedEnemyKillExp(needed);
                    var sample=new Trial {outcome=trial,nativeExperience=reward};
                    r.trials.Add(sample);
                    var xpEvents=new List<int>();LevelUpManager.OnExpGained+=xpEvents.Add;
                    try
                    {
                        for(int i=0;i<115 && !panel.activeInHierarchy;i++)
                        {
                            if(i==14)InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                            else if(i==16)InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                            yield return null;yield return new WaitForEndOfFrame();
                            if(i%2==0)FrameOnScreen(trial,panel.activeInHierarchy?"choices":"field",folder);
                        }
                    }
                    finally{LevelUpManager.OnExpGained-=xpEvents.Add;}
                    Check(panel.activeInHierarchy && enemy.IsDead && xpEvents.SequenceEqual(new[]{reward}),"native W kill awards normal XP and opens level choices");
                    sample.awardedExperience=xpEvents[0];sample.level=LevelUpManager.GetCurrentLevel();
                    var choices=Get<IList>(levelUI,"currentChoices").Cast<object>().Select(x=>x.ToString()).ToArray();
                    int index=Array.IndexOf(choices,"AttackPower");
                    if(index<0)index=Array.IndexOf(choices,"Magic");
                    if(index<0)index=Array.FindIndex(choices,x=>x!="RestoreHealth" && x!="MaxHealth");
                    var stat=(CharacterStatType)Enum.Parse(typeof(CharacterStatType),choices[index]);var button=Get<Button[]>(levelUI,"statButtons")[index];
                    var range=Get<Text[]>(levelUI,"statRangeTexts")[index];
                    var value=Get<Text[]>(levelUI,"statValueTexts")[index];
                    sample.range=range.text;
                    sample.stat=stat.ToString();sample.selectedIndex=index;sample.before=stats.GetValue(stat);
                    var config=DifficultyBalanceService.GetProgressionConfig();config.TryGetLevelUpStatValue(stat,out var setting);
                    sample.configured=setting.value;
                    for(int i=0;i<6;i++){yield return null;yield return new WaitForEndOfFrame();FrameOnScreen(trial,"choices",folder);}
                    var corners=new Vector3[4];button.GetComponent<RectTransform>().GetWorldCorners(corners);
                    var canvas=button.GetComponentInParent<Canvas>().rootCanvas;
                    var canvasCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
                    var pixels=corners.Select(v=>RectTransformUtility.WorldToScreenPoint(canvasCamera,v)).ToArray();
                    sample.cardX=Mathf.FloorToInt(pixels.Min(v=>v.x));sample.cardY=Screen.height-Mathf.CeilToInt(pixels.Max(v=>v.y));
                    sample.cardWidth=Mathf.CeilToInt(pixels.Max(v=>v.x))-sample.cardX;
                    sample.cardHeight=Screen.height-Mathf.FloorToInt(pixels.Min(v=>v.y))-sample.cardY;
                    ChooseExample(trial);
                    button.onClick.Invoke();
                    sample.badge=value.text;sample.after=stats.GetValue(stat);sample.expected=sample.before+(setting.mode==CharacterStatModifierMode.PercentAdd?stats.GetBaseValue(stat)*config.GetRuntimeModifierValue(setting):setting.value)*trial;
                    Check(sample.badge=="x"+trial && value.font.HasCharacter('x') && Math.Abs(sample.after-sample.expected)<.0001,"native badge and actual stat agree "+trial);
                    yield return new WaitForEndOfFrame();FrameOnScreen(trial,"result",folder);
                    for(int i=0;i<6&&panel.activeInHierarchy;i++){yield return null;yield return new WaitForEndOfFrame();if(panel.activeInHierarchy)FrameOnScreen(trial,"result",folder);}
                    while(panel.activeInHierarchy)yield return null;
                    for(int i=0;i<10;i++){yield return null;yield return new WaitForEndOfFrame();if(i%2==0)FrameOnScreen(trial,"after",folder);}
                }
            }
            finally{InputSystem.RemoveDevice(keyboard);InputSystem.settings=prior;UnityEngine.Object.Destroy(settings);UnityEngine.Random.state=savedRandom;}
            // Prepare the saved Intestine checkpoint used by a later, fresh Editor process.
            LevelUpManager.ResetProgress();
            LevelUpManager.AddResolvedEnemyKillExp(80);
            r.coldOffers=Get<IList>(levelUI,"currentChoices").Cast<object>().Select(o=>o.ToString()).ToArray();
            Check(panel.activeInHierarchy && r.coldOffers.Length==5 && LevelUpManager.HasPendingLevelUp(),"open choice and a second entitlement for cold continue");
            Check(SaveService.TrySaveActiveRun(out var error),"save actual Intestine checkpoint "+error);
        }
    }
}
