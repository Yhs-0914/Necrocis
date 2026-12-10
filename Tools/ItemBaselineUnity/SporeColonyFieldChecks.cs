using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class SporeColonyFieldChecks
    {
        [Serializable] private class Frame
        {
            public double elapsed;
            public int hosts, spores, sporeHits, hostHits;
            public float leftHp, rightHp, sporeX, sporeY, hostX, hostY, targetX, targetY;
            public bool burst;
        }
        [Serializable] private class Report : HubItemReport
        {
            public int hostDemoSeed;
            public double spawnAt, impactAt;
            public float power, sporeDamage;
            public List<Frame> frames = new List<Frame>();
        }
        private static Report r;
        public static void Run(){r=new Report();HubItemPlayMode.Run("sporeField",r,Trial,allowGameView:true);}

        private static EnemyController BCell(EnemySpawnRuleConfig rule,MonsterBalanceCatalog catalog,BiomeManager biome,Vector3 pos)
        {
            pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
            var e=new GameObject("075 field BCell").AddComponent<EnemyController>();
            e.Configure(null,rule,pos,pos,new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
            e.SetAiSuppressed(true);return e;
        }

        private static IEnumerator Trial(PlayerController owner)
        {
            Begin(owner);Reset();
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)yield return null;
            for(int i=0;i<60;i++)yield return null;
            var biome=BiomeManager.Active;
            var entry=owner.transform.position;
            var lane=FindFlatFieldLane(biome,entry,entry.y-biome.GetGroundHeight(entry),-7,9);
            foreach(var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))s.enabled=false;
            foreach(var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))s.enabled=false;
            foreach(var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))h.enabled=false;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray())e.gameObject.SetActive(false);
            owner.SpawnAt(lane);owner.FaceDirection(PlayerController.Direction.Right);
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData{level=3,experience=0});
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,4);r.power=owner.Stats.AttackPower;
            var rule=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset").GetEnemySpawnRules().First(x=>x.name=="BCell");
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var victim=BCell(rule,catalog,biome,FieldMuzzle(owner)+Vector3.right*2.3f);
            var left=BCell(rule,catalog,biome,lane-Vector3.right*5);
            var right=BCell(rule,catalog,biome,lane+Vector3.right*7+Vector3.forward*.8f);
            var camera=DontStarveCamera.GetActiveCamera();
            DontStarveCamera.Instance.SnapToTarget();yield return new WaitForSeconds(.75f);
            var ui=owner.GetComponent<PlayerItemInventoryUI>();
            foreach(string id in new[]{"infected_host","spore_colony"})
            {
                Check(ui.RequestReward(new[]{id},_=>{}),"open "+id+" on terrain");
                Get<Transform>(ui,"cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Check(inv.ContainsItem(id) && !ui.IsOpen,"actual selected reward "+id);
            }
            double start=Time.timeAsDouble;
            float oldStep=Time.captureDeltaTime;Time.captureDeltaTime=1f/32;
            var oldRandom=UnityEngine.Random.state;
            var normalReaction=EnemyDefeatBindings.PlayerKillReaction;
            for(int seed=0;seed<1024;seed++)
            {
                UnityEngine.Random.InitState(seed);
                if(UnityEngine.Random.value<.15f){r.hostDemoSeed=seed;break;}
            }
            EnemyDefeatBindings.PlayerKillReaction=(e,allow)=>{
                if(e==victim)UnityEngine.Random.InitState(r.hostDemoSeed);
                normalReaction(e,allow);
            };
            var leftGate=new Gate();var rightGate=new Gate();bool fired=false;
            var folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");Directory.CreateDirectory(folder);
            try
            {
                using(left.BindDamageGate(leftGate))
                using(right.BindDamageGate(rightGate))
                {
                    for(int frame=0;frame<378;frame++)
                    {
                        if(!fired && Time.timeAsDouble-start>=5.9){Call(attack,"RangedAttack");fired=true;}
                        yield return null; yield return new WaitForEndOfFrame();
                        double elapsed=Time.timeAsDouble-start;
                        var units=UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None);
                        var spore=units.SingleOrDefault(x=>x.Kind==PlayerBioSummon.SummonKind.Spore);
                        int hosts=units.Count(x=>x.Kind==PlayerBioSummon.SummonKind.InfectedHost);
                        var target=camera.WorldToScreenPoint(left.transform.position+Vector3.up*.25f);
                        var f=new Frame{elapsed=elapsed,hosts=hosts,spores=spore!=null?1:0,leftHp=left.Stats.CurrentHealth,rightHp=right.Stats.CurrentHealth,
                            sporeHits=leftGate.Hits.Count,hostHits=rightGate.Hits.Count,targetX=target.x,targetY=Screen.height-target.y,burst=GameObject.Find("SporeDustBurst")!=null};
                        if(hosts>0)
                        {
                            var host=units.First(x=>x.Kind==PlayerBioSummon.SummonKind.InfectedHost);
                            var body=host.transform.Find("InfectedBody").GetComponent<SpriteRenderer>();
                            var centre=camera.WorldToScreenPoint(body.bounds.center);
                            f.hostX=centre.x;f.hostY=Screen.height-centre.y;
                        }
                        if(spore!=null)
                        {
                            if(r.spawnAt==0)r.spawnAt=elapsed;
                            var visual=spore.transform.Find("SporeJumper").GetComponent<SpriteRenderer>();
                            Check(visual.gameObject.activeInHierarchy && visual.sprite.name=="spore_jumper", "dedicated spore body");
                            var centre=camera.WorldToScreenPoint(visual.bounds.center);
                            f.sporeX=centre.x;f.sporeY=Screen.height-centre.y;
                        }
                        if(elapsed>=5.45 && (frame%2==0 || spore!=null || f.burst))
                        {
                            r.frames.Add(f);
                            var shot=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(folder,frame.ToString("D3")+".jpg"),shot.EncodeToJPG(92));UnityEngine.Object.Destroy(shot);
                        }
                        if(leftGate.Hits.Count>0 && elapsed>leftGate.Hits[0].time-start+1)break;
                    }
                }
                Check(Math.Abs(r.spawnAt-8)<.04,"real eight-second spawn on terrain");
                Check(leftGate.Hits.Count==1 && leftGate.Hits[0].source.EffectId.Contains("spore_colony"),"left target receives one spore contact");
                r.sporeDamage=leftGate.Hits[0].damage;r.impactAt=leftGate.Hits[0].time-start;
                Equal(r.power,r.sporeDamage,"full snapshot"); Check(left.IsDead,"spore defeats its BCell");
                Check(rightGate.Hits.Count>=1 && rightGate.Hits.All(h=>h.source.EffectId=="bio-summon/attack"),"only the infected host strikes its target");
                Check(r.frames.Any(f=>f.hosts==1 && f.spores==1) && r.frames.All(f=>f.hosts<=1),"both companions coexist; spore kill never adds a host");
                Check(r.frames.Any(f=>f.burst) && r.frames.Last().spores==0,"dust burst visible and jumper consumed");
            }
            finally{EnemyDefeatBindings.PlayerKillReaction=normalReaction;Time.captureDeltaTime=oldStep;UnityEngine.Random.state=oldRandom;}
        }
    }
}
