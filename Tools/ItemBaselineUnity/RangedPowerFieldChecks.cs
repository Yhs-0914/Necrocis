using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class RangedPowerFieldChecks
    {
        [Serializable] private class Sample
        {
            public string label;
            public float scale, reach, width, radius, socketError;
            public int lines; public Vector3 start, end, screenStart; public string shader; public Vector2 uvOffset;
        }
        [Serializable] private class Report : HubItemReport
        {
            public List<Sample> samples = new List<Sample>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("powerField", report, Capture, allowGameView:true);
        }
        private static IEnumerator Capture(PlayerController owner)
        {
            Begin(owner);Reset();Time.captureDeltaTime=1f/40;
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for(int i=0;i<60;i++)yield return null;
            var biome=BiomeManager.Active;var entry=owner.transform.position;
            var lane=FindFlatFieldLane(biome,entry,entry.y-biome.GetGroundHeight(entry),-8,10);
            foreach(var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))h.enabled=false;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray())if(e!=null)e.gameObject.SetActive(false);
            var rule=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset").GetEnemySpawnRules().First(x=>x.name=="BCell");
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var camera=DontStarveCamera.GetActiveCamera();camera.orthographicSize=7.5f;
            var original=InputSystem.settings;var config=UnityEngine.Object.Instantiate(original);
            config.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            config.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=config;var keyboard=InputSystem.AddDevice<Keyboard>("Power field");

            try
            {
                foreach(bool beam in new[]{false,true})
                foreach(int configId in new[]{1,10,16,46,44})
                {
                    int power=configId>=44?16:configId;
                    bool large=configId>=44, multi=configId==44;
                    Reset();owner.SpawnAt(lane);owner.FaceDirection(PlayerController.Direction.Right);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,power);
                    float growth=Mathf.Clamp(.02f*(owner.Stats.AttackPower-1f),-.05f,.30f);
                    float scale=(1f+(beam?.5f:1f)*growth)*(large?1.45f:1);
                    if(large)Acquire("hypertrophy_cell");
                    if(multi){Acquire("double_core");Acquire("triple_core");Acquire("laryngeal_nerve");}
                    if(beam)Acquire("beam_organ");
                    var dest=lane+Vector3.right*6.0f;dest.y=biome.GetGroundHeight(dest)+rule.heightOffset;
                    var obj=new GameObject("Preview BCell");fixtures.Add(obj);var target=obj.AddComponent<EnemyController>();
                    target.Configure(null,rule,dest,dest,new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
                    target.SetAiSuppressed(true);target.Stats.SetBaseStat(CharacterStatType.MaxHealth,1000,true);
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return new WaitForSeconds(2.2f);
                    Set(attack,"lastAttackTime",float.NegativeInfinity);
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                    for(int frame=0;frame<6;frame++){yield return null;yield return new WaitForEndOfFrame();}
                    var sample=new Sample{label=(beam?"beam":"shot")+configId,scale=scale};
                    if(beam)
                    {
                        var visuals=((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().ToArray();
                        var line=visuals[0].GetComponent<LineRenderer>();
                        var body=Get<SpriteRenderer>(owner,"spriteRenderer");
                        object[] args={body,Vector3.zero};
                        var socketMethod=typeof(RangedMuzzleSockets).GetMethod("TryGetWorldPosition",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                        Check((bool)socketMethod.Invoke(null,args),"current pose has a mouth anchor");
                        Vector3 mouth=(Vector3)args[1];
                        sample.start=line.GetPosition(0);sample.end=line.GetPosition(1);
                        sample.screenStart=camera.WorldToScreenPoint(sample.start); sample.shader=line.sharedMaterial.shader.name; sample.uvOffset=line.sharedMaterial.mainTextureOffset;
                        sample.width=line.endWidth;sample.radius=line.endWidth*.5f;sample.reach=BeamSegment(line).magnitude;
                        Check(sample.shader=="Necrocis/BeamBody" && Mathf.Abs(sample.uvOffset.x-.03f)<.0001f,"first visible texture column at muzzle");
                        sample.lines=visuals.Length;sample.socketError=Vector3.Distance(mouth,sample.start);
                        Check(visuals.Length==(multi?5:1),"beam count");
                        for(int j=0;j<visuals.Length;j++)
                        {
                            var drawn=visuals[j].GetComponent<LineRenderer>();
                            Check(drawn.positionCount==2 && visuals[j].GetComponentsInChildren<LineRenderer>(true).Length==1,"one full-width beam without bridge");
                            Equal(1.6f*scale,drawn.startWidth,"full width from first vertex");
                            if(!multi || j<4)Check(Vector3.Distance(drawn.GetPosition(0),mouth)<.0003f,"forward visual and hit ray at mouth");
                            else Check(Vector3.Distance(drawn.GetPosition(0),mouth)>.05f,"independent rear emitter");
                        }
                    }
                    else
                    {
                        var shots=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
                        sample.lines=shots.Length;Check(shots.Length==(multi?5:1),"projectile count");
                        var shot=shots[0];
                        sample.radius=(float)Call(shot,"GetScaledHitCheckRadius");sample.reach=Get<float>(shot,"pulseRangeBudget");
                        var body=shot.GetComponentInChildren<SpriteRenderer>();sample.width=body.bounds.size.x;
                        Equal(.58f*scale,sample.radius,"trial hit radius");
                    }
                    Equal(large?10:8,sample.reach,"range independent of power");report.samples.Add(sample);
                    var tex=ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),sample.label+".png"),tex.EncodeToPNG());UnityEngine.Object.Destroy(tex);
                    if(beam && (configId==10 || multi))
                    {
                        var folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),sample.label+"-clip");
                        Directory.CreateDirectory(folder);
                        for(int f=0;f<75;f++)
                        {
                            if(configId==10 && f==15)InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W,Key.RightArrow));
                            if(configId==10 && f==30)InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                            if(f==61)InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                            yield return null;yield return new WaitForEndOfFrame();
                            if(configId==10 && f<61)
                            {
                                var liveLine=((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().Single().GetComponent<LineRenderer>();
                                object[] socketArgs={Get<SpriteRenderer>(owner,"spriteRenderer"),Vector3.zero};
                                var lookup=typeof(RangedMuzzleSockets).GetMethod("TryGetWorldPosition",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
                                Check((bool)lookup.Invoke(null,socketArgs) && Vector3.Distance(liveLine.GetPosition(0),(Vector3)socketArgs[1])<.0005f,"mouth and beam coincide on rendered frame "+f);
                            }
                            var frame=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(folder,f.ToString("D3")+".jpg"),frame.EncodeToJPG(92));UnityEngine.Object.Destroy(frame);
                        }
                        Check(!Get<bool>(attack,"sustainedBeamActive"),"release clears channel");
                    }
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());yield return null;
                }
            }
            finally
            {

                InputSystem.RemoveDevice(keyboard);InputSystem.settings=original;UnityEngine.Object.Destroy(config);Reset();
            }
            SceneLoader.Instance.ReturnToHub();
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading)yield return null;
        }
    }
}
