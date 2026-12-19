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
    public static class CompoundAntigenChecks
    {
        private const string Item = PlayerItemIds.CompoundAntigenId;
        private const string Nerve = PlayerItemIds.FreezingNerveId;
        private const string Fissure = PlayerItemIds.FrozenFissureId;
        private const string WarriorE = "warrior/E";
        private static readonly HealthEffectSource Status = HealthEffectSource.ForOwner(typeof(CompoundAntigenChecks), "fixture");
        private static PlayerClassSkillController skills;

        public static void Run() => HubItemPlayMode.Run("antigen125", new HubItemReport(), owner => Drive(Cases(owner)));

        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-antigen125PriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -antigen125PriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 125 report.");
            HubItemPlayMode.Run("antigen125Continue", new HubItemReport(),
                owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }

        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("antigen125Visual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Setup(owner);
            Clear();
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 5, job = JobType.Warrior });
            var entry = inv.ItemEntries.Single(item => item.ItemId == Item);
            Check(inv.ItemEntries.Count == 114 && entry.Icon != null
                && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Item), "Hub registers 125 and uses its own sprite");
            Check(entry.CardDescription.Contains("2종") && entry.CardDescription.Contains("+22%")
                && entry.Description.Contains("6초") && entry.Description.Contains("최대 2명"), "card and full text match the contract");
            CheckRewardPool();
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Item }, _ => { }), "real reward panel can display 125");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Item) && !inv.TryAcquireItem(Item, out _), "reward grants a unique copy");
            yield return new WaitForSeconds(.25f);

            foreach (int kinds in new[] { 0, 1, 2, 4, 3, 5, 6, 7 })
            {
                var target = Target(2);
                ApplyStatuses(target, kinds);
                if (kinds == 1)
                {
                    target.StatusEffects.ApplyPoison(9, 9, 2, Status.WithEffect("second-poison"));
                    target.StatusEffects.ApplyStun(9);
                }
                float expected = kinds == 0 || kinds == 1 || kinds == 2 || kinds == 4 ? 50 : 61;
                float hp = target.Stats.CurrentHealth;
                var gate = new Gate();
                using (target.BindDamageGate(gate)) Cleave();
                Equal(expected, Damage(gate, WarriorE), "distinct poison/bleed/slow mask " + kinds);
                Equal(expected, hp - target.Stats.CurrentHealth, "one direct HP debit for mask " + kinds);
                Check(gate.Hits.Count == 1, "no additional hit for mask " + kinds);
                target.gameObject.SetActive(false);
            }

            Clear(Item);
            var group = new[] { Target(1.5f), Target(2f), Target(2.6f), Target(3.15f) };
            var gates = group.Select(_ => new Gate()).ToArray();
            gates[0].Block = DamageBlockReason.Immune;
            var bindings = group.Select((foe, i) => foe.BindDamageGate(gates[i])).ToArray();
            try
            {
                foreach (var foe in group) ApplyStatuses(foe, 3, 18);
                Cleave();
                Check(gates.Select(gate => Damage(gate, WarriorE)).SequenceEqual(new[] { 61f, 61f, 61f, 50f }),
                    "blocked preview shows 61 but only two accepted targets consume the area cast budget");
                Check(group[0].Stats.CurrentHealth == 1000, "blocked preview leaves HP unchanged");
                gates[0].Block = DamageBlockReason.None;
                Cleave();
                Check(gates.Select(gate => gate.Hits.Last().damage).SequenceEqual(new[] { 61f, 50f, 50f, 61f }),
                    "per-target cooldown starts only for accepted enhanced hits");
            }
            finally { foreach (var binding in bindings) binding.Dispose(); }

            Clear(Item);
            var clockTarget = Target(2);
            ApplyStatuses(clockTarget, 3, 18);
            var clock = new Gate();
            using (clockTarget.BindDamageGate(clock))
            {
                Cleave();
                yield return new WaitForSeconds(5.80f);
                Cleave();
                yield return new WaitForSeconds(.26f);
                Cleave();
                var hits = clock.Hits.Where(hit => hit.source.EffectId.EndsWith(WarriorE, StringComparison.Ordinal)).ToArray();
                Check(hits.Select(hit => hit.damage).SequenceEqual(new[] { 61f, 50f, 61f })
                    && hits[1].time - hits[0].time < 6 && hits[2].time - hits[0].time >= 6,
                    "same target uses 61/50/61 on either side of six seconds");
            }
            var life = clockTarget.LogicalLife;
            var snapshot = clockTarget.CaptureSuspension();
            var context = clockTarget.SpawnContext;
            clockTarget.ReleaseForSuspension(snapshot);
            var obj = new GameObject("125 resumed target");
            obj.SetActive(false);
            fixtures.Add(obj);
            var resumed = obj.AddComponent<EnemyController>();
            resumed.PrepareSuspendedRestore(null, snapshot, context);
            Check(resumed.PublishSuspendedRestore() && ReferenceEquals(life, resumed.LogicalLife), "chunk resumes same logical enemy");
            var resumedGate = new Gate();
            using (resumed.BindDamageGate(resumedGate)) Cleave();
            Equal(50f, Damage(resumedGate, WarriorE), "chunk suspension preserves cooldown");

            foreach (var order in new[] { new[] { Item, Nerve, Bleeds[1] }, new[] { Bleeds[1], Nerve, Item } })
            {
                Clear(order);
                var target = Target(2);
                var gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    Cleave();
                    Equal(50, Damage(gate, WarriorE), "first hit applies its statuses afterward " + string.Join("/", order));
                    Check(target.StatusEffects.IsBleeding && target.StatusEffects.IsSlowed, "029 and 026 supply distinct status types");
                    Cleave();
                    Equal(61, Damage(gate, WarriorE), "next cast benefits in either acquisition order");
                }
            }

            float meleeControl = 0;
            foreach (bool equipped in new[] { false, true })
            {
                Clear(equipped ? new[] { Item } : Array.Empty<string>());
                var target = Target(2);
                var gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    target.StatusEffects.ApplyPoison(3, .4f, 7, Status.WithEffect("poison"));
                    target.StatusEffects.ApplyBleed(3, .4f, 9, Status.WithEffect("bleed"));
                    Call(attack, "MeleeAttack");
                    float melee = Damage(gate, "basic/melee");
                    if (equipped) Equal(meleeControl, melee, "native Q stays unchanged into two statuses");
                    else meleeControl = melee;
                    Inflict(target, 12);
                    Equal(12, gate.Hits.Last().damage, "native W stays unchanged into two statuses");
                    yield return new WaitForSeconds(.47f);
                    Equal(7, gate.Hits.Single(hit => hit.source == Status.WithEffect("poison")).damage, "poison tick keeps its authored damage");
                    Equal(9, gate.Hits.Single(hit => hit.source == Status.WithEffect("bleed")).damage, "bleed tick keeps its authored damage");
                }
            }

            foreach (var order in new[] { new[] { Item, Fissure }, new[] { Fissure, Item } })
            {
                Clear(order);
                var target = Target(2);
                ApplyStatuses(target, 6);
                var gate = new Gate();
                using (target.BindDamageGate(gate)) Cleave();
                Equal(61, Damage(gate, WarriorE), "125 reads statuses before the 122 rider");
                Equal(11, gate.Hits.Single(hit => hit.source.EffectId.Contains(Fissure)).damage, "122 retains its separate 55% payload");
            }

            // 081 and 125 both modify the direct hit. Neither multiplier belongs on the 122 rider.
            foreach (var order in Orders(new[] { PlayerItemIds.HeartSniperId, Item, Fissure }))
            {
                Clear(order);
                var target = Target(2);
                target.Stats.SetCurrentHealth(600);
                ApplyStatuses(target, 6);
                var gate = new Gate();
                using (target.BindDamageGate(gate)) Cleave();
                Equal(76.25f, Damage(gate, WarriorE), "50 x 1.25 x 1.22 at 60 percent HP");
                Equal(11, gate.Hits.Single(hit => hit.source.EffectId.Contains(Fissure)).damage,
                    "081 and 125 do not multiply the 122 rider");
            }

            yield return ClassRoutes();
            Clear(Item, Nerve, Bleeds[1]);
            Check(SaveService.TrySaveActiveRun(out _), "save 125, 026 and 029 into the real Normal slot");
            RemoveFromPanel(owner);
            Check(!inv.ContainsItem(Item) && inv.ContainsItem(Nerve) && inv.ContainsItem(Bleeds[1]), "F8 search removes only 125");
            var removedTarget = Target(2);
            ApplyStatuses(removedTarget, 7);
            var removedGate = new Gate();
            using (removedTarget.BindDamageGate(removedGate)) Cleave();
            Equal(50, Damage(removedGate, WarriorE), "F8 removal stops amplification");
            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "same-process Continue restores the actual Normal slot");
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Nerve) && inv.ContainsItem(Bleeds[1]), "same-process Continue restores all three items");
        }

        private static void CheckRewardPool()
        {
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Item) == CampaignRewardRole.Attack, "125 is an attack reward");
            bool Offered(string[] owned, JobType job) => CampaignRewardRules.ChooseOffers(catalog, owned, Item, 7, job, 5).Contains(Item);
            Check(!Offered(null, JobType.Warrior) && !Offered(null, JobType.Archer)
                && !Offered(new[] { Poisons[0], Poisons[1] }, JobType.Mage), "job alone or two copies of one kind cannot open eligibility");
            Check(Offered(new[] { Nerve }, JobType.Warrior) && Offered(new[] { Nerve }, JobType.Archer)
                && Offered(new[] { Nerve, Bleeds[1] }, JobType.Mage), "class status counts and mage can combine two item families");
            Check(Offered(new[] { PlayerItemIds.FrictionMucusId }, JobType.Warrior)
                && Offered(new[] { PlayerItemIds.InfectionTransferenceId }, JobType.Warrior)
                && Offered(new[] { PlayerItemIds.TentacleColonyId }, JobType.Archer),
                "112 field slow, 078 kill poison and tentacle colony slow are eligible sources");
            Check(!Offered(new[] { Item, Nerve }, JobType.Warrior), "125 is unique");
            Check(CampaignRewardRules.ChooseStarterOffers(new[] { Item }, null, 7, JobType.Archer).Count == 0,
                "actual starter rule does not offer 125 to a fresh run");
            Check(CampaignRewardRules.RefreshOffers(new[] { Item }, catalog, null, null, 7, JobType.Warrior, 5).All(id => id != Item)
                && CampaignRewardRules.RefreshOffers(null, catalog, new[] { Nerve }, Item, 7, JobType.Warrior, 5).Contains(Item),
                "world rewards revalidate saved offers and can refill with eligible 125");
        }

        private static IEnumerator ClassRoutes()
        {
            Setting("archerSkill1", "projectileDamage", 50f);
            Clear(Item);
            var first = Target(2);
            var next = Target(2.6f);
            var last = Target(3.2f);
            var gates = new[] { new Gate(), new Gate(), new Gate() };
            using (first.BindDamageGate(gates[0]))
            using (next.BindDamageGate(gates[1]))
            using (last.BindDamageGate(gates[2]))
            {
                foreach (var target in new[] { first, next, last }) ApplyStatuses(target, 3);
                var arrows = Fan();
                ApplyArrow(arrows[0], first);
                ApplyArrow(arrows[1], first);
                ApplyArrow(arrows[2], next);
                ApplyArrow(arrows[3], last);
                Check(gates[0].Hits.Select(hit => hit.damage).SequenceEqual(new[] { 61f, 50f })
                    && Damage(gates[1], "archer/E") == 61 && Damage(gates[2], "archer/E") == 50,
                    "Archer E shares two slots and boosts only the target's first accepted arrow");
            }

            Clear(Item, PlayerItemIds.HeartSniperId);
            var high = Target(2);
            ApplyStatuses(high, 3);
            var arrowGate = new Gate();
            using (high.BindDamageGate(arrowGate)) ApplyArrow(Fan().First(), high);
            Equal(76.25f, Damage(arrowGate, "archer/E"), "081 and 125 stack once on a direct skill projectile");

            Clear(Item, Nerve);
            var newlyPoisoned = Target(2);
            var probe = new Gate();
            using (newlyPoisoned.BindDamageGate(probe))
            {
                var arrows = Fan();
                ApplyArrow(arrows[0], newlyPoisoned);
                ApplyArrow(arrows[1], newlyPoisoned);
                Check(newlyPoisoned.StatusEffects.IsSlowed && newlyPoisoned.StatusEffects.IsPoisoned
                    && probe.Hits.Select(hit => hit.damage).SequenceEqual(new[] { 50f, 50f }),
                    "two states added by the first arrow cannot boost the second arrow in the same cast");
            }

            var routes = new[] { "warrior/R", "mage/E", "mage/R", "archer/R" };
            Setting("warriorSkill2", "searchRange", .01f);
            Setting("mageSkill1", "radius", 10f);
            Setting("mageSkill1", "baseDamage", 50f);
            Setting("mageSkill1", "additionalDamage", 0f);
            Setting("mageSkill1", "additionalDamageMin", 0f);
            Setting("mageSkill1", "additionalDamageMax", 0f);
            Setting("mageSkill2", "detonationDelay", .09f);
            Setting("archerSkill2", "aimDuration", 0f);
            Setting("archerSkill2", "virusExplosionRadius", 5f);
            foreach (string route in routes)
            {
                float control = 0f, explosion = 0f;
                foreach (bool equipped in new[] { false, true })
                {
                    Clear(equipped ? new[] { Item } : Array.Empty<string>());
                    var target = Target(2);
                    ApplyStatuses(target, 3);
                    var gate = new Gate();
                    var sideGate = new Gate();
                    var side = route == "archer/R" ? Enemy(target.transform.position + Vector3.right * 2.8f) : null;
                    if (side != null) ApplyStatuses(side, 3);
                    using (side?.BindDamageGate(sideGate))
                    using (target.BindDamageGate(gate))
                    {
                        switch (route)
                        {
                            case "warrior/R": skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteWarriorSkill2Dash")); break;
                            case "mage/E":
                                UnityEngine.Random.InitState(125);
                                Call(skills, "ExecuteMageSkill1");
                                break;
                            case "mage/R": skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteMageSkill2", target)); break;
                            case "archer/R":
                                skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteArcherSkill2"));
                                ApplyArrow(Arrows().Single(), target);
                                break;
                        }
                        yield return new WaitForSeconds(.2f);
                        float direct = Damage(gate, route);
                        if (equipped) Equal(control * 1.22f, direct, route + " primary uses the same 22% multiplier");
                        else control = direct;
                        if (side != null)
                        {
                            float secondary = Damage(sideGate, "virus-explosion");
                            if (equipped) Equal(explosion, secondary, "Archer R derived virus explosion is unchanged on a qualified side target");
                            else explosion = secondary;
                        }
                    }
                }
            }

            Clear(Item);
            var delayed = Target(2);
            ApplyStatuses(delayed, 3);
            var delayedProbe = new Gate();
            using (delayed.BindDamageGate(delayedProbe))
            {
                var arrows = Fan();
                RemoveFromPanel(player);
                Acquire(Item);
                ApplyArrow(arrows[0], delayed);
                Equal(50, Damage(delayedProbe, "archer/E"), "remove/reacquire retires an old in-flight cast");
            }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Setup(owner);
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Nerve) && inv.ContainsItem(Bleeds[1]),
                "fresh MainMenu Continue restores 125, 026 and 029");
            var target = Target(2);
            ApplyStatuses(target, 3);
            var gate = new Gate();
            using (target.BindDamageGate(gate)) Cleave();
            Equal(61, Damage(gate, WarriorE), "fresh Continue amplifies the first cast on a new enemy");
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
            owner.SpawnAt(origin + Vector3.left * 1.08f);
            owner.FaceDirection(PlayerController.Direction.Right);
            skills = owner.GetComponent<PlayerClassSkillController>();
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 20, job = JobType.Warrior });
            skills.ApplyJob(JobType.Warrior);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.Magic, 0);
            Setting("warriorSkill1", "damage", 50f);
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(row => row.monsterDefinition != null
                && row.monsterDefinition.tier == MonsterTier.Normal && row.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            InputSettings original = InputSystem.settings;
            InputSettings settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("125 field E");
            try
            {
                foreach (bool equipped in new[] { false, true })
                {
                    Clear(equipped ? new[] { Item } : Array.Empty<string>());
                    Set(skills, "nextSkill1ReadyTime", float.NegativeInfinity);
                    Vector3 point = origin + Vector3.right * .94f;
                    point.y = map.GetGroundHeight(point) + rule.heightOffset;
                    var obj = new GameObject("125 field target");
                    fixtures.Add(obj);
                    var foe = obj.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                        catalog.progression, 0);
                    foe.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(map)));
                    foe.SetAiSuppressed(true);
                    foe.SuppressExperienceReward = true;
                    foe.GetComponent<EnemyContactDamage>().SetDamageActive(false);
                    foe.Stats.SetBaseStat(CharacterStatType.MaxHealth, 180, true);
                    ApplyStatuses(foe, 5);
                    float hp = foe.Stats.CurrentHealth;
                    string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(dir);
                    var gate = new Gate();
                    using (foe.BindDamageGate(gate))
                    {
                        for (int frame = 0; frame < 54; frame++)
                        {
                            if (frame == 8) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                            if (frame == 9) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (frame == 12)
                            {
                                float expected = equipped ? 61 : 50;
                                Equal(expected, Damage(gate, WarriorE), "real keyboard E uses the same direct-hit contract");
                                Equal(expected, hp - foe.Stats.CurrentHealth, $"field immediate HP loss {expected:F0}, equipped={equipped}");
                                Check(foe.StatusEffects.IsPoisoned && foe.StatusEffects.IsSlowed, "125 leaves both status courses active");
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
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.Magic, 0);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.position = Origin;
            owner.transform.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            Setting("warriorSkill1", "range", 7f);
            Setting("warriorSkill1", "damage", 50f);
        }

        private static void Clear(params string[] items)
        {
            foreach (var arrow in Arrows()) arrow.gameObject.SetActive(false);
            skills.StopAllCoroutines();
            Reset(items);
        }

        private static void RemoveFromPanel(PlayerController owner)
        {
            var panel = owner.GetComponent<PlayerItemTestPanel>();
            Call(panel, "ShowPanel");
            Get<InputField>(panel, "searchField").text = "복합 항원";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
        }

        private static void Cleave() => Call(skills, "ExecuteWarriorSkill1Cleave");
        private static EnemyController Target(float distance) => Enemy(Origin + Vector3.forward * distance);
        private static SkillProjectile[] Arrows() => UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None);
        private static SkillProjectile[] Fan()
        {
            Call(skills, "ExecuteArcherSkill1FanShot");
            return Arrows();
        }
        private static void Setting(string config, string field, object value) => Set(Get<object>(skills, config), field, value);
        private static float Damage(Gate gate, string effect)
            => gate.Hits.Last(hit => hit.source.EffectId.EndsWith(effect, StringComparison.Ordinal)).damage;
        private static void ApplyArrow(SkillProjectile projectile, EnemyController enemy)
        {
            projectile.transform.position = enemy.transform.position;
            Physics.SyncTransforms();
            Call(projectile, "TryApplyHit", enemy.GetComponent<Collider>());
        }
        private static void ApplyStatuses(EnemyController enemy, int kinds, float duration = 9)
        {
            if ((kinds & 1) != 0) enemy.StatusEffects.ApplyPoison(duration, duration, 1, Status.WithEffect("poison"));
            if ((kinds & 2) != 0) enemy.StatusEffects.ApplyBleed(duration, duration, 1, Status.WithEffect("bleed"));
            if ((kinds & 4) != 0) enemy.StatusEffects.ApplyMoveSpeedSlow(.3f, duration, Status.WithEffect("slow"));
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
