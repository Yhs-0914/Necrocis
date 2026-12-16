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
    public static class FrictionMucusChecks
    {
        private const string Mucus = PlayerItemIds.FrictionMucusId;
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private const float SlowedSpeed = 7.5f;
        private static HubItemReport report;

        public static void Run() =>
            HubItemPlayMode.Run("friction", new HubItemReport(), Cases);

        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-frictionPriorReport");
            if (index < 0 || index + 1 >= args.Length)
                throw new ArgumentException("Provide the passing 112 Hub report with -frictionPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous == null || previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("The report must be a passing, local Hub run with a save path.");

            HubItemPlayMode.Run("frictionContinue", new HubItemReport(), Continue, continueFrom: previous.saveRoot);
        }

        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            report = new HubItemReport();
            HubItemPlayMode.Run("frictionVisual", report, Visual, allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var entry = inv.ItemEntries.Single(item => item.ItemId == Mucus);
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Mucus),
                "112 loads the sprite extracted from the catalog");
            Check(entry.CardDescription.Contains("반경 3m · 1.8초 · 적 둔화 25%"),
                "the short card matches radius, duration and slow");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Mucus) == CampaignRewardRole.Utility &&
                Enumerable.Range(0, 300).Any(seed => CampaignRewardRules.ChooseOffers(catalog, null, null, seed).Contains(Mucus)),
                "112 is eligible as a utility reward");

            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Mucus }, _ => { }), "real reward card opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Mucus) && !inv.TryAcquireItem(Mucus, out _), "reward grants one copy");
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                Vector3 origin = owner.transform.position;
                var nearby = Enemy(origin + Vector3.forward * 2.9f);
                var atEdge = Enemy(origin - Vector3.right * 3f);
                var outside = Enemy(origin - Vector3.forward * 3.1f);
                yield return new WaitForSeconds(.7f);
                yield return Dash(keyboard, origin);
                Check(Get<bool>(owner, "isDashing"), "Space starts an ordinary dash");
                var trail = ActiveTrace();
                Check(trail != null && Vector2.Distance(new Vector2(trail.transform.position.x, trail.transform.position.z),
                    new Vector2(origin.x, origin.z)) < .001f, "trace anchors to the dash start before movement");
                var sprite = trail.GetComponent<SpriteRenderer>();
                Equal(6f, sprite.sprite.bounds.size.x * sprite.transform.lossyScale.x, "trace sprite matches 6m diameter");
                Equal(SlowedSpeed, nearby.Stats.MoveSpeed, "at 2.9m moves 25% slower immediately");
                Equal(SlowedSpeed, atEdge.Stats.MoveSpeed, "the 3m edge is included");
                Equal(10f, outside.Stats.MoveSpeed, "outside radius keeps base speed");
                double started = Time.timeAsDouble;

                nearby.StatusEffects.ApplyMoveSpeedSlow(.3f, .4f);
                Equal(7f, nearby.Stats.MoveSpeed, "stronger slow supersedes 112");
                yield return new WaitForSeconds(.45f);
                Equal(SlowedSpeed, nearby.Stats.MoveSpeed, "112 remains after stronger slow expires");
                nearby.transform.position = origin + Vector3.forward * 3.2f;
                yield return null;
                yield return null;
                Equal(10f, nearby.Stats.MoveSpeed, "leaving the footprint removes only the 112 slow");
                while (Time.timeAsDouble < started + 1.47) yield return null;
                nearby.transform.position = origin + Vector3.forward * 2.9f;
                yield return null;
                yield return null;
                Equal(SlowedSpeed, nearby.Stats.MoveSpeed, "re-entry before expiry reapplies 112");
                while (Time.timeAsDouble < started + 1.85) yield return null;
                Check(ActiveTrace() == null, "trace expires at its original deadline after re-entry");
                Equal(10f, nearby.Stats.MoveSpeed, "all 112 slowing ends with the trace");

                foreach (var order in Orders(new[] { Mucus, Sole }))
                {
                    Reset(order);
                    nearby = Enemy(origin + Vector3.forward * 2.9f);
                    Vector3 nextOrigin = origin + Vector3.right * 4f;
                    var nextEnemy = Enemy(nextOrigin + Vector3.forward * 2.9f);
                    yield return Dash(keyboard, origin);
                    Equal(SlowedSpeed, nearby.Stats.MoveSpeed, "112 triggers at start in " + string.Join("/", order));
                    Check(owner.BeginBossDisplacement(), "forced movement interrupts this dash");
                    owner.EndBossDisplacement();
                    yield return new WaitForSeconds(.9f);
                    Equal(10f, owner.MoveSpeed, "interrupted dash grants no 111 bonus");
                    Equal(SlowedSpeed, nearby.Stats.MoveSpeed, "112 remains after a dash interrupted after launch");
                    yield return Dash(keyboard, nextOrigin);
                    Equal(10f, nearby.Stats.MoveSpeed, "next dash replaces old field and its slow");
                    Equal(SlowedSpeed, nextEnemy.Stats.MoveSpeed, "replacement field slows at the new origin");
                    yield return new WaitForSeconds(.2f);
                    Equal(13f, owner.MoveSpeed, "111 boosts completed dash along with 112");
                    Check(SaveService.TrySaveActiveRun(out var why), "save 112 in a Normal slot " + why);
                    nextEnemy.StatusEffects.ApplyMoveSpeedSlow(.1f, 3f);
                    var panel = owner.GetComponent<PlayerItemTestPanel>();
                    Call(panel, "ShowPanel");
                    Get<InputField>(panel, "searchField").text = "friction";
                    Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                    Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                    Call(panel, "HidePanel");
                    Check(ActiveTrace() == null && inv.ContainsItem(Sole) && !inv.ContainsItem(Mucus),
                        "F8 removes the trace with only 112");
                    Equal(9f, nextEnemy.Stats.MoveSpeed, "F8 removal preserves unrelated slow");
                    Check(SaveService.TryContinue(GameDifficulty.Normal, out why) &&
                        SaveService.TryRestorePendingSession(out _, out why), "restore the actual Normal slot " + why);
                    Check(inv.ContainsItem(Mucus) && ActiveTrace() == null, "restore ownership without the old field");
                    yield return new WaitForSeconds(.7f);
                }

                using (owner.MovementExecutions.TryAcquire(owner))
                {
                    yield return Dash(keyboard, origin);
                    Check(ActiveTrace() == null, "a blocked Space attempt during special movement makes no trace");
                }
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            Reset(Mucus);
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
                yield return null;
            while (Time.timeSinceLevelLoad < .75f) yield return null;
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var origin = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry));
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray())
                if (enemy != null) enemy.gameObject.SetActive(false);
            var target = Enemy(origin + Vector3.forward * 2f);
            owner.SpawnAt(origin + Vector3.right * 1.5f);
            var follow = DontStarveCamera.Instance;
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 4.5f;
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                yield return Dash(keyboard, origin);
                var directory = Path.GetDirectoryName(HubItemPlayMode.ReportPath);
                var frames = Path.Combine(directory, "frames");
                Directory.CreateDirectory(frames);
                for (int frame = 0; frame < 40; frame++)
                {
                    yield return new WaitForEndOfFrame();
                    if (frame == 5)
                    {
                        Equal(SlowedSpeed, target.Stats.MoveSpeed, "112 slows a controlled enemy on Intestine terrain");
                        Check(ActiveTrace() != null, "the active ground trace renders on Intestine terrain");
                        Capture("trace.png");
                    }
                    var screen = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(frames, frame.ToString("D3") + ".jpg"), screen.EncodeToJPG(92)); }
                    finally { UnityEngine.Object.Destroy(screen); }
                    yield return new WaitForSeconds(.05f);
                }
                Check(ActiveTrace() == null, "the 112 trace disappears after expiry");
                yield return new WaitForEndOfFrame();
                Capture("expired.png");
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(inv.ContainsItem(Mucus) && inv.ContainsItem(Sole), "MainMenu Continue restores 112 and 111");
            Check(ActiveTrace() == null, "a new editor process restores no transient trace");
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                Vector3 origin = owner.transform.position;
                var target = Enemy(origin + Vector3.forward * 2.9f);
                yield return new WaitForSeconds(.7f);
                yield return Dash(keyboard, origin);
                Check(ActiveTrace() != null, "112 creates a new trace after continuing");
                Equal(SlowedSpeed, target.Stats.MoveSpeed, "restored 112 slows enemies on a new dash");
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static GameObject ActiveTrace() => GameObject.Find("FrictionMucusTrace");

        private static IEnumerator Dash(Keyboard keyboard, Vector3 origin)
        {
            player.SpawnAt(origin);
            player.FaceDirection(PlayerController.Direction.Right);
            Set(player, "lastDashTime", float.NegativeInfinity);
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        private static Keyboard AddKeyboard(out InputSettings original, out InputSettings settings)
        {
            original = InputSystem.settings;
            settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            return InputSystem.AddDevice<Keyboard>("112 dash checks");
        }

        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings original, InputSettings settings)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }

        private static void Capture(string file)
        {
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), file), image.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(image); }
            report.captures.Add(file);
        }
    }
}
