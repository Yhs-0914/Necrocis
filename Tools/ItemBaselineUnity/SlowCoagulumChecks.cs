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
    public static class SlowCoagulumChecks
    {
        private const string Item = PlayerItemIds.SlowCoagulumId;
        private const string Cold = PlayerItemIds.FreezingNerveId;
        private const string Bleed = "hemorrhage_organ";
        private const string Clot = PlayerItemIds.ClotDisruptorId;
        private static readonly HealthEffectSource Wound = HealthEffectSource.ForOwner(typeof(SlowCoagulumChecks), "wound");
        private static readonly HealthEffectSource Weak = Wound.WithEffect("weak");
        private static PlayerClassSkillController skills;

        public static void Run() => HubItemPlayMode.Run("coagulum128", new HubItemReport(), owner => Drive(Cases(owner)));

        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-coagulum128PriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -coagulum128PriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 128 report.");
            HubItemPlayMode.Run("coagulum128Continue", new HubItemReport(),
                owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }

        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("coagulum128Visual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Setup(owner);
            Reset();
            var row = inv.ItemEntries.Single(item => item.ItemId == Item);
            Check(inv.ItemEntries.Count == 105 && row.Icon != null && row.Icon == Resources.Load<Sprite>("ItemIcons/" + Item),
                "Hub registers 128 with its own sprite");
            Check(row.CardDescription.Contains("1틱") && row.CardDescription.Contains("최대 1명")
                && row.Description.Contains("부여당 한 번"), "card and full text match the contract");
            string[] catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Item) == CampaignRewardRole.Attack
                && CampaignRewardRules.ChooseOffers(catalog, null, Item, 3).Contains(Item)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Item }, Item, 3).Contains(Item), "128 is a unique attack reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Item }, _ => { }), "real reward panel opens with 128");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Item) && !inv.TryAcquireItem(Item, out _), "reward grants one copy");
            yield return new WaitForSeconds(.25f);

            var target = Target();
            ApplyWound(target);
            var course = Course(target, Wound);
            double startEnd = End(course);
            Melee();
            Check(!Extended(course), "Q cannot add a tick to an unslowed target");
            ApplySlow(target);
            Inflict(target, 10);
            Call(skills, "ExecuteWarriorSkill1Cleave");
            Check(!Extended(course), "W and E cannot add a tick to a slowed target's existing wound");
            Melee();
            Check(Extended(course), "accepted Q queues a bonus tick");
            Melee();
            SameTime(startEnd, End(course), "two qualifying Q hits leave the base deadline unchanged");

            foreach (float duration in new[] { .55f, 1.68f, 2.02f })
            {
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Item } : Array.Empty<string>());
                    target = Target();
                    ApplySlow(target);
                    double start = Time.timeAsDouble;
                    target.StatusEffects.ApplyBleed(duration, .8f, 7, Wound);
                    course = Course(target, Wound);
                    double firstTick = Next(course);
                    var gate = new Gate();
                    using (target.BindDamageGate(gate))
                    {
                        Melee();
                        Check(gate.Ticks(Wound) == 0, "128 never gives an immediate bleed tick");
                        SameTime(firstTick, Next(course), "0.8s cadence stays at its original phase");
                        SameTime(start + duration, End(course), "base expiry retains its original deadline");
                        Melee();
                        while (Time.timeAsDouble < start + duration + .85) yield return null;
                    }
                    var ticks = gate.Hits.Where(hit => hit.source == Wound).ToArray();
                    int expected = (int)Math.Floor(duration / .8d) + (equipped ? 1 : 0);
                    Check(ticks.Length == expected, $"duration={duration}, equipped={equipped} yields {expected} scheduled ticks");
                    for (int i = 0; i < ticks.Length; i++)
                    {
                        Check(Math.Abs(ticks[i].time - firstTick - .8 * i) < .038, "tick keeps its original deadline");
                        Equal(7, ticks[i].damage, "tick keeps its original source and damage");
                    }
                    Check(!target.StatusEffects.IsBleeding, "wound expires normally after the timeline");
                    if (equipped)
                    {
                        ApplyWound(target);
                        course = Course(target, Wound);
                        Melee();
                        Check(Extended(course), "a fresh wound after expiry can queue its own bonus");
                    }
                }
            }

            Reset(Item);
            var group = new[] { Target(-.62f), Target(), Target(.62f) };
            foreach (var foe in group) { ApplyWound(foe); ApplySlow(foe); }
            var gates = new[] { new Gate { Block = DamageBlockReason.Immune }, new Gate(), new Gate() };
            var leases = group.Select((foe, i) => foe.BindDamageGate(gates[i])).ToArray();
            try
            {
                Melee();
                Check(gates.All(gate => gate.Hits.Count == 1) && !Extended(Course(group[0], Wound))
                    && group.Skip(1).Count(foe => Extended(Course(foe, Wound))) == 1,
                    "Q hits three but extends one, and immune Q consumes no slot");
                Melee();
                Check(group.Skip(1).All(foe => Extended(Course(foe, Wound))), "another Q can extend the remaining eligible target");
            }
            finally { foreach (var lease in leases) lease.Dispose(); }

            Reset(Item);
            target = Target();
            ApplySlow(target);
            ApplyWound(target);
            target.StatusEffects.ApplyBleed(4, 1, 2, Weak);
            var strong = Course(target, Wound);
            var weak = Course(target, Weak);
            Melee();
            Check(Extended(strong) && !Extended(weak), "select strongest eligible source by damage rate");
            Melee();
            Check(Extended(weak), "a separately applied weaker source can extend on a later Q");

            foreach (var order in new[] { new[] { Item, Cold, Bleed }, new[] { Bleed, Cold, Item } })
            {
                Reset(order);
                target = Target();
                var source = effects.GetItemHealthEffectSource(Bleed, "bleed");
                Melee();
                course = Course(target, source);
                Check(target.StatusEffects.IsSlowed && !Extended(course), "same-hit slow and bleed cannot qualify " + string.Join("/", order));
                double oldNext = Next(course);
                yield return new WaitForSeconds(.26f);
                double now = Time.timeAsDouble;
                Melee();
                Check(Extended(course), "already present 026 and 029 qualify");
                SameTime(now + 3.2, End(course), "029 refresh uses its ordinary duration");
                SameTime(oldNext, Next(course), "029 refresh and 128 keep next tick");
                yield return new WaitForSeconds(.16f);
                now = Time.timeAsDouble;
                Melee();
                SameTime(now + 3.2, End(course), "another renewal uses its ordinary duration");
            }

            foreach (var order in new[] { new[] { Item, Clot }, new[] { Clot, Item } })
            {
                Reset(order);
                target = Target();
                Set(target, "facingDirection", 0);
                ApplyWound(target);
                ApplySlow(target);
                course = Course(target, Wound);
                double previous = End(course);
                double firstTick = Next(course);
                var gate = new Gate();
                using (target.BindDamageGate(gate)) Melee();
                Check(gate.Ticks(Wound) == 1, "124 advances one original tick " + string.Join("/", order));
                SameTime(firstTick + .8, Next(course), "124 skips the advanced tick's original slot");
                SameTime(previous, End(course), "128 preserves the original deadline");
                Check(Extended(course), "128 queues one tick separately from the advanced tick");
            }

            Reset(Item, Clot);
            target = Target();
            ApplySlow(target);
            target.StatusEffects.ApplyBleed(.55f, .8f, 7, Wound);
            course = Course(target, Wound);
            double queuedAt = Next(course);
            var queuedGate = new Gate();
            using (target.BindDamageGate(queuedGate))
            {
                Melee();
                Inflict(target, 10);
                Check(queuedGate.Ticks(Wound) == 0, "124 leaves the bonus tick at its original cadence");
                yield return new WaitForSeconds(.86f);
                Check(queuedGate.Ticks(Wound) == 1, "the queued bonus ticks once even without an ordinary scheduled tick");
                Check(Math.Abs(queuedAt - queuedGate.Hits.Last().time) < .04, "the 128 bonus arrives at the next original deadline");
            }

            Reset(Item);
            target = Target();
            ApplyWound(target);
            ApplySlow(target);
            Melee();
            var identity = target.LogicalLife;
            var snapshot = target.CaptureSuspension();
            var context = target.SpawnContext;
            target.ReleaseForSuspension(snapshot);
            var resumedObject = new GameObject("128 resumed target");
            resumedObject.SetActive(false);
            fixtures.Add(resumedObject);
            var resumed = resumedObject.AddComponent<EnemyController>();
            resumed.PrepareSuspendedRestore(null, snapshot, context);
            Check(resumed.PublishSuspendedRestore() && ReferenceEquals(identity, resumed.LogicalLife), "same enemy resumes from a chunk snapshot");
            course = Course(resumed, Wound);
            startEnd = End(course);
            Melee();
            Check(Extended(course) && resumed.StatusEffects.IsSlowed, "chunk snapshot preserves slow and extension marker");
            SameTime(startEnd, End(course), "the resumed wound cannot get a second extension");

            Reset(Item, Cold, Bleed);
            target = Target();
            ApplyWound(target);
            ApplySlow(target);
            course = Course(target, Wound);
            Check(SaveService.TrySaveActiveRun(out _), "save 128, 026 and 029 to the real Normal slot");
            var pending = new Gate();
            pending.Callback = _ => inv.RemoveItem(Item);
            using (target.BindDamageGate(pending)) Melee();
            Check(!Extended(course), "removal during direct damage cancels the old Q extension");
            Acquire(Item);
            Melee();
            Check(Extended(course), "new acquisition can extend an eligible wound");
            startEnd = End(course);
            RemoveFromPanel(owner);
            Check(!inv.ContainsItem(Item) && inv.ContainsItem(Cold) && inv.ContainsItem(Bleed), "F8 removes only 128");
            SameTime(startEnd, End(course), "F8 keeps an extension already applied to the enemy");
            Acquire(Item);
            Melee();
            SameTime(startEnd, End(course), "reacquiring 128 cannot extend the same application again");
            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "same-process Continue restores the actual Normal slot");
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Cold) && inv.ContainsItem(Bleed), "same-process Continue restores all three items");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Setup(owner);
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Cold) && inv.ContainsItem(Bleed), "fresh MainMenu Continue restores 128, 026 and 029");
            var target = Target();
            var source = effects.GetItemHealthEffectSource(Bleed, "bleed");
            Inflict(target, 10);
            var course = Course(target, source);
            Check(target.StatusEffects.IsSlowed && !Extended(course), "restored W applies original slow and bleed");
            double start = End(course);
            Melee();
            Check(Extended(course), "first qualifying Q after fresh Continue extends the wound");
            SameTime(start, End(course), "restored 128 preserves the base deadline");
            yield return null;
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            SceneLoader.Instance.LoadBiome(BiomeType.Intestine);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(.85f);
            var map = BiomeManager.Active;
            Vector3 spawn = owner.transform.position;
            Vector3 origin = FindFlatFieldLane(map, spawn, spawn.y - map.GetGroundHeight(spawn), -3, 4);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(origin);
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 3.8f;
            owner.SpawnAt(origin + Vector3.left * 1.15f);
            owner.FaceDirection(PlayerController.Direction.Right);
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(row => row.monsterDefinition != null
                && row.monsterDefinition.tier == MonsterTier.Normal && row.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            InputSettings original = InputSystem.settings;
            InputSettings settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("128 field Q");
            try
            {
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Cold, Bleed, Item } : new[] { Cold, Bleed });
                    Set(attack, "lastMeleeTime", double.NegativeInfinity);
                    Vector3 point = origin + Vector3.right * .85f;
                    point.y = map.GetGroundHeight(point) + rule.heightOffset;
                    var obj = new GameObject("128 field target");
                    fixtures.Add(obj);
                    var target = obj.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                        catalog.progression, 0);
                    target.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(map)));
                    target.SetAiSuppressed(true);
                    target.SuppressExperienceReward = true;
                    target.GetComponent<EnemyContactDamage>().SetDamageActive(false);
                    target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 200, true);
                    var source = effects.GetItemHealthEffectSource(Bleed, "bleed");
                    Inflict(target, 10);
                    double firstTick = Next(Course(target, source));
                    Check(target.StatusEffects.IsSlowed && target.StatusEffects.IsBleeding, "real W applies 026 slow and 029 bleed");
                    string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(dir);
                    var gate = new Gate();
                    using (target.BindDamageGate(gate))
                    {
                        for (int frame = 0; frame < 265; frame++)
                        {
                            if (frame == 25) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
                            if (frame == 26) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (frame == 32)
                            {
                                double hitTime = gate.Hits.Single(hit => hit.source.EffectId.EndsWith("basic/melee", StringComparison.Ordinal)).time;
                                Check(gate.Ticks(source) == 0, "real Q never adds an immediate bleed tick");
                                SameTime(firstTick, Next(Course(target, source)), "real Q preserves the 0.8s schedule");
                                SameTime(hitTime + 3.2, End(Course(target, source)), "real Q refreshes ordinary duration");
                                Check(Extended(Course(target, source)) == equipped, "real Q queues its bonus only with 128");
                            }
                            if (frame == 262)
                            {
                                var ticks = gate.Hits.Where(hit => hit.source == source).ToArray();
                                Check(ticks.Length == (equipped ? 5 : 4), $"field bleed ticks {ticks.Length}, equipped={equipped}");
                                Check(!target.StatusEffects.IsBleeding, "field wound naturally expires");
                                for (int i = 0; i < ticks.Length; i++)
                                    Check(Math.Abs(ticks[i].time - firstTick - .8 * i) < .04, "field tick preserves original phase");
                            }
                            if (frame % 5 != 0) continue;
                            var screen = ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes(Path.Combine(dir, (frame / 5).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                            finally { UnityEngine.Object.Destroy(screen); }
                        }
                    }
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
            }
        }

        private static void Setup(PlayerController owner)
        {
            Begin(owner);
            skills = owner.GetComponent<PlayerClassSkillController>();
            Set(skills, "enemyMask", (LayerMask)(~0));
            Set(attack, "meleeTargetMask", (LayerMask)(~0));
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.position = Origin;
            owner.transform.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            Physics.SyncTransforms();
        }

        private static void RemoveFromPanel(PlayerController owner)
        {
            var panel = owner.GetComponent<PlayerItemTestPanel>();
            Call(panel, "ShowPanel");
            Get<InputField>(panel, "searchField").text = "한랭 응고체";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
        }

        private static void Melee() => Call(attack, "MeleeAttack");
        private static EnemyController Target(float x = 0f) => Enemy(Origin + Vector3.forward * 2 + Vector3.right * x);
        private static void ApplyWound(EnemyController target) => target.StatusEffects.ApplyBleed(4, .8f, 7, Wound);
        private static void ApplySlow(EnemyController target) => target.StatusEffects.ApplyMoveSpeedSlow(.35f, 6, Wound.WithEffect("slow"));
        private static object Course(EnemyController target, HealthEffectSource source) => Call(Get<object>(target.StatusEffects, "bleed"), "Find", source);
        private static double End(object course) => Get<double>(course, "End");
        private static double Next(object course) => Get<double>(course, "Next");
        private static bool Extended(object course) => (bool)course.GetType().GetProperty("HasAddedTick", Fields).GetValue(course);
        private static void SameTime(double expected, double actual, string label)
            => Check(Math.Abs(expected - actual) < .002, $"{label} expected={expected:F3} actual={actual:F3}");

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
    }
}
