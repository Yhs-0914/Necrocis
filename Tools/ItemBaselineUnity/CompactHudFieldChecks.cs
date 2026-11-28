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
    public static class CompactHudFieldChecks
    {
        [Serializable] private class Sample { public string name; public int current, maximum, hearts, x,y,width,height; }
        [Serializable] private class Report : HubItemReport { public List<Sample> samples=new List<Sample>(); }
        private static Report r;
        public static void Run(){r=new Report();HubItemPlayMode.Run("compactHud",r,Trial,allowGameView:true);}
        private static IEnumerator Trial(PlayerController owner)
        {
            Begin(owner);Reset();
            var hud=UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
            var stats=owner.Stats.RuntimeStats;
            UnityEngine.Random.InitState(112820);
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None).First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)yield return null;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray())if(e!=null)e.SetAiSuppressed(true);
            owner.HealthComponent.GrantTemporaryInvincibility(60);
            yield return new WaitForSeconds(2.6f);
            bool baseline=Environment.GetEnvironmentVariable("NECROCIS_HUD_BASELINE")=="1";
            if (!baseline)
            {
                var logs = new List<string>();
                void Observe(string message,string trace,LogType type)
                {
                    if (type==LogType.Log && message.Contains("아이템 획득:")) logs.Add(message);
                }
                Application.logMessageReceived+=Observe;
                try
                {
                    var picker=owner.GetComponent<PlayerItemInventoryUI>();
                    Check(picker.RequestReward(new[]{"dilute_mucus"},_=>{}),"open reward");
                    Get<Transform>(picker,"cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                    Acquire("piercing_mucus");
                    inv.RestoreSavedItems(inv.CaptureSavedItems());
                    Check(logs.Count==2 && logs[0].Contains("(dilute_mucus)") && logs[1].Contains("(piercing_mucus)"),
                        "one log per real pickup including tier replacement and none on restore");
                    Check(!Resources.FindObjectsOfTypeAll<Canvas>().Any(x=>x.gameObject.scene.IsValid() && x.name=="ItemPickupNotifierCanvas"),
                        "no notification canvas immediately after pickup");
                    Check(!UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t=>t.isActiveAndEnabled && t.text.Contains("아이템 획득")),
                        "no pickup message on screen");
                }
                finally { Application.logMessageReceived-=Observe; }
            }
            foreach(var v in new[]{("starting",10,10),("grown",13,20),("critical",1,19),("large-save",19,80)})
            {
                stats.SetBaseStat(CharacterStatType.MaxHealth,v.Item3,true);stats.SetCurrentHealth(v.Item2);
                yield return null;yield return new WaitForEndOfFrame();Canvas.ForceUpdateCanvases();
                var rect=Get<RectTransform>(hud,"heartContainer");var corners=new Vector3[4];rect.GetWorldCorners(corners);
                var points=corners.Select(c=>RectTransformUtility.WorldToScreenPoint(null,c)).ToArray();
                var s=new Sample{name=v.Item1,current=(int)stats.CurrentHealth,maximum=(int)stats.MaxHealth,
                    hearts=Get<List<Image>>(hud,"heartImages").Count,x=Mathf.RoundToInt(points.Min(p=>p.x)),y=Screen.height-Mathf.RoundToInt(points.Max(p=>p.y)),
                    width=Mathf.RoundToInt(points.Max(p=>p.x)-points.Min(p=>p.x)),height=Mathf.RoundToInt(points.Max(p=>p.y)-points.Min(p=>p.y))};
                r.samples.Add(s);
                Check(s.maximum==(baseline?v.Item3:Math.Min(20,v.Item3)) && s.current==v.Item2,"actual player HP "+s.name);
                Check(s.hearts==(s.maximum+1)/2,"one heart per two HP "+s.name);
                if(!baseline)
                {
                    Check(s.width<=Screen.width*.22f && s.height<=Screen.height*.12f,"HUD stays within bounded top-left area");
                    Check(rect.GetComponent<Image>()==null && rect.GetComponentsInChildren<Text>(true).Length==0,"HUD has no backdrop or numeric readout");
                    var hearts=Get<List<Image>>(hud,"heartImages");
                    Check(hearts.All(h=>h.isActiveAndEnabled && h.rectTransform.sizeDelta==new Vector2(38,38)) &&
                          rect.GetComponentsInChildren<Graphic>().Length==hearts.Count,"HUD shows only 38-unit hearts");
                    var half=Get<Sprite>(hud,"halfHeartSprite");var full=Get<Sprite>(hud,"fullHeartSprite");
                    Check(hearts.Sum(h=>h.sprite==half?1:h.sprite==full && h.color==Color.white?2:0)==s.current,"filled heart units equal actual HP");
                }
                var tex=ScreenCapture.CaptureScreenshotAsTexture();var dir=Path.GetDirectoryName(HubItemPlayMode.ReportPath);
                File.WriteAllBytes(Path.Combine(dir,v.Item1+".png"),tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
            }
        }
    }
}
