using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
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
    public static class BloodtrailReceptorChecks
    {
        private const string Receptor = PlayerItemIds.BloodtrailReceptorId;
        private const string Bleed = PlayerItemIds.HemorrhageOrganId;
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private static readonly HealthEffectSource Wound = HealthEffectSource.ForOwner(typeof(BloodtrailReceptorChecks), "wound");

        private sealed class FlatSurface : IPlayerWorldSurface
        {
            internal Func<Vector3, bool> Accept = _ => true;
            private readonly float height;
            internal FlatSurface(float height) => this.height = height;
            public float TileSize => 10f;
            public float GetGroundHeight(Vector3 position) => height;
            public bool CanMove(Vector3 from, Vector3 to) => Accept(to - from);
        }

        public static void Run() => HubItemPlayMode.Run("bloodtrail", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-bloodtrailPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -bloodtrailPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 123 report.");
            HubItemPlayMode.Run("bloodtrailContinue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("bloodtrailVisual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Vector3 origin = new Vector3(120, owner.transform.position.y, 120);
            var entry = inv.ItemEntries.Single(item => item.ItemId == Receptor);
            Check(inv.ItemEntries.Count == 108, "Hub contains 108 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Receptor), "123 uses its catalog sprite");
            Check(entry.CardDescription.Contains("4m") && entry.CardDescription.Contains("40°")
                && entry.CardDescription.Contains("+0.55"), "123 card includes its range, cone and speed");
            string[] catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Receptor) == CampaignRewardRole.Utility
                && CampaignRewardRules.ChooseOffers(catalog, null, Receptor, 3).Contains(Receptor)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Receptor }, Receptor, 3).Contains(Receptor), "123 is a unique utility reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Receptor }, _ => { }), "real 123 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Receptor) && !inv.TryAcquireItem(Receptor, out _), "reward grants one copy");
            CheckBoundaries(origin);

            var surface = new FlatSurface(origin.y);
            var oldSurface = PlayerWorldBindings.ResolveSurface;
            PlayerWorldBindings.ResolveSurface = () => surface;
            var keyboard = AddKeyboard(out var settings, out var original);
            try
            {
                yield return new WaitForSeconds(.6f);
                Reset(Receptor, Bleed);
                var target = Enemy(origin + Vector3.right * 3.7f);
                yield return Position(keyboard, origin);
                yield return Walk(keyboard, Key.RightArrow, 10, "healthy enemy has no speed bonus");
                yield return Position(keyboard, origin);
                Inflict(target, 10);
                Check(target.StatusEffects.IsBleeding, "actual player W applies the owned 029 bleed");
                Equal(10, owner.MoveSpeed, "stationary player has no bonus");
                yield return Walk(keyboard, Key.RightArrow, 10.55f, "actual horizontal pursuit");
                yield return Position(keyboard, origin);
                yield return Walk(keyboard, Key.UpArrow, 10, "sideways walking stays at base");
                yield return Position(keyboard, origin);
                yield return Walk(keyboard, Key.LeftArrow, 10, "walking away stays at base");
                yield return Position(keyboard, origin);
                Keys(keyboard, Key.RightArrow, Key.UpArrow);
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                Equal(10, owner.MoveSpeed, "45-degree diagonal outside the cone stays at base");
                Keys(keyboard);

                Reset(Receptor);
                var near = Enemy(origin + Vector3.left * 1.4f);
                var far = Enemy(origin + Vector3.right * 3.6f);
                WoundEnemy(far);
                yield return Position(keyboard, origin);
                yield return Walk(keyboard, Key.RightArrow, 10.55f, "closer healthy enemy is ignored");
                yield return Position(keyboard, origin);
                WoundEnemy(near);
                yield return Walk(keyboard, Key.RightArrow, 10, "closer bleeding target is chosen even when its direction fails", 2);
                for (int i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
                Equal(10.55f, owner.MoveSpeed, "continuing straight retargets as the forward enemy becomes closer");
                yield return Position(keyboard, origin);
                Check(near.TryTakeDamage(1000, Wound).Died, "nearer target dies through actual damage");
                yield return Walk(keyboard, Key.RightArrow, 10.55f, "dead nearer enemy releases selection to next bleeding enemy");
                Keys(keyboard);
                far.gameObject.SetActive(false);
                yield return Position(keyboard, origin);
                yield return Walk(keyboard, Key.RightArrow, 10, "inactive target cannot grant speed");

                Reset(Receptor);
                target = Enemy(origin + Vector3.right * 3.7f);
                yield return Position(keyboard, origin);
                WoundEnemy(target, .26f);
                Keys(keyboard, Key.RightArrow);
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                Equal(10.55f, owner.MoveSpeed, "short bleed still grants the full bonus");
                while (target.StatusEffects.IsBleeding) yield return null;
                yield return new WaitForFixedUpdate();
                Equal(10, owner.MoveSpeed, "expiration removes the chase bonus while input stays held");

                Reset(Receptor);
                target = Enemy(origin + Vector3.forward * 3.7f);
                WoundEnemy(target);
                surface.Accept = delta => Mathf.Abs(delta.x) < .0001f;
                yield return Position(keyboard, origin);
                Keys(keyboard, Key.RightArrow, Key.UpArrow);
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                Equal(10.55f, owner.MoveSpeed, "accepted forward wall slide qualifies even when diagonal input was 45 degrees off");
                yield return MeasureSpeed(10.55f / Mathf.Sqrt(2), "bonus follows the actual forward slide");

                Reset(Receptor);
                target = Enemy(origin + new Vector3(2.35f, 0, 2.35f));
                WoundEnemy(target);
                surface.Accept = delta => Mathf.Abs(delta.z) < .0001f;
                yield return Position(keyboard, origin);
                Keys(keyboard, Key.RightArrow, Key.UpArrow);
                for (int i = 0; i < 4; i++) yield return new WaitForFixedUpdate();
                Equal(10, owner.MoveSpeed, "rejected diagonal cannot boost a side slide");
                yield return MeasureSpeed(10 / Mathf.Sqrt(2), "side slide uses normal displacement");

                Reset(Receptor);
                target = Enemy(origin + Vector3.right * 3.7f);
                WoundEnemy(target);
                yield return Position(keyboard, origin);
                surface.Accept = delta => delta.magnitude <= 10f * Time.fixedDeltaTime + .001f;
                yield return Walk(keyboard, Key.RightArrow, 10, "ordinary step still fits when the boosted step is rejected");
                yield return Position(keyboard, origin);
                surface.Accept = _ => false;
                Vector3 before = Position();
                Keys(keyboard, Key.RightArrow);
                for (int i = 0; i < 5; i++) yield return new WaitForFixedUpdate();
                Equal(0, Vector3.Distance(Position(), before), "fully blocked walk does not move");
                Equal(10, owner.MoveSpeed, "fully blocked input grants no speed");
                surface.Accept = _ => true;
                using (owner.MovementExecutions.TryAcquire(owner))
                {
                    Check(owner.TryMoveByWorld(Vector3.right * .3f), "controlled forced move is accepted");
                    yield return new WaitForFixedUpdate();
                    Equal(10, owner.MoveSpeed, "separate movement execution does not trigger pursuit");
                }

                foreach (var order in new[] { new[] { Receptor, Bleed, Sole }, new[] { Sole, Bleed, Receptor } })
                {
                    Reset(order);
                    target = Enemy(origin + Vector3.right * 6.2f);
                    Inflict(target, 10);
                    yield return Position(keyboard, origin);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    Set(owner, "lastDashTime", float.NegativeInfinity);
                    Keys(keyboard, Key.Space);
                    yield return null;
                    Keys(keyboard);
                    Check(Get<bool>(owner, "isDashing"), "native ordinary dash starts");
                    Equal(10, owner.MoveSpeed, "dash has no 123 walking modifier");
                    while (Get<bool>(owner, "isDashing")) yield return null;
                    Equal(13, owner.MoveSpeed, "111 remains after ordinary dash");
                    yield return Walk(keyboard, Key.RightArrow, 13.55f, "111 and 123 add after native dash in " + string.Join("/", order));
                }

                Reset(Receptor, Bleed);
                target = Enemy(origin + Vector3.right * 3.7f);
                WoundEnemy(target, 8);
                yield return Position(keyboard, origin);
                yield return Walk(keyboard, Key.RightArrow, 10.55f, "eligible before F8 and save");
                Check(SaveService.TrySaveActiveRun(out _), "save 123 and 029 to the real Normal slot");
                var panel = owner.GetComponent<PlayerItemTestPanel>();
                Call(panel, "ShowPanel");
                Get<InputField>(panel, "searchField").text = "혈흔 추적기";
                Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                Call(panel, "HidePanel");
                Check(!inv.ContainsItem(Receptor) && inv.ContainsItem(Bleed), "F8 removes only 123");
                Equal(10, owner.MoveSpeed, "F8 removal immediately clears chase speed");
                Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                    "same-process Continue restores the actual Normal slot");
                Check(inv.ContainsItem(Receptor) && inv.ContainsItem(Bleed), "actual slot restores 123 and 029");
                yield return Position(keyboard, origin);
                Equal(10, owner.MoveSpeed, "restored ownership does not create stale movement bonus");
                if (target != null) target.gameObject.SetActive(false);
                WoundEnemy(Enemy(origin + Vector3.right * 3.7f));
                yield return Walk(keyboard, Key.RightArrow, 10.55f, "a fresh qualifying step works after restoration");
            }
            finally
            {
                PlayerWorldBindings.ResolveSurface = oldSurface;
                ReleaseKeyboard(keyboard, settings, original);
            }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(inv.ContainsItem(Receptor) && inv.ContainsItem(Bleed), "fresh MainMenu Continue restores 123 and 029");
            Vector3 origin = new Vector3(120, owner.transform.position.y, 120);
            var oldSurface = PlayerWorldBindings.ResolveSurface;
            var surface = new FlatSurface(origin.y);
            PlayerWorldBindings.ResolveSurface = () => surface;
            var keyboard = AddKeyboard(out var settings, out var original);
            try
            {
                var foe = Enemy(origin + Vector3.right * 3.7f);
                yield return Position(keyboard, origin);
                Equal(10, owner.MoveSpeed, "fresh Continue has base speed when idle");
                Inflict(foe, 10);
                yield return Walk(keyboard, Key.RightArrow, 10.55f, "fresh Continue measures real pursuit with restored items");
            }
            finally
            {
                PlayerWorldBindings.ResolveSurface = oldSurface;
                ReleaseKeyboard(keyboard, settings, original);
            }
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            SceneLoader.Instance.LoadBiome(BiomeType.Intestine);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(.85f);
            var map = BiomeManager.Active;
            Vector3 spawn = owner.transform.position;
            Vector3 origin = FindFlatFieldLane(map, spawn, spawn.y - map.GetGroundHeight(spawn), -2, 6);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(origin + Vector3.right * 1.5f);
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 3.75f;
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(x => x.monsterDefinition != null
                && x.monsterDefinition.tier == MonsterTier.Normal && x.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var keyboard = AddKeyboard(out var settings, out var original);
            try
            {
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Bleed, Receptor } : new[] { Bleed });
                    yield return Position(keyboard, origin);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    Vector3 point = origin + Vector3.right * 3.85f;
                    point.y = map.GetGroundHeight(point) + rule.heightOffset;
                    var obj = new GameObject("123 field target");
                    fixtures.Add(obj);
                    var foe = obj.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                    foe.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(map)));
                    foe.SetAiSuppressed(true);
                    foe.SuppressExperienceReward = true;
                    foe.GetComponent<EnemyContactDamage>().SetDamageActive(false);
                    foe.Stats.SetBaseStat(CharacterStatType.MaxHealth, 60, true);
                    Inflict(foe, 10);
                    Check(foe.StatusEffects.IsBleeding, "real player projectile establishes bleed on the Intestine enemy");
                    string directory = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(directory);
                    double start = 0;
                    float startX = 0;
                    for (int frame = 0; frame < 42; frame++)
                    {
                        Keys(keyboard, frame >= 8 && frame < 26 ? new[] { Key.RightArrow } : Array.Empty<Key>());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (frame == 13)
                        {
                            start = Time.fixedTimeAsDouble;
                            startX = Position().x;
                            Equal(equipped ? 10.55f : 10f, owner.MoveSpeed, "field keyboard pursuit uses the expected stat");
                        }
                        if (frame == 24)
                        {
                            float speed = (Position().x - startX) / (float)(Time.fixedTimeAsDouble - start);
                            Check(Mathf.Abs(speed - (equipped ? 10.55f : 10f)) < .08f, $"actual Intestine pursuit {speed:F3}m/s, equipped={equipped}");
                        }
                        if (frame % 2 != 0) continue;
                        var screen = ScreenCapture.CaptureScreenshotAsTexture();
                        try { File.WriteAllBytes(Path.Combine(directory, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                        finally { UnityEngine.Object.Destroy(screen); }
                    }
                    Equal(10, owner.MoveSpeed, "stopping clears speed in the field");
                }
            }
            finally { ReleaseKeyboard(keyboard, settings, original); }
        }

        private static void CheckBoundaries(Vector3 origin)
        {
            var runtime = typeof(PlayerController).Assembly.GetType("Necrocis.BloodtrailReceptor", true);
            const BindingFlags staticMethods = BindingFlags.Static | BindingFlags.NonPublic;
            var find = runtime.GetMethod("FindHeading", staticMethods);
            var accepts = runtime.GetMethod("IsHeadingToward", staticMethods);
            var atEdge = Enemy(origin + Vector3.right * 4);
            WoundEnemy(atEdge);
            Check((Vector3)find.Invoke(null, new object[] { origin }) == Vector3.right, "horizontal 4.00m is included");
            atEdge.gameObject.SetActive(false);
            WoundEnemy(Enemy(origin + Vector3.right * 4.01f));
            Check((Vector3)find.Invoke(null, new object[] { origin }) == Vector3.zero, "horizontal 4.01m is excluded");
            foreach (float angle in new[] { -40.1f, -40f, 40f, 40.1f })
            {
                Vector3 step = Quaternion.Euler(0, angle, 0) * Vector3.right;
                Check((bool)accepts.Invoke(null, new object[] { step, Vector3.right }) == (Mathf.Abs(angle) <= 40),
                    "inclusive cone boundary " + angle);
            }
        }

        private static void WoundEnemy(EnemyController enemy, float seconds = 5)
            => enemy.StatusEffects.ApplyBleed(seconds, .17f, .1f, Wound);
        private static Vector3 Position() => player.GetComponent<Rigidbody>().position;
        private static IEnumerator Position(Keyboard keyboard, Vector3 origin)
        {
            Keys(keyboard);
            player.SpawnAt(origin);
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
        }
        private static IEnumerator Walk(Keyboard keyboard, Key key, float expected, string label, int steps = 6)
        {
            Keys(keyboard, key);
            for (int i = 0; i < 3; i++) yield return new WaitForFixedUpdate();
            Equal(expected, player.MoveSpeed, label + " stat");
            yield return MeasureSpeed(expected, label, steps);
        }
        private static IEnumerator MeasureSpeed(float expected, string label, int steps = 6)
        {
            Vector3 before = Position();
            double start = Time.fixedTimeAsDouble;
            for (int i = 0; i < steps; i++) yield return new WaitForFixedUpdate();
            Vector3 delta = Position() - before;
            delta.y = 0;
            float speed = delta.magnitude / (float)(Time.fixedTimeAsDouble - start);
            Check(Mathf.Abs(speed - expected) < .09f, $"{label}: {speed:F3}m/s (expected {expected:F3})");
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
        private static Keyboard AddKeyboard(out InputSettings settings, out InputSettings original)
        {
            original = InputSystem.settings;
            settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            return InputSystem.AddDevice<Keyboard>("123 movement test");
        }
        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings settings, InputSettings original)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
}
