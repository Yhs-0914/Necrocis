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
    public static class AcidSealChecks
    {
        private const string Item = PlayerItemIds.AcidSealId;
        private const string Rupture = "acidic_rupture";
        private const string Poison = "toxic_mucosa";
        private static readonly HealthEffectSource SeedPoison = HealthEffectSource.ForOwner(typeof(AcidSealChecks), "seed-poison");

        public static void Run() => HubItemPlayMode.Run("acidSeal126", new HubItemReport(), owner => Drive(Cases(owner)));

        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-acidSeal126PriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -acidSeal126PriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 126 report.");
            HubItemPlayMode.Run("acidSeal126Continue", new HubItemReport(),
                owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }

        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("acidSeal126Visual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Setup(owner);
            Reset();
            var row = inv.ItemEntries.Single(item => item.ItemId == Item);
            Check(inv.ItemEntries.Count == 108 && row.Icon != null && row.Icon == Resources.Load<Sprite>("ItemIcons/" + Item),
                "Hub registers independent 126 with its own sprite");
            Check(row.CardDescription.Contains("0.9m") && row.CardDescription.Contains("2초") && row.CardDescription.Contains("0.4")
                && row.Description.Contains("5초") && row.Description.Contains("최대 1개"), "card and details match the contract");
            string[] catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Item) == CampaignRewardRole.Attack
                && CampaignRewardRules.ChooseOffers(catalog, new[] { Rupture }, Item, 3).Contains(Item)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Item }, Item, 3).Contains(Item), "126 is a unique attack reward outside the acid tiers");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Item }, _ => { }), "real reward panel opens with 126");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Item) && !inv.TryAcquireItem(Item, out _), "reward grants one copy");
            yield return new WaitForSeconds(.26f);

            var target = Target();
            Melee();
            Check(!Seals().Any(), "clean Q has no seal");
            PoisonTarget(target);
            var probe = new Gate();
            using (target.BindDamageGate(probe))
            {
                Inflict(target, 10);
                var skill = owner.GetComponent<PlayerClassSkillController>();
                Set(skill, "enemyMask", (LayerMask)(~0));
                Call(skill, "ExecuteWarriorSkill1Cleave");
                Check(probe.Hits.Any(hit => hit.source.EffectId.EndsWith("warrior/E", StringComparison.Ordinal))
                    && !Seals().Any(), "W and E cannot trigger 126 against a poisoned target");
                probe.Block = DamageBlockReason.Immune;
                Melee();
                Check(!Seals().Any(), "immune Q leaves field slot and cooldown unused");
                probe.Block = DamageBlockReason.None;
                Melee();
                var seal = Seals().Single();
                Equal(.9f, Get<float>(seal, "radius"), "exact radius");
                Equal(2f, Get<float>(seal, "lifeDuration"), "exact lifetime");
                Equal(.4f, Get<float>(seal, "tickDamage"), "exact damage");
                Equal(1f, Get<float>(seal, "tickInterval"), "one second per tick");
                Check((new Vector2(seal.transform.position.x, seal.transform.position.z)
                    - new Vector2(target.transform.position.x, target.transform.position.z)).sqrMagnitude < .0001f,
                    "seal centers on the hit location");
                var sprite = seal.GetComponentInChildren<SpriteRenderer>();
                Check(sprite.sprite.name == "Acid seal" && sprite.sortingOrder == 1201, "seal uses its own ground treatment");
            }

            Reset(Item);
            target = Target();
            var inside = Enemy(target.transform.position + Vector3.right * .89f);
            var outside = Enemy(target.transform.position + Vector3.left * .91f);
            var insideGate = new Gate();
            var outsideGate = new Gate();
            probe = new Gate();
            using (target.BindDamageGate(probe))
            using (inside.BindDamageGate(insideGate))
            using (outside.BindDamageGate(outsideGate))
            {
                PoisonTarget(target);
                double spawned = Time.timeAsDouble;
                Melee();
                var first = Seals().Single();
                float oldExpiry = Get<float>(first, "expiresAt");
                while (Time.timeAsDouble < spawned + .35) yield return null;
                Melee();
                Check(ReferenceEquals(first, Seals().Single()) && Get<float>(first, "expiresAt") == oldExpiry,
                    "repeated Q neither creates a second seal nor extends its life");
                while (Time.timeAsDouble < spawned + 2.08) yield return null;
                var pulses = Ticks(probe);
                Check(!Seals().Any() && pulses.Length == 2 && Ticks(insideGate).Length == 2 && Ticks(outsideGate).Length == 0,
                    "exactly two pulses, including an unpoisoned neighbor at .89m and excluding .91m");
                for (int i = 0; i < pulses.Length; i++)
                {
                    Equal(.4f, pulses[i].damage, "individual raw damage");
                    Check(Math.Abs(pulses[i].time - spawned - i - 1) < .035, "pulse " + (i + 1) + " uses its original deadline");
                }
                Equal(.8f, target.Stats.DamageRemainder(pulses[0].source), "two pulses remain in the acquisition ledger after expiration");
                while (Time.timeAsDouble < spawned + 4.78) yield return null;
                Melee();
                Check(!Seals().Any(), "global cooldown survives expiry through five seconds");
                while (Time.timeAsDouble < spawned + 5.05) yield return null;
                Melee();
                Check(Seals().Length == 1, "Q opens a new seal after five seconds");
                float hp = target.Stats.CurrentHealth;
                yield return new WaitForSeconds(1.06f);
                Equal(1, hp - target.Stats.CurrentHealth, "next seal settles one HP from same-acquisition fractional damage");
            }

            Reset(Item);
            target = Target();
            PoisonTarget(target);
            target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1, true);
            Melee();
            Check(target.IsDead && Seals().Length == 1, "fatal Q leaves the seal at the poisoned target's last position");

            foreach (var order in new[] { new[] { Item, Poison, Rupture }, new[] { Rupture, Poison, Item } })
            {
                Reset(order);
                target = Target();
                probe = new Gate();
                using (target.BindDamageGate(probe))
                {
                    Melee();
                    Check(target.StatusEffects.IsPoisoned && !Seals().Any() && LegacyFields().Length == 1,
                        "poison newly applied by Q qualifies only on a later hit " + string.Join("/", order));
                    var family = LegacyFields().Single();
                    float deadline = Get<float>(family, "nextTickTime");
                    var distantFamily = effects.ApplyAcidOnDirectSkillHit(Origin + Vector3.back * 8);
                    Check(distantFamily != null && LegacyFields().Length == 2, "017 fills both of its own slots");
                    yield return new WaitForSeconds(.16f);
                    Melee();
                    Check(Seals().Length == 1 && LegacyFields().Length == 2 && LegacyFields().Contains(family)
                        && Get<float>(family, "nextTickTime") == deadline, "126 keeps a separate third field and original 017 tick");
                    var field = Seals().Single();
                    Check(field.GetComponentInChildren<SpriteRenderer>().sprite != family.GetComponentInChildren<SpriteRenderer>().sprite,
                        "overlapping acid fields keep distinct visuals");
                    yield return new WaitForSeconds(1.05f);
                    var seal = Ticks(probe).Single();
                    var acid = probe.Hits.Single(hit => hit.source.EffectId.Contains("/" + Rupture + "/"));
                    Equal(.4f, seal.damage, "126 deals its own tick alongside 017");
                    Equal(.5f, acid.damage, "017 keeps its own tick");
                    Check(seal.source != acid.source, "each acquisition owns its own fractional ledger");
                    Check(SaveService.TrySaveActiveRun(out _), "save combined build to the actual Normal slot");
                    RemoveFromPanel(owner);
                    Check(!inv.ContainsItem(Item) && inv.ContainsItem(Poison) && inv.ContainsItem(Rupture) && !Seals().Any()
                        && LegacyFields().Length == 2, "F8 removes only 126 and its live field");
                    Equal(0, target.Stats.DamageRemainder(seal.source), "F8 clears only the retired seal source");
                    Equal(.5f, target.Stats.DamageRemainder(acid.source), "017's remainder survives F8 removal");
                }
            }

            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "same-process Continue restores the actual Normal slot");
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Poison) && inv.ContainsItem(Rupture)
                && !Seals().Any() && !LegacyFields().Any(), "Continue restores equipment and clears transient fields");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Setup(owner);
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Poison) && inv.ContainsItem(Rupture)
                && !Seals().Any() && !LegacyFields().Any(), "fresh MainMenu Continue restores all three acquired items without fields");
            var target = Target();
            Inflict(target, 10);
            Check(target.StatusEffects.IsPoisoned && !Seals().Any(), "restored poison comes from W");
            Melee();
            Check(Seals().Length == 1 && LegacyFields().Length == 1, "first Q after Continue creates both independent fields");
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
            var keyboard = InputSystem.AddDevice<Keyboard>("126 field Q");
            try
            {
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Poison, Item } : new[] { Poison });
                    Set(attack, "lastMeleeTime", double.NegativeInfinity);
                    Vector3 point = origin + Vector3.right * .85f;
                    point.y = map.GetGroundHeight(point) + rule.heightOffset;
                    var obj = new GameObject("126 field target");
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
                    Check(target.StatusEffects.IsPoisoned, "real W establishes poison on the field target");
                    string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(dir);
                    var gate = new Gate();
                    using (target.BindDamageGate(gate))
                    {
                        for (int frame = 0; frame < 144; frame++)
                        {
                            if (frame == 9) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
                            if (frame == 10) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (frame == 15)
                            {
                                Check(gate.Hits.Any(hit => hit.source.EffectId.EndsWith("basic/melee", StringComparison.Ordinal)),
                                    "real keyboard Q reaches the field target");
                                Check(Seals().Length == (equipped ? 1 : 0), $"field spawn matches equipment, equipped={equipped}");
                                if (equipped)
                                {
                                    var seal = Seals().Single();
                                    Equal(map.GetGroundHeight(point) + .05f, seal.transform.position.y, "seal lies on the field floor");
                                    Equal(1.8f, seal.GetComponentInChildren<SpriteRenderer>().bounds.size.x, "ground art diameter matches the hit area");
                                }
                            }
                            if (frame == 137)
                            {
                                var pulses = Ticks(gate);
                                Check(pulses.Length == (equipped ? 2 : 0) && !Seals().Any(),
                                    $"field seal tick count {pulses.Length}, equipped={equipped}");
                                Equal(equipped ? .8f : 0f, pulses.Sum(hit => hit.damage), "field total raw seal damage");
                            }
                            if (frame % 3 != 0) continue;
                            var screen = ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes(Path.Combine(dir, (frame / 3).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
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
            Get<InputField>(panel, "searchField").text = "산성 밀봉포";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
        }

        private static void Melee() => Call(attack, "MeleeAttack");
        private static EnemyController Target() => Enemy(Origin + Vector3.forward * 2);
        private static void PoisonTarget(EnemyController enemy) => enemy.StatusEffects.ApplyPoison(12, 12, 1, SeedPoison);
        private static AcidPuddle[] Seals() => FieldsNamed("AcidSealPuddle");
        private static AcidPuddle[] LegacyFields() => FieldsNamed("AcidPuddle");
        private static AcidPuddle[] FieldsNamed(string name)
            => UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None).Where(puddle => puddle.name == name).ToArray();
        private static (HealthEffectSource source, double time, float damage)[] Ticks(Gate gate)
            => gate.Hits.Where(hit => hit.source.EffectId.Contains("/" + Item + "/")).ToArray();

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
