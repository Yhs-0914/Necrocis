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
    public static class FrozenFissureChecks
    {
        private const string Fissure = PlayerItemIds.FrozenFissureId;
        private const string Nerve = PlayerItemIds.FreezingNerveId;
        private const string Mucus = PlayerItemIds.FrictionMucusId;
        private static readonly HealthEffectSource Strong = HealthEffectSource.ForOwner(typeof(FrozenFissureChecks), "strong-slow");
        private static readonly HealthEffectSource Weak = Strong.WithEffect("weak");
        private static PlayerClassSkillController skills;

        public static void Run() => HubItemPlayMode.Run("fissure", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-fissurePriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -fissurePriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 122 report.");
            HubItemPlayMode.Run("fissureContinue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("fissureVisual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Setup(owner);
            Clear();
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 5, job = JobType.Warrior });
            var entry = inv.ItemEntries.Single(item => item.ItemId == Fissure);
            Check(inv.ItemEntries.Count == 114, "Hub contains 114 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Fissure), "122 uses its catalog sprite");
            Check(entry.CardDescription.Contains("0.75초") && entry.CardDescription.Contains("55%"), "122 card shows cost and damage");
            Check(entry.Description.Contains("6초"), "122 full description shows per-target cooldown");
            string[] catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Fissure) == CampaignRewardRole.Attack
                && CampaignRewardRules.ChooseOffers(catalog, null, Fissure, 3, level: 5).Contains(Fissure)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Fissure }, Fissure, 3, level: 5).Contains(Fissure), "122 is a unique attack reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Fissure }, _ => { }), "real 122 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Fissure) && !inv.TryAcquireItem(Fissure, out _), "reward grants one copy");
            yield return new WaitForSeconds(.25f);

            var target = Target(2);
            var gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(Primary(gate, "warrior/E") && Procs(gate) == 0, "clean target receives only E primary");
                Slow(target, .6f, .31f);
                float before = target.Stats.CurrentHealth;
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Equal(11, Bonus(gate), "20 attack power grants 11 bonus even with .31s remaining");
                Check(!target.StatusEffects.IsSlowed && target.Stats.CurrentHealth < before - 11, "short slow is fully consumed and separate HP damage lands");
            }

            Clear(Fissure);
            target = Target(2);
            gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Slow(target, .6f, 10);
                target.StatusEffects.ApplyMoveSpeedSlow(.2f, 11, Weak);
                double end = Deadline(target);
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(Math.Abs(end - Deadline(target) - .75) < .001, "exactly 0.75s removed from strongest slow");
                Equal(.6f, target.StatusEffects.ActiveSlowRatio, "remaining strongest slow keeps its ratio");
                double first = gate.Hits.Single(hit => IsFissure(hit.source)).time;
                yield return new WaitForSeconds(5.86f);
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(Procs(gate) == 1, "a new cast before six seconds cannot consume again");
                yield return new WaitForSeconds(.22f);
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(Procs(gate) == 2 && gate.Hits.Last(hit => IsFissure(hit.source)).time - first >= 6, "same logical enemy is eligible after six seconds");
            }
            var life = target.LogicalLife;
            var snapshot = target.CaptureSuspension();
            var context = target.SpawnContext;
            target.ReleaseForSuspension(snapshot);
            var resumedObject = new GameObject("122 resumed target");
            resumedObject.SetActive(false);
            fixtures.Add(resumedObject);
            var resumed = resumedObject.AddComponent<EnemyController>();
            resumed.PrepareSuspendedRestore(null, snapshot, context);
            Check(resumed.PublishSuspendedRestore() && ReferenceEquals(life, resumed.LogicalLife),
                "restore the same logical enemy to a new native controller");
            gate = new Gate();
            using (resumed.BindDamageGate(gate))
            {
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(Primary(gate, "warrior/E") && Procs(gate) == 0, "chunk suspension does not reset the target cooldown");
            }

            Clear(Fissure);
            target = Target(2);
            Slow(target, .6f, .5f);
            target.StatusEffects.ApplyMoveSpeedSlow(.2f, 4, Weak);
            double weakEnd = Time.timeAsDouble + 4;
            gate = new Gate { Block = DamageBlockReason.Immune };
            using (target.BindDamageGate(gate))
            {
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(Procs(gate) == 0 && target.StatusEffects.ActiveSlowRatio == .6f, "an immune direct hit does not consume the slow or reserve cooldown");
                gate.Block = DamageBlockReason.None;
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(Procs(gate) == 1 && Math.Abs(Deadline(target) - weakEnd) < .001, "strong short slow is consumed and weaker source keeps original deadline");
                Equal(.2f, target.StatusEffects.ActiveSlowRatio, "weaker slow resumes immediately");
            }

            Clear(Fissure);
            var group = new[] { Target(1.6f), Target(2.25f), Target(3f) };
            var gates = group.Select(_ => new Gate()).ToArray();
            var bindings = group.Select((enemy, i) => enemy.BindDamageGate(gates[i])).ToArray();
            try
            {
                foreach (var enemy in group) Slow(enemy);
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(gates.All(probe => Primary(probe, "warrior/E")), "warrior area E still hits three targets");
                Check(Procs(gates[0]) == 1 && Procs(gates[1]) == 1 && Procs(gates[2]) == 0, "the first two eligible targets consume separate cast slots");
            }
            finally { foreach (var binding in bindings) binding.Dispose(); }

            foreach (var order in new[] { new[] { Fissure, Nerve }, new[] { Nerve, Fissure } })
            {
                Clear(order);
                target = Target(2);
                gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    Call(skills, "ExecuteWarriorSkill1Cleave");
                    Check(Procs(gate) == 0 && target.StatusEffects.IsSlowed, "own item slow on this hit does not qualify for 122");
                    yield return new WaitForSeconds(.33f);
                    Inflict(target, 3);
                    Check(Procs(gate) == 0, "ordinary W into existing slow does not proc");
                    Call(skills, "ExecuteWarriorSkill1Cleave");
                    Check(Procs(gate) == 1 && Math.Abs(Deadline(target) - Time.timeAsDouble - 2.0) < .025,
                        "122 consumes the previous slow before E refreshes 026 for two seconds in " + string.Join("/", order));
                }
            }

            foreach (var order in new[] { new[] { Fissure, Mucus }, new[] { Mucus, Fissure } })
            {
                Clear(order);
                target = Target(2);
                Call(effects, "PlaceFrictionMucus", Origin, Time.timeAsDouble);
                double fieldEnd = Deadline(target);
                Check(fieldEnd > Time.timeAsDouble + 1.7, "112 places its real 1.8s trace");
                Call(skills, "ExecuteWarriorSkill1Cleave");
                yield return new WaitForSeconds(.1f);
                Check(Math.Abs(Deadline(target) - fieldEnd + .75) < .03, "112 stays shortened through field refresh in " + string.Join("/", order));
                yield return new WaitForSeconds(1.04f);
                Check(!target.StatusEffects.IsSlowed && GameObject.Find("FrictionMucusTrace") != null,
                    "consumed slow expires while the field still exists");
            }

            yield return ClassRoutes();

            Clear(Fissure, Nerve);
            Check(SaveService.TrySaveActiveRun(out _), "save 122 and 026 to the real Normal slot");
            var panel = owner.GetComponent<PlayerItemTestPanel>();
            Call(panel, "ShowPanel");
            Get<InputField>(panel, "searchField").text = "동결 균열";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
            Check(!inv.ContainsItem(Fissure) && inv.ContainsItem(Nerve), "F8 removes only 122");
            target = Target(2);
            Slow(target);
            gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(Procs(gate) == 0, "F8 removal stops otherwise eligible damage");
            }
            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "same-process Continue restores the actual Normal slot");
            Check(inv.ContainsItem(Fissure) && inv.ContainsItem(Nerve), "same-process Continue restores both items");
        }

        private static IEnumerator ClassRoutes()
        {
            Clear(Fissure);
            var group = new[] { Target(1.6f), Target(2.2f), Target(2.8f) };
            var gates = group.Select(_ => new Gate()).ToArray();
            var bindings = group.Select((enemy, i) => enemy.BindDamageGate(gates[i])).ToArray();
            try
            {
                foreach (var enemy in group) Slow(enemy);
                Call(skills, "ExecuteArcherSkill1FanShot");
                var arrows = UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None);
                Check(arrows.Length >= 5, "one native Archer E spawns a fan");
                ApplyArrow(arrows[0], group[0]);
                ApplyArrow(arrows[1], group[0]);
                ApplyArrow(arrows[2], group[1]);
                ApplyArrow(arrows[3], group[2]);
                Check(gates.All(probe => Primary(probe, "archer/E")), "native arrows reach all three targets");
                Check(Procs(gates[0]) == 1 && Procs(gates[1]) == 1 && Procs(gates[2]) == 0, "shared fan budget and first hit per target");
            }
            finally { foreach (var binding in bindings) binding.Dispose(); }

            Clear(Fissure, Nerve);
            var target = Target(2);
            var gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Call(skills, "ExecuteArcherSkill1FanShot");
                var arrows = UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None);
                ApplyArrow(arrows[0], target);
                ApplyArrow(arrows[1], target);
                Check(target.StatusEffects.IsSlowed && Procs(gate) == 0, "later arrows cannot trigger against a newly slowed target in the same cast");
            }

            Clear(Fissure);
            target = Target(2);
            var side = Enemy(target.transform.position + Vector3.right * 2.8f);
            Slow(target);
            Slow(side);
            target.StatusEffects.ApplyPoison(4, 1, 1, Strong);
            var sideGate = new Gate();
            gate = new Gate();
            Setting("archerSkill2", "aimDuration", 0f);
            Setting("archerSkill2", "virusExplosionRadius", 5f);
            using (target.BindDamageGate(gate))
            using (side.BindDamageGate(sideGate))
            {
                skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteArcherSkill2"));
                ApplyArrow(UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).Single(), target);
                Check(Primary(gate, "archer/R") && Procs(gate) == 1, "native Archer R primary procs");
                Check(sideGate.Hits.Any(hit => hit.source.EffectId.EndsWith("virus-explosion", StringComparison.Ordinal))
                    && Procs(sideGate) == 0, "actual Archer R secondary explosion is excluded");
            }

            Clear(Fissure);
            target = Target(2);
            Slow(target);
            gate = new Gate();
            Setting("warriorSkill2", "searchRange", .01f);
            using (target.BindDamageGate(gate))
            {
                skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteWarriorSkill2Dash"));
                yield return new WaitForSeconds(.2f);
                Check(Primary(gate, "warrior/R") && Procs(gate) == 1, "native Warrior R primary procs");
            }

            Clear(Fissure);
            target = Target(2);
            Slow(target);
            gate = new Gate();
            Setting("mageSkill1", "radius", 10f);
            using (target.BindDamageGate(gate))
            {
                Call(skills, "ExecuteMageSkill1");
                Check(Primary(gate, "mage/E") && Procs(gate) == 1, "native Mage E primary procs");
            }

            Clear(Fissure);
            target = Target(2, EnemyEncounterRole.Boss);
            Slow(target);
            gate = new Gate();
            Setting("mageSkill2", "detonationDelay", .12f);
            using (target.BindDamageGate(gate))
            {
                skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteMageSkill2", target));
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 40);
                yield return new WaitForSeconds(.21f);
                Check(target.IsBossEncounter && Primary(gate, "mage/R") && Procs(gate) == 1, "native delayed Mage R procs on a slowed boss that accepts damage");
                Equal(11, Bonus(gate), "delayed hit retains the attack power at cast time");
            }
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Setup(owner);
            Check(inv.ContainsItem(Fissure) && inv.ContainsItem(Nerve), "fresh MainMenu Continue restores both items");
            var target = Target(2);
            Slow(target);
            var gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(Procs(gate) == 1, "a new enemy after Continue can be triggered immediately");
                Equal(11, Bonus(gate), "restored 122 still applies 55 percent of attack power");
            }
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
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(x => x.monsterDefinition != null
                && x.monsterDefinition.tier == MonsterTier.Normal && x.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            InputSettings original = InputSystem.settings;
            InputSettings settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("122 field E");
            try
            {
                float baselineLoss = 0;
                foreach (bool equipped in new[] { false, true })
                {
                    Clear(equipped ? new[] { Fissure } : Array.Empty<string>());
                    Set(skills, "nextSkill1ReadyTime", float.NegativeInfinity);
                    Vector3 point = origin + Vector3.right * .94f;
                    point.y = map.GetGroundHeight(point) + rule.heightOffset;
                    var obj = new GameObject("122 field target");
                    fixtures.Add(obj);
                    var foe = obj.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                    foe.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(map)));
                    foe.SetAiSuppressed(true);
                    foe.SuppressExperienceReward = true;
                    foe.GetComponent<EnemyContactDamage>().SetDamageActive(false);
                    foe.Stats.SetBaseStat(CharacterStatType.MaxHealth, 60, true);
                    Slow(foe, .3f, 1.22f);
                    double end = Deadline(foe);
                    float before = foe.Stats.CurrentHealth;
                    string directory = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(directory);
                    var gate = new Gate();
                    using (foe.BindDamageGate(gate))
                    {
                        for (int frame = 0; frame < 58; frame++)
                        {
                            if (frame == 8) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                            if (frame == 9) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (frame == 12)
                            {
                                Check(Primary(gate, "warrior/E"), "real keyboard E reaches the field target");
                                Check(Procs(gate) == (equipped ? 1 : 0), $"gear changes only the extra direct hit, equipped={equipped}");
                                float hpLoss = before - foe.Stats.CurrentHealth;
                                Check(Math.Abs(end - Deadline(foe) - (equipped ? .75 : 0)) < .035, "field slow deadline shifts by the configured amount");
                                Check(hpLoss > 0, $"field immediate HP loss {hpLoss:F0}, equipped={equipped}");
                                if (equipped) Equal(11, hpLoss - baselineLoss, "field 122 adds 11 immediate HP damage at attack power 20");
                                else baselineLoss = hpLoss;
                            }
                            if (frame == 42) Check(foe.StatusEffects.IsSlowed == !equipped, "field slow has expired earlier when 122 is equipped");
                            if (frame % 2 != 0) continue;
                            var screen = ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes(Path.Combine(directory, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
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
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.position = Origin;
            owner.transform.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            Setting("warriorSkill1", "range", 7f);
        }

        private static void Clear(params string[] items)
        {
            foreach (var arrow in UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None))
                arrow.gameObject.SetActive(false);
            skills.StopAllCoroutines();
            Reset(items);
        }
        private static void Setting(string config, string field, object value) => Set(Get<object>(skills, config), field, value);
        private static void ApplyArrow(SkillProjectile projectile, EnemyController enemy)
        {
            projectile.transform.position = enemy.transform.position;
            Physics.SyncTransforms();
            Call(projectile, "TryApplyHit", enemy.GetComponent<Collider>());
        }
        private static EnemyController Target(float distance, EnemyEncounterRole role = EnemyEncounterRole.Field)
        {
            Vector3 point = Origin + Vector3.forward * distance;
            if (role == EnemyEncounterRole.Field) return Enemy(point);
            var obj = new GameObject("122 boss hit fixture");
            fixtures.Add(obj);
            var foe = obj.AddComponent<EnemyController>();
            var rule = new EnemySpawnRuleConfig { name = "122 boss hit fixture", maxHealth = 1000, expReward = 0 };
            foe.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(null, null, role));
            foe.SetAiSuppressed(true);
            Physics.SyncTransforms();
            return foe;
        }
        private static void Slow(EnemyController enemy, float ratio = .3f, float duration = 4)
            => enemy.StatusEffects.ApplyMoveSpeedSlow(ratio, duration, Strong);
        private static double Deadline(EnemyController enemy)
        {
            object course = Call(enemy.StatusEffects, "CaptureStrongestSlow", Time.timeAsDouble);
            return course == null ? 0 : Get<double>(course, "End");
        }
        private static bool IsFissure(HealthEffectSource source) => source.EffectId.Contains(Fissure);
        private static bool Primary(Gate gate, string skill) => gate.Hits.Any(hit => hit.source.EffectId.EndsWith(skill, StringComparison.Ordinal));
        private static int Procs(Gate gate) => gate.Hits.Count(hit => IsFissure(hit.source));
        private static float Bonus(Gate gate) => gate.Hits.Where(hit => IsFissure(hit.source)).Sum(hit => hit.damage);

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
