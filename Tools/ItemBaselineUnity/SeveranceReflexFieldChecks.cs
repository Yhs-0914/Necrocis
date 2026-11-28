using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class SeveranceReflexFieldChecks
    {
        private const string Id = "severance_reflex";
        [Serializable] private class Frame
        {
            public double time, remaining;
            public float q, w;
            public int hp;
            public string hearts;
        }
        [Serializable] private class Report : HubItemReport
        {
            public List<Frame> frames = new List<Frame>();
            public List<double> hits = new List<double>(), outgoing = new List<double>();
            public List<float> damages = new List<float>();
            public List<string> attacks = new List<string>();
            public int hudX, hudY, hudWidth, hudHeight, playerX, playerY, enemyX, enemyY;
        }
        private static Report r;
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("severanceField", r, Trial, allowGameView: true);
        }

        private static IEnumerator Trial(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for (int i = 0; i < 60; i++) yield return null;
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var ground = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry));
            foreach (var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) h.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray()) if (e != null) e.gameObject.SetActive(false);
            owner.SpawnAt(ground);
            owner.FaceDirection(PlayerController.Direction.Right);
            var stats = owner.Stats.RuntimeStats;
            stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            stats.SetCurrentHealth(10);
            stats.SetBaseStat(CharacterStatType.AttackPower,10);
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Id }, _ => {}), "present 068 reward on terrain");
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Id) && !ui.IsOpen && stats.CurrentHealth == 10 && stats.MaxHealth == 10, "actual reward selected at 10/10");
            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(x => x.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var pos = ground - Vector3.right * 3.5f;
            pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
            var go = new GameObject("068 BCell");
            fixtures.Add(go);
            var enemy = go.AddComponent<EnemyController>();
            enemy.Configure(null, rule, pos, pos, new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0));
            enemy.SetAiSuppressed(true);
            enemy.Stats.SetBaseStat(CharacterStatType.AttackPower, 1);
            var targetPos=FieldMuzzle(owner);
            targetPos.x=ground.x+1.6f;targetPos.y=biome.GetGroundHeight(targetPos)+rule.heightOffset;
            var targetObject=new GameObject("068 target BCell");
            fixtures.Add(targetObject);
            var target=targetObject.AddComponent<EnemyController>();
            target.Configure(null,rule,targetPos,targetPos,new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
            target.SetAiSuppressed(true);target.Stats.SetBaseStat(CharacterStatType.MaxHealth,1000,true);
            var camera = DontStarveCamera.GetActiveCamera();
            DontStarveCamera.Instance.SnapToTarget();
            yield return new WaitForSeconds(.6f);
            var hud = UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
            var hearts = Get<List<Image>>(hud, "heartImages");
            var full = Get<Sprite>(hud, "fullHeartSprite");
            var half = Get<Sprite>(hud, "halfHeartSprite");
            var corners = new Vector3[4];
            var points = new List<Vector2>();
            foreach (var heart in hearts)
            {
                heart.rectTransform.GetWorldCorners(corners);
                points.AddRange(corners.Select(p => RectTransformUtility.WorldToScreenPoint(null, p)));
            }
            r.hudX = Mathf.FloorToInt(points.Min(p => p.x)) - 3;
            r.hudY = Screen.height - Mathf.CeilToInt(points.Max(p => p.y)) - 3;
            r.hudWidth = Mathf.CeilToInt(points.Max(p => p.x)) + 3 - r.hudX;
            r.hudHeight = Screen.height - Mathf.FloorToInt(points.Min(p => p.y)) + 3 - r.hudY;
            var screenPlayer = camera.WorldToScreenPoint(owner.transform.position);
            var screenEnemy = camera.WorldToScreenPoint(enemy.transform.position);
            r.playerX = (int)screenPlayer.x; r.playerY = Screen.height - (int)screenPlayer.y;
            r.enemyX = (int)screenEnemy.x; r.enemyY = Screen.height - (int)screenEnemy.y;
            string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");
            Directory.CreateDirectory(dir);
            Time.captureDeltaTime = 1f / 32;
            double start = Time.timeAsDouble;
            void Record(CharacterStats _, CharacterHealthChangedEventArgs e)
            {
                if (e.CurrentValue < e.PreviousValue) r.hits.Add(Time.timeAsDouble - start);

            }
            stats.HealthChanged += Record;
            var prior=InputSystem.settings;
            var config=UnityEngine.Object.Instantiate(prior);
            config.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            config.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=config;
            var keyboard=InputSystem.AddDevice<Keyboard>("068 terrain input");
            var gate=new Gate();
            float duration=Get<float>(effects,"severanceReflexDuration");
            int next=0;
            try
            {
                using(target.BindDamageGate(gate))
                {
                    gate.Callback=source=>
                    {
                        var hit=gate.Hits.Last();
                        r.outgoing.Add(hit.time-start);r.damages.Add(hit.damage);
                        r.attacks.Add(source.EffectId.Contains("basic/melee") ? "Q" : "W");
                    };
                    for(int i=0;i<540;i++)
                    {
                        if(i==38 || i==82)Check(enemy.TryPerformAttack(10f),"BCell fires round "+i);
                        double now=Time.timeAsDouble-start;
                        double first=r.hits.Count>0?r.hits[0]:double.PositiveInfinity;
                        double second=r.hits.Count>1?r.hits[1]:double.PositiveInfinity;
                        double due;
                        switch(next)
                        {
                            case 0: due=.125;break;
                            case 1: due=.5;break;
                            case 2: due=first+.125;break;
                            case 3: due=first+.5;break;
                            case 4: due=second+.25;break;
                            case 5: due=second+.75;break;
                            case 6: due=second+duration+.25;break;
                            case 7: due=second+duration+.75;break;
                            default: due=double.PositiveInfinity;break;
                        }
                        if(now>=due)
                        {
                            InputSystem.QueueStateEvent(keyboard,new KeyboardState(next%2==0?Key.Q:Key.W));next++;
                        }
                        else InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if(i%2==0)
                        {
                            int hp=(int)stats.CurrentHealth;
                            string units=string.Concat(hearts.Select(h=>h.sprite==half?"1":h.sprite==full && h.color==Color.white?"2":"0"));
                            Check(units.Sum(ch=>ch-'0')==hp,"native HUD agrees with actual HP");
                            var display=attack.ReadBasicAttackDisplay();
                            r.frames.Add(new Frame {time=Time.timeAsDouble-start,hp=hp,hearts=units,q=display.MeleeDamage,w=display.RangedDamage,
                                remaining=inv.CaptureSavedItems().Single(x=>x.itemId==Id).severanceReflexSecondsRemaining});
                            var texture=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(dir,(r.frames.Count-1).ToString("D3")+".jpg"),texture.EncodeToJPG(90));
                            UnityEngine.Object.Destroy(texture);
                        }
                        if(next==8 && now>second+duration+1.75)break;
                    }
                }
            }
            finally
            {
                stats.HealthChanged-=Record;InputSystem.RemoveDevice(keyboard);InputSystem.settings=prior;UnityEngine.Object.Destroy(config);
            }
            Check(r.hits.Count==2,"two real hits from enemy projectiles");
            Check(r.attacks.SequenceEqual(new[]{"Q","W","Q","W","Q","W","Q","W"}),"eight Q/W strikes reach target on terrain");
            Check(r.damages.SequenceEqual(new[]{10f,10f,13f,13f,13f,13f,10f,10f}),"actual Q and W damage before, during both hits and after expiry");
            double startBuff=r.hits[0],endBuff=r.hits[1]+3d;
            Check(r.frames.All(v => Math.Abs(v.q-(v.time+1e-9>=startBuff && v.time+1e-9<endBuff?13:10))<.001f && v.q==v.w),
                  "native Q/W readout follows the half-open interval on every captured frame");
            foreach (var frame in r.frames)
            {
                var last=r.hits.LastOrDefault(t=>t<=frame.time+1e-9);
                double expected=last>0 ? Math.Max(0,last+3-frame.time) : 0;
                Check(Math.Abs(frame.remaining-expected)<.00001,"live remaining time from the latest real injury");
            }
            Near(1000-r.damages.Sum(),target.Stats.CurrentHealth,"actual target HP",.001);
        }
        private static void Near(float expected,float actual,string label,double tolerance) =>
            Check(Math.Abs(expected-actual)<tolerance,label);
    }
}
