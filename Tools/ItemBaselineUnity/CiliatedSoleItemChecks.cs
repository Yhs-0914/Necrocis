using System;
using System.Collections;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class CiliatedSoleItemChecks
    {
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private const string Nerve = PlayerItemIds.OverclockNerveId;
        internal const float ExpectedMoveBonus = 3f;
        private const float NerveMoveBonus = 2f;
        private const double ExpectedDuration = 1;
        private const double ExpectedCooldown = 2;
        private static HubItemReport report;
        private static SlotReport slot;
        private static SlotReport previousSlot;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static SavedItemStateData Timers() => inv.CaptureSavedItems().Single(item => item.itemId == Sole);

        [Serializable] private sealed class SlotReport : HubItemReport
        {
            public double buffRemaining, cooldownRemaining;
            public float walkSpeed, currentHealth, maxHealth;
        }

        private sealed class BlockingSurface : IPlayerWorldSurface
        {
            public float TileSize => 1f;
            public float GetGroundHeight(Vector3 position) => position.y;
            public bool CanMove(Vector3 from, Vector3 to) => false;
        }

        public static void Run()
        {
            report = new HubItemReport();
            HubItemPlayMode.Run("ciliatedSole", report, owner => DriveCases(Cases(owner)));
        }

        public static void WriteSlot()
        {
            slot = new SlotReport();
            HubItemPlayMode.Run("soleWrite", slot, owner => DriveCases(WriteSlotCases(owner)));
        }

        public static void ContinueSlot()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-solePriorReport");
            if (index < 0 || index + 1 >= args.Length)
                throw new ArgumentException("Provide the WriteSlot report with -solePriorReport.");
            previousSlot = JsonUtility.FromJson<SlotReport>(File.ReadAllText(args[index + 1]));
            if (previousSlot == null || previousSlot.status != "PASS")
                throw new InvalidOperationException("Provide a passing WriteSlot report.");
            slot = new SlotReport();
            HubItemPlayMode.Run("soleContinue", slot, ContinueSlotCases, continueFrom: previousSlot.saveRoot);
        }

        private static IEnumerator WriteSlotCases(PlayerController owner)
        {
            Begin(owner);
            Reset(Nerve, Sole);
            Stats.SetCurrentHealth(5);
            var original = InputSystem.settings;
            var settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("111 portable slot");
            try
            {
                yield return new WaitForSeconds(.7f);
                yield return StartDash(keyboard, owner.transform.position);
                yield return FinishDash();
                ObserveSlot();
                Check(slot.buffRemaining > ExpectedDuration - .05 && slot.cooldownRemaining > ExpectedCooldown - .05,
                    "save during active 111 boost");
                Check(SaveService.TrySaveActiveRun(out var reason), "write Normal slot before editor exit " + reason);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
            }
        }

        private static IEnumerator ContinueSlotCases(PlayerController owner)
        {
            Begin(owner);
            ObserveSlot();
            Check(inv.AcquiredItems.Select(item => item.ItemId).SequenceEqual(new[] { Nerve, Sole }),
                "actual MainMenu Continue restores both items in order from prior process");
            Equal(previousSlot.currentHealth, slot.currentHealth, "continued current HP");
            Equal(previousSlot.maxHealth, slot.maxHealth, "continued maximum HP");
            Equal(previousSlot.walkSpeed, slot.walkSpeed, "continued active movement bonus");
            Check(slot.buffRemaining > 0 && slot.buffRemaining <= previousSlot.buffRemaining &&
                slot.cooldownRemaining > slot.buffRemaining &&
                Math.Abs((slot.cooldownRemaining - slot.buffRemaining) -
                    (previousSlot.cooldownRemaining - previousSlot.buffRemaining)) < .03,
                "both saved timers resume on the same clock");
            var panel = owner.GetComponent<PlayerItemTestPanel>();
            Call(panel, "ShowPanel");
            Get<InputField>(panel, "searchField").text = "ciliated";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Check(!inv.ContainsItem(Sole) && inv.ContainsItem(Nerve), "real F8 panel removes only filtered 111");
            Equal(previousSlot.walkSpeed - ExpectedMoveBonus, Stats.MoveSpeed, "F8 removal clears only the ciliated sole bonus");
            Call(panel, "HidePanel");
            yield return null;
        }

        private static void ObserveSlot()
        {
            var timers = Timers();
            slot.buffRemaining = timers.ciliatedSoleBuffRemaining;
            slot.cooldownRemaining = timers.ciliatedSoleCooldownRemaining;
            slot.walkSpeed = Stats.MoveSpeed;
            slot.currentHealth = Stats.CurrentHealth;
            slot.maxHealth = Stats.MaxHealth;
        }

        // Keep nested assertion failures in HubItemPlayMode's report rather than
        // leaving the parent coroutine suspended until the editor timeout.
        private static IEnumerator DriveCases(IEnumerator scenario)
        {
            try
            {
                while (scenario.MoveNext())
                {
                    if (scenario.Current is IEnumerator child)
                    {
                        using var frames = (IDisposable)DriveCases(child);
                        var iterator = (IEnumerator)frames;
                        while (iterator.MoveNext()) yield return iterator.Current;
                    }
                    else yield return scenario.Current;
                }
            }
            finally
            {
                (scenario as IDisposable)?.Dispose();
            }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            float previousCaptureDelta = Time.captureDeltaTime;
            Begin(owner);
            Check(Time.timeScale > 0f, "starter choice is completed and gameplay is running");
            var entry = inv.ItemEntries.Single(item => item.ItemId == Sole);
            var icon = Resources.Load<Sprite>("ItemIcons/" + Sole);
            Check(icon != null && entry.Icon == icon, "item card loads the 111 catalog sprite");
            Check(entry.CardDescription == "일반 대시 완료 후 이속 +3\n1초 지속 · 재발동 2초",
                "item card has the three approved values");
            string[] ids = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Sole) == CampaignRewardRole.Utility &&
                  Enumerable.Range(0, 300).Any(seed => CampaignRewardRules.ChooseStarterOffers(ids, null, seed).Contains(Sole)) &&
                  Enumerable.Range(0, 300).Any(seed => CampaignRewardRules.ChooseOffers(ids, null, null, seed).Contains(Sole)),
                "111 can appear in starter and ordinary rewards as utility");
            Check(!CampaignRewardRules.ChooseOffers(ids, new[] { Sole }, null, 0).Contains(Sole),
                "already owned 111 is excluded");

            var inputSettings = InputSystem.settings;
            var configured = UnityEngine.Object.Instantiate(inputSettings);
            configured.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            configured.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = configured;
            var keyboard = InputSystem.AddDevice<Keyboard>("111 dash checks");
            Time.captureDeltaTime = .01f;
            try
            {
                yield return new WaitForSeconds(.7f);
                Reset();
                float baseMove = Stats.MoveSpeed;
                Vector3 spawn = player.transform.position;
                yield return StartDash(keyboard, spawn);
                yield return FinishDash();
                Equal(baseMove, Stats.MoveSpeed, "normal dash without item");
                yield return CheckWalkingSpeed(keyboard, spawn, baseMove);

                var ui = owner.GetComponent<PlayerItemInventoryUI>();
                string selected = null;
                Check(ui.RequestReward(new[] { Sole }, id => selected = id), "open an actual 111 reward card");
                Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Check(selected == Sole && !ui.IsOpen && inv.ContainsItem(Sole), "actual card selection grants 111");
                yield return StartDash(keyboard, spawn);
                yield return FinishDash();
                Equal(baseMove + ExpectedMoveBonus, Stats.MoveSpeed, "solo 111 bonus");
                yield return CheckWalkingSpeed(keyboard, spawn, baseMove + ExpectedMoveBonus);

                float withNerve = baseMove + NerveMoveBonus;
                float withBoth = withNerve + ExpectedMoveBonus;
                foreach (var order in Orders(new[] { Sole, Nerve }))
                {
                    Reset(order);
                    Equal(withNerve, Stats.MoveSpeed, "before dash in order " + string.Join(",", order));
                    Check(!inv.TryAcquireItem(Sole, out _), "111 cannot stack");
                    yield return StartDash(keyboard, spawn);
                    Equal(withNerve, Stats.MoveSpeed, "in-progress dash");
                    yield return FinishDash();
                    Equal(withBoth, Stats.MoveSpeed, "111 applies to the existing flat walk modifier");
                    var started = Timers();
                    Check(started.ciliatedSoleBuffRemaining > ExpectedDuration - .04
                        && started.ciliatedSoleBuffRemaining <= ExpectedDuration + .0001
                        && started.ciliatedSoleCooldownRemaining > ExpectedCooldown - .04
                        && started.ciliatedSoleCooldownRemaining <= ExpectedCooldown + .0001,
                        "duration and cooldown start at dash completion");
                    double expires = Time.timeAsDouble + started.ciliatedSoleBuffRemaining;
                    double ready = Time.timeAsDouble + started.ciliatedSoleCooldownRemaining;

                    while (Time.timeAsDouble < expires - .07) yield return null;
                    Equal(withBoth, Stats.MoveSpeed, "buff active before the deadline");
                    // Shorten only the controller's dash cooldown for this test so we can start
                    // a second dash on demand. The item's internal 2-second clock remains live.
                    yield return StartDash(keyboard, spawn);
                    yield return FinishDash();
                    Equal(withNerve, Stats.MoveSpeed, "early second dash does not refresh the expired buff");
                    Check(Math.Abs(ready - Time.timeAsDouble - Timers().ciliatedSoleCooldownRemaining) < .03,
                        "early dash did not restart the internal cooldown");

                    while (Time.timeAsDouble < ready) yield return null;
                    yield return StartDash(keyboard, spawn);
                    yield return FinishDash();
                    Equal(withBoth, Stats.MoveSpeed, "dash after cooldown retriggers");

                    var beforeSave = Timers();
                    Check(SaveService.TrySaveActiveRun(out var why), "write Normal slot " + why);
                    Check(inv.RemoveItem(Sole), "remove 111 through the inventory API used by F8");
                    Equal(withNerve, Stats.MoveSpeed, "removal preserves 062");
                    SaveService.UseStorageRootForTests(report.saveRoot);
                    Check(SaveService.TryContinue(GameDifficulty.Normal, out why) &&
                          SaveService.TryRestorePendingSession(out _, out why), "restore Normal slot " + why);
                    Check(inv.AcquiredItems.Select(item => item.ItemId).SequenceEqual(order), "restore acquisition order");
                    Equal(withBoth, Stats.MoveSpeed, "restore exactly one movement bonus");
                    var restored = Timers();
                    Check(Math.Abs(beforeSave.ciliatedSoleBuffRemaining - restored.ciliatedSoleBuffRemaining) < .03 &&
                          Math.Abs(beforeSave.ciliatedSoleCooldownRemaining - restored.ciliatedSoleCooldownRemaining) < .03,
                        "Normal slot preserves both remaining timers");
                }

                inv.RestoreSavedItems(new[] { new SavedItemStateData
                {
                    itemId = Sole, ciliatedSoleBuffRemaining = .9, ciliatedSoleCooldownRemaining = 1.7
                } });
                Equal(baseMove + ExpectedMoveBonus, Stats.MoveSpeed, "old active save uses the current bonus");
                var legacyTimers = Timers();
                Check(Math.Abs(legacyTimers.ciliatedSoleBuffRemaining - .9) < .0001 &&
                    Math.Abs(legacyTimers.ciliatedSoleCooldownRemaining - 1.7) < .0001,
                    "old save preserves its remaining duration and cooldown");
                inv.RestoreSavedItems(new[] { new SavedItemStateData
                {
                    itemId = Sole, ciliatedSoleBuffRemaining = 1.5, ciliatedSoleCooldownRemaining = 1.9
                } });
                var longerLegacyTimers = Timers();
                Check(Math.Abs(longerLegacyTimers.ciliatedSoleBuffRemaining - ExpectedDuration) < .0001 &&
                    Math.Abs(longerLegacyTimers.ciliatedSoleCooldownRemaining - 1.9) < .0001,
                    "a longer saved buff is capped at the new duration without extending the cooldown");
                inv.RestoreSavedItems(new[] { new SavedItemStateData { itemId = Sole } });
                Equal(baseMove, Stats.MoveSpeed, "saved 111 without timers begins ready and idle");
                yield return StartDash(keyboard, spawn);
                Check(player.BeginBossDisplacement(), "boss movement interrupts active dash");
                player.EndBossDisplacement();
                yield return new WaitForSeconds(.25f);
                Equal(baseMove, Stats.MoveSpeed, "boss interruption does not proc");

                var originalSurface = PlayerWorldBindings.ResolveSurface;
                try
                {
                    var wall = new BlockingSurface();
                    PlayerWorldBindings.ResolveSurface = () => wall;
                    yield return StartDash(keyboard, spawn);
                    yield return FinishDash();
                    Equal(baseMove, Stats.MoveSpeed, "rejected dash movement does not proc");
                }
                finally
                {
                    PlayerWorldBindings.ResolveSurface = originalSurface;
                }

                using (player.MovementExecutions.TryAcquire(player))
                {
                    yield return DashInput(keyboard);
                    player.TryMoveByWorld(Vector3.forward * .5f);
                    yield return new WaitForSeconds(.25f);
                    Equal(baseMove, Stats.MoveSpeed, "skill or traversal lease and forced movement do not proc");
                }
                Check(Timers().ciliatedSoleCooldownRemaining == 0, "interruptions do not spend the cooldown");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = inputSettings;
                Time.captureDeltaTime = previousCaptureDelta;
                UnityEngine.Object.Destroy(configured);
            }
        }

        private static IEnumerator StartDash(Keyboard keyboard, Vector3 spawn)
        {
            player.SpawnAt(spawn);
            player.FaceDirection(PlayerController.Direction.Right);
            Set(player, "lastDashTime", float.NegativeInfinity);
            yield return null;
            yield return DashInput(keyboard);
            Check(Get<bool>(player, "isDashing"), "Space starts a normal dash");
        }

        private static IEnumerator DashInput(Keyboard keyboard)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
        }

        private static IEnumerator FinishDash()
        {
            double deadline = Time.timeAsDouble + 1;
            while (Get<bool>(player, "isDashing") && Time.timeAsDouble < deadline) yield return null;
            Check(!Get<bool>(player, "isDashing"), "normal dash finishes");
        }

        private static IEnumerator CheckWalkingSpeed(Keyboard keyboard, Vector3 spawn, float expected)
        {
            player.SpawnAt(spawn);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
            yield return null;
            yield return new WaitForFixedUpdate();
            var body = player.GetComponent<Rigidbody>();
            bool useBody = body != null && player.GetComponent<CharacterController>() == null;
            float start = useBody ? body.position.x : player.transform.position.x;
            const int steps = 10;
            for (int i = 0; i < steps; i++) yield return new WaitForFixedUpdate();
            float end = useBody ? body.position.x : player.transform.position.x;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            float speed = (end - start) / (steps * Time.fixedDeltaTime);
            Check(Mathf.Abs(speed - expected) < .02f,
                "actual Hub walk speed expected=" + expected + " measured=" + speed);
        }
    }
}
