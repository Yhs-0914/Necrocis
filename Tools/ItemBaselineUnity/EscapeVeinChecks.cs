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
    public static class EscapeVeinChecks
    {
        private const string Vein = PlayerItemIds.EscapeVeinId;
        private const string Shield = PlayerItemIds.PlateletMembraneId;
        private const string Skin = PlayerItemIds.ReflectiveSkinId;
        private const string Armor = PlayerItemIds.ExoskeletonId;
        private static readonly string[] Movement = { Vein, PlayerItemIds.CiliatedSoleId, PlayerItemIds.FrictionMucusId,
            PlayerItemIds.AfterimageFiberId, PlayerItemIds.ElasticJointId, PlayerItemIds.PressurePouchId,
            PlayerItemIds.LandingPadId, PlayerItemIds.CornerNerveId, PlayerItemIds.TwinStepId, PlayerItemIds.SteadyStepId };
        private static readonly HealthEffectSource Source = HealthEffectSource.ForOwner(typeof(EscapeVeinChecks), "incoming");

        public static void Run() => HubItemPlayMode.Run("vein", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-veinPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -veinPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 120 report.");
            HubItemPlayMode.Run("veinContinue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("veinVisual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Vector3 origin = owner.transform.position;
            var entry = inv.ItemEntries.Single(item => item.ItemId == Vein);
            Check(inv.ItemEntries.Count == 108, "Hub contains 108 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Vein), "120 uses the supplied catalog sprite");
            Check(entry.CardDescription.Contains("+0.85") && entry.CardDescription.Contains("1.5초")
                && entry.CardDescription.Contains("8초"), "120 card matches the bonus, duration and cooldown");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Vein) == CampaignRewardRole.Survival
                && CampaignRewardRules.ChooseOffers(catalog, null, Vein, 3).Contains(Vein)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Vein }, Vein, 3).Contains(Vein), "120 is a unique survival reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Vein }, _ => { }), "real 120 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Vein) && !inv.TryAcquireItem(Vein, out _), "reward grants one copy");
            CheckTimerBoundaries();

            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                yield return new WaitForSeconds(.7f);
                Prepare(owner, origin);
                float baseSpeed = owner.MoveSpeed;
                owner.HealthComponent.GrantTemporaryInvincibility(.3f);
                Check(owner.TryTakeDamage(new EnemyDamageRequest(4, null, Source)).HpBlock == DamageBlockReason.Invincible,
                    "invincibility rejects combat HP loss");
                CheckResting(baseSpeed, "invincibility");
                Equal(2, Take(2, kind: EnemyDamageKind.Environment).HpApplied, "environment takes 2 HP");
                CheckResting(baseSpeed, "environment");
                var coordinator = owner.GetComponent<PlayerDamageCoordinator>();
                Equal(2, coordinator.ApplyBypassDamage(2, Source).HpApplied, "bypass takes 2 HP");
                CheckResting(baseSpeed, "bypass");
                Equal(1, ((DamageResult)Call(coordinator, "PayHealthCost", 1f, Source)).HpApplied, "self cost takes 1 HP");
                CheckResting(baseSpeed, "self cost");
                Equal(0, Take(.5f).HpApplied, "first half unit only enters the damage ledger");
                CheckResting(baseSpeed, "uncommitted fraction");
                Equal(1, Take(.5f).HpApplied, "same-source second half commits 1 HP");
                var started = State();
                Check(started.escapeVeinBuffRemaining > 1.49 && started.escapeVeinCooldownRemaining > 7.99,
                    "one committed loss starts both timers");
                Equal(baseSpeed + .85f, owner.MoveSpeed, "a committed hit boosts speed immediately");

                Keys(keys, Key.RightArrow);
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                yield return MeasureWalk(owner, baseSpeed + .85f, "actual boosted Hub walk");
                Keys(keys);
                double expires = Time.timeAsDouble + State().escapeVeinBuffRemaining;
                double ready = Time.timeAsDouble + State().escapeVeinCooldownRemaining;
                Equal(1, Take(1).HpApplied, "a second hit still takes 1 HP");
                Check(Math.Abs(Time.timeAsDouble + State().escapeVeinBuffRemaining - expires) < .0001
                    && Math.Abs(Time.timeAsDouble + State().escapeVeinCooldownRemaining - ready) < .0001,
                    "a hit during the cooldown refreshes neither timer");
                while (Time.timeAsDouble <= expires + .04) yield return null;
                Equal(baseSpeed, owner.MoveSpeed, "speed is back to base after 1.5 seconds");
                Equal(1, Take(1).HpApplied, "a hit between buff expiry and cooldown expiry still deals damage");
                Check(State().escapeVeinBuffRemaining == 0, "expired buff stays off before the cooldown ends");
                while (Time.timeAsDouble <= ready + .02) yield return null;
                Equal(1, Take(1).HpApplied, "combat hit deals damage after cooldown");
                Equal(baseSpeed + .85f, owner.MoveSpeed, "120 triggers again after eight seconds");

                Reset(Vein);
                Prepare(owner, origin);
                var status = owner.GetComponent<PlayerStatusEffectController>()
                    ?? owner.gameObject.AddComponent<PlayerStatusEffectController>();
                status.ApplyDamageOverTime(.08f, .08f, new EnemyDamageRequest(2, Enemy(origin + Vector3.forward * 6)));
                yield return new WaitForSeconds(.14f);
                Equal(18, owner.Stats.CurrentHealth, "real enemy periodic combat damage takes 2 HP");
                Equal(baseSpeed + .85f, owner.MoveSpeed, "enemy periodic HP loss also triggers 120");

                Reset(Vein, Shield);
                Prepare(owner, origin);
                Check(Take(1).HpBlock == DamageBlockReason.Absorbed, "032 absorbs a full one-HP hit");
                CheckResting(baseSpeed, "full shield absorption");

                foreach (var order in new[] { new[] { Vein, Armor, Shield, Skin }, new[] { Skin, Shield, Armor, Vein } })
                {
                    Reset(order);
                    Prepare(owner, origin);
                    var enemy = Enemy(origin + Vector3.forward * 6);
                    Equal(5, Take(8, enemy).HpApplied, "8 to 6 after armor, shield absorbs 1 and 5 HP is lost");
                    Equal(997, enemy.Stats.CurrentHealth, "071 reflects 75% of actual 5-HP loss with whole-unit ledger");
                    Equal(baseSpeed - 1.5f + .85f, owner.MoveSpeed, "120 adds to speed after 070 penalty in " + string.Join("/", order));
                    Check(State().escapeVeinCooldownRemaining > 7.99, "partial shield damage starts the cooldown once");
                }

                Reset(Vein, PlayerItemIds.SplitRegenerationId);
                Prepare(owner, origin);
                var revival = Take(50);
                Check(revival.Revived && revival.HpApplied > 0 && !owner.IsDead, "066 survival leaves committed HP loss");
                Equal(baseSpeed + .85f, owner.MoveSpeed, "net HP loss after revival can trigger 120");

                Reset(Vein);
                Prepare(owner, origin);
                using (var execution = owner.MovementExecutions.TryAcquire(owner))
                {
                    Check(execution != null, "separate movement execution owns the lock");
                    Take(2);
                    Equal(baseSpeed + .85f, owner.MoveSpeed, "hit starts the buff during locked movement");
                    Vector3 before = Position(owner);
                    Keys(keys, Key.RightArrow);
                    yield return new WaitForSeconds(.3f);
                    Equal(0, Mathf.Abs(Position(owner).x - before.x), "120 never bypasses the movement lock");
                    Check(State().escapeVeinBuffRemaining is > 1.0 and < 1.3, "buff duration elapses while the lock is held");
                }
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                yield return MeasureWalk(owner, baseSpeed + .85f, "remaining bonus takes effect after releasing the lock");
                Keys(keys);

                foreach (var order in new[] { Movement, Movement.Reverse().ToArray() })
                {
                    Reset(order);
                    Prepare(owner, new Vector3(120, origin.y, 120));
                    owner.FaceDirection(PlayerController.Direction.Right);
                    yield return null;
                    Take(2);
                    Equal(baseSpeed + .85f, owner.MoveSpeed, "111–120 acquisition order starts only 120 on a hit");
                    var items = inv.CaptureSavedItems();
                    Check(items.Single(x => x.itemId == PlayerItemIds.LandingPadId).landingPadGuardRemaining == 0
                        && items.Single(x => x.itemId == PlayerItemIds.TwinStepId).twinStepCooldownRemaining == 0,
                        "hit does not arm landing guard or trigger twin step");
                    yield return Dash(keys, owner);
                    Equal(baseSpeed + 3.85f, owner.MoveSpeed, "dash completion combines 111 and 120 additively in " + string.Join("/", order));
                    Check(inv.CaptureSavedItems().Single(x => x.itemId == PlayerItemIds.AfterimageFiberId).afterimageFiberWindowRemaining > 0,
                        "113 opens its separate dash follow-up window");
                }

                Reset(Movement);
                Prepare(owner, origin);
                Take(2);
                var saved = State();
                Check(SaveService.TrySaveActiveRun(out _), "save both active timers to the Normal slot");
                var panel = owner.GetComponent<PlayerItemTestPanel>();
                Call(panel, "ShowPanel");
                Get<InputField>(panel, "searchField").text = "도주 정맥";
                Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                Call(panel, "HidePanel");
                Check(!inv.ContainsItem(Vein) && Movement.Skip(1).All(inv.ContainsItem), "F8 Korean search removes only 120");
                Equal(baseSpeed, owner.MoveSpeed, "F8 removal clears an active speed bonus");
                Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                    "same-process Continue restores the actual Normal slot");
                var restored = State();
                Check(Math.Abs(restored.escapeVeinBuffRemaining - saved.escapeVeinBuffRemaining) < .04
                    && Math.Abs(restored.escapeVeinCooldownRemaining - saved.escapeVeinCooldownRemaining) < .04,
                    "same process restores both remaining timers");
                Equal(baseSpeed + .85f, owner.MoveSpeed, "restored active speed applies immediately");
                Check(Movement.All(inv.ContainsItem), "all ten movement items restore in the same process");
            }
            finally { ReleaseKeyboard(keys, original, settings); }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(Movement.All(inv.ContainsItem), "fresh MainMenu Continue restores all ten movement items");
            var restored = State();
            Check(restored.escapeVeinBuffRemaining > 0 && restored.escapeVeinCooldownRemaining > 6.5,
                $"fresh process restores buff {restored.escapeVeinBuffRemaining:F3}s and cooldown {restored.escapeVeinCooldownRemaining:F3}s");
            Equal(10.85f, owner.MoveSpeed, "fresh process restores the active walking speed");
            yield return new WaitForSeconds((float)State().escapeVeinBuffRemaining + .05f);
            Equal(10f, owner.MoveSpeed, "fresh process returns to base after the restored buff expires");
            Equal(1, Take(1).HpApplied, "fresh process accepts a hit during the remaining cooldown");
            Check(State().escapeVeinBuffRemaining == 0 && State().escapeVeinCooldownRemaining > 0,
                "restored cooldown blocks the hit's speed bonus");
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            SceneLoader.Instance.LoadBiome(BiomeType.Intestine);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(.85f);
            var biome = BiomeManager.Active;
            Vector3 spawn = owner.transform.position;
            Vector3 origin = FindFlatFieldLane(biome, spawn, spawn.y - biome.GetGroundHeight(spawn), -9, 4);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(origin - Vector3.right * 1.1f);
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 4.8f;
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(x => x.monsterDefinition != null
                && x.monsterDefinition.tier == MonsterTier.Normal && x.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                float baselineHpLoss = 0;
                float baselineSpeed = 0;
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Vein } : Array.Empty<string>());
                    Prepare(owner, origin);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    Vector3 point = origin + Vector3.right * 2.8f + Vector3.forward * .27f;
                    point.y = biome.GetGroundHeight(point) + rule.heightOffset;
                    var foeObject = new GameObject("120 field contact");
                    fixtures.Add(foeObject);
                    var foe = foeObject.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition,
                        catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                    foe.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(biome)));
                    foe.SetAiSuppressed(true);
                    var contact = foe.GetComponent<EnemyContactDamage>();
                    contact.Configure(foe, true, 4, .35f);
                    var frames = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(frames);
                    int hitFrame = -1;
                    float hpLoss = 0;
                    int frame = 0;
                    float startX = 0;
                    double startTime = 0;
                    float retreatSpeed = 0;
                    Action<CharacterStats, CharacterHealthChangedEventArgs> capture = (_, change) =>
                    {
                        if (hitFrame >= 0 || change.CurrentValue >= change.PreviousValue) return;
                        hitFrame = frame;
                        hpLoss = change.PreviousValue - change.CurrentValue;
                        contact.SetDamageActive(false);
                    };
                    owner.Stats.HealthChanged += capture;
                    try
                    {
                        for (; frame < 62; frame++)
                        {
                            Keys(keyboard, hitFrame >= 0 ? new[] { Key.LeftArrow }
                                : frame >= 7 ? new[] { Key.RightArrow } : Array.Empty<Key>());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (hitFrame >= 0 && frame == hitFrame + 10)
                            {
                                startX = Position(owner).x;
                                startTime = Time.fixedTimeAsDouble;
                            }
                            if (hitFrame >= 0 && frame == hitFrame + 35)
                                retreatSpeed = (startX - Position(owner).x) / (float)(Time.fixedTimeAsDouble - startTime);
                            if (frame % 2 != 0) continue;
                            var screen = ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes(Path.Combine(frames, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                            finally { UnityEngine.Object.Destroy(screen); }
                        }
                    }
                    finally { owner.Stats.HealthChanged -= capture; }
                    Check(hitFrame >= 0 && hpLoss > 0, $"real Intestine enemy contact causes {hpLoss} HP loss, equipped={equipped}");
                    float expected = equipped ? 10.85f : 10f;
                    Check(Mathf.Abs(retreatSpeed - expected) < .08f, $"actual Intestine retreat {retreatSpeed:F3} m/s, equipped={equipped}");
                    if (equipped)
                    {
                        Equal(baselineHpLoss, hpLoss, "contact HP loss matches the control");
                        Check(Mathf.Abs(retreatSpeed - baselineSpeed - .85f) < .08f, "120 adds 0.85 m/s to actual escape movement");
                        Check(State().escapeVeinBuffRemaining > 0, "field capture ends within the active buff");
                    }
                    else { baselineHpLoss = hpLoss; baselineSpeed = retreatSpeed; }
                }
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static void CheckTimerBoundaries()
        {
            var type = typeof(PlayerController).Assembly.GetType("Necrocis.EscapeVeinRuntime", true);
            object runtime = Activator.CreateInstance(type, true);
            Check((bool)Call(runtime, "TryTrigger", 20d), "first eligible hit triggers");
            Check((bool)Call(runtime, "IsActive", 21.499d) && !(bool)Call(runtime, "IsActive", 21.5d), "exact 1.5-second boundary");
            Check(!(bool)Call(runtime, "TryTrigger", 27.999d) && (bool)Call(runtime, "TryTrigger", 28d), "exact 8-second boundary");
            Call(runtime, "Restore", new SavedItemStateData(), 30d);
            Check(!(bool)Call(runtime, "IsActive", 30d) && (bool)Call(runtime, "TryTrigger", 30d), "old saves start with both timers cleared");
        }

        private static DamageResult Take(float amount, EnemyController enemy = null, EnemyDamageKind kind = EnemyDamageKind.DirectCombat)
        {
            Call(player.HealthComponent, "StopInvincibilityRoutine");
            return player.TryTakeDamage(new EnemyDamageRequest(amount, enemy, Source, kind));
        }
        private static SavedItemStateData State() => inv.CaptureSavedItems().Single(item => item.itemId == Vein);
        private static Vector3 Position(PlayerController owner) => owner.GetComponent<Rigidbody>().position;
        private static void Prepare(PlayerController owner, Vector3 point)
        {
            owner.SpawnAt(point);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 20, true);
            owner.HealthComponent.ResetHealth();
        }
        private static void CheckResting(float baseSpeed, string label)
        {
            Equal(baseSpeed, player.MoveSpeed, label + " keeps base walking speed");
            Check(State().escapeVeinBuffRemaining == 0 && State().escapeVeinCooldownRemaining == 0, label + " leaves both timers clear");
        }
        private static IEnumerator MeasureWalk(PlayerController owner, float expected, string label)
        {
            float before = Position(owner).x;
            double start = Time.fixedTimeAsDouble;
            for (int i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
            float speed = Mathf.Abs(Position(owner).x - before) / (float)(Time.fixedTimeAsDouble - start);
            Check(Mathf.Abs(expected - speed) < .07f, $"{label}: {speed:F3} m/s, expected {expected:F2}");
        }
        private static IEnumerator Dash(Keyboard keyboard, PlayerController owner)
        {
            Set(owner, "lastDashTime", float.NegativeInfinity);
            yield return null;
            float before = Position(owner).x;
            Keys(keyboard, Key.Space);
            yield return null;
            Keys(keyboard);
            Check(Get<bool>(owner, "isDashing"), "normal dash starts with walking bonus");
            while (Get<bool>(owner, "isDashing")) yield return null;
            float distance = Position(owner).x - before;
            Check(distance > 2.3f, $"ordinary dash traverses the clear Hub lane: {distance:F3} m");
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
            return InputSystem.AddDevice<Keyboard>("120 retreat checks");
        }
        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings original, InputSettings settings)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
}
