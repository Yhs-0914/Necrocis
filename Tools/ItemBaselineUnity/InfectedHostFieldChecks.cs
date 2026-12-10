using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class InfectedHostFieldChecks
    {
        [Serializable] private class Frame
        {
            public double time;
            public float hp, allyX, allyZ, screenX, screenY, age;
            public int hosts, strikes;
            public bool victimDefeated;
        }
        [Serializable] private class Report : HubItemReport
        {
            public List<Frame> frames = new List<Frame>();
            public List<float> damage = new List<float>();
            public List<double> hitTimes = new List<double>();
            public int demoSeed;
            public float power, targetMax, lifetime;
            public string bodySprite;
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("hostField",report,Trial,allowGameView:true);
        }

        private static EnemyController BCell(EnemySpawnRuleConfig rule, MonsterBalanceCatalog catalog, BiomeManager biome, Vector3 position)
        {
            position.y=biome.GetGroundHeight(position)+rule.heightOffset;
            var obj=new GameObject("074 field BCell");
            var enemy=obj.AddComponent<EnemyController>();
            enemy.Configure(null,rule,position,position,new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
            enemy.SetAiSuppressed(true);
            return enemy;
        }

        private static IEnumerator Trial(PlayerController owner)
        {
            Begin(owner); Reset();
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for(int i=0;i<60;i++)yield return null;
            var biome=BiomeManager.Active;
            var entry=owner.transform.position;
            var lane=FindFlatFieldLane(biome,entry,entry.y-biome.GetGroundHeight(entry));
            foreach(var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))spawner.enabled=false;
            foreach(var spawner in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))spawner.enabled=false;
            foreach(var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))hazard.enabled=false;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray())e.gameObject.SetActive(false);
            owner.SpawnAt(lane);owner.FaceDirection(PlayerController.Direction.Right);
            var ui=owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[]{"infected_host"},_=>{}),"offer on terrain");
            Get<Transform>(ui,"cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem("infected_host") && !ui.IsOpen,"actual 074 reward selected");
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var rule=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(r=>r.name=="BCell");
            // Keep both real kill XP rewards without pausing the six-second scene for a level-up.
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 3, experience = 0 });
            Check(LevelUpManager.GetExpRequired()>30,"enough room for two normal BCell XP rewards");
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,5);
            report.power=owner.Stats.AttackPower;
            var victim=BCell(rule,catalog,biome,FieldMuzzle(owner)+Vector3.right*2);
            var target=BCell(rule,catalog,biome,victim.transform.position+Vector3.right*3.5f+Vector3.forward*.5f);
            report.targetMax=target.Stats.CurrentHealth;
            var camera=DontStarveCamera.GetActiveCamera();
            DontStarveCamera.Instance.SnapToTarget();
            yield return new WaitForSeconds(.75f);

            var oldRandom=UnityEngine.Random.state;
            float oldStep=Time.captureDeltaTime;
            Time.captureDeltaTime=1f/32;
            // Select an example of a successful roll; production probability is checked independently.
            int seed=0;
            for(;seed<100000;seed++)
            {
                UnityEngine.Random.InitState(seed);
                if(Enumerable.Range(0,4).All(_=>UnityEngine.Random.value<.15f)) break;
            }
            report.demoSeed=seed;
            bool died=false;
            var normalReaction = EnemyDefeatBindings.PlayerKillReaction;
            EnemyDefeatBindings.PlayerKillReaction = (e, allowHostSpawn) =>
            {
                if (e == victim)
                {
                    died = true;
                    Check(allowHostSpawn && !e.IsElite && !e.IsBossEncounter && effects.HasInfectedHost, "real normal W kill eligible");
                    UnityEngine.Random.InitState(seed);
                }
                normalReaction(e, allowHostSpawn);
            };
            var gate=new Gate();
            var dir=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");
            Directory.CreateDirectory(dir);
            var start=Time.timeAsDouble;
            double spawned=-1,expired=-1;
            Vector3 spawnPos=Vector3.zero, endPos=Vector3.zero;
            try
            {
                using(target.BindDamageGate(gate))
                {
                    for(int frame=0;frame<275;frame++)
                    {
                        if(frame==14)Call(attack,"RangedAttack");
                        yield return null; yield return new WaitForEndOfFrame();
                        var allies=UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None)
                            .Where(x=>x.Kind==PlayerBioSummon.SummonKind.InfectedHost).ToArray();
                        Check(allies.Length<=1,"ally kill never creates another host");
                        var f=new Frame{time=Time.timeAsDouble-start,hosts=allies.Length,victimDefeated=died,
                            hp=target.Stats.CurrentHealth,strikes=gate.Hits.Count};
                        if(allies.Length>0)
                        {
                            var ally=allies[0];
                            if(spawned<0)
                            {
                                spawned=Time.timeAsDouble;spawnPos=ally.transform.position;
                                var body=ally.transform.Find("InfectedBody").GetComponent<SpriteRenderer>();
                                report.bodySprite=body.sprite.name;
                                Check(rule.idleSprites.Contains(body.sprite) || rule.moveSprites.Contains(body.sprite),"native BCell silhouette");
                                Check(body.transform.Find("AllyChevron").GetComponent<SpriteRenderer>().sprite!=null,"ally marker visible");
                            }
                            endPos=ally.transform.position;
                            var screen=camera.WorldToScreenPoint(endPos);
                            f.allyX=endPos.x;f.allyZ=endPos.z;f.screenX=screen.x;f.screenY=Screen.height-screen.y;f.age=(float)(Time.timeAsDouble-spawned);
                        }
                        else if(spawned>=0 && expired<0)expired=Time.timeAsDouble;
                        if(frame%2==0)
                        {
                            report.frames.Add(f);
                            var capture=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(dir,frame.ToString("D3")+".jpg"),capture.EncodeToJPG(92));
                            UnityEngine.Object.Destroy(capture);
                        }
                        if(expired>=0 && Time.timeAsDouble-expired>.45)break;
                    }
                    report.damage.AddRange(gate.Hits.Select(x=>x.damage));
                    report.hitTimes.AddRange(gate.Hits.Select(x=>x.time-start));
                    Check(gate.Hits.All(x=>x.source.EffectId=="bio-summon/attack"),"every target hit from ally");
                }
                report.lifetime=(float)(expired-spawned);
                Check(died && spawned>=0 && Math.Abs(report.lifetime-6)<.065,"actual W kill converted to six-second ally");
                Check(report.damage.SequenceEqual(new[]{1.5f,1.5f,1.5f}) && target.IsDead,"three 30% attacks defeat second BCell");
                Check(report.frames.Any(f=>f.hosts>0 && f.allyX>spawnPos.x+1) && endPos.x<spawnPos.x,"chase then return toward player");
            }
            finally { EnemyDefeatBindings.PlayerKillReaction=normalReaction; UnityEngine.Random.state=oldRandom; Time.captureDeltaTime=oldStep; }
        }
    }
}
