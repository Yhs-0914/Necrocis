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
    public static class TentacleColonyFieldChecks
    {
        [Serializable] private class Frame
        {
            public double elapsed;
            public float[] hp=new float[3], speed=new float[3], travel=new float[3], screenX=new float[3], screenY=new float[3];
            public bool[] artwork=new bool[3];
        }
        [Serializable] private class TrioFrame
        {
            public double elapsed;
            public int hosts, spores, bound;
            public float screenX, screenY;
        }
        [Serializable] private class Report : HubItemReport
        {
            public List<Frame> frames=new List<Frame>();
            public List<TrioFrame> trio=new List<TrioFrame>();
            public double firstPulse,secondPulse,visibleSeconds;
            public float baseSpeed,power,coveredWhileBound,coveredByThird;
        }
        private static Report r;
        public static void Run(){r=new Report();HubItemPlayMode.Run("bindField",r,Trial,allowGameView:true);}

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
            var lane=FindFlatFieldLane(biome,entry,entry.y-biome.GetGroundHeight(entry),-5,9);
            foreach(var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))spawner.enabled=false;
            foreach(var spawner in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))spawner.enabled=false;
            foreach(var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))h.enabled=false;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray())e.gameObject.SetActive(false);
            owner.SpawnAt(lane);owner.FaceDirection(PlayerController.Direction.Right);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);r.power=owner.Stats.AttackPower;
            var rule=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(x=>x.name=="BCell");
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var offsets=new[]{new Vector3(-4,0,-.9f),new Vector3(.2f,0,1.75f),new Vector3(2.4f,0,-.9f)};
            var foes=new EnemyController[3];var bodies=new Rigidbody[3];var gates=new Gate[3];var leases=new List<IDisposable>();
            var camera=DontStarveCamera.GetActiveCamera();
            DontStarveCamera.Instance.SnapToTarget();
            float oldStep=Time.captureDeltaTime,oldFixed=Time.fixedDeltaTime;
            Time.captureDeltaTime=Time.fixedDeltaTime=1f/40;
            try
            {
                for(int i=0;i<foes.Length;i++)
                {
                    var pos=lane+offsets[i];pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
                    var e=new GameObject("076 BCell "+i).AddComponent<EnemyController>();
                    e.Configure(null,rule,pos,pos,new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
                    e.SetAiSuppressed(true); e.GetComponent<EnemyContactDamage>().enabled=false;
                    Call(e,"SetDestination",pos+Vector3.right*12);
                    foes[i]=e;bodies[i]=e.GetComponent<Rigidbody>();gates[i]=new Gate();leases.Add(e.BindDamageGate(gates[i]));
                }
                yield return new WaitForSeconds(.5f);
                var ui=owner.GetComponent<PlayerItemInventoryUI>();
                Check(ui.RequestReward(new[]{"tentacle_colony"},_=>{}),"show real 076 reward on terrain");
                Get<Transform>(ui,"cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Check(inv.ContainsItem("tentacle_colony") && !ui.IsOpen,"selected 076");
                double start=Time.timeAsDouble,firstArt=-1; r.baseSpeed=foes[0].Stats.MoveSpeed;
                var folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");Directory.CreateDirectory(folder);
                for(int tick=0;tick<259;tick++)
                {
                    yield return null;
                    var f=new Frame { elapsed=Time.timeAsDouble-start };
                    for(int i=0;i<3;i++)
                    {
                        float x=bodies[i].position.x;
                        f.speed[i]=foes[i].Stats.MoveSpeed;
                        foes[i].MoveTowardDestination(Time.deltaTime);
                        f.travel[i]=bodies[i].position.x-x;
                    }
                    yield return new WaitForEndOfFrame();
                    for(int i=0;i<3;i++)
                    {
                        f.hp[i]=foes[i].Stats.CurrentHealth;
                        var art=foes[i].transform.Find("TentacleColonyBind");
                        f.artwork[i]=art!=null && art.gameObject.activeInHierarchy;
                        var renderer=Get<SpriteRenderer>(foes[i],"spriteRenderer");
                        var screen=camera.WorldToScreenPoint(renderer.bounds.center);
                        f.screenX[i]=screen.x;f.screenY[i]=Screen.height-screen.y;
                    }
                    if(f.artwork[0] && firstArt<0)firstArt=f.elapsed;
                    if(!f.artwork[0] && firstArt>=0 && r.visibleSeconds==0)r.visibleSeconds=f.elapsed-firstArt;
                    if(f.elapsed>=3.12 && f.elapsed<=4.1)
                    {
                        r.coveredWhileBound+=f.travel[0];r.coveredByThird+=f.travel[2];
                    }
                    if(tick%2!=0)continue;
                    r.frames.Add(f);
                    var shot=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder,(r.frames.Count-1).ToString("D3")+".jpg"),shot.EncodeToJPG(92));
                    UnityEngine.Object.Destroy(shot);
                }
                Check(gates[0].Hits.Count==2 && gates[1].Hits.Count==2 && gates[2].Hits.Count==0,"nearest two chosen on both pulses");
                r.firstPulse=gates[0].Hits[0].time-start;r.secondPulse=gates[0].Hits[1].time-start;
                Check(Math.Abs(r.firstPulse-3)<.026 && Math.Abs(r.secondPulse-6)<.026,"natural 3/6 second pulses");
                Check(gates[0].Hits.Concat(gates[1].Hits).All(h=>h.damage==1),"each bind sends one HP at 10 attack power");
                Check(r.frames.Any(f=>f.artwork[0] && f.artwork[1] && !f.artwork[2]),"two moving enemies visibly bound");
                Check(Math.Abs(r.visibleSeconds-1.2)<.035,"visible lifetime tracks slow");
                Check(r.coveredByThird>.3f && Math.Abs(r.coveredWhileBound/r.coveredByThird-.5f)<.025f,"actual movement delta is halved");
                Check(r.frames.Any(f=>f.elapsed>4.3 && f.elapsed<6 && !f.artwork[0] && f.speed[0]==r.baseSpeed),"normal speed after release");
                foreach (var e in foes) e.gameObject.SetActive(false);
                var trio=RecordTrio(owner,ui,biome,rule,catalog,lane,camera);
                while(trio.MoveNext()) yield return trio.Current;
            }
            finally
            {
                foreach(var lease in leases)lease.Dispose();
                Time.captureDeltaTime=oldStep;Time.fixedDeltaTime=oldFixed;
            }
        }

        private static IEnumerator RecordTrio(PlayerController owner,PlayerItemInventoryUI ui,BiomeManager biome,
            EnemySpawnRuleConfig rule,MonsterBalanceCatalog catalog,Vector3 lane,Camera camera)
        {
            Reset();
            owner.SpawnAt(lane);owner.FaceDirection(PlayerController.Direction.Right);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,4);
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData{level=3,experience=0});
            void Choose(string id)
            {
                Check(ui.RequestReward(new[]{id},_=>{}),"trio field offer "+id);
                Get<Transform>(ui,"cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Check(inv.ContainsItem(id),"trio field pickup "+id);
            }
            EnemyController Spawn(Vector3 pos)
            {
                pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
                var e=new GameObject("076 trio BCell").AddComponent<EnemyController>();
                e.Configure(null,rule,pos,pos,new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
                e.SetAiSuppressed(true);return e;
            }
            var victim=Spawn(FieldMuzzle(owner)+Vector3.right*2.4f);
            var left=Spawn(lane-Vector3.right*4.7f);
            var right=Spawn(lane+Vector3.right*4.95f+Vector3.forward*.35f);
            var normal=EnemyDefeatBindings.PlayerKillReaction;var rng=UnityEngine.Random.state;
            int seed=0;for(;seed<1024;seed++){UnityEngine.Random.InitState(seed);if(UnityEngine.Random.value<.15f)break;}
            EnemyDefeatBindings.PlayerKillReaction=(e,allow)=>{if(e==victim)UnityEngine.Random.InitState(seed);normal(e,allow);};
            string folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"trio");Directory.CreateDirectory(folder);
            try
            {
                Choose("infected_host");Choose("spore_colony");
                double start=Time.timeAsDouble;bool fired=false,acquired=false;
                for(int n=0;n<420;n++)
                {
                    double t=Time.timeAsDouble-start;
                    if(!acquired && t+1e-7>=5){Choose("tentacle_colony");acquired=true;}
                    if(!fired && t+1e-7>=6.1){Call(attack,"RangedAttack");fired=true;}
                    yield return null;yield return new WaitForEndOfFrame();
                    if(t<6.6 || n%2!=0)continue;
                    var units=UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None);
                    var hostCount=units.Count(u=>u.Kind==PlayerBioSummon.SummonKind.InfectedHost);
                    int count=0;foreach(var e in new[]{left,right})
                    {
                        if(e!=null && e.gameObject.activeSelf && !e.IsDead && e.StatusEffects.IsSlowed)count++;
                    }
                    var body=Get<SpriteRenderer>(right,"spriteRenderer");
                    Vector3 focus=camera.WorldToScreenPoint(body.bounds.center);
                    r.trio.Add(new TrioFrame{elapsed=Time.timeAsDouble-start,hosts=hostCount,spores=units.Length-hostCount,bound=count,screenX=focus.x,screenY=Screen.height-focus.y});
                    var shot=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder,(r.trio.Count-1).ToString("D3")+".jpg"),shot.EncodeToJPG(92));
                    UnityEngine.Object.Destroy(shot);
                    if(t>=9.4)break;
                }
                Check(r.trio.Any(f=>f.hosts==1 && f.spores==1 && f.bound==2),"074, 075 and two 076 bindings coexist in the rendered game");
            }
            finally{EnemyDefeatBindings.PlayerKillReaction=normal;UnityEngine.Random.state=rng;}
        }
    }
}
