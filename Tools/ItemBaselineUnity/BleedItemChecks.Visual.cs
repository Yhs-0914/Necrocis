using System;
using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Necrocis;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static partial class BleedItemChecks
    {
        private static IEnumerator CheckVisuals()
        {
            var sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Images/enemy/B세포 IDLE (1).png")
                .OfType<Sprite>().OrderBy(x=>x.name,StringComparer.Ordinal).First();
            var camera = new GameObject("Bleed inspection camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1.7f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.045f, .055f, .07f);
            camera.cullingMask = 1 << CaptureLayer;
            camera.transform.position = Origin + new Vector3(0,3,-5);
            camera.transform.LookAt(Origin + Vector3.up * .25f);
            var buffer = new RenderTexture(640,480,24);
            buffer.Create();
            try
            {
                for (int t=0; t<Bleeds.Length; t++)
                {
                    Reset(Bleeds[t]);
                    var target = VisualTarget(camera, sprite);
                    string prefix = "tier" + (t + 1);
                    HubItemPlayMode.Capture(camera, buffer, prefix + "-before");
                    double start = Time.timeAsDouble;
                    Inflict(target, 20);
                    yield return new WaitForSeconds(.35f);
                    var visual = target.GetComponent<EnemyStatusVisualOverlay>();
                    Call(visual,"LateUpdate");
                    var tint = Get<SpriteRenderer>(visual,"bleedOverlay");
                    var mark = Get<LineRenderer>(visual,"bleedMark");
                    Check(tint.enabled && tint.sprite == Get<SpriteRenderer>(target,"spriteRenderer").sprite, "bleed tint follows source sprite");
                    Check(mark.enabled && mark.loop && mark.sortingOrder > tint.sortingOrder,"visible closed blood drop");
                    HubItemPlayMode.Capture(camera, buffer, prefix + "-active");
                    while (Time.timeAsDouble < start+.845) yield return null;
                    Call(visual,"LateUpdate");Check(tint.color.g>.2f,"accepted tick brightens bleed");
                    HubItemPlayMode.Capture(camera, buffer, prefix + "-tick");
                    inv.RemoveItem(Bleeds[t]);
                    Check(!mark.enabled && !tint.enabled,"retired effect disables both renderers");
                    // Let the enemy damage flash from the last tick clear before comparison.
                    yield return new WaitForSeconds(.28f);
                    HubItemPlayMode.Capture(camera, buffer, prefix + "-cleared");
                }
                foreach (bool bleedFirst in new[]{false,true})
                {
                    Reset(Bleeds[1]);var target=VisualTarget(camera,sprite);
                    var other=HealthEffectSource.ForOwner(target,"visual-poison");
                    if(bleedFirst)Inflict(target,10);
                    target.StatusEffects.ApplyPoison(5,1,1,other);
                    target.StatusEffects.ApplyMoveSpeedSlow(.3f,5);
                    if(!bleedFirst)Inflict(target,10);
                    yield return new WaitForSeconds(.36f);
                    var movingBody = target.GetComponent<Rigidbody>();
                    movingBody.interpolation = RigidbodyInterpolation.None;
                    for (int frame = 0; frame < 8; frame++)
                    {
                        movingBody.position += Vector3.right * .09f;
                        yield return null;
                    }
                    var visual=target.GetComponent<EnemyStatusVisualOverlay>();
                    Call(visual,"LateUpdate");
                    Check(!Get<SpriteRenderer>(visual,"bleedOverlay").enabled,
                        "only the green body tint is drawn for the triple status");
                    Check(target.transform.Find("ColdWake").GetComponent<LineRenderer>().enabled && Get<LineRenderer>(visual,"bleedMark").enabled
                        && Get<SpriteRenderer>(visual,"poisonOverlay").enabled,"all three status cues coexist");
                    HubItemPlayMode.Capture(camera,buffer,bleedFirst?"bleed-first":"bleed-last");
                    inv.RemoveItem(Bleeds[1]);
                    Check(!Get<LineRenderer>(visual,"bleedMark").enabled && target.transform.Find("ColdWake").GetComponent<LineRenderer>().enabled
                        && Get<SpriteRenderer>(visual,"poisonOverlay").enabled, "only the bleed cue disappears");
                    if(bleedFirst)HubItemPlayMode.Capture(camera,buffer,"after-bleed-removal");
                }
                Reset();
                CaptureIcons(camera,buffer,Bleeds);
            }
            finally
            {
                UnityEngine.Object.Destroy(camera.gameObject);
                buffer.Release();
                UnityEngine.Object.Destroy(buffer);
            }
        }
    }
}
