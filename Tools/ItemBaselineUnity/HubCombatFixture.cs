using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEngine;
using UnityEditor;

namespace NecrocisEditor
{
    internal static class HubCombatFixture
    {
        internal const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        internal static readonly Vector3 Origin = new Vector3(120, 25, 120);
        internal static PlayerItemManager inv;
        internal static PlayerItemCombatEffects effects;
        internal static PlayerAttack attack;
        internal static PlayerController player;
        internal static readonly List<GameObject> fixtures = new List<GameObject>();

        internal static void Check(bool result, string label) => HubItemPlayMode.Check(result, label);

        // Rendered endpoints are also the physical damage segment.
        internal static Vector3 BeamSegment(LineRenderer line) =>
            line.GetPosition(line.positionCount - 1) - line.GetPosition(line.positionCount - 2);

        internal static void Equal(float expected, float actual, string label)
            => Check(Mathf.Abs(expected - actual) < .0002f, label + " expected=" + expected + " actual=" + actual);

        internal static T Get<T>(object obj, string name) => (T)obj.GetType().GetField(name, Fields).GetValue(obj);
        internal static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Fields).SetValue(obj, value);
        internal static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Fields).Invoke(obj, args);

        internal static void Acquire(string id) => Check(inv.TryAcquireItem(id, out var reason), "acquire " + id + " " + reason);
        internal static void Reset(params string[] ids)
        {
            foreach (var obj in fixtures) if (obj != null) { obj.SetActive(false); UnityEngine.Object.Destroy(obj); }
            fixtures.Clear();
            foreach (var p in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)) p.gameObject.SetActive(false);
            attack.StopAllCoroutines();
            inv.ClearAllItems();
            foreach (string id in ids) Acquire(id);
        }
        internal static Projectile Shot(Vector3 origin, Vector3 direction, float damage = 100, Projectile.SpawnKind kind = Projectile.SpawnKind.Normal)
        {
            var obj = PlayerProjectilePool.Instance.GetPooledObject();
            obj.transform.position = origin;
            obj.SetActive(true);
            var shot = obj.GetComponent<Projectile>();
            shot.Launch(direction, damage, (LayerMask)(~0), 60, effects, kind);
            obj.GetComponent<ProjectileDirectionalSprite>().SetDirection(direction);
            Physics.SyncTransforms();
            return shot;
        }
        internal static BoxCollider Wall(Vector3 center, Vector3 size)
        {
            var obj = new GameObject("Wall reflection fixture");
            fixtures.Add(obj);
            obj.transform.position = center;
            var wall = obj.AddComponent<BoxCollider>();
            wall.size = size;
            Physics.SyncTransforms();
            return wall;
        }
        internal static EnemyController Enemy(Vector3 position)
        {
            var obj = new GameObject("Status target");
            fixtures.Add(obj);
            obj.transform.position = position;
            var enemy = obj.AddComponent<EnemyController>();
            enemy.ConfigureWithContext(null, new EnemySpawnRuleConfig { name = "Status target", maxHealth = 1000,
                expReward = 0, moveSpeed = 10, attackDamage = 0, enableContactDamage = false, separationDistance = 0 },
                position, position, new EnemySpawnContext(null,null));
            enemy.Stats.SetBaseStat(CharacterStatType.MoveSpeed, 10f);
            enemy.SetAiSuppressed(true);
            Physics.SyncTransforms();
            return enemy;
        }
        internal static void Travel(Projectile shot, float distance)
        {
            Physics.SyncTransforms();
            Call(shot, "AdvanceReflectingFlight", distance);
        }
        internal static IEnumerable<string[]> Orders(string[] ids)
        {
            if (ids.Length == 0) { yield return Array.Empty<string>(); yield break; }
            foreach (string id in ids)
                foreach (var rest in Orders(ids.Where(x => x != id).ToArray()))
                    yield return new[] { id }.Concat(rest).ToArray();
        }

        internal static void Hit(Projectile shot, EnemyController enemy)
        {
            shot.transform.position=enemy.transform.position;
            Physics.SyncTransforms();
            Call(shot,"HandleHit",enemy.GetComponent<Collider>());
        }
        internal static void Inflict(EnemyController enemy, float damage)
            => Hit(Shot(enemy.transform.position,Vector3.forward,damage),enemy);

        internal sealed class Gate : IEnemyDamageGate
        {
            public DamageBlockReason Block;
            public Action<HealthEffectSource> Callback;
            public readonly List<(HealthEffectSource source, double time, float damage)> Hits = new List<(HealthEffectSource,double,float)>();
            public DamageBlockReason EvaluateDamage(EnemyController enemy, float value, HealthDeltaPreview preview)
            {
                Hits.Add((preview.Source,Time.timeAsDouble,value));
                Callback?.Invoke(preview.Source);
                return Block;
            }
            public int Ticks(HealthEffectSource source) => Hits.Count(hit=>hit.source==source);
        }
        internal static readonly string[] Piercing={"dilute_mucus","piercing_mucus","binding_mucus"};
        internal static readonly string[] Beams={"luminous_tissue","beam_organ","focusing_organ"};
        internal static readonly string[] Splits={"split_fragment","split_tissue","radial_tissue"};
        internal static readonly string[] Walls={"elastic_vessel","vascular_reflection","layered_vessel"};
        internal static readonly string[] Bleeds = {"ruptured_capillary", "hemorrhage_organ", "spurting_vessel"};
        internal static readonly string[] Poisons={"dilute_mucosa","toxic_mucosa","concentrated_mucosa"};
        internal const int CaptureLayer = 31;

        internal static EnemyController VisualTarget(Camera camera, Sprite sprite)
        {
            var obj = new GameObject("Status visual recipient");
            fixtures.Add(obj);
            var actor = obj.AddComponent<EnemyController>();
            var rule = new EnemySpawnRuleConfig {
                name = "Status visual recipient", maxHealth = 1000, moveSpeed = 10, attackDamage = 0,
                enableContactDamage = false, idleSprites = new[]{sprite}, moveSprites = new[]{sprite},
                useBillboard = false, useYSort = false, scale = Vector3.one * 1.4f
            };
            actor.ConfigureWithContext(null, rule, Origin, Origin, new EnemySpawnContext(null,null));
            actor.SetAiSuppressed(true);
            Get<SpriteRenderer>(actor,"spriteRenderer").transform.rotation = camera.transform.rotation;
            foreach (var part in obj.GetComponentsInChildren<Transform>()) part.gameObject.layer = CaptureLayer;
            return actor;
        }

        internal static void CaptureIcons(Camera camera, RenderTexture buffer, string[] ids)
        {
            camera.orthographicSize=2.4f;
            for(int t=0;t<ids.Length;t++)
            {
                inv.TryGetItemEntry(ids[t],out var entry);
                var obj=new GameObject(ids[t]);fixtures.Add(obj);
                obj.transform.SetPositionAndRotation(Origin+Vector3.right*((t-1)*2f),camera.transform.rotation);
                var renderer=obj.AddComponent<SpriteRenderer>();renderer.sprite=entry.Icon;
                obj.transform.localScale=Vector3.one*TextureSpriteCache.GetUniformScaleForWorldSize(entry.Icon,1.9f);
                obj.layer=CaptureLayer;
            }
            HubItemPlayMode.Capture(camera,buffer,"item-icons");
        }

        internal static Vector3 FindFlatFieldLane(BiomeManager biome, Vector3 start, float entryHeight, int minX = -1, int maxX = 12)
        {
            foreach (int dz in new[]{13,-13,17,-17,10,-10,20,-20,24,-24,0})
            foreach (int dx in new[]{0,-7,7,14,-14})
            {
                var p=start+new Vector3(dx,0,dz);
                bool flat=Enumerable.Range(minX, maxX - minX + 1).All(x=>Enumerable.Range(-1,4).All(z=>{
                    var point=p+new Vector3(x,0,z);
                    var cell=biome.WorldToGrid(point);
                    return biome.IsWalkable(cell.x,cell.y) && Mathf.Abs(biome.GetGroundHeight(point)-biome.GetGroundHeight(p))<.02f;
                }));
                if (!flat) continue;
                p.y=biome.GetGroundHeight(p)+entryHeight;
                return p;
            }
            throw new InvalidOperationException("No flat campaign lane");
        }

        internal static Vector3 FieldMuzzle(PlayerController owner)
        {
            // Read the socket independently from the authored pose.
            owner.PlayAttackAnimation(false);
            var body=Get<SpriteRenderer>(owner,"spriteRenderer");
            var rows=new SerializedObject(Resources.Load<ScriptableObject>("AttackVisuals/RangedMuzzleSockets")).FindProperty("sockets");
            var socket=Enumerable.Range(0,rows.arraySize).Select(rows.GetArrayElementAtIndex)
                .First(r=>r.FindPropertyRelative("sprite").objectReferenceValue==body.sprite);
            var local=(socket.FindPropertyRelative("pixel").vector2Value-body.sprite.pivot)/body.sprite.pixelsPerUnit;
            if(body.flipX)local.x=-local.x;if(body.flipY)local.y=-local.y;
            return body.transform.TransformPoint(local);
        }

        internal static void Begin(PlayerController owner)
        {
            player = owner;
            inv = owner.GetComponent<PlayerItemManager>();
            effects = owner.GetComponent<PlayerItemCombatEffects>();
            attack = owner.GetComponent<PlayerAttack>();
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            if (!SaveService.FindWorldReward(CampaignRewardRules.StarterRewardId).collected)
            {
                if (!ui.IsOpen) Call(ui, "TryOpenStartingReward");
                Call(ui, "SelectReward", Get<List<string>>(ui, "rewardOptions").First(inv.CanAcquireItem));
            }
            Time.captureDeltaTime = 1f / 60f;
        }
    }
}
