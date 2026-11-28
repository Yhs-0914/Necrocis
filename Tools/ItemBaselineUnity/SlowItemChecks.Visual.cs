using static NecrocisEditor.HubCombatFixture;
using System;
using System.Collections;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;

namespace NecrocisEditor
{
    public static partial class SlowItemChecks
    {
        private static IEnumerator VisualCases()
        {
            var sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Images/enemy/B세포 IDLE (1).png")
                .OfType<Sprite>().OrderBy(x=>x.name,StringComparer.Ordinal).First();
            var camera = new GameObject("Slow inspection camera").AddComponent<Camera>();
            camera.enabled=false;camera.orthographic=true;camera.orthographicSize=2.0f;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.045f,.055f,.07f);
            camera.cullingMask=1<<CaptureLayer;
            camera.transform.position=Origin+new Vector3(0,4,-5);
            camera.transform.LookAt(Origin + new Vector3(0f, .15f, -.45f));
            var buffer = new RenderTexture(640,480,24);buffer.Create();
            try
            {
                for(int t=0;t<3;t++)
                {
                    Reset(Ids[t]);
                    var enemy=VisualTarget(camera,sprite);
                    var rb=enemy.GetComponent<Rigidbody>();
                    rb.interpolation = RigidbodyInterpolation.None;
                    rb.position=Origin+new Vector3(-1.4f,0f,-.45f);
                    enemy.transform.position=rb.position;
                    Physics.SyncTransforms();
                    yield return null;
                    HubItemPlayMode.Capture(camera,buffer,"tier"+(t+1)+"-before");
                    Inflict(enemy,1);yield return new WaitForSeconds(.22f);
                    var trail=enemy.transform.Find("ColdWake").GetComponent<LineRenderer>();
                    Check(trail.useWorldSpace && !trail.enabled && trail.positionCount==0, "standing still has no invented path");
                    var body = Get<SpriteRenderer>(enemy,"spriteRenderer");
                    body.flipX = !body.flipX;
                    yield return null;
                    Check(trail.positionCount == 0, "turning the sprite in place cannot paint a route");
                    body.flipX = !body.flipX;
                    var route = new Vector3[22];
                    for (int n=0; n<route.Length; n++)
                    {
                        float turn=Mathf.SmoothStep(0f,1f,n/21f);
                        float angle=Mathf.Lerp(-14f,88f,turn)*Mathf.Deg2Rad;
                        var direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                        for(int frame=0; frame<3; frame++)
                        {
                            rb.position+=direction*.055f;
                            yield return null;
                        }
                        Check(trail.enabled && trail.positionCount>=2, "movement draws a continuous strip");
                        route[n]=trail.GetPosition(trail.positionCount-1);
                        if(n==8)
                        {
                            Check(Vector3.Distance(trail.GetPosition(0),route[n])>.8f,"ribbon spans ground already crossed");
                            Check(Vector3.Distance(route[2],trail.GetPosition(0))<.8f,"old points stay behind the actor");
                        }
                        if(t==2) HubItemPlayMode.Capture(camera,buffer,"wake-"+n.ToString("D2"));
                    }
                    var points=new Vector3[trail.positionCount];
                    trail.GetPositions(points);
                    foreach(int index in new[]{5,10,17})
                        Check(points.Any(pos=>Vector3.Distance(pos,route[index])<.12f),"turn follows recorded world position "+index);
                    Check(enemy.GetComponentsInChildren<LineRenderer>().Count(r=>r.name=="ColdWake")==1
                        && !enemy.GetComponentsInChildren<SpriteRenderer>(true).Any(r=>r.name=="FrostStep" || r.name=="ColdWisp"),
                        "one continuous wake with no stamps or attached wisp");
                    HubItemPlayMode.Capture(camera,buffer,"tier"+(t+1)+"-slow");
                    if(t==2)
                    {
                        for(int n=22;n<46;n++)
                        {
                            for(int frame=0;frame<3;frame++)yield return null;
                            HubItemPlayMode.Capture(camera,buffer,"wake-"+n.ToString("D2"));
                        }
                        Check(enemy.StatusEffects.IsSlowed && !trail.enabled && trail.positionCount==0,
                            "a stopped target stays slowed while its old route fully evaporates");
                        // Renew the same source in place so this independent restart check
                        // cannot coincide with the end of the three-second status.
                        Inflict(enemy,1);
                        var atRest=enemy.transform.position;
                        for(int step=1;step<=4;step++)
                        {
                            enemy.SetPositionFromExternalPattern(atRest + Vector3.left*(step*.085f));
                            yield return null; yield return null;
                        }
                        Check(trail.enabled && trail.positionCount>=2 &&
                            Vector3.Distance(trail.GetPosition(0),trail.GetPosition(trail.positionCount-1))<.5f,
                            "motion restarts with only fresh points: slowed="+enemy.StatusEffects.IsSlowed+
                            " points="+trail.positionCount+" displacement="+(enemy.transform.position-atRest));

                        inv.RemoveItem(Ids[t]);
                    }
                    else if(t==1)
                    {
                        rb.position+=Vector3.right*5f;
                        yield return null;yield return null;
                        Check(!trail.enabled && trail.positionCount==0, "teleport clears history instead of connecting distant positions");
                        rb.position-=Vector3.right*5f;
                        yield return null;yield return null;
                        inv.RemoveItem(Ids[t]);
                    }
                    else yield return new WaitForSeconds(Seconds[t]);
                    Check(!trail.enabled && trail.positionCount==0 && !enemy.StatusEffects.IsSlowed,
                        "expiry or removal clears ribbon immediately");
                    HubItemPlayMode.Capture(camera,buffer,"tier"+(t+1)+"-clear");
                }

                Reset(Ids[0]);var mixed=VisualTarget(camera,sprite);Inflict(mixed,1);
                mixed.StatusEffects.ApplyMoveSpeedSlow(.5f,.9f);
                yield return new WaitForSeconds(.42f);
                mixed.GetComponent<Rigidbody>().position+=Vector3.right*.6f;yield return null;yield return null;
                HubItemPlayMode.Capture(camera,buffer,"strong-over-weak");
                yield return new WaitForSeconds(.55f);
                CheckSpeed(mixed,8.5f,"only weak slow visible after external expires");
                mixed.GetComponent<Rigidbody>().position+=Vector3.right*.4f;yield return null;yield return null;
                HubItemPlayMode.Capture(camera,buffer,"remaining-weak");

                foreach(bool first in new[]{true,false})
                {
                    Reset(Ids[1]);mixed=VisualTarget(camera,sprite);
                    var independent=HealthEffectSource.ForOwner(mixed,"visual-skill-poison");
                    if(first) mixed.StatusEffects.ApplyPoison(4,1,1,independent);
                    Inflict(mixed,1);
                    if(!first) mixed.StatusEffects.ApplyPoison(4,1,1,independent);
                    yield return new WaitForSeconds(.42f);
                    mixed.GetComponent<Rigidbody>().position+=Vector3.right*.8f;yield return null;yield return null;
                    var overlay=mixed.GetComponent<EnemyStatusVisualOverlay>();Call(overlay,"LateUpdate");
                    var poison=Get<SpriteRenderer>(overlay,"poisonOverlay");
                    var mark=mixed.transform.Find("ColdWake").GetComponent<LineRenderer>();
                    Check(poison.enabled && mark.enabled && mark.sortingOrder<poison.sortingOrder,"green body and ground wake");
                    HubItemPlayMode.Capture(camera,buffer,first?"poison-then-slow":"slow-then-poison");
                    inv.RemoveItem(Ids[1]);Check(poison.enabled&&!mark.enabled,"removing slow leaves isolated poison feedback");
                    if(first)HubItemPlayMode.Capture(camera,buffer,"remaining-poison");
                }
                Reset();
                CaptureIcons(camera, buffer, Ids);
            }
            finally
            {
                UnityEngine.Object.Destroy(camera.gameObject);buffer.Release();UnityEngine.Object.Destroy(buffer);
            }
        }
    }
}
