using System;
using System.Collections;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;

namespace NecrocisEditor
{
    public static partial class PoisonItemChecks
    {
        private const int CaptureLayer = 31;

        private static IEnumerator VisualChecks()
        {
            const string spritePath = "Assets/_Project/Art/Images/enemy/B세포 IDLE (1).png";
            var sprite = AssetDatabase.LoadAllAssetsAtPath(spritePath).OfType<Sprite>().OrderBy(s => s.name, StringComparer.Ordinal).First();
            var camera = new GameObject("Poison capture camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1.65f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.045f,.055f,.07f);
            camera.cullingMask = 1 << CaptureLayer;
            camera.transform.position = Origin + new Vector3(0, 3, -5);
            camera.transform.LookAt(Origin + Vector3.up * .25f);
            var target = new RenderTexture(640, 480, 24);
            target.Create();
            try
            {
                Check(player.Stats.CurrentHealth>0,"render fixture starts with a living player");
                for (int t = 0; t < 3; t++)
                {
                    Reset(Ids[t]);
                    var obj = new GameObject("Poison visual recipient");
                    fixtures.Add(obj);
                    var enemy = obj.AddComponent<EnemyController>();
                    enemy.Configure(null,new EnemySpawnRuleConfig {
                        name = "Poison visual recipient", maxHealth = 1000, moveSpeed = 0, attackDamage = 0, enableContactDamage = false,
                        idleSprites = new[]{sprite}, moveSprites = new[]{sprite}, useBillboard = false, useYSort = false, scale = Vector3.one * 1.4f
                    }, Origin, Origin);
                    enemy.SetAiSuppressed(true);
                    var body = Get<SpriteRenderer>(enemy, "spriteRenderer");
                    body.transform.rotation = camera.transform.rotation;
                    foreach (var part in obj.GetComponentsInChildren<Transform>()) part.gameObject.layer = CaptureLayer;
                    HubItemPlayMode.Capture(camera, target, "tier"+(t+1)+"-before");
                    var hitProbe=new Gate();
                    using (enemy.BindDamageGate(hitProbe)) Inflict(enemy,2);
                    var overlay = enemy.GetComponent<EnemyStatusVisualOverlay>();
                    Check(overlay != null,"poison overlay component created, tier="+t+" hits="+hitProbe.Hits.Count+" targetHp="+enemy.Stats.CurrentHealth+" ownerHp="+player.Stats.CurrentHealth+" effectsEnabled="+effects.enabled+" ownerGen="+Source(t).EffectId+" hasItem="+effects.HasToxicMucosa+" targetPos="+enemy.transform.position+" active="+enemy.gameObject.activeInHierarchy);
                    foreach (var part in obj.GetComponentsInChildren<Transform>()) part.gameObject.layer = CaptureLayer;
                    yield return new WaitForSeconds(.55f);
                    Call(overlay,"LateUpdate");
                    var green = Get<SpriteRenderer>(overlay,"poisonOverlay");
                    Check(green.enabled && green.sprite == body.sprite,"poison follows active B-cell sprite");
                    var ordinary = green.color;
                    HubItemPlayMode.Capture(camera,target,"tier"+(t+1)+"-active");
                    yield return new WaitForSeconds(.47f);
                    Call(overlay,"LateUpdate");
                    Check(green.color.r > ordinary.r && green.color.a > ordinary.a,"tick brightens the poison layer");
                    HubItemPlayMode.Capture(camera,target,"tier"+(t+1)+"-tick");
                    if (t==1)
                    {
                        var skill=HealthEffectSource.ForOwner(enemy,"independent-visual-skill");
                        enemy.StatusEffects.ApplyPoison(2,1,.25f,skill);
                        inv.RemoveItem(Ids[t]);
                        yield return new WaitForSeconds(.25f);
                        Check(green.enabled && enemy.StatusEffects.IsPoisoned,"skill keeps poison visible after item removal");
                        HubItemPlayMode.Capture(camera,target,"skill-after-item-removal");
                        yield return new WaitForSeconds(1.9f);
                    }
                    else yield return new WaitForSeconds(Seconds[t]-1+.1f);
                    Check(!green.enabled && !enemy.StatusEffects.IsPoisoned,"poison visual clears on removal or expiry");
                    HubItemPlayMode.Capture(camera,target,"tier"+(t+1)+"-clear");
                }
                Reset();
                camera.orthographicSize=2.4f;
                for(int t=0;t<3;t++)
                {
                    inv.TryGetItemEntry(Ids[t],out var entry);
                    var obj=new GameObject(Ids[t]);
                    fixtures.Add(obj);
                    obj.transform.SetPositionAndRotation(Origin+Vector3.right*((t-1)*2),camera.transform.rotation);
                    var renderer=obj.AddComponent<SpriteRenderer>();
                    renderer.sprite=entry.Icon;
                    obj.transform.localScale=Vector3.one*TextureSpriteCache.GetUniformScaleForWorldSize(entry.Icon,1.9f);
                    obj.layer=CaptureLayer;
                }
                HubItemPlayMode.Capture(camera,target,"item-icons");
            }
            finally
            {
                UnityEngine.Object.Destroy(camera.gameObject);
                target.Release();
                UnityEngine.Object.Destroy(target);
            }
        }
    }
}
