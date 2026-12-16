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
    public static class CiliatedSoleFieldChecks
    {
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private const float ExpectedMoveBonus = CiliatedSoleItemChecks.ExpectedMoveBonus;
        private const int WalkingSteps = 88;
        private static FieldReport report;

        [Serializable] private sealed class FieldReport : HubItemReport
        {
            public int width, height;
            public string scene;
            public Vector3 spawn;
            public List<Trial> trials = new List<Trial>();
        }

        [Serializable] private sealed class Trial
        {
            public string name;
            public float dashDistance, firstSecondDistance;
            public int normalSteps, buffedSteps;
            public List<Sample> samples = new List<Sample>();
        }

        [Serializable] private sealed class Sample
        {
            public int frame;
            public string phase;
            public double seconds, buffRemaining;
            public float distance, speed;
        }

        public static void Run()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            report = new FieldReport();
            HubItemPlayMode.Run("soleField", report, Cases, allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var original = InputSystem.settings;
            var settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("111 field input");
            float oldCapture = Time.captureDeltaTime;
            float oldFixed = Time.fixedDeltaTime;
            Time.captureDeltaTime = Time.fixedDeltaTime = .02f;
            try
            {
                var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                    .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
                portal.TryEnterPortal(owner.gameObject);
                while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
                    yield return null;
                while (Time.timeSinceLevelLoad < .75f) yield return null;
                var biome = BiomeManager.Active;
                var entry = owner.transform.position;
                foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
                    spawner.enabled = false;
                foreach (var spawner in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
                    spawner.enabled = false;
                foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
                    hazard.enabled = false;
                foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray())
                    if (enemy != null) enemy.gameObject.SetActive(false);
                var start = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -2, 27);
                report.scene = SceneManager.GetActiveScene().name;
                report.spawn = start;
                report.width = Screen.width;
                report.height = Screen.height;
                owner.SpawnAt(start + Vector3.right * 11.5f);
                var follow = DontStarveCamera.Instance;
                follow.SnapToTarget();
                follow.enabled = false;
                DontStarveCamera.GetActiveCamera().orthographicSize = 8.5f;
                var body = owner.GetComponent<Rigidbody>();
                bool useBody = body != null && owner.GetComponent<CharacterController>() == null;
                Vector3 Position() => useBody ? body.position : owner.transform.position;
                float baseSpeed = owner.MoveSpeed;
                var ui = owner.GetComponent<PlayerItemInventoryUI>();
                for (int i = 0; i < 2; i++)
                {
                    bool held = i == 1;
                    if (held)
                    {
                        var ids = inv.ItemEntries.Select(e => e.ItemId).ToArray();
                        var offers = Enumerable.Range(0, 1000).Select(seed => CampaignRewardRules.ChooseOffers(ids, null, null, seed))
                            .First(row => row.Contains(Sole));
                        Check(ui.RequestReward(offers, _ => { }), "an ordinary reward draw offers 111 in Intestine");
                        yield return null;
                        var buttons = Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>();
                        var button = buttons[offers.IndexOf(Sole)];
                        button.onClick.Invoke();
                        Check(inv.ContainsItem(Sole) && !ui.IsOpen, "select actual 111 reward in Intestine");
                    }
                    owner.SpawnAt(start);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    yield return new WaitForSeconds(.9f);
                    var trial = new Trial { name = held ? "after" : "before" };
                    report.trials.Add(trial);
                    double started = Time.timeAsDouble;
                    string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), trial.name);
                    Directory.CreateDirectory(folder);
                    yield return new WaitForEndOfFrame();
                    Capture(trial, folder, "ready", started, Position().x - start.x, owner.MoveSpeed);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                    yield return null;
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    Check(Get<bool>(owner, "isDashing"), "actual Space input starts dash " + trial.name);
                    while (Get<bool>(owner, "isDashing"))
                    {
                        yield return new WaitForEndOfFrame();
                        Capture(trial, folder, "dash", started, Position().x - start.x, owner.MoveSpeed);
                        yield return null;
                    }
                    var walkStart = Position();
                    trial.dashDistance = walkStart.x - start.x;
                    Check(trial.dashDistance > 1f, "dash covers ground " + trial.name);
                    Equal(baseSpeed + (held ? ExpectedMoveBonus : 0f), owner.MoveSpeed, "walk speed immediately after dash");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
                    float previousX = walkStart.x;
                    for (int frame = 0; frame < WalkingSteps + 25 && trial.normalSteps + trial.buffedSteps < WalkingSteps; frame++)
                    {
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        float x = Position().x;
                        float step = x - previousX;
                        if (step < .0001f) continue;
                        bool buffed = Mathf.Abs(step - (baseSpeed + ExpectedMoveBonus) * Time.fixedDeltaTime) < .002f;
                        Check(buffed ? held : Mathf.Abs(step - baseSpeed * Time.fixedDeltaTime) < .002f,
                            "actual walking step " + trial.name + " " + (trial.normalSteps + trial.buffedSteps + 1));
                        if (buffed) trial.buffedSteps++;
                        else trial.normalSteps++;
                        if (trial.normalSteps + trial.buffedSteps == 50) trial.firstSecondDistance = x - walkStart.x;
                        previousX = x;
                        Capture(trial, folder, buffed ? "buffed walk" : "walk", started, x - start.x, step / Time.fixedDeltaTime);
                    }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    Check(trial.normalSteps + trial.buffedSteps == WalkingSteps && Mathf.Abs(Position().z - walkStart.z) < .005f,
                        WalkingSteps + " actual physics steps along the same flat lane");
                    int buffedInFirstSecond = Math.Min(50, trial.buffedSteps);
                    Check(Mathf.Abs(trial.firstSecondDistance - (baseSpeed + ExpectedMoveBonus * buffedInFirstSecond * Time.fixedDeltaTime)) < .005f,
                        "one second walking distance " + trial.name);
                    Check(!held || trial.buffedSteps >= 47 && trial.buffedSteps <= 50 && trial.normalSteps > 0,
                        "temporary boost expires during actual walking");
                    yield return null;
                }
                Equal(report.trials[0].dashDistance, report.trials[1].dashDistance, "111 preserves actual dash distance");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                Time.captureDeltaTime = oldCapture;
                Time.fixedDeltaTime = oldFixed;
                UnityEngine.Object.Destroy(settings);
            }
        }

        private static void Capture(Trial trial, string folder, string phase, double started, float distance, float speed)
        {
            int frame = trial.samples.Count;
            var state = inv.CaptureSavedItems().FirstOrDefault(item => item.itemId == Sole);
            trial.samples.Add(new Sample
            {
                frame = frame, phase = phase, seconds = Time.timeAsDouble - started, distance = distance,
                speed = speed, buffRemaining = state?.ciliatedSoleBuffRemaining ?? 0
            });
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(folder, frame.ToString("D3") + ".jpg"), image.EncodeToJPG(92)); }
            finally { UnityEngine.Object.Destroy(image); }
        }
    }
}
