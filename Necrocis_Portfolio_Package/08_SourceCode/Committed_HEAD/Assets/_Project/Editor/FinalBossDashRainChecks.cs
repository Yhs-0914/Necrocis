using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using ProceduralMap;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NecrocisEditor
{
    public static class FinalBossDashRainChecks
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string ScenePath = "Assets/_Project/Scenes/FinalBoss.unity";
        private const string DamageProbePrefix = "[DashRainDamageRequest] ";
        private static readonly Vector3 Direction = Vector3.right;
        private static readonly Vector3 Lateral = Vector3.back;
        private static readonly List<string> damageRequests = new List<string>();
        private static readonly Stack<IEnumerator> scenario = new Stack<IEnumerator>();
        private static bool passed, baseline, requireProbe, demo, previousOptionsEnabled;
        private static EnterPlayModeOptions previousOptions;
        private static float previousCaptureDelta, previousTimeScale;
        private static double deadline;
        private static int lastFrame, completedCases;

        private sealed class Trial
        {
            internal readonly string Name;
            internal readonly Vector3 Origin;
            internal bool Finished;
            internal Exception Error;
            internal Trial(string name, Vector3 origin) { Name = name; Origin = origin; }
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run this entry point in batch mode.");
            string[] args = Environment.GetCommandLineArgs();
            Begin(args.Contains("-dashRainBaseline"), args.Contains("-dashRainRequireProbe"), false);
        }

        [MenuItem("Necrocis/Tests/Final Boss/DashRain 1.7 Demo")]
        private static void RunDemo()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            int mode = EditorUtility.DisplayDialogComplex("DashRain demo",
                "Use a disposable project copy. The demo places the player 1.7 units from the center line and uses isolated test saves.",
                "After fix", "Cancel", "Before fix");
            if (mode != 1 && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Begin(mode == 2, false, true);
        }

        private static void Begin(bool useBaseline, bool mustObserveRequests, bool showDemo)
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Start in Edit Mode.");
            baseline = useBaseline;
            requireProbe = mustObserveRequests;
            demo = showDemo;
            passed = false;
            lastFrame = -1;
            previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            previousOptions = EditorSettings.enterPlayModeOptions;
            previousCaptureDelta = Time.captureDeltaTime;
            previousTimeScale = Time.timeScale;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            GameplayFocusOwner.TestFocusOverride = true;
            SaveService.UseStorageRootForTests(Path.GetFullPath("tmp/dashrain-saves-" + Guid.NewGuid().ToString("N")));
            SessionRuntimeBindings.Register();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scenario.Push(RunCases());
            completedCases = 0;
            deadline = EditorApplication.timeSinceStartup + 300d;
            Application.logMessageReceived += OnLog;
            EditorApplication.playModeStateChanged += OnPlayMode;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                Check(EditorApplication.timeSinceStartup < deadline, "DashRain checks timed out.");
                if (lastFrame == Time.frameCount || Time.frameCount < 3) return;
                lastFrame = Time.frameCount;
                while (scenario.Count > 0)
                {
                    IEnumerator current = scenario.Peek();
                    if (!current.MoveNext())
                    {
                        (scenario.Pop() as IDisposable)?.Dispose();
                        continue;
                    }
                    if (current.Current is IEnumerator nested) scenario.Push(nested);
                    else return;
                }
                Check(completedCases == (demo ? 1 : 13), "Every scheduled case must finish.");
                passed = true;
                Debug.Log("[DashRainChecks] PASS " + (demo ? "demo" : baseline ? "baseline" : "regression") + $" cases={completedCases}");
            }
            catch (Exception exception) { Debug.LogException(exception); }
            EditorApplication.update -= Tick;
            EditorApplication.isPlaying = false;
        }

        private static IEnumerator RunCases()
        {
            InputManager.Instance.Focus.SetNativeFocused(true);
            InputManager.ResetSessionClock();
            Time.timeScale = 1f;
            Time.captureFramerate = 60;
            EditorSceneManager.LoadSceneInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var arena = FinalBossArena.Instance;
            var map = arena.GetComponent<MapGenerator>();
            while (!map.IsReady || PlayerController.Instance == null) yield return null;
            var player = PlayerController.Instance;
            var health = player.GetComponent<Health>();
            var phaseOne = arena.GetComponent<FinalBossPhaseOneController>();
            Vector3 entry = arena.UVToWorld(new Vector2(.5f, .33f));
            Place(player, map, entry);
            while (!phaseOne.IsEncounterStarted) yield return null;
            phaseOne.DestroyAllPillarsForTest();
            while (phaseOne.CurrentPhase != 2) yield return null;
            var phaseTwo = arena.GetComponent<FinalBossPhaseTwoController>();
            float threshold = arena.Balance.phaseTwo.phaseThreeHealthRatio;
            phaseTwo.BossDamageTarget.TakeDamage(phaseTwo.MaxHealth * (1f - threshold + .01f));
            Check(phaseTwo.CurrentPhase == 3, "Damage transitions the real boss into phase III.");
            var boss = phaseTwo.PhaseThree;
            while (boss.IsDetaching) yield return null;
            Check(boss.IsActive && boss.HasMobileAppearance, "Phase III finished detaching.");
            boss.StopAllCoroutines();
            SetField(boss, "attacking", true);
            var root = GetField<Transform>(boss, "mobileRoot");
            var effects = GetField<Transform>(boss, "effectRoot");
            Vector3 origin = FindOpenRunway(arena, map, GetField<Vector2>(boss, "footprint"));
            Debug.Log($"[DashRainChecks] Phase III ready origin={origin.ToString("F4")}");

            if (demo)
            {
                yield return RunTrial("side-1.7", boss, root, effects, player, health, map, origin, 6f, 1.7f, 60, baseline ? 1 : 0);
                yield break;
            }
            yield return RunTrial("side-1.5", boss, root, effects, player, health, map, origin, 6f, 1.5f, 120, 1);
            yield return RunTrial("side-1.6", boss, root, effects, player, health, map, origin, 6f, 1.6f, 60, 1);
            yield return RunTrial("side-1.7", boss, root, effects, player, health, map, origin, 6f, 1.7f, 60, baseline ? 1 : 0);
            yield return RunTrial("side-1.9", boss, root, effects, player, health, map, origin, 6f, 1.9f, 60, 0);
            yield return RunTrial("before-start", boss, root, effects, player, health, map, origin, -1f, 0f, 60, baseline ? 1 : 0);
            yield return RunTrial("inside-end", boss, root, effects, player, health, map, origin, 11.9f, 0f, 23, 1);
            yield return RunTrial("beyond-end", boss, root, effects, player, health, map, origin, 13f, 0f, 23, baseline ? 1 : 0);
            yield return RunTrial("leave-mid-dash", boss, root, effects, player, health, map, origin, 6f, 0f, 60, 0);
            yield return RunTrial("pause-after-hit", boss, root, effects, player, health, map, origin, 2f, 0f, 60, 1);
            yield return RunTrial("stay-in-path", boss, root, effects, player, health, map, origin, 5f, 0f, 120, 1);
            yield return RunTrial("invincible", boss, root, effects, player, health, map, origin, 6f, 0f, 60, 1);
            Vector2Int wallCell = map.WorldToCell(origin + Direction * 8f);
            var wall = new RectInt(wallCell.x, wallCell.y - 2, 1, 5);
            map.SetAuthoredAreaBlocked(wall, true);
            try
            {
                yield return RunTrial("wall", boss, root, effects, player, health, map, origin, 6.1f, 0f, 60, baseline ? 1 : 0);
            }
            finally { map.SetAuthoredAreaBlocked(wall, false); }
            yield return RunTrial("grabthrow", boss, root, effects, player, health, map, origin, 5f, 0f, 60, 1);
        }

        private static IEnumerator RunTrial(string name, FinalBossPhaseThreeController boss, Transform root, Transform effects,
            PlayerController player, Health health, MapGenerator map, Vector3 origin, float forward, float lateral, int fps, int expectedRequests)
        {
            foreach (Transform child in effects) UnityEngine.Object.Destroy(child.gameObject);
            yield return null;
            Time.captureFramerate = fps;
            health.ResetHealth();
            float startingHp = player.CurrentHealth;
            root.position = origin;
            Place(player, map, origin + Direction * 8f);
            damageRequests.Clear();
            bool grab = name == "grabthrow";
            var trial = new Trial(name, origin);
            var pattern = (IEnumerator)typeof(FinalBossPhaseThreeController)
                .GetMethod(grab ? "GrabThrow" : "DashRain", PrivateInstance).Invoke(boss, null);
            boss.StartCoroutine(Observe(pattern, trial, boss, player));

            var warning = effects.Find("FinalBoss_WarningArea");
            Check(warning != null, name + " creates real rectangular warning.");
            if (!grab)
                Check(Mathf.Abs(warning.localScale.x - 3.2f) < .001f && Mathf.Abs(warning.localScale.z - 12f) < .001f,
                    name + " keeps the warning width and length.");
            Vector3 target = origin + Direction * forward + Lateral * lateral;
            Place(player, map, target);
            if (name == "invincible") health.GrantTemporaryInvincibility(3f);
            bool acted = false, earlyRain = false, grabbed = false;
            float pauseStart = 0f, pauseEnd = 0f;
            while (!trial.Finished && (grab || effects.Find("FinalBoss_WarningCircle") == null))
            {
                float progress = Vector3.Dot(root.position - origin, Direction);
                grabbed |= player.IsBossDisplaced;
                if (!acted && name == "leave-mid-dash" && progress >= 2f)
                {
                    Place(player, map, target + Lateral * 1.9f);
                    acted = true;
                }
                if (!acted && name == "pause-after-hit" && progress >= 3f)
                {
                    acted = true;
                    pauseStart = progress;
                    Time.timeScale = 0f;
                    for (int frame = 0; frame < 8; frame++) yield return null;
                    pauseEnd = Vector3.Dot(root.position - origin, Direction);
                    earlyRain = effects.Find("FinalBoss_WarningCircle") != null;
                    Time.timeScale = 1f;
                }
                yield return null;
            }
            if (trial.Error != null) throw trial.Error;
            float distance = Vector3.Dot(root.position - origin, Direction);
            float directHp = player.CurrentHealth;
            string effect = grab ? "phase3/grab" : "phase3/dash";
            int directRequests = CountRequests(effect);
            bool rainScheduled = effects.Find("FinalBoss_WarningCircle") != null;
            while (!trial.Finished) yield return null;
            if (trial.Error != null) throw trial.Error;
            int rainRequests = CountRequests("phase3/falling-cell");
            Debug.Log(FormattableString.Invariant(
                $"[DashRainCase] {name} fps={fps} s={forward:F3} w={lateral:F3} distance={distance:F5} hp={startingHp:F2}->{directHp:F2}->{player.CurrentHealth:F2} directRequests={directRequests} fallingRequests={rainRequests} pause={pauseStart:F5}/{pauseEnd:F5} earlyRain={earlyRain} grabbed={grabbed}"));

            if (requireProbe) Check(directRequests == expectedRequests, name + " direct request count.");
            float expectedHp = startingHp - (name == "invincible" ? 0f : 2f * expectedRequests);
            Check(Mathf.Approximately(expectedHp, directHp), name + " direct HP change.");
            if (grab)
            {
                Check(grabbed && !player.IsBossDisplaced, "GrabThrow grabs and releases the player.");
                completedCases++;
                yield break;
            }
            Check(rainScheduled && (!requireProbe || rainRequests > 0) && player.CurrentHealth < directHp,
                name + " runs the separate falling-cell attack.");
            if (name == "wall")
                Check(distance > 3f && distance < 6.1f, "Real map wall stops the boss before the test point.");
            else if (name == "pause-after-hit")
                Check(acted && Mathf.Approximately(pauseStart, pauseEnd) && earlyRain == baseline
                    && (baseline ? distance < 11f : Mathf.Abs(distance - 12f) < .001f), "Pause behavior matches this version.");
            else if (baseline && fps == 23)
                Check(distance > 12.05f, name + " reproduces overshoot.");
            else if (!baseline)
                Check(Mathf.Abs(distance - 12f) < .001f, name + " terminates at maximum distance.");
            if (name == "leave-mid-dash") Check(acted, "Player moved out before the boss reached the test position.");
            completedCases++;
        }

        private static IEnumerator Observe(IEnumerator pattern, Trial trial, FinalBossPhaseThreeController boss, PlayerController player)
        {
            Vector3 previous = trial.Origin;
            while (true)
            {
                bool more;
                try { more = pattern.MoveNext(); }
                catch (Exception exception) { trial.Error = exception; break; }
                Vector3 position = boss.Position;
                if (position != previous)
                {
                    Debug.Log(FormattableString.Invariant(
                        $"[DashRainStep] {trial.Name} frame={Time.frameCount} dt={Time.deltaTime:F6} from={previous.ToString("F5")} to={position.ToString("F5")} player={player.transform.position.ToString("F5")} hp={player.CurrentHealth:F2}"));
                    previous = position;
                }
                if (!more) break;
                yield return pattern.Current;
            }
            (pattern as IDisposable)?.Dispose();
            trial.Finished = true;
        }

        private static Vector3 FindOpenRunway(FinalBossArena arena, MapGenerator map, Vector2 footprint)
        {
            RectInt room = arena.RoomArea;
            for (int z = room.y + 10; z < room.yMax - 8; z++)
            for (int x = room.x + 6; x < room.xMax - 16; x++)
            {
                Vector3 position = map.GetCellCenterWorld(x, z);
                if (arena.IsWalkable(position, footprint) && arena.CanTraverse(position, position + Direction * 14f, footprint))
                    return position;
            }
            throw new InvalidOperationException("Could not find a 14-unit open runway in FinalBoss.");
        }

        private static void Place(PlayerController player, MapGenerator map, Vector3 point)
        {
            Vector2Int cell = map.WorldToCell(point);
            point.y = map.GetCellCenterWorld(cell.x, cell.y).y;
            player.SpawnAt(point);
        }

        private static T GetField<T>(object owner, string name) => (T)owner.GetType().GetField(name, PrivateInstance).GetValue(owner);
        private static void SetField(object owner, string name, object value) => owner.GetType().GetField(name, PrivateInstance).SetValue(owner, value);
        private static int CountRequests(string effect) => damageRequests.Count(message => message.StartsWith(effect + " ", StringComparison.Ordinal));

        private static void OnLog(string message, string stack, LogType type)
        {
            if (message.StartsWith(DamageProbePrefix, StringComparison.Ordinal))
                damageRequests.Add(message.Substring(DamageProbePrefix.Length));
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayMode;
            Application.logMessageReceived -= OnLog;
            while (scenario.Count > 0) (scenario.Pop() as IDisposable)?.Dispose();
            Time.captureDeltaTime = previousCaptureDelta;
            Time.timeScale = previousTimeScale;
            GameplayFocusOwner.TestFocusOverride = null;
            SaveService.ResetStaticStateForTests();
            EditorSettings.enterPlayModeOptions = previousOptions;
            EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled;
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        private static void Check(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException(reason);
        }
    }
}
