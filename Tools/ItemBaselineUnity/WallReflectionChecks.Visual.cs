using System;
using System.Collections;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NecrocisEditor
{
    public static partial class WallReflectionChecks
    {
        private const int CaptureLayer = 31;
        private static void MarkVisible(GameObject obj)
        {
            foreach (Transform part in obj.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = CaptureLayer;
        }
        private static void Capture(Camera cam, RenderTexture buffer, string name)
        {
            RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = buffer });
            var previous = RenderTexture.active;
            var texture = new Texture2D(buffer.width,buffer.height,TextureFormat.RGBA32,false);
            try
            {
                RenderTexture.active = buffer;
                texture.ReadPixels(new Rect(0,0,buffer.width,buffer.height),0,0);
                texture.Apply();
                var pixels=texture.GetPixels32();
                var bg=pixels[0];
                Check(pixels.Count(c=>Math.Abs(c.r-bg.r)+Math.Abs(c.g-bg.g)+Math.Abs(c.b-bg.b)>20)>80,"visible foreground "+name);
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(reportPath),name+".png"),texture.EncodeToPNG());
                report.captures.Add(name+".png");
            }
            finally { RenderTexture.active=previous; UnityEngine.Object.Destroy(texture); }
        }
        private static IEnumerator CheckVisuals()
        {
            Reset(WallIds[1]);
            var main=DontStarveCamera.GetActiveCamera();
            var follow=main.GetComponent<DontStarveCamera>();
            var savedPosition=main.transform.position;
            var savedRotation=main.transform.rotation;
            bool wasFollowing=follow!=null&&follow.enabled;
            if (follow!=null) follow.enabled=false;
            var cam=new GameObject("Wall inspection camera").AddComponent<Camera>();
            cam.enabled=false;cam.orthographic=true;cam.orthographicSize=2.5f;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.06f,.07f,.09f);
            cam.cullingMask=1<<CaptureLayer;
            var buffer=new RenderTexture(800,480,24);buffer.Create();
            try
            {
                cam.transform.SetPositionAndRotation(Origin+Vector3.up*12,Quaternion.Euler(90,0,0));
                main.transform.SetPositionAndRotation(cam.transform.position,cam.transform.rotation);
                var wall=Wall(Origin+Vector3.forward*1.1f,new Vector3(4,3,.15f));
                wall.transform.rotation=Quaternion.Euler(0,-32,0);
                var marker=wall.gameObject.AddComponent<LineRenderer>();marker.positionCount=2;
                marker.useWorldSpace=false;marker.sharedMaterial=TextureSpriteCache.GetSpriteMaterial();
                marker.startColor=marker.endColor=new Color(.47f,.54f,.63f);
                marker.startWidth=marker.endWidth=.09f;
                marker.SetPosition(0,Vector3.left*2);marker.SetPosition(1,Vector3.right*2);
                MarkVisible(wall.gameObject);
                var shot=Shot(Origin-Vector3.forward*.8f,Vector3.forward);
                MarkVisible(shot.gameObject);
                var art=shot.GetComponentInChildren<SpriteRenderer>();
                var startSprite=art.sprite;
                Capture(cam,buffer,"incoming");
                Travel(shot,2.35f);
                Check(art.sprite!=startSprite,"actual prefab uses a different directional sprite after angled wall");
                var impacts=UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)
                    .Where(r=>r.name=="Ring"&&r.enabled&&r.transform.parent!=null&&r.transform.parent.GetComponent("CombatImpactVfx")!=null)
                    .Select(r=>r.transform.parent.gameObject).Where(obj=>Vector3.Distance(obj.transform.position,wall.transform.position)<2).Distinct().ToArray();
                Check(impacts.Length==1,"one pooled wall-contact ring");
                MarkVisible(impacts[0]);
                Capture(cam,buffer,"ricochet");
                var fx=impacts[0];shot.gameObject.SetActive(false);
                yield return new WaitForSeconds(.23f);
                Check(!fx.activeInHierarchy,"wall spark returns to pool");
                Capture(cam,buffer,"after-contact");
                Reset();
                for(int i=0;i<WallIds.Length;i++)
                {
                    inv.TryGetItemEntry(WallIds[i],out var entry);
                    var icon=new GameObject(WallIds[i]);
                    fixtures.Add(icon);
                    icon.transform.SetPositionAndRotation(Origin+Vector3.right*((i-1)*2.4f),cam.transform.rotation);
                    var renderer=icon.AddComponent<SpriteRenderer>();renderer.sprite=entry.Icon;
                    icon.transform.localScale=Vector3.one*TextureSpriteCache.GetUniformScaleForWorldSize(entry.Icon,2.1f);
                    MarkVisible(icon);
                }
                Capture(cam,buffer,"item-icons");
            }
            finally
            {
                main.transform.SetPositionAndRotation(savedPosition,savedRotation);
                if(follow!=null)follow.enabled=wasFollowing;
                UnityEngine.Object.Destroy(cam.gameObject);buffer.Release();UnityEngine.Object.Destroy(buffer);
            }
        }
    }
}
