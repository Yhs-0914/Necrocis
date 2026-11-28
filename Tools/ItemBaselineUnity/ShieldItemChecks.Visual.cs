using System.Collections;
using System.Linq;
using Necrocis;

using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static partial class ShieldItemChecks
    {
        private static IEnumerator CheckVisuals()
        {
            var camera = new GameObject("Shield inspection camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.045f,.055f,.07f);
            camera.cullingMask = 1 << CaptureLayer;
            var buffer = new RenderTexture(640,480,24);
            buffer.Create();
            StartCase();
            yield return new WaitForSeconds(.75f);
            var body = (SpriteRenderer)Call(effects, "FindPlayerSpriteRenderer");
            Check(body != null && body.sprite != null, "actual Hub player sprite exists");
            var pose = body.sprite;
            int bodyLayer = body.gameObject.layer;
            void CaptureBody(string name)
            {
                body.gameObject.layer = CaptureLayer;
                body.sprite = pose;
                Call(effects, "UpdatePlateletMembraneOutline");
                camera.transform.rotation = body.transform.rotation;
                camera.transform.position = body.bounds.center - camera.transform.forward*8f;
                camera.orthographicSize = Mathf.Max(body.bounds.size.x,body.bounds.size.y)*.92f;
                HubItemPlayMode.Capture(camera,buffer,name);
            }
            try
            {
                CaptureBody("before");
                for(int t=0;t<3;t++)
                {
                    StartCase(Ids[t]);
                    var enemy=Enemy(Origin);
                    string prefix="tier"+(t+1);
                    CaptureBody(prefix+"-full");
                    var shell=body.GetComponentInChildren<MeshRenderer>();
                    Check(shell!=null && shell.enabled && shell.name=="PlayerShieldShell","blue shield mesh");
                    Check(shell.sortingOrder>body.sortingOrder && body.transform.Find("PlateletMembraneVisual")==null,"no outer item sprite");
                    HitPlayer(enemy,Capacity[t]*.5f);
                    CaptureBody(prefix+"-half");
                    var block=new MaterialPropertyBlock();
                    float dim=1, bright=0;
                    for (int frame=0;frame<16;frame++)
                    {
                        yield return null;
                        Call(effects,"UpdatePlateletMembraneOutline");
                        shell.GetPropertyBlock(block);
                        float alpha=block.GetColor("_Color").a;
                        dim=Mathf.Min(dim,alpha); bright=Mathf.Max(bright,alpha);
                        if(t==1) CaptureBody("pulse-"+frame.ToString("D2"));
                    }
                    Check(dim<.34f && bright>.86f,"low shield alternates between visible dim and bright phases");
                    CaptureBody(prefix+"-blink");
                    HitPlayer(enemy,Capacity[t]*.5f);
                    Check(!shell.enabled,"depletion immediately hides shield");
                    CaptureBody(prefix+"-empty");
                    yield return new WaitForSeconds(Interval[t]+.25f);
                    CaptureBody(prefix+"-recharged");shell.GetPropertyBlock(block);
                    Check(shell.enabled && Mathf.Approximately(block.GetColor("_Color").a,1),"recharge returns steady full shell");
                    inv.RemoveItem(Ids[t]);
                    Check(!shell.enabled && body.GetComponentsInChildren<MeshRenderer>(true).Count(x=>x.name=="PlayerShieldShell")==1,"removal and renderer reuse");
                }
                Reset();
                body.gameObject.layer=bodyLayer;
                camera.transform.position=Origin+new Vector3(0,3,-5);
                camera.transform.LookAt(Origin+Vector3.up*.25f);
                CaptureIcons(camera,buffer,Ids);
            }
            finally
            {
                body.gameObject.layer=bodyLayer;
                buffer.Release();
                UnityEngine.Object.Destroy(buffer);
                UnityEngine.Object.Destroy(camera.gameObject);
            }
        }
    }
}
