using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class OrganTentacleFieldChecks
    {
        private const string Id = "organ_tentacle";
        [Serializable] private class Frame
        {
            public float seconds;
            public int visibleTentacles;
            public float tipHeight;
            public Vector3[] groundOrigins;
            public float[] hpLost;
        }
        [Serializable] private class Trial
        {
            public string name;
            public List<float> distances = new List<float>();
            public List<Vector2> targetPixels = new List<Vector2>();
            public List<double> strikeTimes = new List<double>();
            public List<int> recipientOrder = new List<int>();
            public List<Frame> frames = new List<Frame>();
        }
        [Serializable] private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public List<Trial> trials = new List<Trial>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("tentacleField", report, RunTrials, allowGameView: true);
        }

        private static IEnumerator RunTrials(PlayerController owner)
        {
            Begin(owner); Reset();
            Time.captureDeltaTime=1f/30;
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None).First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for(int i=0;i<60;i++) yield return null;
            var biome=BiomeManager.Active;
            var entry=owner.transform.position;
            report.entryHeightAboveTerrain=entry.y-biome.GetGroundHeight(entry);
            var lane=FindFlatFieldLane(biome,entry,report.entryHeightAboveTerrain, -10, 10);
            foreach(var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) h.enabled=false;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray()) if(e!=null)e.gameObject.SetActive(false);
            var rule=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset").GetEnemySpawnRules().First(r=>r.name=="BCell");
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var camera=DontStarveCamera.GetActiveCamera();
            camera.orthographicSize=7.5f;
            foreach (bool tied in new[] { false, true })
            {
                Reset();
                owner.SpawnAt(lane);
                owner.FaceDirection(PlayerController.Direction.Right);
                yield return new WaitForSeconds(2.5f);
                var offsets = tied ? new[] { Vector3.left*3, Vector3.right*3, Vector3.forward*3 }
                    : new[] { new Vector3(4,0,0), new Vector3(-2.6f,0,1), new Vector3(.9f,0,-1.7f) };
                var trial = new Trial { name = tied ? "tie" : "nearest" };
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
                var targets = new List<EnemyController>();
                foreach (var delta in offsets)
                {
                    var pos = owner.transform.position + delta;
                    pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
                    var obj = new GameObject("054 BCell " + targets.Count);
                    fixtures.Add(obj);
                    var target = obj.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0);
                    target.Configure(null,rule,pos,pos,balance);
                    target.SetAiSuppressed(true);
                    target.Stats.SetBaseStat(CharacterStatType.MaxHealth,10000,true);
                    targets.Add(target);
                }
                yield return new WaitForSeconds(.32f);
                Equal(biome.GetGroundHeight(lane)+report.entryHeightAboveTerrain,owner.transform.position.y,"native player height");
                var hp = targets.Select(e=>e.Stats.CurrentHealth).ToArray();
                var bindings = new List<IDisposable>();
                double began = Time.timeAsDouble;
                try
                {
                    for (int index=0;index<targets.Count;index++)
                    {
                        int id=index;
                        var e=targets[id];var pos=e.transform.position;
                        var delta=pos-owner.transform.position;delta.y=0;
                        trial.distances.Add(delta.magnitude);
                        var body=e.GetComponentsInChildren<SpriteRenderer>().First(s=>s.sprite!=null);
                        var pixel=camera.WorldToScreenPoint(body.bounds.center);
                        trial.targetPixels.Add(new Vector2(pixel.x,Screen.height-pixel.y));
                        Check(e.WorldQueries.HasTerrain && Mathf.Abs(pos.y-biome.GetGroundHeight(pos))<.002f,"terrain-bound BCell");
                        var gate=new Gate();
                        gate.Callback=source=>{
                            if (!source.EffectId.Contains(Id)) return;
                            trial.recipientOrder.Add(id);
                            if(trial.recipientOrder.Count%2==1)trial.strikeTimes.Add(Time.timeAsDouble-began);
                        };
                        bindings.Add(e.BindDamageGate(gate));
                    }
                    string folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),trial.name);
                    Directory.CreateDirectory(folder);
                    Acquire(Id);
                    for (int i=0;i<119;i++)
                    {
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        var strikes = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                            .Where(v => v.enabled && v.gameObject.name == "OrganTentacleStrike")
                            .OrderBy(v => v.transform.position.x).ToArray();
                        var roots = strikes.Select(v => v.transform.position).ToArray();
                        float height = 0;
                        if (strikes.Length > 0)
                        {
                            height = strikes[0].GetComponent<MeshFilter>().sharedMesh.bounds.max.y;
                            if (trial.frames.All(old => old.visibleTentacles == 0))
                            {
                                var expected = tied ? new[]{0,1} : new[]{1,2};
                                Check(strikes.Length == 2 && strikes.All(v => v.sharedMaterial.mainTexture.name.Contains("organ_tentacle")),
                                    "two separately textured ground strikes");
                                foreach (int index in expected)
                                {
                                    var body = targets[index].GetComponentsInChildren<SpriteRenderer>().First(v => v.sprite != null);
                                    var center = camera.WorldToScreenPoint(body.bounds.center);
                                    var root = roots.OrderBy(point => Mathf.Abs(camera.WorldToScreenPoint(point).x-center.x)).First();
                                    var foot = camera.WorldToScreenPoint(root);
                                    Check(Mathf.Abs(root.y-biome.GetGroundHeight(root)) < .002f, "root on sampled biome elevation");
                                    Check(Mathf.Abs(foot.x-center.x) < 8 && foot.y < center.y-8,
                                        "root projects below body on its own feet, target " + index + " px=" + (center.y-foot.y));
                                }
                            }
                        }
                        trial.frames.Add(new Frame{seconds=(float)(Time.timeAsDouble-began), visibleTentacles=strikes.Length,
                            groundOrigins=roots, tipHeight=height,
                            hpLost=targets.Select((e,k)=>hp[k]-e.Stats.CurrentHealth).ToArray()});
                        var screen=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder,i.ToString("D3")+".jpg"),screen.EncodeToJPG(92));
                        UnityEngine.Object.Destroy(screen);
                    }
                }
                finally { foreach (var binding in bindings) binding.Dispose(); }
                var order=tied?new[]{0,1,0,1,0,1}:new[]{2,1,2,1,2,1};
                Check(trial.recipientOrder.SequenceEqual(order),"three real sweeps hit the intended nearest / first spawned pair");
                for (int i=0;i<3;i++)
                    Check(Math.Abs(trial.strikeTimes[i]-(i+1)*1.2)<.034,"actual timer within one 30fps frame");
                Check(trial.frames.Any(s=>s.visibleTentacles==2) && trial.frames.Last().visibleTentacles==0,"sprites appeared and expired");
                for (int i=0;i<3;i++) Equal(order.Contains(i)?9:0,trial.frames.Last().hpLost[i],"actual HP lost by BCell "+i);
                foreach (double contact in trial.strikeTimes)
                {
                    var stroke = trial.frames.Where(frame => frame.seconds >= contact-.001 && frame.seconds < contact+.5 && frame.visibleTentacles>0).ToArray();
                    Check(stroke.Length>=8 && Math.Abs(stroke[0].seconds-contact)<.001,"first visible emergence coincides with damage");
                    float peak = stroke.Max(frame=>frame.tipHeight);
                    Check(stroke[0].tipHeight>0 && stroke[0].tipHeight<peak*.45f && peak>1f &&
                        stroke.Last().tipHeight<peak*.2f,"tip rises then withdraws");
                    Check(stroke.All(frame=>frame.groundOrigins.SequenceEqual(stroke[0].groundOrigins)),
                        "both bases fixed for entire animation");
                }
                report.trials.Add(trial);
            }
            Reset();SceneLoader.Instance.ReturnToHub();
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading)yield return null;
        }
    }
}
