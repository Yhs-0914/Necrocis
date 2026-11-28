using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    public static class RearShotFieldChecks
    {
        [Serializable] private sealed class Frame
        {
            public float frontMetres, rearMetres, frontLoss, rearLoss;
            public bool frontFlying, rearFlying, frontReturning, rearReturning;
        }

        [Serializable] private sealed class Trial
        {
            public string name, frontSprite, rearSprite;
            public Vector3 mouth, rearOrigin, playerPosition;
            public float frontApex, rearApex;
            public List<Frame> frames = new List<Frame>();
        }

        [Serializable] private sealed class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public List<Trial> trials = new List<Trial>();
        }

        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("rearField", report, RunTrials, allowGameView: true);
        }

        private static IEnumerator RunTrials(PlayerController owner)
        {
            Begin(owner); Reset();
            Time.captureDeltaTime=1f/30;
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None).First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for(int i=0;i<60;i++) yield return null;
            var biome=BiomeManager.Active;
            var entry=owner.transform.position;
            report.entryHeightAboveTerrain=entry.y-biome.GetGroundHeight(entry);
            var lane=FindFlatFieldLane(biome,entry,report.entryHeightAboveTerrain, -10, 10);
            foreach(var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) h.enabled=false;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray()) if(e!=null)e.gameObject.SetActive(false);
            var rule=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset").GetEnemySpawnRules().First(r=>r.name=="BCell");
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var camera=DontStarveCamera.GetActiveCamera();
            camera.orthographicSize=7.5f;
            var original=InputSystem.settings;
            var settings=UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=settings;
            var keyboard=InputSystem.AddDevice<Keyboard>("RearShotFieldTrial");
            try
            {
                foreach (string name in new[] { "baseline", "rear" })
                {
                    bool hasRear = name == "rear";
                    Reset();
                    if (hasRear) Acquire("laryngeal_nerve");
                    Check(inv.AcquiredItems.Count == (hasRear ? 1 : 0), "only the featured loadout is equipped");
                    owner.SpawnAt(lane);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
                    yield return new WaitForSeconds(2.5f);
                    var trial = new Trial { name = name, mouth = FieldMuzzle(owner), playerPosition = owner.transform.position };
                    var targets = new List<EnemyController>();
                    foreach (int side in new[] { 1, -1 })
                    {
                        Vector3 position = lane + Vector3.right * (side * 4f);
                        position.y = biome.GetGroundHeight(position) + rule.heightOffset;
                        var obj = new GameObject("048 field BCell " + side);
                        fixtures.Add(obj);
                        obj.transform.position = position;
                        var actor = obj.AddComponent<EnemyController>();
                        var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                        actor.Configure(null, rule, position, position, balance);
                        actor.SetAiSuppressed(true);
                        actor.Stats.SetBaseStat(CharacterStatType.MaxHealth, 10000, true);
                        targets.Add(actor);
                    }
                    yield return new WaitForSeconds(.35f);
                    Equal(biome.GetGroundHeight(lane) + report.entryHeightAboveTerrain, owner.transform.position.y, "player at actual entry height");
                    foreach (var e in targets)
                    {
                        Check(e.WorldQueries != null && e.WorldQueries.HasTerrain, "BCell bound to campaign terrain");
                        Equal(biome.GetGroundHeight(e.transform.position), e.transform.position.y, "BCell stands on ground");
                    }
                    var hp = targets.Select(t => t.Stats.CurrentHealth).ToArray();
                    Set(attack, "lastAttackTime", float.NegativeInfinity);
                    string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), name);
                    Directory.CreateDirectory(folder);
                    Projectile front = null, rear = null;
                    for (int i = 0; i < 44; i++)
                    {
                        if (i == 4) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                        if (i == 7) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (front == null)
                        {
                            var shots = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
                            if (shots.Length > 0)
                            {
                                Check(shots.Length == (hasRear ? 2 : 1), "one W creates correct shot count");
                                front = shots.Single(p => Get<Vector3>(p, "moveDirection").x > .99f);
                                Check(Vector3.Distance(front.transform.position, trial.mouth) < .002f, "front shot at mouth");
                                trial.frontSprite = front.GetComponentInChildren<SpriteRenderer>().sprite.name;
                                if (hasRear)
                                {
                                    rear = shots.Single(p => Get<Vector3>(p, "moveDirection").x < -.99f);
                                    trial.rearOrigin = rear.transform.position;
                                    Check(trial.rearOrigin.x < lane.x, "rear shot spawns behind player");
                                    Equal(trial.mouth.y, trial.rearOrigin.y, "rear shot at same height");
                                    trial.rearSprite = rear.GetComponentInChildren<SpriteRenderer>().sprite.name;
                                }
                            }
                        }
                        var frame = new Frame {
                            frontFlying = front != null && front.isActiveAndEnabled,
                            rearFlying = rear != null && rear.isActiveAndEnabled,
                            frontMetres = front != null ? front.transform.position.x - trial.mouth.x : 0,
                            rearMetres = rear != null ? trial.rearOrigin.x - rear.transform.position.x : 0,
                            frontReturning = front != null && Get<bool>(front, "returning"),
                            rearReturning = rear != null && Get<bool>(rear, "returning"),
                            frontLoss = hp[0] - targets[0].Stats.CurrentHealth, rearLoss = hp[1] - targets[1].Stats.CurrentHealth
                        };
                        trial.frames.Add(frame);
                        trial.frontApex = Mathf.Max(trial.frontApex, frame.frontMetres);
                        trial.rearApex = Mathf.Max(trial.rearApex, frame.rearMetres);
                        var image = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder, i.ToString("D3") + ".jpg"), image.EncodeToJPG(94));
                        UnityEngine.Object.Destroy(image);
                    }
                    report.trials.Add(trial);
                    Check(front != null && !front.isActiveAndEnabled && (!hasRear || rear != null && !rear.isActiveAndEnabled), "shot flights finished");
                    Equal(20, trial.frames.Last().frontLoss, "actual front HP loss");
                    Equal(hasRear ? 15 : 0, trial.frames.Last().rearLoss, "actual rear HP loss");
                    Check(!trial.frames.Any(f => f.frontReturning || f.rearReturning), "both shots travel in their launch directions");
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
            }
            Reset();
            SceneLoader.Instance.ReturnToHub();
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading) yield return null;
        }
    }
}
