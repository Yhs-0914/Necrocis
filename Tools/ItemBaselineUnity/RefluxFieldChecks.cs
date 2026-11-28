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
    public static class RefluxFieldChecks
    {
        [Serializable] private sealed class Frame
        {
            public bool flying, returning;
            public float offset;
            public Vector2 screen;
            public float[] hp;
        }

        [Serializable] private sealed class Trial
        {
            public bool enlarged;
            public string sprite;
            public Vector3 mouth;
            public float apex, budget;
            public List<string> hits = new List<string>();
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
            HubItemPlayMode.Run("refluxField", report, RunTrials, allowGameView: true);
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
            var lane=FindFlatFieldLane(biome,entry,report.entryHeightAboveTerrain);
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
            var keyboard=InputSystem.AddDevice<Keyboard>("RefluxFieldTrial");
            try
            {
                foreach (bool enlarged in new[] { false, true })
                {
                    Reset(enlarged ? new[] { "reflux_organ", "hypertrophy_cell" } : new[] { "reflux_organ" });
                    owner.SpawnAt(lane);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
                    yield return new WaitForSeconds(2.5f);
                    var trial = new Trial { enlarged = enlarged, mouth = FieldMuzzle(owner) };
                    var enemies = new List<EnemyController>();
                    Projectile shot = null;
                    foreach (float distance in new[] { 1.9f, 3.8f, 5.8f, 7.6f })
                    {
                        int index = enemies.Count;
                        var position = trial.mouth + Vector3.right * distance;
                        position.y = biome.GetGroundHeight(position) + rule.heightOffset;
                        var obj = new GameObject("Reflux field BCell " + index);
                        fixtures.Add(obj);
                        obj.transform.position = position;
                        var target = obj.AddComponent<EnemyController>();
                        var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                        target.Configure(null, rule, position, position, balance);
                        target.SetAiSuppressed(true);
                        target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 10000, true);
                        target.DamageAccepted += _ => trial.hits.Add((shot != null && Get<bool>(shot, "returning") ? "return " : "out ") + index);
                        enemies.Add(target);
                    }
                    yield return new WaitForSeconds(.35f);
                    foreach (var target in enemies)
                    {
                        Check(target.WorldQueries != null && target.WorldQueries.HasTerrain, "BCell attached to campaign terrain");
                        Equal(biome.GetGroundHeight(target.transform.position), target.transform.position.y, "standing BCell ground height");
                    }
                    Equal(biome.GetGroundHeight(owner.transform.position) + report.entryHeightAboveTerrain, owner.transform.position.y, "native player height");
                    var initial = enemies.Select(e => e.Stats.CurrentHealth).ToArray();
                    Set(attack, "lastAttackTime", float.NegativeInfinity);
                    var folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), enlarged ? "10m" : "8m");
                    Directory.CreateDirectory(folder);
                    for (int i = 0; i < 50; i++)
                    {
                        if (i == 4) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                        if (i == 7) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (shot == null)
                        {
                            shot = UnityEngine.Object.FindFirstObjectByType<Projectile>();
                            if (shot != null)
                            {
                                trial.sprite = shot.GetComponentInChildren<SpriteRenderer>().sprite.name;
                                trial.budget = Get<float>(shot, "pulseRangeBudget");
                                Check(Vector3.Distance(shot.transform.position, trial.mouth) < .01f, "launched at calibrated mouth");
                            }
                        }
                        Vector3 pos = shot != null ? shot.transform.position : trial.mouth;
                        var px = camera.WorldToScreenPoint(pos);
                        bool flying = shot != null && shot.gameObject.activeInHierarchy;
                        var frame = new Frame {
                            flying = flying, returning = flying && Get<bool>(shot, "returning"),
                            screen = new Vector2(px.x, Screen.height - px.y), offset = pos.x - trial.mouth.x,
                            hp = enemies.Select((e, n) => initial[n] - e.Stats.CurrentHealth).ToArray()
                        };
                        trial.frames.Add(frame);
                        if (flying) trial.apex = Mathf.Max(trial.apex, frame.offset);
                        var image = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder, i.ToString("D3") + ".jpg"), image.EncodeToJPG(94));
                        UnityEngine.Object.Destroy(image);
                    }
                    report.trials.Add(trial);
                    Check(shot != null && !shot.gameObject.activeSelf, "returned to player");
                    Check(trial.frames.Any(f => f.returning), "return flight rendered");
                    Equal(enlarged ? 10 : 8, trial.apex, "observed native turnaround in metres");
                    Check(trial.hits.SequenceEqual(new[] { "out 0","out 1","out 2","return 3","return 2","return 1" }), "field contact order " + string.Join("/",trial.hits));
                    Check(trial.frames.Last().hp.SequenceEqual(new[] { 10f,16f,16f,10f }), "actual field HP " + string.Join("/",trial.frames.Last().hp));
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
