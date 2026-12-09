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
    public static class TwinStepChecks
    {
        private const string Twin = PlayerItemIds.TwinStepId;
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private const string Mucus = PlayerItemIds.FrictionMucusId;
        private const string Fiber = PlayerItemIds.AfterimageFiberId;
        private const string Joint = PlayerItemIds.ElasticJointId;
        private const string Pouch = PlayerItemIds.PressurePouchId;
        private const string Pad = PlayerItemIds.LandingPadId;
        private const string Nerve = PlayerItemIds.CornerNerveId;
        private static readonly string[] Combo = { Twin, Sole, Mucus, Fiber, Joint, Pouch, Pad, Nerve };

        private sealed class BlockingSurface : IPlayerWorldSurface
        {
            public float TileSize => 1f;
            public float GetGroundHeight(Vector3 position) => position.y;
            public bool CanMove(Vector3 from, Vector3 to) => false;
        }

        public static void Run() => HubItemPlayMode.Run("twin", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-twinPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -twinPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 118 report.");
            HubItemPlayMode.Run("twinContinue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("twinVisual", new HubItemReport(), Visual, allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Vector3 origin = new Vector3(120, owner.transform.position.y, 120);
            var entry = inv.ItemEntries.Single(item => item.ItemId == Twin);
            Check(inv.ItemEntries.Count == 108, "Hub contains 108 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Twin), "118 uses the original catalog sprite");
            Check(entry.CardDescription.Contains("1.5초 내 1.5m") && entry.CardDescription.Contains("-0.25초")
                && entry.CardDescription.Contains("4초"), "118 card shows window, distance, reduction and rearm");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Twin) == CampaignRewardRole.Utility
                && CampaignRewardRules.ChooseOffers(catalog, null, Twin, 3).Contains(Twin)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Twin }, Twin, 3).Contains(Twin), "118 is a unique utility reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Twin }, _ => { }), "real 118 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Twin) && !inv.TryAcquireItem(Twin, out _), "reward grants one copy");
            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                yield return new WaitForSeconds(.7f);
                CheckBoundaries(owner);
                yield return StartDash(keys, origin);
                Check(owner.BeginBossDisplacement(), "forced movement interrupts ordinary dash");
                owner.EndBossDisplacement();
                yield return Hold(keys, Key.RightArrow, .22f);
                Check(Remaining() == 0, "interrupted dash opens no distance window");
                yield return Rest(keys);

                yield return StartDash(keys, origin);
                float started = DashStart;
                Check(Remaining() == 0, "dash start spends no 118 cooldown");
                yield return FinishDash();
                Check(Remaining() == 0, "dash distance earns no 118 credit");
                Check(owner.TryMoveByWorld(Vector3.back * 1.75f), "controlled external movement displaces 1.75m");
                var surface = PlayerWorldBindings.ResolveSurface;
                try
                {
                    var blocker = new BlockingSurface();
                    PlayerWorldBindings.ResolveSurface = () => blocker;
                    yield return Hold(keys, Key.RightArrow, .10f);
                }
                finally { PlayerWorldBindings.ResolveSurface = surface; }
                Check(Remaining() == 0 && DashStart == started, "knockback and blocked input do not count toward 1.5m");
                yield return Hold(keys, Key.RightArrow, .075f);
                Check(Remaining() == 0, "short actual walk is insufficient");
                yield return WalkUntilTrigger(keys, Key.LeftArrow);
                Equal(.25f, started - DashStart, "walking back counts path length and removes 0.25s");
                Check(Remaining() > 3.9, "first qualifying walk starts the 4s cooldown");
                double ready = Time.timeAsDouble + Remaining();
                double originalReady = started + Get<float>(owner, "dashCooldown");
                while (Time.timeAsDouble < originalReady - .13) yield return null;
                Keys(keys, Key.Space);
                yield return null;
                Check(IsDashing && Time.timeAsDouble < originalReady, "real second dash starts before the unmodified deadline");
                Keys(keys);
                yield return FinishDash();
                float secondStart = DashStart;
                yield return Hold(keys, Key.RightArrow, .24f);
                Check(secondStart == DashStart && Math.Abs(ready - Time.timeAsDouble - Remaining()) < .04,
                    "another dash and qualifying walk cannot refresh the internal cooldown");
                yield return Rest(keys);

                Reset(Twin);
                yield return StartDash(keys, origin);
                yield return FinishDash();
                yield return Hold(keys, Key.RightArrow, .075f);
                Check(Remaining() == 0 && SaveService.TrySaveActiveRun(out _), "save during a partially walked dash window");
                Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                    "restore the partial-window slot");
                yield return Hold(keys, Key.RightArrow, .23f);
                Check(Remaining() == 0, "restoring a slot discards the old dash attribution");
                yield return Rest(keys);

                foreach (var order in new[] { Combo, Combo.Reverse().ToArray() })
                {
                    Reset(order);
                    owner.SpawnAt(origin);
                    Physics.SyncTransforms();
                    float half = owner.HitCollider.bounds.extents.z;
                    Wall(new Vector3(origin.x, owner.HitCollider.bounds.min.y + .75f, origin.z + half + .5f),
                        new Vector3(32, 2, .2f));
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
                    var slowTarget = Enemy(origin + Vector3.back * 1.7f);
                    Vector3 pushPoint = origin + Vector3.right * 3.05f + Vector3.back * .57f;
                    var pushed = Enemy(pushPoint);
                    yield return StartDash(keys, origin);
                    started = DashStart;
                    Equal(7.5f, slowTarget.Stats.MoveSpeed, "112 still slows at dash start in " + string.Join("/", order));
                    yield return FinishDash();
                    Check((pushed.GetComponent<Rigidbody>().position - pushPoint).sqrMagnitude > .29f,
                        "115 still pushes at the same dash completion");
                    yield return WalkUntilTrigger(keys, Key.RightArrow);
                    Equal(.25f, started - DashStart, "118 still shortens dash with its movement items");
                    Equal(13.35f, owner.MoveSpeed, "111 and wall walking 117 still stack and contribute distance");
                    Inflict(pushed, 20);
                    yield return new WaitForSeconds(.19f);
                    Equal(968, pushed.Stats.CurrentHealth, "113 still echoes the first Q/W damage");
                    yield return Hold(keys, Key.RightArrow, .31f);
                    yield return Hold(keys, Key.LeftArrow, .07f);
                    Equal(13.9f, owner.MoveSpeed, "114 still activates on reversal after continuous walking");
                    Check(inv.CaptureSavedItems().Single(x => x.itemId == Pad).landingPadGuardRemaining == 0,
                        "ordinary dashing and walking do not arm 116");
                    Equal(.25f, started - DashStart, "later steps of the same dash do not shorten it again");
                    yield return Rest(keys);
                }

                double saved = Remaining();
                Check(saved > 3 && SaveService.TrySaveActiveRun(out _), "save an active 118 internal cooldown");
                var panel = owner.GetComponent<PlayerItemTestPanel>();
                Call(panel, "ShowPanel");
                Get<InputField>(panel, "searchField").text = Twin;
                Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                Call(panel, "HidePanel");
                Check(!inv.ContainsItem(Twin) && Combo.Skip(1).All(inv.ContainsItem), "F8 removes only 118");
                yield return StartDash(keys, origin);
                started = DashStart;
                yield return FinishDash();
                yield return Hold(keys, Key.RightArrow, .24f);
                Equal(started, DashStart, "dash after F8 removal retains its original cooldown");
                yield return Rest(keys);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                    "restore the active cooldown Normal slot");
                Check(inv.ContainsItem(Twin) && Math.Abs(saved - Remaining()) < .04, "slot restores 118 and its remaining internal cooldown");
            }
            finally { ReleaseKeyboard(keys, original, settings); }
        }

        private static void CheckBoundaries(PlayerController owner)
        {
            var type = typeof(PlayerController).Assembly.GetType("Necrocis.TwinStepRuntime", true);
            float start = Time.time;
            float cooldown = Get<float>(owner, "dashCooldown");
            Set(owner, "lastDashTime", start);
            double now = Time.timeAsDouble;
            object test = Activator.CreateInstance(type, true);
            Call(test, "CompleteDash", now);
            Check(!(bool)Call(test, "ObserveWalk", owner, 1.49f, now + 1.48), "1.49m is below the threshold");
            Check((bool)Call(test, "ObserveWalk", owner, .01f, now + 1.5), "1.50m at the 1.50s boundary qualifies");
            Check(!(bool)Call(test, "ObserveWalk", owner, 1.5f, now + 1.5), "a qualifying dash is consumed once");
            test = Activator.CreateInstance(type, true);
            Call(test, "CompleteDash", now);
            Check(!(bool)Call(test, "ObserveWalk", owner, 1.5f, now + 1.501), "walk after 1.5s does not qualify");
            Set(owner, "lastDashTime", start - cooldown + .1f);
            test = Activator.CreateInstance(type, true);
            Call(test, "CompleteDash", now);
            Check((bool)Call(test, "ObserveWalk", owner, 1.5f, now), "a remaining 0.1s can still be shortened");
            Equal(start, DashStart + cooldown, "remaining dash cooldown is clamped to zero");
            Set(owner, "lastDashTime", start - cooldown - .1f);
            test = Activator.CreateInstance(type, true);
            Call(test, "CompleteDash", now);
            Check(!(bool)Call(test, "ObserveWalk", owner, 1.5f, now), "an already-ready dash does not consume the item");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(Combo.All(inv.ContainsItem), "fresh MainMenu Continue restores all eight movement items");
            double remaining = Remaining();
            Check(remaining > 0 && remaining < 4, $"fresh process restores the remaining cooldown ({remaining:F3}s)");
            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                Vector3 origin = new Vector3(120, owner.transform.position.y, 120);
                yield return new WaitForSeconds((float)remaining + .08f);
                yield return StartDash(keys, origin);
                float start = DashStart;
                yield return FinishDash();
                yield return WalkUntilTrigger(keys, Key.RightArrow);
                Equal(.25f, start - DashStart, "fresh-process 118 shortens the next ordinary dash");
            }
            finally { ReleaseKeyboard(keys, original, settings); }
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            Reset(Twin);
            SceneLoader.Instance.LoadBiome(BiomeType.Intestine);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(.85f);
            var map = BiomeManager.Active;
            var spawn = owner.transform.position;
            var origin = FindFlatFieldLane(map, spawn, spawn.y - map.GetGroundHeight(spawn), -3, 14);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(origin + Vector3.right * 4.8f);
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 6f;
            owner.SpawnAt(origin);
            owner.FaceDirection(PlayerController.Direction.Right);
            Set(owner, "lastDashTime", float.NegativeInfinity);
            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                var frames = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(frames);
                bool launched = false, shortened = false, secondPressed = false, earlyDash = false;
                float start = 0f, baseCooldown = Get<float>(owner, "dashCooldown");
                for (int frame = 0; frame < 67; frame++)
                {
                    if (frame == 7) Keys(keys, Key.Space);
                    else if (shortened && !secondPressed && Time.time >= DashStart + baseCooldown + .02f)
                    {
                        Keys(keys, Key.RightArrow, Key.Space);
                        secondPressed = true;
                    }
                    else Keys(keys, launched && !secondPressed && !IsDashing ? new[] { Key.RightArrow } : Array.Empty<Key>());
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (!launched && IsDashing) { launched = true; start = DashStart; }
                    if (!shortened && Remaining() > 0)
                    {
                        Equal(.25f, start - DashStart, "native field walking reduces the dash timer by 0.25s");
                        shortened = true;
                    }
                    if (secondPressed && IsDashing && !earlyDash)
                    {
                        Check(Time.time < start + baseCooldown, "native second dash starts before the original deadline");
                        earlyDash = true;
                    }
                    if (frame % 2 != 0) continue;
                    var screen = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(frames, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                    finally { UnityEngine.Object.Destroy(screen); }
                }
                Check(launched && shortened && earlyDash, "field capture includes first dash, walking proc and early second dash");
            }
            finally { ReleaseKeyboard(keys, original, settings); }
        }

        private static bool IsDashing => Get<bool>(player, "isDashing");
        private static float DashStart => Get<float>(player, "lastDashTime");
        private static double Remaining() => inv.CaptureSavedItems().Single(x => x.itemId == Twin).twinStepCooldownRemaining;
        private static IEnumerator StartDash(Keyboard keys, Vector3 origin)
        {
            player.SpawnAt(origin);
            player.FaceDirection(PlayerController.Direction.Right);
            Set(player, "lastDashTime", float.NegativeInfinity);
            yield return null;
            Keys(keys, Key.Space);
            yield return null;
            Keys(keys);
            Check(IsDashing, "Space starts a native dash");
        }
        private static IEnumerator FinishDash()
        {
            double deadline = Time.timeAsDouble + .65;
            while (IsDashing && Time.timeAsDouble < deadline) yield return null;
            Check(!IsDashing, "native dash completes");
        }
        private static IEnumerator WalkUntilTrigger(Keyboard keys, Key key)
        {
            Keys(keys, key);
            double deadline = Time.timeAsDouble + .4;
            while (Remaining() == 0 && Time.timeAsDouble < deadline) yield return null;
            Check(Remaining() > 0, "native walking reaches the 1.5m trigger");
        }
        private static IEnumerator Hold(Keyboard keys, Key key, float time)
        {
            Keys(keys, key);
            yield return new WaitForSeconds(time);
        }
        private static IEnumerator Rest(Keyboard keys)
        {
            Keys(keys);
            yield return new WaitForSeconds(.055f);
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
            return InputSystem.AddDevice<Keyboard>("118 walking checks");
        }
        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings original, InputSettings settings)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
}
