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
    public static class ClotDisruptorChecks
    {
        private const string Clot = PlayerItemIds.ClotDisruptorId;
        private const string Bleed = PlayerItemIds.HemorrhageOrganId;
        private static readonly HealthEffectSource Wound = HealthEffectSource.ForOwner(typeof(ClotDisruptorChecks), "wound");
        private static readonly HealthEffectSource Weak = Wound.WithEffect("weak");

        public static void Run() => HubItemPlayMode.Run("clot124", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-clot124PriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -clot124PriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 124 report.");
            HubItemPlayMode.Run("clot124Continue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("clot124Visual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Setup(owner);
            Reset();
            var entry = inv.ItemEntries.Single(item => item.ItemId == Clot);
            Check(inv.ItemEntries.Count == 108, "Hub contains 108 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Clot), "124 uses its catalog sprite");
            Check(entry.CardDescription.Contains("120°") && entry.CardDescription.Contains("1틱") && entry.CardDescription.Contains("4초"),
                "124 card includes arc, tick and cooldown");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Clot) == CampaignRewardRole.Attack
                && CampaignRewardRules.ChooseOffers(catalog, null, Clot, 3).Contains(Clot)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Clot }, Clot, 3).Contains(Clot), "124 is a unique attack reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Clot }, _ => { }), "real 124 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Clot) && !inv.TryAcquireItem(Clot, out _), "reward grants one copy");
            CheckCone();
            yield return new WaitForSeconds(.26f);

            var target = NewTarget();
            var gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                double start = Time.timeAsDouble;
                target.StatusEffects.ApplyBleed(2.03f, .5f, 7, Wound);
                yield return new WaitForSeconds(.14f);
                double strike = Time.timeAsDouble;
                Call(attack, "MeleeAttack");
                Check(gate.Hits.Count == 2 && gate.Ticks(Wound) == 1, "rear Q adds exactly one immediate tick after base damage");
                Equal(7, gate.Hits.Single(hit => hit.source == Wound).damage, "early tick retains its original damage and source");
                yield return new WaitForSeconds(1.98f);
                var ticks = gate.Hits.Where(hit => hit.source == Wound).ToArray();
                Check(ticks.Length == 4 && Math.Abs(ticks[0].time - strike) < .001, "exactly four ticks including the advanced tick");
                for (int i = 1; i < ticks.Length; i++)
                    Check(Math.Abs(ticks[i].time - start - .5 * (i + 1)) < .035, $"original deadline for remaining tick {i + 1}");
                Equal(28, ticks.Sum(hit => hit.damage), "total raw bleed remains 28");
            }

            Reset(Clot);
            target = NewTarget();
            WoundAt(target, 8.8f);
            target.StatusEffects.ApplyBleed(8.8f, .8f, 2, Weak);
            gate = new Gate { Block = DamageBlockReason.Immune };
            using (target.BindDamageGate(gate))
            {
                Fire(target, Vector3.forward);
                Check(gate.Ticks(Wound) == 0, "immune W deals no early tick");
                gate.Block = DamageBlockReason.None;
                Fire(target, Vector3.back);
                Fire(target, Vector3.right);
                Check(gate.Ticks(Wound) == 0 && gate.Ticks(Weak) == 0, "front and side W leave both courses intact");
                Fire(target, Vector3.forward, Projectile.SpawnKind.SplitChild);
                Check(gate.Ticks(Wound) == 0, "derived split W cannot advance bleed");
                gate.Callback = source => { if (source != Wound) Set(target, "facingDirection", 3); };
                Fire(target, Vector3.forward);
                gate.Callback = null;
                Check(gate.Ticks(Wound) == 1 && gate.Ticks(Weak) == 0, "W uses pre-hit facing even if the enemy turns during damage");
                Set(target, "facingDirection", 0);
                var other = NewTarget(3.3f);
                var otherGate = new Gate();
                WoundAt(other);
                using (other.BindDamageGate(otherGate))
                {
                    Fire(other, Vector3.forward);
                    Check(otherGate.Ticks(Wound) == 1, "another enemy owns an independent cooldown");
                }
                yield return new WaitForSeconds(3.81f);
                int before = gate.Ticks(Wound);
                Fire(target, Vector3.forward);
                Check(gate.Ticks(Wound) == before, "same target held until four seconds");
                yield return new WaitForSeconds(.28f);
                before = gate.Ticks(Wound);
                Fire(target, Vector3.forward);
                Check(gate.Ticks(Wound) == before + 1, "same target procs after four seconds");
            }
            var life = target.LogicalLife;
            var snapshot = target.CaptureSuspension();
            var context = target.SpawnContext;
            target.ReleaseForSuspension(snapshot);
            var resumedObject = new GameObject("124 resumed target");
            resumedObject.SetActive(false);
            fixtures.Add(resumedObject);
            var resumed = resumedObject.AddComponent<EnemyController>();
            resumed.PrepareSuspendedRestore(null, snapshot, context);
            Check(resumed.PublishSuspendedRestore() && ReferenceEquals(resumed.LogicalLife, life),
                "native suspension restores the same logical enemy");
            gate = new Gate();
            using (resumed.BindDamageGate(gate))
            {
                Fire(resumed, Vector3.forward);
                Check(gate.Hits.Count == 1 && gate.Ticks(Wound) == 0, "resumed enemy still owns its prior cooldown");
            }

            Reset(Clot);
            target = NewTarget();
            target.StatusEffects.ApplyBleed(2.8f, 1.2f, 5, Wound);
            target.StatusEffects.ApplyBleed(2.8f, .8f, 5, Weak);
            gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Beam(auxiliary: true);
                Check(gate.Ticks(Wound) == 0 && gate.Ticks(Weak) == 0, "auxiliary beam stays out of 124");
                Beam(auxiliary: false);
                Check(gate.Ticks(Wound) == 0 && gate.Ticks(Weak) == 1, "primary W beam advances the earlier deadline when damages tie");
            }

            foreach (var order in new[] { new[] { Clot, Bleed }, new[] { Bleed, Clot } })
            {
                Reset(order);
                target = NewTarget();
                gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    HealthEffectSource source = effects.GetItemHealthEffectSource(Bleed, "bleed");
                    Fire(target, Vector3.forward, damage: 20);
                    Check(target.StatusEffects.IsBleeding && gate.Ticks(source) == 0, "clean hit applies 029 without accelerating its new bleed");
                    Fire(target, Vector3.forward);
                    Check(gate.Ticks(source) == 1, "second direct hit advances 029 bleed in " + string.Join("/", order));
                    Equal(3, gate.Hits.Single(hit => hit.source == source).damage, "remaining stronger 029 tick is snapshotted before renewal");
                }
            }

            Reset(Clot);
            target = NewTarget();
            gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                target.StatusEffects.ApplyBleed(1.02f, 1, 1.5f, Wound);
                Fire(target, Vector3.forward);
                Equal(.5f, target.Stats.DamageRemainder(Wound), "immediate fractional tick uses the original HP ledger");
                double time = Time.timeAsDouble;
                yield return new WaitForSeconds(1.09f);
                Check(gate.Ticks(Wound) == 1, "advance of final tick does not repeat at the old deadline");
                Check(Time.timeAsDouble > time && !target.StatusEffects.IsBleeding, "original status expiry still ends the effect");
            }

            Reset(Clot, Bleed);
            Check(SaveService.TrySaveActiveRun(out _), "save 124 and 029 to the real Normal slot");
            var panel = owner.GetComponent<PlayerItemTestPanel>();
            Call(panel, "ShowPanel");
            Get<InputField>(panel, "searchField").text = "응고 방해소";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
            Check(!inv.ContainsItem(Clot) && inv.ContainsItem(Bleed), "F8 removes only 124");
            target = NewTarget();
            gate = new Gate();
            WoundAt(target);
            using (target.BindDamageGate(gate))
            {
                Fire(target, Vector3.forward);
                Check(gate.Ticks(Wound) == 0, "removed 124 cannot advance an existing tick");
            }
            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "same-process Continue restores the actual Normal slot");
            Check(inv.ContainsItem(Clot) && inv.ContainsItem(Bleed), "same-process Continue restores both items");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Setup(owner);
            Check(inv.ContainsItem(Clot) && inv.ContainsItem(Bleed), "fresh MainMenu Continue restores both items");
            var target = NewTarget();
            WoundAt(target);
            var gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Fire(target, Vector3.forward);
                Check(gate.Ticks(Wound) == 1, "fresh Continue can advance a new enemy's bleed");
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
            owner.SpawnAt(origin + Vector3.left * 1.15f);
            owner.FaceDirection(PlayerController.Direction.Right);
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(x => x.monsterDefinition != null
                && x.monsterDefinition.tier == MonsterTier.Normal && x.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            InputSettings original = InputSystem.settings;
            InputSettings settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("124 field Q");
            try
            {
                float baselineImmediate = 0, baselineEnd = 0;
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Bleed, Clot } : new[] { Bleed });
                    Set(attack, "lastMeleeTime", double.NegativeInfinity);
                    Vector3 point = origin + Vector3.right * .85f;
                    point.y = map.GetGroundHeight(point) + rule.heightOffset;
                    var obj = new GameObject("124 field target");
                    fixtures.Add(obj);
                    var foe = obj.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                    foe.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(map)));
                    foe.SetAiSuppressed(true);
                    foe.SuppressExperienceReward = true;
                    foe.GetComponent<EnemyContactDamage>().SetDamageActive(false);
                    foe.Stats.SetBaseStat(CharacterStatType.MaxHealth, 60, true);
                    Call(foe, "UpdateFacingFromVector", Vector3.right);
                    Inflict(foe, 20);
                    Check(foe.StatusEffects.IsBleeding, "real W establishes bleed on the field target");
                    var source = effects.GetItemHealthEffectSource(Bleed, "bleed");
                    float before = foe.Stats.CurrentHealth;
                    string directory = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(directory);
                    var gate = new Gate();
                    using (foe.BindDamageGate(gate))
                    {
                        for (int frame = 0; frame < 70; frame++)
                        {
                            if (frame == 8) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
                            if (frame == 9) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (frame == 13)
                            {
                                Check(gate.Hits.Any(hit => hit.source != source), "real keyboard Q reaches the field target");
                                Check(gate.Ticks(source) == (equipped ? 1 : 0), $"immediate field bleed tick, equipped={equipped}");
                                float loss = before - foe.Stats.CurrentHealth;
                                Check(loss > 0, $"field immediate HP loss {loss:F0}, equipped={equipped}");
                                if (equipped) Equal(3, loss - baselineImmediate, "124 advances one 3-HP tick");
                                else baselineImmediate = loss;
                            }
                            if (frame == 65)
                            {
                                Check(gate.Ticks(source) == 1, "old deadline leaves both trials at exactly one bleed tick");
                                float total = before - foe.Stats.CurrentHealth;
                                if (equipped) Equal(baselineEnd, total, "total damage matches after the old deadline");
                                else baselineEnd = total;
                                Check(total > 0, $"field HP loss after old deadline {total:F0}, equipped={equipped}");
                            }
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
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            body.position = Origin;
            owner.transform.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            Set(attack, "meleeTargetMask", (LayerMask)(~0));
            Set(attack, "rangedTargetMask", (LayerMask)(~0));
            Physics.SyncTransforms();
        }

        private static void CheckCone()
        {
            var runtime = typeof(PlayerController).Assembly.GetType("Necrocis.ClotDisruptorRuntime", true);
            var method = runtime.GetMethod("IsRear", BindingFlags.NonPublic | BindingFlags.Static);
            foreach (float degrees in new[] { -60.1f, -60f, 0f, 60f, 60.1f, 90f, 180f })
            {
                Vector3 toward = Quaternion.Euler(0, degrees, 0) * Vector3.back;
                Check((bool)method.Invoke(null, new object[] { Vector3.forward, toward }) == (Mathf.Abs(degrees) <= 60),
                    $"rear arc boundary {degrees} degrees");
            }
        }

        private static EnemyController NewTarget(float offset = 2f)
        {
            var foe = Enemy(Origin + Vector3.forward * offset);
            Set(foe, "facingDirection", 0);
            return foe;
        }
        private static void WoundAt(EnemyController target, float duration = 3)
            => target.StatusEffects.ApplyBleed(duration, 1, 7, Wound);
        private static void Fire(EnemyController target, Vector3 direction, Projectile.SpawnKind kind = Projectile.SpawnKind.Normal, float damage = 10)
            => Hit(Shot(target.transform.position, direction, damage, kind), target);
        private static void Beam(bool auxiliary)
            => Call(attack, "FireBeamWithProfile", Vector3.forward, (BasicAttackDamage)10f, 10f, HealthEffectSource.Legacy,
                new BeamAttackProfile(4, 1m), default(ExplosionAttackProfile), (Vector3?)Origin, auxiliary);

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
