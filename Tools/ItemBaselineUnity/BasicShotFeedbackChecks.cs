using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class BasicShotFeedbackChecks
    {
        [Serializable] private sealed class Report : HubItemReport
        {
            public int directions, attackFrames;
        }

        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("basicShotFeedback", report, Cases);
        }

        private static MonoBehaviour[] Bursts() => UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .Where(x => x.GetType().Name == "CombatImpactVfx").ToArray();

        private static void ClearBursts()
        {
            foreach (var fx in Bursts()) RuntimePool.Release(fx.gameObject);
        }

        private static IEnumerable<string[]> CoreLoadouts()
        {
            yield return new[]{"double_core"};
            yield return new[]{"triple_core"};
            yield return new[]{"double_core","triple_core"};
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            yield return new WaitForSeconds(.6f);
            var library = Resources.Load<ScriptableObject>("AttackVisuals/RangedMuzzleSockets");
            var serialized = new SerializedObject(library).FindProperty("sockets");
            var pixels = new Dictionary<Sprite, Vector2>();
            for (int i = 0; i < serialized.arraySize; i++)
            {
                var row = serialized.GetArrayElementAtIndex(i);
                pixels.Add((Sprite)row.FindPropertyRelative("sprite").objectReferenceValue, row.FindPropertyRelative("pixel").vector2Value);
            }

            var body = Get<SpriteRenderer>(player,"spriteRenderer");
            var camera = DontStarveCamera.GetActiveCamera();
            var fallback = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Generated/FinalBoss/FinalBossPlayerFallback.prefab").GetComponent<PlayerController>();
            Equal(2.5f, Get<float>(attack, "meleeSlashHeightOffset"), "Hub Q visual height");
            Equal(2.5f, Get<float>(fallback.GetComponent<PlayerAttack>(), "meleeSlashHeightOffset"), "fallback Q visual height");
            foreach (var row in new[] { ("Up",0,1), ("UpRight",1,1), ("Right",1,0), ("DownRight",1,-1),
                ("Down",0,-1), ("DownLeft",-1,-1), ("Left",-1,0), ("UpLeft",-1,1) })
            {
                Reset(); ClearBursts();
                var facing = new Vector3(row.Item2,0,row.Item3).normalized;
                Set(player,"lastMoveDirection",facing);
                Set(player,"movement",Vector3.zero);
                Call(attack,"RangedAttack");
                var shots = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
                Check(shots.Length == 1 && Vector3.Angle(Get<Vector3>(shots[0],"moveDirection"), facing) < .01f, "regular W shot direction " + row.Item1);
                var fx = Bursts().Single(x=>Get<bool>(x,"showRing") && Get<SpriteRenderer>(x,"muzzleBody")==body);
                Check(Vector3.Distance(shots[0].transform.position, fx.transform.position)<.0002f, "physical spawn matches visible muzzle " + row.Item1);
                Equal(fx.transform.position.y, Get<float>(shots[0], "flightHeight"), "W begins flying at muzzle height");
                var rendered = shots[0].GetComponentInChildren<SpriteRenderer>().transform;
                Check(Vector2.Distance(camera.WorldToScreenPoint(rendered.position), camera.WorldToScreenPoint(fx.transform.position))<.25f,
                    "projectile sprite starts at the flash " + row.Item1);
                var frames = Get<Sprite[]>(player,"ranged"+row.Item1);
                Check(frames.SequenceEqual(Get<Sprite[]>(fallback,"ranged"+row.Item1)),"Hub and fallback share poses " + row.Item1);
                Check(body.sprite == frames[0],"fire uses first live pose " + row.Item1);
                foreach (var sprite in frames)
                {
                    Check(pixels.TryGetValue(sprite,out var pixel) && sprite.rect.size.x > pixel.x && sprite.rect.size.y > pixel.y && pixel.x >= 0 && pixel.y >= 0,"socket in sliced pose " + sprite.name);
                    body.sprite = sprite;
                    foreach (bool flip in new[]{false,true})
                    {
                        body.flipX=flip;
                        Call(fx,"LateUpdate");
                        Vector2 local=(pixel-sprite.pivot)/sprite.pixelsPerUnit;
                        if (flip) local.x=-local.x;
                        var expected=camera.WorldToScreenPoint(body.transform.TransformPoint(local));
                        var actual=camera.WorldToScreenPoint(fx.transform.position);
                        Check(Vector2.Distance(actual,expected)<.25f,"socket on screen "+sprite.name+" flip="+flip);
                    }
                    body.flipX=false;
                    report.attackFrames++;
                }
                report.directions++;
            }
            Check(report.directions==8 && report.attackFrames==59,"all authored ranged poses covered");
            Reset(); ClearBursts();
            player.FaceDirection(PlayerController.Direction.Right);
            foreach (var loadout in CoreLoadouts())
            {
                Reset(loadout); ClearBursts();
                Call(attack,"RangedAttack");
                var shots=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
                var muzzle=Bursts().Single(x=>Get<SpriteRenderer>(x,"muzzleBody")==body).transform.position;
                int count=loadout.Length==2 ? 4 : loadout[0]=="double_core" ? 2 : 3;
                Check(shots.Length==count && shots.All(p=>Vector3.Distance(p.transform.position,muzzle)<.0002f),
                    "entire fan uses one launch point: "+count);
            }

            Reset("laryngeal_nerve"); ClearBursts();
            Call(attack,"RangedAttack");
            var frontAndBack = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
            var forwardShot = frontAndBack.Single(p=>Get<Vector3>(p,"moveDirection").x>.99f);
            var rearShot = frontAndBack.Single(p=>Get<Vector3>(p,"moveDirection").x<-.99f);
            Check(rearShot.transform.position.x < player.transform.position.x, "rear bullet still emerges behind the player");
            Equal(forwardShot.transform.position.y,rearShot.transform.position.y,"rear and front share the corrected flight height");

            Reset(); ClearBursts();
            body.enabled=false;
            try
            {
                Call(attack,"RangedAttack");
                var root = Get<Transform>(attack,"firePoint") ?? player.transform;
                var expected = root.position + Vector3.right*Get<float>(attack,"projectileSpawnOffset")
                    + Vector3.up*(Get<float>(attack,"projectileSpawnHeight")+Get<float>(attack,"projectileSpawnExtraHeight"));
                var shot = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
                Check(Vector3.Distance(shot.transform.position,expected)<.0002f,"missing visual origin uses configured fire point");
            }
            finally { body.enabled=true; }

            Reset("cell_proliferation","double_core"); ClearBursts();
            float chance=Get<float>(effects,"cellProliferationChance");
            Set(effects,"cellProliferationChance",1f);
            var playerStart=player.transform.position;
            Call(attack,"RangedAttack");
            var anchor=Bursts().Single(x=>Get<SpriteRenderer>(x,"muzzleBody")==body);
            Vector3 savedLocal=player.transform.InverseTransformPoint(anchor.transform.position);
            foreach(var shot in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)) shot.gameObject.SetActive(false);
            player.transform.position+=Vector3.right;
            player.FaceDirection(PlayerController.Direction.Down);
            double deadline=Time.timeAsDouble+1;
            Projectile[] repeated;
            do
            {
                yield return null;
                repeated=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
            } while(repeated.Length==0 && Time.timeAsDouble<deadline);
            Check(repeated.Length==2,"delayed forward volley after changing position and facing");
            foreach(var shot in repeated)
            {
                var dir=Get<Vector3>(shot,"moveDirection");
                var start=shot.transform.position-dir*Get<float>(shot,"traveledDistance");
                Check(Vector3.Distance(start,player.transform.TransformPoint(savedLocal))<.002f,"repeat uses original pose relative to moved actor");
            }
            player.transform.position=playerStart;
            Set(effects,"cellProliferationChance",chance);
            Reset(); ClearBursts();
            var enemySprite=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Images/enemy/B세포 IDLE (1).png").OfType<Sprite>().First();
            EnemyController Recipient()
            {
                var enemy=VisualTarget(camera,enemySprite);
                enemy.transform.position=owner.transform.position+Vector3.right*2;
                Physics.SyncTransforms();
                return enemy;
            }
            bool Flashes(EnemyController e) => e.GetComponents<MonoBehaviour>().Any(c=>c.GetType().Name=="CombatHitFlash" && Get<bool>(c,"flashing"));
            void Shoot(EnemyController e, float damage, Projectile.SpawnKind kind=Projectile.SpawnKind.Normal)
            {
                ClearBursts();
                Hit(Shot(owner.transform.position,Vector3.right,damage,kind),e);
            }
            var target=Recipient();
            float before=target.Stats.CurrentHealth;
            Shoot(target,.5f);
            Check(target.Stats.CurrentHealth==before && Flashes(target) && Bursts().Length==0, "unblocked fractional contact flashes without particles");
            Shoot(target,.5f);
            Check(target.Stats.CurrentHealth==before-1 && Flashes(target) && Bursts().Length==0,"second half settles HP without particles");
            target=Recipient(); before=target.Stats.CurrentHealth;
            using(target.BindDamageGate(new Gate{Block=DamageBlockReason.Immune}))
            {
                Shoot(target,1);
                Check(target.Stats.CurrentHealth==before && !Flashes(target) && Bursts().Length==0,"blocked contact has no false hit feedback");
            }
            foreach(var kind in new[]{Projectile.SpawnKind.SplitChild,Projectile.SpawnKind.VoidCellChild})
            {
                Shoot(target,2,kind);
                Check(Flashes(target) && Bursts().Any(f=>Mathf.Abs(Get<float>(f,"effectScale")-.38f)<.001f), "existing derived hit feedback "+kind);
            }
            Shoot(target,target.Stats.CurrentHealth);
            Check(target.IsDead && Bursts().Any(f=>Get<bool>(f,"showRing") && Mathf.Abs(Get<float>(f,"duration")-.46f)<.001f),"lethal hit retains death feedback");
            ClearBursts(); Reset();
        }
    }
}
