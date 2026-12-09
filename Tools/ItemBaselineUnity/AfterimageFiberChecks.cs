using System;
using System.Collections;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class AfterimageFiberChecks
    {
        private const string Fiber = PlayerItemIds.AfterimageFiberId;
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private const string Mucus = PlayerItemIds.FrictionMucusId;
        private static bool IsEcho(HealthEffectSource source) => source.EffectId.EndsWith("/echo", StringComparison.Ordinal)
            && source.EffectId.Contains(Fiber);
        private static int Echoes(Gate gate) => gate.Hits.Count(hit => IsEcho(hit.source));
        private static SavedItemStateData State() => inv.CaptureSavedItems().Single(item => item.itemId == Fiber);

        public static void Run() => HubItemPlayMode.Run("fiber", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("fiberVisual", new HubItemReport(), Visual, allowGameView: true);
        }
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-fiberPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -fiberPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 113 report.");
            HubItemPlayMode.Run("fiberContinue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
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

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Vector3 origin = owner.transform.position;
            var entry = inv.ItemEntries.Single(item => item.ItemId == Fiber);
            Check(inv.ItemEntries.Count == 108, "Hub contains 108 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Fiber), "113 uses the catalog sprite");
            Check(entry.CardDescription.Contains("0.12초 뒤 공격력 60% 피해"), "113 card matches the new delay and damage");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.ChooseOffers(catalog, null, Fiber, 7).Contains(Fiber)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Fiber }, Fiber, 7).Contains(Fiber),
                "113 is eligible as a unique attack reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Fiber }, _ => { }), "real reward card opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Fiber) && !inv.TryAcquireItem(Fiber, out _), "reward grants one copy");
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
                yield return new WaitForSeconds(.7f);
                yield return StartDash(keyboard, origin);
                Check(State().afterimageFiberWindowRemaining == 0, "Space start does not open the window");
                Check(owner.BeginBossDisplacement(), "forced movement interrupts the dash");
                owner.EndBossDisplacement();
                yield return new WaitForSeconds(.65f);
                Check(State().afterimageFiberWindowRemaining == 0, "interruption leaves the window closed");

                yield return StartDash(keyboard, origin);
                yield return FinishDash();
                Check(State().afterimageFiberWindowRemaining > 1.25, "normal dash opens the 1.3 second window");
                yield return Press(keyboard, Key.Q); // Miss before any target exists.
                Check(State().afterimageFiberCooldownRemaining == 0, "a missed Q spends no cooldown");
                var first = Enemy(owner.transform.position + Vector3.right * 2f);
                var second = Enemy(owner.transform.position + Vector3.right * 2f + Vector3.forward * .55f);
                var gateA = new Gate { Block = DamageBlockReason.Immune };
                var gateB = new Gate { Block = DamageBlockReason.Immune };
                using (first.BindDamageGate(gateA))
                using (second.BindDamageGate(gateB))
                {
                    yield return Press(keyboard, Key.Q);
                    Check(gateA.Hits.Count + gateB.Hits.Count == 2 && State().afterimageFiberCooldownRemaining == 0,
                        "immune Q hits both targets and spends no cooldown");
                    gateA.Block = gateB.Block = DamageBlockReason.None;
                    yield return Press(keyboard, Key.Q);
                    Check(State().afterimageFiberWindowRemaining == 0 && State().afterimageFiberCooldownRemaining > 2.9,
                        "first accepted Q closes the window and starts 3 second cooldown");
                    Check(Echoes(gateA) + Echoes(gateB) == 0, "echo is delayed");
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 40);
                    yield return new WaitForSeconds(.23f);
                    Check(Echoes(gateA) + Echoes(gateB) == 1, "multi-target Q schedules only one echo");
                    var echoed = Echoes(gateA) == 1 ? gateA : gateB;
                    Equal(12, echoed.Hits.Last().damage, "echo snapshots 60% of attack power at the original Q hit");
                    double elapsed = echoed.Hits.Last().time - echoed.Hits[echoed.Hits.Count - 2].time;
                    Check(elapsed >= .119 && elapsed < .14, $"Q echo delay measured {elapsed:F4}s");
                    Equal(52, 2000 - first.Stats.CurrentHealth - second.Stats.CurrentHealth, "two original Q hits and one echo reduce HP");
                }
                yield return StartDash(keyboard, origin);
                yield return FinishDash();
                Check(State().afterimageFiberWindowRemaining == 0, "dash during cooldown cannot rearm");
                yield return new WaitForSeconds(3f);
                yield return StartDash(keyboard, origin);
                yield return FinishDash();
                yield return new WaitForSeconds(1.32f);
                Check(State().afterimageFiberWindowRemaining == 0, "unused window expires at 1.3 seconds");

                Reset(Fiber);
                yield return StartDash(keyboard, origin);
                yield return FinishDash();
                var recycled = Enemy(owner.transform.position + Vector3.right * 3f);
                Hit(Shot(recycled.transform.position, Vector3.right, 20, Projectile.SpawnKind.SplitChild), recycled);
                Check(State().afterimageFiberCooldownRemaining == 0, "derived split hits do not consume the window");
                Inflict(recycled, 20);
                Check(State().afterimageFiberCooldownRemaining > 2.9, "direct projectile schedules an echo");
                Vector3 point = recycled.transform.position;
                recycled.gameObject.SetActive(false);
                recycled.gameObject.SetActive(true);
                recycled.ConfigureWithContext(null, new EnemySpawnRuleConfig { name = "Reused actor", maxHealth = 1000,
                    expReward = 0, enableContactDamage = false }, point, point, new EnemySpawnContext(null, null));
                recycled.SetAiSuppressed(true);
                yield return new WaitForSeconds(.24f);
                Equal(1000, recycled.Stats.CurrentHealth, "reused enemy instance is protected by its new generation");

                foreach (var order in new[] { new[] { Fiber, Sole, Mucus }, new[] { Mucus, Sole, Fiber } })
                {
                    Reset(order);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
                    var slowed = Enemy(origin + Vector3.forward * 2f);
                    yield return StartDash(keyboard, origin);
                    Equal(7.5f, slowed.Stats.MoveSpeed, "112 applies on dash start in " + string.Join("/", order));
                    yield return FinishDash();
                    Check(inv.CaptureSavedItems().Single(item => item.itemId == Sole).ciliatedSoleBuffRemaining > .9,
                        "111 applies on completion alongside 113");
                    var target = Enemy(owner.transform.position + Vector3.right * 3.5f);
                    var gate = new Gate();
                    using (target.BindDamageGate(gate))
                    {
                        yield return Press(keyboard, Key.W);
                        while (gate.Hits.Count == 0 && State().afterimageFiberWindowRemaining > 0) yield return null;
                        Check(gate.Hits.Any(hit => hit.source.EffectId.Contains("basic/ranged")), "real W projectile hits after dash");
                        yield return new WaitForSeconds(.23f);
                        Check(Echoes(gate) == 1, "113 echoes W with 111 and 112");
                        Equal(12f, gate.Hits.Last().damage, "W echo also scales from attack power");
                    }
                }

                Reset(Fiber, Beams[0]);
                yield return StartDash(keyboard, origin);
                yield return FinishDash();
                var beamTarget = Enemy(owner.transform.position + Vector3.right * 3f);
                var beamGate = new Gate();
                using (beamTarget.BindDamageGate(beamGate))
                {
                    yield return Press(keyboard, Key.W);
                    yield return new WaitForSeconds(.26f);
                    Check(beamGate.Hits.Any(hit => hit.source.EffectId.Contains("basic/beam")) && Echoes(beamGate) == 1,
                        "a native W beam triggers exactly one echo");
                }

                Reset(Fiber, Sole, Mucus);
                yield return StartDash(keyboard, origin);
                yield return FinishDash();
                double window = State().afterimageFiberWindowRemaining;
                Check(SaveService.TrySaveActiveRun(out var why) && SaveService.TryContinue(GameDifficulty.Normal, out why)
                    && SaveService.TryRestorePendingSession(out _, out why), "save and restore a live dash window " + why);
                Check(Math.Abs(State().afterimageFiberWindowRemaining - window) < .04, "restored dash window keeps saved remaining time");
                var pending = Enemy(owner.transform.position + Vector3.right * 3f);
                var pendingGate = new Gate();
                using (pending.BindDamageGate(pendingGate))
                {
                    Inflict(pending, 20);
                    Check(State().afterimageFiberCooldownRemaining > 2.95 && SaveService.TrySaveActiveRun(out why),
                        "save a Normal slot while an echo is pending " + why);
                    var panel = owner.GetComponent<PlayerItemTestPanel>();
                    Call(panel, "ShowPanel");
                    Get<InputField>(panel, "searchField").text = "afterimage";
                    Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                    Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                    Call(panel, "HidePanel");
                    Check(!inv.ContainsItem(Fiber) && inv.ContainsItem(Sole) && inv.ContainsItem(Mucus), "F8 search and removal only removes 113");
                    yield return new WaitForSeconds(.23f);
                    Check(Echoes(pendingGate) == 0, "F8 removal cancels a pending echo");
                    Check(SaveService.TryContinue(GameDifficulty.Normal, out why) && SaveService.TryRestorePendingSession(out _, out why),
                        "restore from the pending echo slot " + why);
                    Check(State().afterimageFiberCooldownRemaining > 2.9, "restored slot keeps the cooldown");
                    yield return new WaitForSeconds(.24f);
                    Check(Echoes(pendingGate) == 0, "restoring does not repeat the pending target hit");
                }
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(inv.ContainsItem(Fiber) && inv.ContainsItem(Sole) && inv.ContainsItem(Mucus),
                "fresh MainMenu Continue restores all three items");
            double remaining = State().afterimageFiberCooldownRemaining;
            Check(remaining > 0 && remaining <= 3, $"fresh process restores the cooldown ({remaining:F3}s)");
            Check(State().afterimageFiberWindowRemaining == 0, "no consumed window reopens");
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                yield return new WaitForSeconds((float)remaining + .05f);
                yield return StartDash(keyboard, owner.transform.position);
                yield return FinishDash();
                Check(State().afterimageFiberWindowRemaining > 1.25, "113 rearms after the continued cooldown");
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            Reset(Fiber);
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(.75f);
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var origin = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -3, 12);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(origin + Vector3.right * 3f);
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 5.5f;
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(r => r.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            Vector3 position = origin + Vector3.right * 5.6f;
            position.y = biome.GetGroundHeight(position) + rule.heightOffset;
            var target = new GameObject("113 field BCell").AddComponent<EnemyController>();
            target.Configure(null, rule, position, position, new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0));
            target.SetAiSuppressed(true);
            target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
            var gate = new Gate();
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                using (target.BindDamageGate(gate))
                {
                    owner.SpawnAt(origin);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    Set(owner, "lastDashTime", float.NegativeInfinity);
                    Set(attack, "lastAttackTime", double.NegativeInfinity);
                    var folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                    Directory.CreateDirectory(folder);
                    bool attacked = false;
                    for (int frame = 0; frame < 62; frame++)
                    {
                        if (frame == 6) Keys(keyboard, Key.Space);
                        else if (frame > 7 && !attacked && !Get<bool>(owner, "isDashing"))
                        {
                            Keys(keyboard, Key.W);
                            attacked = true;
                        }
                        else Keys(keyboard);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (frame % 2 == 0)
                        {
                            var screen = ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes(Path.Combine(folder, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                            finally { UnityEngine.Object.Destroy(screen); }
                        }
                    }
                    Check(gate.Hits.Count == 2 && gate.Hits[0].source.EffectId.Contains("basic/ranged") && Echoes(gate) == 1,
                        "native dash and W hit the visible BCell once, then 113 echoes once in Intestine");
                    Equal(12f, gate.Hits[1].damage, "field echo delivers attack power 60%");
                    double delay = gate.Hits[1].time - gate.Hits[0].time;
                    Check(delay >= .119 && delay < .14, $"field echo delay measured {delay:F4}s");
                }
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static IEnumerator StartDash(Keyboard keyboard, Vector3 origin)
        {
            player.SpawnAt(origin);
            player.FaceDirection(PlayerController.Direction.Right);
            Set(player, "lastDashTime", float.NegativeInfinity);
            yield return null;
            Keys(keyboard, Key.Space);
            yield return null;
            Keys(keyboard);
            Check(Get<bool>(player, "isDashing"), "Space starts an ordinary dash");
        }

        private static IEnumerator FinishDash()
        {
            double deadline = Time.timeAsDouble + 1;
            while (Get<bool>(player, "isDashing") && Time.timeAsDouble < deadline) yield return null;
            Check(!Get<bool>(player, "isDashing"), "ordinary dash completes");
        }

        private static IEnumerator Press(Keyboard keyboard, Key key)
        {
            Set(attack, key == Key.Q ? "lastMeleeTime" : "lastAttackTime", double.NegativeInfinity);
            Keys(keyboard);
            yield return null;
            Keys(keyboard, key);
            yield return null;
            Keys(keyboard);
            yield return null;
        }

        private static void Keys(Keyboard keyboard, params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        private static Keyboard AddKeyboard(out InputSettings original, out InputSettings settings)
        {
            original = InputSystem.settings;
            settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            return InputSystem.AddDevice<Keyboard>("113 item checks");
        }

        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings original, InputSettings settings)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
}
