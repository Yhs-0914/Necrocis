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
    public static class NerveWickChecks
    {
        private const string Item = PlayerItemIds.NerveWickId;
        private const string Poison = "dilute_mucosa";
        private const string Bleed = "hemorrhage_organ";
        private static readonly HealthEffectSource Seed = HealthEffectSource.ForOwner(typeof(NerveWickChecks), "seed");
        private static PlayerClassSkillController skills;

        public static void Run() => HubItemPlayMode.Run("wick127", new HubItemReport(), owner => Drive(Cases(owner)));

        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-wick127PriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -wick127PriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 127 report.");
            HubItemPlayMode.Run("wick127Continue", new HubItemReport(),
                owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }

        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("wick127Visual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Setup(owner);
            Clear();
            var entry = inv.ItemEntries.Single(item => item.ItemId == Item);
            Check(inv.ItemEntries.Count == 105 && entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Item),
                "Hub registers 127 with its own sprite");
            Check(entry.CardDescription.Contains("첫 중독") && entry.CardDescription.Contains("25%")
                && entry.Description.Contains("모든 독") && entry.Description.Contains("5초"), "card and details match the contract");
            string[] catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Item) == CampaignRewardRole.Attack
                && CampaignRewardRules.ChooseOffers(catalog, null, Item, 3).Contains(Item)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Item }, Item, 3).Contains(Item), "127 is a unique attack reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Item }, _ => { }), "real reward panel opens with 127");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Item) && !inv.TryAcquireItem(Item, out _), "reward grants one copy");
            yield return new WaitForSeconds(.25f);

            var target = Target();
            ApplyBleed(target);
            var gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Inflict(target, 10);
                Check(!target.StatusEffects.IsPoisoned && Ignitions(gate) == 0, "127 itself does not apply poison");
                target.StatusEffects.ApplyPoison(3, 1, 1, Seed.WithEffect("external"));
                Check(target.StatusEffects.IsPoisoned && Ignitions(gate) == 0, "non-attack poison does not trigger 127");
                Acquire(Poison);
                Inflict(target, 10);
                Check(Ignitions(gate) == 0, "second poison source does not trigger 127");
            }

            foreach (var order in new[] { new[] { Item, Poison, Bleed }, new[] { Bleed, Poison, Item } })
            {
                Clear(order);
                target = Target();
                gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    Melee();
                    Check(target.StatusEffects.IsPoisoned && target.StatusEffects.IsBleeding && Ignitions(gate) == 0,
                        "a hit adding both statuses does not trigger " + string.Join("/", order));
                    Melee();
                    Check(Ignitions(gate) == 0, "Q refresh does not trigger");
                }
                target.gameObject.SetActive(false);
                target = Target();
                ApplyBleed(target);
                gate = new Gate();
                float hp = target.Stats.CurrentHealth;
                using (target.BindDamageGate(gate)) Melee();
                Check(gate.Hits.Count == 2 && Ignitions(gate) == 1 && target.StatusEffects.IsPoisoned, "already bleeding target ignites once");
                Equal(10, Bonus(gate), "40 attack power gives 10 immediate damage");
                Equal(50, hp - target.Stats.CurrentHealth, "Q base 40 plus separate 10 HP in either item order");
                target.gameObject.SetActive(false);
                target = Target();
                ApplyBleed(target);
                gate = new Gate();
                using (target.BindDamageGate(gate)) Inflict(target, 2);
                Equal(10, Bonus(gate), "W damage and another enemy's timer do not set this target's payload");
            }

            Clear(Item, Poison);
            target = Target();
            ApplyBleed(target);
            Inflict(target, 10);
            var life = target.LogicalLife;
            var snapshot = target.CaptureSuspension();
            var context = target.SpawnContext;
            target.ReleaseForSuspension(snapshot);
            var resumedObject = new GameObject("127 resumed target");
            resumedObject.SetActive(false);
            fixtures.Add(resumedObject);
            var resumed = resumedObject.AddComponent<EnemyController>();
            resumed.PrepareSuspendedRestore(null, snapshot, context);
            Check(resumed.PublishSuspendedRestore() && ReferenceEquals(life, resumed.LogicalLife), "chunk resumes the same logical enemy");
            yield return new WaitForSeconds(2.1f);
            gate = new Gate();
            using (resumed.BindDamageGate(gate))
            {
                Check(resumed.StatusEffects.IsBleeding && !resumed.StatusEffects.IsPoisoned, "poison expires on the resumed bleeding enemy");
                Inflict(resumed, 10);
                Check(Ignitions(gate) == 0 && resumed.StatusEffects.IsPoisoned, "chunk suspension does not reset 127 cooldown");
            }

            Clear(Item, Poison);
            target = Target();
            ApplyBleed(target);
            gate = new Gate { Block = DamageBlockReason.Immune };
            using (target.BindDamageGate(gate))
            {
                Inflict(target, 10);
                Check(!target.StatusEffects.IsPoisoned && Ignitions(gate) == 0, "immune primary generates no poison or ignition");
                gate.Block = DamageBlockReason.None;
                double start = Time.timeAsDouble;
                Inflict(target, 10);
                while (Time.timeAsDouble < start + 2.12) yield return null;
                Check(!target.StatusEffects.IsPoisoned, "short poison has ended");
                Inflict(target, 10);
                Check(target.StatusEffects.IsPoisoned && Ignitions(gate) == 1, "a clean-to-poison transition inside five seconds cannot ignite");
                while (Time.timeAsDouble < start + 5.06) yield return null;
                Inflict(target, 10);
                var procs = gate.Hits.Where(hit => IsIgnition(hit.source)).ToArray();
                Check(procs.Length == 2 && procs[1].time - procs[0].time >= 5, "a new transition re-arms after five seconds");
                target.StatusEffects.ApplyPoison(8, 8, 1, Seed.WithEffect("long-poison"));
                while (Time.timeAsDouble < start + 10.18) yield return null;
                Inflict(target, 10);
                Check(Ignitions(gate) == 2 && target.StatusEffects.IsPoisoned, "even past cooldown an active second source blocks a new ignition");
            }

            Clear(Item, Poison);
            target = Target();
            ApplyBleed(target);
            gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Hit(Shot(target.transform.position, Vector3.forward, 10, Projectile.SpawnKind.SplitChild), target);
                Check(target.StatusEffects.IsPoisoned && Ignitions(gate) == 0, "split child can still poison but cannot ignite");
            }
            foreach (bool auxiliary in new[] { false, true })
            {
                Clear(Item, Poison, "beam_organ");
                target = Target();
                ApplyBleed(target);
                gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    Call(attack, "FireBeamWithProfile", Vector3.forward, (BasicAttackDamage)10f, 10f, HealthEffectSource.Legacy,
                        new BeamAttackProfile(4, 1m), default(ExplosionAttackProfile), (Vector3?)Origin, auxiliary);
                    Check(target.StatusEffects.IsPoisoned && Ignitions(gate) == (auxiliary ? 0 : 1),
                        "only the primary W beam can ignite, auxiliary=" + auxiliary);
                }
            }

            Clear(Item, Poison);
            target = Target();
            ApplyBleed(target);
            gate = new Gate();
            using (target.BindDamageGate(gate)) Call(skills, "ExecuteWarriorSkill1Cleave");
            Check(gate.Hits.Any(hit => hit.source.EffectId.EndsWith("warrior/E", StringComparison.Ordinal))
                && Ignitions(gate) == 1, "native E with an item poison can ignite");

            Clear(Item, Poison);
            target = Target();
            ApplyBleed(target);
            gate = new Gate();
            Set(Get<object>(skills, "mageSkill2"), "detonationDelay", .09f);
            using (target.BindDamageGate(gate))
            {
                skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteMageSkill2", target));
                yield return new WaitForSeconds(.2f);
                Check(gate.Hits.Any(hit => hit.source.EffectId.EndsWith("mage/R", StringComparison.Ordinal))
                    && Ignitions(gate) == 1, "native delayed R with an item poison can ignite");
            }

            foreach (var owned in new[] { new[] { Item }, new[] { Item, Poison } })
            {
                Clear(owned);
                target = Target();
                ApplyBleed(target);
                gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    var arrows = Fan();
                    ApplyArrow(arrows[0], target);
                    ApplyArrow(arrows[1], target);
                    Check(target.StatusEffects.IsPoisoned && Ignitions(gate) == 1,
                        "Archer E native poison can ignite, and item/native sources never duplicate it");
                }
            }

            Clear(Item, Bleed);
            target = Target();
            gate = new Gate();
            using (target.BindDamageGate(gate)) ApplyArrow(Fan()[0], target);
            Check(target.StatusEffects.IsPoisoned && target.StatusEffects.IsBleeding && Ignitions(gate) == 0,
                "Archer E cannot use its own same-hit item bleed as the prerequisite");

            const string acid = PlayerItemIds.AcidicRuptureId;
            foreach (var order in new[] { new[] { Item, acid, Poison }, new[] { acid, Poison, Item } })
            {
                Clear(order);
                target = Target();
                ApplyBleed(target);
                gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    Melee();
                    Check(Ignitions(gate) == 1 && GameObject.Find("AcidPuddle") != null,
                        "Q creates the 017 pool and 127 ignites the new poison");
                    Melee();
                    Check(Ignitions(gate) == 1 && GameObject.Find("AcidPuddle") != null,
                        "later Q refreshes 017 while 127 sees active poison " + string.Join("/", order));
                }
            }

            Clear(Item, Poison);
            target = Target();
            ApplyBleed(target);
            gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                var arrows = Fan();
                RemoveFromPanel(owner);
                Acquire(Item);
                ApplyArrow(arrows[0], target);
                Check(target.StatusEffects.IsPoisoned && Ignitions(gate) == 0, "F8 removes the captured effect from an old in-flight skill");
            }

            Clear(Item, Poison, Bleed);
            target = Target();
            ApplyBleed(target);
            gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 5);
                Inflict(target, 10);
                var proc = gate.Hits.Single(hit => IsIgnition(hit.source));
                Equal(1.25f, proc.damage, "25 percent retains fractional damage");
                Equal(.25f, target.Stats.DamageRemainder(proc.source), "source owns the fractional balance");
                Check(SaveService.TrySaveActiveRun(out _), "save 127 and both status items into the real Normal slot");
                RemoveFromPanel(owner);
                Check(!inv.ContainsItem(Item) && target.StatusEffects.IsPoisoned && target.StatusEffects.IsBleeding,
                    "F8 removal preserves independent poison and bleed courses");
                Equal(0, target.Stats.DamageRemainder(proc.source), "F8 retires the ignition remainder");
            }
            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "same-process Continue restores the actual Normal slot");
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Poison) && inv.ContainsItem(Bleed), "same-process Continue restores all three items");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Setup(owner);
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Poison) && inv.ContainsItem(Bleed), "fresh MainMenu Continue restores 127 and both status items");
            var target = Target();
            ApplyBleed(target);
            var gate = new Gate();
            using (target.BindDamageGate(gate)) Inflict(target, 10);
            Equal(10, Bonus(gate), "immediate ignition after fresh Continue still uses 25% of attack power");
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
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 40);
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(row => row.monsterDefinition != null
                && row.monsterDefinition.tier == MonsterTier.Normal && row.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            InputSettings original = InputSystem.settings;
            InputSettings settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("127 field Q");
            try
            {
                float control = 0;
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Bleed, Item } : new[] { Bleed });
                    Set(attack, "lastMeleeTime", double.NegativeInfinity);
                    Vector3 point = origin + Vector3.right * .85f;
                    point.y = map.GetGroundHeight(point) + rule.heightOffset;
                    var obj = new GameObject("127 field target");
                    fixtures.Add(obj);
                    var target = obj.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                        catalog.progression, 0);
                    target.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(map)));
                    target.SetAiSuppressed(true);
                    target.SuppressExperienceReward = true;
                    target.GetComponent<EnemyContactDamage>().SetDamageActive(false);
                    target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 180, true);
                    Inflict(target, 10);
                    Check(target.StatusEffects.IsBleeding && !target.StatusEffects.IsPoisoned, "real W establishes only bleed before Q");
                    Acquire(Poison);
                    float hp = target.Stats.CurrentHealth;
                    string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(dir);
                    var gate = new Gate();
                    using (target.BindDamageGate(gate))
                    {
                        for (int frame = 0; frame < 60; frame++)
                        {
                            if (frame == 9) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
                            if (frame == 10) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (frame == 15)
                            {
                                Check(gate.Hits.Any(hit => hit.source.EffectId.EndsWith("basic/melee", StringComparison.Ordinal))
                                    && target.StatusEffects.IsBleeding && target.StatusEffects.IsPoisoned, "real Q gives the bleeding target its first poison");
                                Equal(equipped ? 10 : 0, Bonus(gate), "field immediate ignition damage");
                                float loss = hp - target.Stats.CurrentHealth;
                                if (equipped) Equal(control + 10, loss, "field adds exactly ten immediate HP loss");
                                else control = loss;
                                Check(loss > 0, $"field immediate HP loss {loss:F0}, equipped={equipped}");
                            }
                            if (frame % 2 != 0) continue;
                            var screen = ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes(Path.Combine(dir, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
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
            Set(attack, "rangedTargetMask", (LayerMask)(~0));
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 40);
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.position = Origin;
            owner.transform.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            Physics.SyncTransforms();
        }

        private static void Clear(params string[] items)
        {
            foreach (var arrow in UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None))
                arrow.gameObject.SetActive(false);
            skills.StopAllCoroutines();
            Reset(items);
        }
        private static void RemoveFromPanel(PlayerController owner)
        {
            var panel = owner.GetComponent<PlayerItemTestPanel>();
            Call(panel, "ShowPanel");
            Get<InputField>(panel, "searchField").text = "신경 심지";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
        }

        private static void Melee() => Call(attack, "MeleeAttack");
        private static EnemyController Target() => Enemy(Origin + Vector3.forward * 2);
        private static void ApplyBleed(EnemyController enemy) => enemy.StatusEffects.ApplyBleed(16, 16, 1, Seed.WithEffect("bleed"));
        private static bool IsIgnition(HealthEffectSource source) => source.EffectId.Contains("/" + Item + "/");
        private static int Ignitions(Gate gate) => gate.Hits.Count(hit => IsIgnition(hit.source));
        private static float Bonus(Gate gate) => gate.Hits.Where(hit => IsIgnition(hit.source)).Sum(hit => hit.damage);
        private static SkillProjectile[] Fan()
        {
            Call(skills, "ExecuteArcherSkill1FanShot");
            return UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None);
        }
        private static void ApplyArrow(SkillProjectile projectile, EnemyController enemy)
        {
            projectile.transform.position = enemy.transform.position;
            Physics.SyncTransforms();
            Call(projectile, "TryApplyHit", enemy.GetComponent<Collider>());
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
    }
}
