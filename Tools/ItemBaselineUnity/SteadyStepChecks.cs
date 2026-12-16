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
    public static class SteadyStepChecks
    {
        private const string Steady = PlayerItemIds.SteadyStepId;
        private const string Shield = PlayerItemIds.PlateletMembraneId;
        private const string Nerve = PlayerItemIds.CornerNerveId;
        private const string Twin = PlayerItemIds.TwinStepId;
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private const string Mucus = PlayerItemIds.FrictionMucusId;
        private const string Pad = PlayerItemIds.LandingPadId;
        private static readonly string[] Combo = { Steady, Sole, Mucus, PlayerItemIds.AfterimageFiberId,
            PlayerItemIds.ElasticJointId, PlayerItemIds.PressurePouchId, Pad, Nerve, Twin };
        private const float BaselineDistance = .8f;

        private sealed class Surface : IPlayerWorldSurface
        {
            private readonly float height;
            internal bool blockWalking;
            internal float requestedPush;
            internal Surface(float height) => this.height = height;
            public float TileSize => 10f;
            public float GetGroundHeight(Vector3 position) => height;
            public bool CanMove(Vector3 from, Vector3 to)
            {
                Vector3 delta = to - from;
                if (Mathf.Abs(delta.z) > .0001f) requestedPush = Mathf.Abs(delta.z);
                return !blockWalking || Mathf.Abs(delta.x) < .001f;
            }
        }

        public static void Run() => HubItemPlayMode.Run("steady", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-steadyPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -steadyPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 119 report.");
            HubItemPlayMode.Run("steadyContinue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("steadyVisual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Vector3 origin = new Vector3(120, owner.transform.position.y, 120);
            var entry = inv.ItemEntries.Single(item => item.ItemId == Steady);
            Check(inv.ItemEntries.Count == 105, "Hub contains 105 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Steady), "119 uses the original catalog sprite");
            Check(entry.CardDescription.Contains("밀침 무효") && entry.CardDescription.Contains("+1")
                && entry.CardDescription.Contains("0.8초") && entry.CardDescription.Contains("6초"), "119 card matches guard and timers");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Steady) == CampaignRewardRole.Survival
                && CampaignRewardRules.ChooseOffers(catalog, null, Steady, 3).Contains(Steady)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Steady }, Steady, 3).Contains(Steady), "119 is a unique survival reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Steady }, _ => { }), "real 119 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Steady) && !inv.TryAcquireItem(Steady, out _), "reward grants one copy");

            var surface = new Surface(origin.y);
            var oldSurface = PlayerWorldBindings.ResolveSurface;
            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                yield return new WaitForSeconds(.7f);
                PlayerWorldBindings.ResolveSurface = () => surface;
                Reset();
                var enemy = CreateEnemy(origin, false, EnemyEncounterRole.Field);
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, .8f, 4f, "baseline while walking");
                Acquire(Steady);
                yield return Position(keys, origin, walk: false);
                yield return Contact(enemy, surface, .8f, 4f, "119 at rest");
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, 0f, 4f, "first contact while walking", repeatGuardedContact: true);
                Equal(11f, owner.MoveSpeed, "119 immediately adds one to movement speed");
                var triggered = State();
                Check(triggered.steadyStepBuffRemaining is > .69 and <= .8
                    && triggered.steadyStepCooldownRemaining is > 5.89 and <= 6, "guard starts the 0.8s boost and 6s cooldown");
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, .8f, 4f, "next walking contact during cooldown");
                yield return new WaitForSeconds((float)State().steadyStepBuffRemaining + .06f);
                Equal(10f, owner.MoveSpeed, "movement speed returns to base at expiry");
                yield return new WaitForSeconds((float)State().steadyStepCooldownRemaining + .06f);
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, 0f, 4f, "119 blocks again after six seconds");
                Reset(Steady);
                enemy = CreateEnemy(origin, false, EnemyEncounterRole.Field);

                surface.blockWalking = true;
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, .8f, 4f, "blocked walking input");
                surface.blockWalking = false;
                var elite = CreateEnemy(origin, true, EnemyEncounterRole.Field);
                yield return Position(keys, origin, walk: true);
                yield return Contact(elite, surface, .8f, elite.CreateContactDamage(4).Amount, "elite contact");
                var boss = CreateEnemy(origin, false, EnemyEncounterRole.Boss);
                yield return Position(keys, origin, walk: true);
                yield return Contact(boss, surface, .8f, boss.CreateContactDamage(4).Amount, "boss contact");
                yield return Position(keys, origin, walk: true);
                Check(owner.BeginBossDisplacement(), "boss scripted movement starts");
                owner.SetBossDisplacementPosition(origin + Vector3.back * .8f);
                Equal(.8f, origin.z - PlayerPosition.z, "scripted boss displacement is unchanged");
                owner.EndBossDisplacement();
                yield return Position(keys, origin, walk: false);
                using (owner.MovementExecutions.TryAcquire(owner))
                {
                    yield return Hold(keys, Key.RightArrow, .10f);
                    yield return Contact(enemy, surface, .8f, 4f, "separate movement execution");
                }
                yield return Position(keys, origin, walk: false);
                Set(owner, "lastDashTime", float.NegativeInfinity);
                owner.FaceDirection(PlayerController.Direction.Right);
                Keys(keys, Key.Space);
                yield return null;
                Keys(keys);
                Check(Get<bool>(owner, "isDashing"), "native dash starts");
                yield return Contact(enemy, surface, .8f, 0f, "native invincible dash keeps existing contact displacement");
                yield return new WaitForSeconds(.2f);

                Reset(Steady, Shield);
                enemy = CreateEnemy(origin, false, EnemyEncounterRole.Field);
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, 0f, 0f, "full shield absorption prevents contact displacement", hit: 1f);

                foreach (var order in new[] { Combo, Combo.Reverse().ToArray() })
                {
                    Reset(order);
                    owner.SpawnAt(origin);
                    Physics.SyncTransforms();
                    float half = owner.HitCollider.bounds.extents.z;
                    Wall(new Vector3(origin.x, owner.HitCollider.bounds.min.y + .75f, origin.z + half + .5f),
                        new Vector3(32, 2, .2f));
                    enemy = CreateEnemy(origin, false, EnemyEncounterRole.Field);
                    yield return Position(keys, origin, walk: true);
                    Equal(12f, owner.MoveSpeed, "117 still boosts ordinary walking in " + string.Join("/", order));
                    yield return Contact(enemy, surface, 0f, 0f, "116 blocks damage and contact displacement");
                    Check(State().steadyStepCooldownRemaining == 0, "116 does not consume the 119 charge");
                    yield return Position(keys, origin, walk: true);
                    yield return Contact(enemy, surface, 0f, 4f, "119 still works in " + string.Join("/", order));
                    Equal(13f, owner.MoveSpeed, "117 and 119 combine while walking near the wall");
                    var items = inv.CaptureSavedItems();
                    Check(items.Single(x => x.itemId == Twin).twinStepCooldownRemaining == 0 &&
                        items.Single(x => x.itemId == Pad).landingPadCooldownRemaining > 0, "contact spends 116 protection and leaves dash items idle");
                }

                yield return Position(keys, origin, walk: false);
                var saved = State();
                Check(SaveService.TrySaveActiveRun(out _), "save all nine movement items to a Normal slot");
                var panel = owner.GetComponent<PlayerItemTestPanel>();
                Call(panel, "ShowPanel");
                Get<InputField>(panel, "searchField").text = Steady;
                Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                Call(panel, "HidePanel");
                Check(!inv.ContainsItem(Steady) && Combo.Skip(1).All(inv.ContainsItem), "F8 removes only 119");
                Equal(10f, owner.MoveSpeed, "F8 removes the live movement bonus");
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, .8f, 4f, "after F8 removal");
                yield return Position(keys, origin, walk: false);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                    "restore the actual Normal slot");
                Check(Combo.All(inv.ContainsItem), "same process restores 119 and the other movement items");
                Check(Math.Abs(State().steadyStepBuffRemaining - saved.steadyStepBuffRemaining) < .04
                    && Math.Abs(State().steadyStepCooldownRemaining - saved.steadyStepCooldownRemaining) < .04,
                    "stored 119 boost and cooldown restore");
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, .8f, 4f, "restored 119 cooldown still applies");
                yield return new WaitForSeconds((float)State().steadyStepCooldownRemaining + .05f);
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, 0f, 4f, "restored 119 triggers after cooldown");
                Check(SaveService.TrySaveActiveRun(out _), "save a freshly used 119 guard for cold Continue");
            }
            finally
            {
                PlayerWorldBindings.ResolveSurface = oldSurface;
                ReleaseKeyboard(keys, original, settings);
            }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(Combo.All(inv.ContainsItem), "fresh MainMenu Continue restores all nine movement items");
            Check(State().steadyStepCooldownRemaining > 4, "fresh Continue preserves the running cooldown");
            Vector3 origin = new Vector3(120, owner.transform.position.y, 120);
            var surface = new Surface(origin.y);
            var oldSurface = PlayerWorldBindings.ResolveSurface;
            PlayerWorldBindings.ResolveSurface = () => surface;
            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                var enemy = CreateEnemy(origin, false, EnemyEncounterRole.Field);
                yield return Position(keys, origin, walk: false);
                yield return Contact(enemy, surface, .8f, 4f, "fresh process at rest");
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, .8f, 4f, "fresh process still respects the cooldown");
                yield return new WaitForSeconds((float)State().steadyStepCooldownRemaining + .05f);
                yield return Position(keys, origin, walk: true);
                yield return Contact(enemy, surface, 0f, 4f, "fresh process triggers after cooldown");
            }
            finally
            {
                PlayerWorldBindings.ResolveSurface = oldSurface;
                ReleaseKeyboard(keys, original, settings);
            }
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            SceneLoader.Instance.LoadBiome(BiomeType.Intestine);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(.85f);
            var biome = BiomeManager.Active;
            Vector3 spawn = owner.transform.position;
            Vector3 origin = FindFlatFieldLane(biome, spawn, spawn.y - biome.GetGroundHeight(spawn), -2, 9);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(origin + Vector3.right * 2.4f);
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 4.6f;
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(x => x.monsterDefinition != null
                && x.monsterDefinition.tier == MonsterTier.Normal && x.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                float baseline = 0f;
                float firstLoss = 0f;
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Steady } : Array.Empty<string>());
                    owner.SpawnAt(origin);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 20, true);
                    owner.HealthComponent.ResetHealth();
                    Vector3 point = origin + Vector3.right * 2.8f + Vector3.forward * .27f;
                    point.y = biome.GetGroundHeight(point) + rule.heightOffset;
                    var foeObject = new GameObject("119 field contact");
                    fixtures.Add(foeObject);
                    var foe = foeObject.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition,
                        catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                    foe.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(biome)));
                    foe.SetAiSuppressed(true);
                    var contact = foe.GetComponent<EnemyContactDamage>();
                    contact.Configure(foe, true, 4, BaselineDistance);
                    var frames = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(frames);
                    bool hit = false;
                    bool sawBoost = false;
                    Vector3 before = default;
                    float contactLoss = 0;
                    float projection = 0;
                    Action<CharacterStats, CharacterHealthChangedEventArgs> capture = (_, change) =>
                    {
                        if (hit || change.CurrentValue >= change.PreviousValue) return;
                        before = PlayerPosition;
                        Vector3 direction = owner.transform.position - foe.transform.position;
                        direction.y = 0;
                        projection = direction.normalized.z;
                        contactLoss = change.PreviousValue - change.CurrentValue;
                        hit = true;
                        contact.SetDamageActive(false);
                    };
                    owner.Stats.HealthChanged += capture;
                    try
                    {
                        for (int frame = 0; frame < 52; frame++)
                        {
                            Keys(keyboard, frame >= 7 && !hit ? new[] { Key.RightArrow } : Array.Empty<Key>());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            sawBoost |= hit && Mathf.Approximately(owner.MoveSpeed, 11f);
                            if (frame % 2 != 0) continue;
                            var screen = ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes(Path.Combine(frames, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                            finally { UnityEngine.Object.Destroy(screen); }
                        }
                    }
                    finally { owner.Stats.HealthChanged -= capture; }
                    Check(hit && Mathf.Abs(projection) > .15f, "real Intestine PhysX contact damages the walking player");
                    float moved = Mathf.Abs((PlayerPosition.z - before.z) / projection);
                    float expected = equipped ? 0f : .8f;
                    Check(Mathf.Abs(moved - expected) < .025f, $"native Intestine contact displacement {moved:F3}m, equipped={equipped}");
                    Check(sawBoost == equipped, "real contact displays the movement bonus when equipped");
                    if (equipped)
                    {
                        Check(baseline > .75f && moved < .025f, "equipped guard cancels the entire measured displacement");
                        Equal(firstLoss, contactLoss, "119 does not change contact HP loss");
                    }
                    else { baseline = moved; firstLoss = contactLoss; }
                }
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static EnemyController CreateEnemy(Vector3 ownerOrigin, bool elite, EnemyEncounterRole role)
        {
            Vector3 away = ownerOrigin + Vector3.forward * 10f;
            var obj = new GameObject("119 contact fixture");
            fixtures.Add(obj);
            var foe = obj.AddComponent<EnemyController>();
            var rule = new EnemySpawnRuleConfig { name = "119 contact", maxHealth = 1000, expReward = 0,
                isElite = elite, enableContactDamage = false, scale = Vector3.one };
            foe.ConfigureWithContext(null, rule, away, away, new EnemySpawnContext(null, null, role));
            foe.SetAiSuppressed(true);
            return foe;
        }
        private static Vector3 PlayerPosition => player.GetComponent<Rigidbody>()?.position ?? player.transform.position;
        private static SavedItemStateData State() => inv.CaptureSavedItems().Single(item => item.itemId == Steady);

        private static IEnumerator Contact(EnemyController foe, Surface surface, float expected, float hp, string label,
            float hit = 4f, bool repeatGuardedContact = false)
        {
            Vector3 before = PlayerPosition;
            float health = player.Stats.CurrentHealth;
            PlaceContactFixture(foe, before + Vector3.forward * .15f);
            Physics.SyncTransforms();
            var contact = foe.GetComponent<EnemyContactDamage>();
            contact.Configure(foe, true, hit, BaselineDistance);
            surface.requestedPush = 0;
            bool applied = contact.TryApplyTo(player);
            if (repeatGuardedContact)
            {
                Check(contact.TryApplyTo(player), "same guarded overlap still registers during hit protection");
                Equal(0f, surface.requestedPush, "repeated collision callback does not push the guard");
            }
            contact.SetDamageActive(false);
            PlaceContactFixture(foe, before + Vector3.forward * 10f);
            Check(applied == (expected > 0 || hp > 0), label + " contact result");
            Equal(expected, surface.requestedPush, label + " requested push");
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Equal(expected, before.z - PlayerPosition.z, label + " actual push");
            Equal(hp, health - player.Stats.CurrentHealth, label + " HP loss");
        }
        private static void PlaceContactFixture(EnemyController foe, Vector3 point)
        {
            foe.SetPositionFromExternalPattern(point);
            foe.transform.position = point;
        }
        private static IEnumerator Position(Keyboard keys, Vector3 origin, bool walk)
        {
            Keys(keys);
            player.SpawnAt(origin);
            player.FaceDirection(PlayerController.Direction.Right);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 20, true);
            player.HealthComponent.ResetHealth();
            yield return null;
            if (walk) Keys(keys, Key.RightArrow);
            yield return new WaitForSeconds(.08f);
        }
        private static IEnumerator Hold(Keyboard keys, Key key, float time)
        {
            Keys(keys, key);
            yield return new WaitForSeconds(time);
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
            return InputSystem.AddDevice<Keyboard>("119 contact checks");
        }
        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings original, InputSettings settings)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
}
