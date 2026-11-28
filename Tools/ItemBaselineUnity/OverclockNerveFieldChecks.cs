using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class OverclockNerveFieldChecks
    {
        [Serializable]
        private class Sample
        {
            public int frame;
            public float seconds, distance, screenX, screenY;
        }
        [Serializable]
        private class Walk
        {
            public string name;
            public float speed, hp, maximum, attackInterval, distance, elapsed, dashDistance;
            public List<Sample> frames = new List<Sample>();
        }
        [Serializable]
        private class Report : HubItemReport
        {
            public List<Walk> trials = new List<Walk>();
            public float firstWalkingStepWithItem, previousWalkingStep;
            public List<float> restoredWalkingSpeeds = new List<float>();
        }
        private static Report report;
        private static void Keys(Keyboard keyboard, params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("nerveField", report, Cases, allowGameView: true);
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            float oldCapture = Time.captureDeltaTime, oldFixed = Time.fixedDeltaTime;
            var original = InputSystem.settings;
            var settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("062 field keyboard");
            Time.fixedDeltaTime = Time.captureDeltaTime = .02f;
            DontStarveCamera follow = null;
            try
            {
                var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                                 .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
                portal.TryEnterPortal(owner.gameObject);
                while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
                    yield return null;
                for (int i = 0; i < 60; i++)
                    yield return null;
                var biome = BiomeManager.Active;
                var entry = owner.transform.position;
                float terrainOffset = entry.y - biome.GetGroundHeight(entry);
                foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
                    spawner.enabled = false;
                foreach (var spawner in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
                    spawner.enabled = false;
                foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
                    hazard.enabled = false;
                foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray())
                    if (enemy != null)
                        enemy.gameObject.SetActive(false);

                var stats = owner.Stats.RuntimeStats;
                stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
                stats.SetCurrentHealth(5);
                Acquire("blood_pressure_burst");
                float baseSpeed = stats.MoveSpeed;
                int halfLane = Mathf.CeilToInt((baseSpeed + 2) / 2f) + 2;
                var centre = FindFlatFieldLane(biome, entry, terrainOffset, -halfLane, halfLane);
                var start = centre - Vector3.right * (baseSpeed + 2) / 2f;
                owner.SpawnAt(centre);
                follow = DontStarveCamera.Instance;
                var camera = DontStarveCamera.GetActiveCamera();
                follow.SnapToTarget();
                follow.enabled = false;
                camera.orthographicSize = 7.5f;
                var body = owner.GetComponent<Rigidbody>();
                Vector3 Position() =>
                    owner.GetComponent<CharacterController>() == null && body != null ? body.position : owner.transform.position;
                for (int trial = 0; trial < 2; trial++)
                {
                    Keys(keyboard);
                    owner.SpawnAt(start);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    if (trial == 1)
                    {
                        var ui = owner.GetComponent<PlayerItemInventoryUI>();
                        Check(ui.RequestReward(new[] { "overclock_nerve" },
                                               _ =>
                                               {}),
                              "actual 062 reward opens");
                        Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                        Check(!ui.IsOpen && inv.ContainsItem("overclock_nerve"), "062 acquired through select button");
                    }
                    yield return new WaitForSeconds(.5f);
                    var result = new Walk { name = trial == 0 ? "before" : "after", speed = stats.MoveSpeed, hp = stats.CurrentHealth,
                                            maximum = stats.MaxHealth, attackInterval = attack.ReadBasicAttackDisplay().RangedInterval };
                    report.trials.Add(result);
                    string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), result.name);
                    Directory.CreateDirectory(folder);
                    var origin = Position();
                    double lastFixed = Time.fixedTimeAsDouble, begin = lastFixed;
                    float lastDistance = 0f;
                    int steps = 0;
                    void Capture(int index, float elapsed)
                    {
                        var pos = Position();
                        Vector3 screen = camera.WorldToScreenPoint(owner.transform.position);
                        result.frames.Add(new Sample { frame = index, seconds = elapsed, distance = pos.x - origin.x, screenX = screen.x,
                                                       screenY = Screen.height - screen.y });
                        var image = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder, index.ToString("D3") + ".jpg"), image.EncodeToJPG(94));
                        UnityEngine.Object.Destroy(image);
                    }
                    yield return new WaitForEndOfFrame();
                    Capture(0, 0);
                    lastFixed = Time.fixedTimeAsDouble;
                    Keys(keyboard, Key.RightArrow);
                    for (int frame = 0; frame < 65 && steps < 50; frame++)
                    {
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        double now = Time.fixedTimeAsDouble;
                        float distance = Position().x - origin.x;
                        if (distance > lastDistance + .0001f)
                        {
                            if (steps == 0)
                                begin = lastFixed;
                            steps++;
                            if (Mathf.Abs((distance - lastDistance) - result.speed * (float)(now - lastFixed)) > .002f)
                                throw new InvalidOperationException("unexpected physics step " + steps + " distance=" +
                                                                    (distance - lastDistance) + " dt=" + (now - lastFixed));
                            Capture(steps, (float)(now - begin));
                            lastDistance = distance;
                        }
                        lastFixed = now;
                    }
                    Keys(keyboard);
                    result.elapsed = (float)(lastFixed - begin);
                    result.distance = lastDistance;
                    Check(steps == 50 && Mathf.Abs(result.elapsed - 1f) < .0001f, "one second of actual walking " + result.name);
                    Check(Mathf.Abs(result.distance - result.speed) < .003f && Mathf.Abs(Position().z - origin.z) < .005f,
                          "distance on real level lane matches speed " + result.name);
                    yield return new WaitForSeconds(.2f);
                    owner.SpawnAt(start);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    Set(owner, "lastDashTime", float.NegativeInfinity);
                    yield return new WaitForSeconds(.2f);
                    var dashStart = Position();
                    Keys(keyboard, Key.Space);
                    yield return null;
                    Keys(keyboard);
                    yield return new WaitForSeconds(.4f);
                    result.dashDistance = Vector2.Distance(new Vector2(dashStart.x, dashStart.z), new Vector2(Position().x, Position().z));
                    Check(result.dashDistance > 1, "native space dash covered ground " + result.name);
                }
                var before = report.trials[0];
                var after = report.trials[1];
                Check(Mathf.Abs(after.distance - before.distance - 2) < .003f, "one second ground displacement increases by exactly two");
                Check(Mathf.Abs(after.dashDistance - before.dashDistance) < .005f, "dash distance measured under identical conditions");
                inv.ClearAllItems();
                Acquire("blood_pressure_burst");
                owner.SpawnAt(start);
                Keys(keyboard);
                yield return new WaitForSeconds(.2f);
                Keys(keyboard, Key.RightArrow);
                yield return new WaitForSeconds(.15f);
                yield return new WaitForEndOfFrame();
                float lastX = Position().x;
                double previousTime = Time.fixedTimeAsDouble;
                yield return null;
                yield return new WaitForEndOfFrame();
                report.previousWalkingStep = (Position().x - lastX) / (float)(Time.fixedTimeAsDouble - previousTime);
                Acquire("overclock_nerve");
                lastX = Position().x;
                previousTime = Time.fixedTimeAsDouble;
                yield return null;
                yield return new WaitForEndOfFrame();
                report.firstWalkingStepWithItem = (Position().x - lastX) / (float)(Time.fixedTimeAsDouble - previousTime);
                Check(Mathf.Abs(report.previousWalkingStep - before.speed) < .005f &&
                          Mathf.Abs(report.firstWalkingStepWithItem - after.speed) < .005f,
                      "held arrow uses new speed on the very next physics step");
                Keys(keyboard);
                yield return null;
                foreach (var ids in new[] { new[] { "overclock_nerve", "forbidden_growth", "blood_pressure_burst" },
                                            new[] { "blood_pressure_burst", "forbidden_growth", "overclock_nerve" } })
                {
                    inv.ClearAllItems();
                    stats.SetCurrentHealth(2);
                    foreach (string id in ids)
                        Acquire(id);
                    Check(SaveService.TrySaveActiveRun(out var why), "save trio in the biome " + why);
                    SaveService.UseStorageRootForTests(report.saveRoot);
                    Check(SaveService.TryContinue(GameDifficulty.Normal, out why) && SaveService.TryRestorePendingSession(out _, out why),
                          "continue trio in the biome " + why);
                    Check(inv.AcquiredItems.Select(item => item.ItemId).SequenceEqual(ids) && stats.CurrentHealth == 2 &&
                              stats.MaxHealth == 6 && Mathf.Abs(attack.ReadBasicAttackDisplay().RangedInterval - .625f) < .0001f,
                          "restored acquisition order, capacity and 059 +20%");
                    owner.SpawnAt(start);
                    Keys(keyboard);
                    yield return new WaitForSeconds(.2f);
                    Keys(keyboard, Key.RightArrow);
                    yield return new WaitForSeconds(.12f);
                    yield return new WaitForEndOfFrame();
                    float startX = Position().x;
                    double startClock = Time.fixedTimeAsDouble;
                    for (int i = 0; i < 25; i++)
                    {
                        yield return null;
                        yield return new WaitForEndOfFrame();
                    }
                    float seconds = (float)(Time.fixedTimeAsDouble - startClock);
                    float speed = (Position().x - startX) / seconds;
                    report.restoredWalkingSpeeds.Add(speed);
                    Check(Mathf.Abs(seconds - .5f) < .0001f && Mathf.Abs(speed - after.speed) < .003f,
                          "post-continue half-second actual walk with all three items");
                    Keys(keyboard);
                    yield return null;
                }
            }
            finally
            {
                if (follow != null)
                    follow.enabled = true;
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
                Time.fixedDeltaTime = oldFixed;
                Time.captureDeltaTime = oldCapture;
            }
            Reset();
            SceneLoader.Instance.ReturnToHub();
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading)
                yield return null;
        }
    }
}
