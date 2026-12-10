using System;
using System.Collections;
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
    public static class ElasticJointChecks
    {
        private const string Joint = PlayerItemIds.ElasticJointId;
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private const string Mucus = PlayerItemIds.FrictionMucusId;
        private const string Fiber = PlayerItemIds.AfterimageFiberId;

        private sealed class BlockingSurface : IPlayerWorldSurface
        {
            public float TileSize => 1f;
            public float GetGroundHeight(Vector3 position) => position.y;
            public bool CanMove(Vector3 from, Vector3 to) => false;
        }

        public static void Run() => HubItemPlayMode.Run("joint", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-jointPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -jointPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 114 report.");
            HubItemPlayMode.Run("jointContinue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("jointVisual", new HubItemReport(), Visual, allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Vector3 origin = owner.transform.position;
            var entry = inv.ItemEntries.Single(item => item.ItemId == Joint);
            Check(inv.ItemEntries.Count == 105, "Hub contains 105 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Joint), "114 uses the original catalog sprite");
            Check(entry.CardDescription.Contains("100°") && entry.CardDescription.Contains("+2"), "114 card matches the trigger and bonus");
            var items = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Joint) == CampaignRewardRole.Utility
                && CampaignRewardRules.ChooseOffers(items, null, Joint, 7).Contains(Joint)
                && !CampaignRewardRules.ChooseOffers(items, new[] { Joint }, Joint, 7).Contains(Joint),
                "114 is a unique utility reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Joint }, _ => { }), "real reward card opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Joint) && !inv.TryAcquireItem(Joint, out _), "reward grants one copy");
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                yield return new WaitForSeconds(.7f);
                CheckBoundaries();
                owner.SpawnAt(origin);
                float baseSpeed = owner.MoveSpeed;
                yield return Hold(keyboard, Key.RightArrow, .08f);
                yield return Hold(keyboard, Key.LeftArrow, .10f);
                Equal(baseSpeed + 2f, owner.MoveSpeed, "turn after a short walk immediately triggers");
                Reset(Joint);
                yield return Rest(keyboard);

                yield return Hold(keyboard, Key.RightArrow, .57f);
                yield return Hold(keyboard, Key.UpArrow, .08f);
                Check(State().elasticJointCooldownRemaining == 0, "90-degree turn does not trigger");
                Keys(keyboard, Key.DownArrow, Key.LeftArrow);
                double limit = Time.timeAsDouble + .16;
                while (State().elasticJointCooldownRemaining == 0 && Time.timeAsDouble < limit) yield return null;
                Equal(baseSpeed + 2f, owner.MoveSpeed, "native 135-degree turn adds 2");
                var started = State();
                Check(started.elasticJointBuffRemaining > .96 && started.elasticJointBuffRemaining <= 1.02
                    && started.elasticJointCooldownRemaining > 2.46, "trigger starts 1s duration and 2.5s cooldown");
                Vector3 before = owner.transform.position;
                double time = Time.fixedTimeAsDouble;
                for (int i = 0; i < 8; i++) yield return new WaitForFixedUpdate();
                Vector3 moved = owner.transform.position - before;
                moved.y = 0;
                Check(Mathf.Abs(moved.magnitude / (float)(Time.fixedTimeAsDouble - time) - (baseSpeed + 2f)) < .07f,
                    "actual motor displacement uses the boosted walking speed");
                yield return Hold(keyboard, Key.RightArrow, .1f);
                Check(State().elasticJointCooldownRemaining < started.elasticJointCooldownRemaining - .15,
                    "reversing during cooldown does not refresh it");
                yield return new WaitForSeconds(.83f);
                Equal(baseSpeed, owner.MoveSpeed, "speed returns to base at expiry");

                Reset(Joint);
                yield return Rest(keyboard);
                owner.SpawnAt(origin);
                yield return Hold(keyboard, Key.RightArrow, .55f);
                yield return Rest(keyboard);
                yield return Hold(keyboard, Key.LeftArrow, .09f);
                Check(State().elasticJointCooldownRemaining == 0, "stopping resets the walking streak");
                yield return Rest(keyboard);
                var originalSurface = PlayerWorldBindings.ResolveSurface;
                try
                {
                    var wall = new BlockingSurface();
                    PlayerWorldBindings.ResolveSurface = () => wall;
                    yield return Hold(keyboard, Key.RightArrow, .6f);
                    yield return Rest(keyboard);
                }
                finally { PlayerWorldBindings.ResolveSurface = originalSurface; }
                yield return Hold(keyboard, Key.LeftArrow, .09f);
                Check(State().elasticJointCooldownRemaining == 0, "movement rejected by terrain earns no charge");

                foreach (var order in new[] { new[] { Joint, Sole, Mucus, Fiber }, new[] { Fiber, Mucus, Sole, Joint } })
                {
                    Reset(order);
                    yield return Rest(keyboard);
                    owner.SpawnAt(origin);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
                    yield return Hold(keyboard, Key.RightArrow, .57f);
                    yield return Dash(keyboard);
                    yield return Hold(keyboard, Key.LeftArrow, .08f);
                    Check(State().elasticJointCooldownRemaining == 0, "ordinary dash breaks the walking streak in " + string.Join("/", order));
                    yield return Rest(keyboard);
                    yield return new WaitForSeconds(2.1f);
                    owner.SpawnAt(origin);
                    yield return Turn(keyboard);
                    Equal(baseSpeed + 2f, owner.MoveSpeed, "114 triggers before the combination dash");
                    var slowed = Enemy(owner.transform.position + Vector3.forward * 2f);
                    yield return Dash(keyboard);
                    Equal(baseSpeed + 5f, owner.MoveSpeed, "111 and 114 walking bonuses add");
                    Equal(7.5f, slowed.Stats.MoveSpeed, "112 still slows a nearby enemy");
                    var target = Enemy(owner.transform.position + Vector3.forward * 3f);
                    Inflict(target, 20);
                    yield return new WaitForSeconds(.16f);
                    Equal(970, target.Stats.CurrentHealth, "113 adds 50% attack power damage alongside 114");
                }

                Reset(Joint, Sole, Mucus, Fiber);
                yield return Rest(keyboard);
                owner.SpawnAt(origin);
                yield return Turn(keyboard);
                var saved = State();
                Check(saved.elasticJointBuffRemaining > .58 && SaveService.TrySaveActiveRun(out _), "save 114 while the buff is active");
                var panel = owner.GetComponent<PlayerItemTestPanel>();
                Call(panel, "ShowPanel");
                Get<InputField>(panel, "searchField").text = "elastic_joint";
                Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                Call(panel, "HidePanel");
                Check(!inv.ContainsItem(Joint) && inv.ContainsItem(Sole) && inv.ContainsItem(Mucus) && inv.ContainsItem(Fiber),
                    "F8 removes only 114");
                Equal(baseSpeed, owner.MoveSpeed, "removal immediately clears the bonus");
                Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                    "same-process restore opens the real Normal slot");
                var restored = State();
                Check(Math.Abs(restored.elasticJointBuffRemaining - saved.elasticJointBuffRemaining) < .04
                    && Math.Abs(restored.elasticJointCooldownRemaining - saved.elasticJointCooldownRemaining) < .04,
                    "save restores both remaining timers");
                Equal(baseSpeed + 2f, owner.MoveSpeed, "same-process restore reapplies active bonus");
                Keys(keyboard);
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static void CheckBoundaries()
        {
            var type = typeof(PlayerController).Assembly.GetType("Necrocis.ElasticJointRuntime", true);
            foreach (var sample in new (int steps, float angle, bool expected)[] { (0, 180f, false), (1, 99.9f, false), (1, 100f, true) })
            {
                object runtime = Activator.CreateInstance(type, true);
                for (int i = 0; i < sample.steps; i++) Call(runtime, "ObserveStep", Vector3.right, .02 * i);
                var direction = Quaternion.Euler(0, sample.angle, 0) * Vector3.right;
                bool triggered = (bool)Call(runtime, "ObserveStep", direction, .02 * sample.steps);
                Check(triggered == sample.expected, $"{sample.steps} preceding steps and a {sample.angle:F1} degree turn");
            }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(new[] { Joint, Sole, Mucus, Fiber }.All(inv.ContainsItem), "fresh MainMenu Continue restores all four movement items");
            double remaining = State().elasticJointCooldownRemaining;
            Check(remaining > 0 && remaining < 2.5, $"fresh process restores the active cooldown ({remaining:F3}s)");
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                float baseSpeed = owner.MoveSpeed - (State().elasticJointBuffRemaining > 0 ? 2f : 0);
                yield return new WaitForSeconds((float)remaining + .1f);
                yield return Turn(keyboard);
                Equal(baseSpeed + 2f, owner.MoveSpeed, "114 can trigger again after continuing");
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            Reset(Joint);
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(.75f);
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var origin = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -6, 10);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(origin + Vector3.right * 2.5f);
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 5.5f;
            owner.SpawnAt(origin);
            float baseSpeed = owner.MoveSpeed;
            bool observed = false;
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                var frames = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(frames);
                for (int frame = 0; frame < 88; frame++)
                {
                    if (frame == 4) Keys(keyboard, Key.RightArrow);
                    if (frame == 12) Keys(keyboard, Key.LeftArrow);
                    if (frame == 30) Keys(keyboard);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (frame >= 12 && !observed && State().elasticJointBuffRemaining > 0)
                    {
                        Equal(baseSpeed + 2f, owner.MoveSpeed, "real direction reversal grants +2 on Intestine terrain");
                        observed = true;
                    }
                    if (frame % 2 != 0) continue;
                    var screen = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(frames, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                    finally { UnityEngine.Object.Destroy(screen); }
                }
                Check(observed && State().elasticJointCooldownRemaining > 0, "field captured the direction reversal and buff");
                Equal(baseSpeed, owner.MoveSpeed, "field buff expires after the turn");
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static SavedItemStateData State() => inv.CaptureSavedItems().Single(item => item.itemId == Joint);
        private static IEnumerator Turn(Keyboard keys)
        {
            yield return Hold(keys, Key.RightArrow, .57f);
            yield return Hold(keys, Key.LeftArrow, .07f);
        }
        private static IEnumerator Hold(Keyboard keys, Key key, float time)
        {
            Keys(keys, key);
            yield return new WaitForSeconds(time);
        }
        private static IEnumerator Rest(Keyboard keys)
        {
            Keys(keys);
            yield return new WaitForSeconds(.07f);
        }
        private static IEnumerator Dash(Keyboard keys)
        {
            player.FaceDirection(PlayerController.Direction.Right);
            Set(player, "lastDashTime", float.NegativeInfinity);
            Keys(keys, Key.Space);
            yield return null;
            Check(Get<bool>(player, "isDashing"), "Space starts an ordinary dash");
            Keys(keys);
            while (Get<bool>(player, "isDashing")) yield return null;
        }
        private static IEnumerator Drive(IEnumerator scenario)
        {
            using var iterator = (IDisposable)scenario;
            while (scenario.MoveNext())
            {
                if (scenario.Current is IEnumerator child)
                {
                    var steps = Drive(child);
                    using var frames = (IDisposable)steps;
                    while (steps.MoveNext()) yield return steps.Current;
                }
                else yield return scenario.Current;
            }
        }
        private static void Keys(Keyboard keyboard, params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        private static Keyboard AddKeyboard(out InputSettings original, out InputSettings settings)
        {
            original = InputSystem.settings;
            settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            return InputSystem.AddDevice<Keyboard>("114 walking checks");
        }
        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings original, InputSettings settings)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
}
