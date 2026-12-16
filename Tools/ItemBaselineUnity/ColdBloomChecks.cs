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
    public static class ColdBloomChecks
    {
        private const string Item = PlayerItemIds.ColdBloomId;
        private const string Nerve = PlayerItemIds.FreezingNerveId;
        private const string Fissure = PlayerItemIds.FrozenFissureId;
        private static readonly HealthEffectSource Seed = HealthEffectSource.ForOwner(typeof(ColdBloomChecks), "independent-slow");
        private static readonly Vector3 Center = Origin + Vector3.forward * 2;

        public static void Run() => HubItemPlayMode.Run("bloom130", new HubItemReport(), owner => Drive(Cases(owner)));

        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-bloom130PriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -bloom130PriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 130 report.");
            HubItemPlayMode.Run("bloom130Continue", new HubItemReport(),
                owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }

        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("bloom130Visual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Setup(owner);
            Reset();
            var row = inv.ItemEntries.Single(item => item.ItemId == Item);
            Check(inv.ItemEntries.Count == 105 && row.Icon != null && row.Icon == Resources.Load<Sprite>("ItemIcons/" + Item),
                "Hub registers 130 with its own sprite");
            Check(row.CardDescription.Contains("1.5m") && row.CardDescription.Contains("15%")
                && row.Description.Contains("1.2초") && row.Description.Contains("4초") && row.Description.Contains("최대 2명"),
                "card and full text match the contract");
            string[] catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Item) == CampaignRewardRole.Utility
                && CampaignRewardRules.ChooseOffers(catalog, null, Item, 3).Contains(Item)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Item }, Item, 3).Contains(Item), "130 is a unique utility reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Item }, _ => { }), "real reward panel opens with 130");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Item) && !inv.TryAcquireItem(Item, out _), "reward grants one copy");
            yield return new WaitForSeconds(.25f);

            var recipient = Target(.7f);
            var donor = Target(0, 8);
            Kill(donor);
            Check(!recipient.StatusEffects.IsSlowed && Cooldown() == 0, "a clean donor cannot spread");
            donor = Target(0, 8, elite: true);
            Slow(donor);
            Kill(donor);
            Check(!recipient.StatusEffects.IsSlowed && Cooldown() == 0, "elite donor cannot spread");
            donor = Target(0, 8, boss: true);
            Slow(donor);
            Kill(donor);
            Check(!recipient.StatusEffects.IsSlowed && Cooldown() == 0, "boss donor cannot spread");
            donor = Target(0, 8);
            Slow(donor);
            donor.TakeDamage(1, Seed);
            donor.TakeFloodDamage(100);
            Check(donor.IsDead && !recipient.StatusEffects.IsSlowed && Cooldown() == 0, "environmental finish cannot spread after a player tag");
            donor.gameObject.SetActive(false);

            Reset(Item);
            donor = Target(0, 8);
            Slow(donor);
            Kill(donor);
            Check(Cooldown() == 0, "no valid destination leaves the item ready");
            donor = Target(0, 8);
            Slow(donor);
            recipient = Target(1.5f);
            var outside = Target(-1.53f);
            Kill(donor);
            Equal(.15f, Ratio(recipient), "the 1.5m boundary is included");
            Check(!outside.StatusEffects.IsSlowed, "1.53m is outside");

            Reset(Item);
            donor = Target(0, 8);
            Slow(donor);
            var closest = Target(.42f);
            var second = Target(-.79f);
            var third = Target(1.25f);
            var elite = Target(.12f, elite: true);
            var boss = Target(-.16f, boss: true);
            Slow(closest, .45f, .32f);
            void ClearStatusesOnDamage(EnemyController enemy, float _) => enemy.StatusEffects.ResetEffects();
            donor.DamageTaken += ClearStatusesOnDamage;
            double begun = Time.timeAsDouble;
            Call(attack, "MeleeAttack");
            donor.DamageTaken -= ClearStatusesOnDamage;
            Check(donor.IsDead && !donor.StatusEffects.IsSlowed, "Q lethal snapshot survives a status-clearing damage callback");
            Equal(.45f, Ratio(closest), "existing stronger slow wins while both sources are active");
            Equal(.15f, Ratio(second), "second nearest ordinary target receives 15% slow");
            Check(!third.StatusEffects.IsSlowed && !elite.StatusEffects.IsSlowed && !boss.StatusEffects.IsSlowed,
                "maximum two nearest ordinary recipients, excluding the nearer elite and boss");
            Check(Math.Abs(BloomEnd(second) - begun - 1.2) < .002, "propagated deadline is 1.2s at activation");
            Check(!HasDirectSlow(second) && Cooldown() > 3.97, "propagation is separately tagged and reserves four seconds");
            while (Time.timeAsDouble < begun + .44) yield return null;
            Equal(.15f, Ratio(closest), "propagated slow resumes when the stronger independent course expires");
            while (Time.timeAsDouble < begun + 1.26) yield return null;
            Equal(0, Ratio(closest), "propagated slow ends at its own deadline");
            Equal(0, Ratio(second), "both recipients expire together");
            while (Time.timeAsDouble < begun + 3.82) yield return null;
            donor = Target(0, 8);
            Slow(donor);
            Kill(donor);
            Check(!closest.StatusEffects.IsSlowed && Cooldown() > 0, "another qualifying defeat before four seconds is ignored");
            while (Time.timeAsDouble < begun + 4.04) yield return null;
            donor = Target(0, 8);
            Slow(donor);
            Kill(donor);
            Check(closest.StatusEffects.IsSlowed && Cooldown() > 3.97, "another qualifying defeat after four seconds spreads again");

            Reset(Item);
            donor = Target(0, 8);
            recipient = Target(.63f);
            var overlapping = Target(-.74f);
            Slow(donor);
            Kill(donor);
            var savedA = recipient.CaptureSuspension();
            var savedB = overlapping.CaptureSuspension();
            var context = recipient.SpawnContext;
            var identity = recipient.LogicalLife;
            recipient.ReleaseForSuspension(savedA);
            overlapping.ReleaseForSuspension(savedB);
            yield return new WaitForSeconds(4.08f);
            var sentinel = Target(0);
            recipient = Resume(savedA, context);
            Check(ReferenceEquals(identity, recipient.LogicalLife) && Ratio(recipient) == .15f && !HasDirectSlow(recipient),
                "a chunk keeps the same logical enemy and only its propagated slow after global cooldown");
            Kill(recipient);
            Check(!sentinel.StatusEffects.IsSlowed && Cooldown() == 0, "propagation alone cannot refresh the chain after cooldown");
            overlapping = Resume(savedB, context);
            Slow(overlapping, .10f);
            Equal(.15f, Ratio(overlapping), "propagation can remain strongest while an independent slow is present");
            Check(HasDirectSlow(overlapping), "weaker independent slow qualifies despite the stronger propagated course");
            Kill(overlapping);
            Equal(.15f, Ratio(sentinel), "independent slow permits a new spread after cooldown");

            foreach (var order in new[] { new[] { Item, Nerve }, new[] { Nerve, Item } })
            {
                Reset(order);
                donor = Target(0, 8);
                recipient = Target(.75f);
                Inflict(donor, 3);
                Check(!donor.IsDead && HasDirectSlow(donor), "normal W applies 026 in " + string.Join("/", order));
                Kill(donor);
                Check(Ratio(recipient) == .15f && !HasDirectSlow(recipient), "separate 130 source spreads in either acquisition order");
            }

            Reset(Item, Fissure);
            donor = Target(0, 8);
            recipient = Target(.65f);
            Slow(donor);
            Kill(donor);
            double oldEnd = BloomEnd(recipient);
            var skills = owner.GetComponent<PlayerClassSkillController>();
            Set(skills, "enemyMask", (LayerMask)(~0));
            var probe = new Gate();
            using (recipient.BindDamageGate(probe)) Call(skills, "ExecuteWarriorSkill1Cleave");
            Check(probe.Hits.Any(hit => hit.source.EffectId.Contains(PlayerItemIds.FrozenFissureId)), "122 can use the propagated slow");
            Check(Math.Abs(oldEnd - BloomEnd(recipient) - .75) < .002, "122 consumes time without converting 130 to a direct slow");
            Check(!HasDirectSlow(recipient), "the shortened slow remains unable to seed 130");

            Reset(Item, Nerve);
            donor = Target(0, 8);
            recipient = Target(.65f);
            var suspended = Target(-.78f);
            Inflict(recipient, 3);
            Slow(donor);
            Kill(donor);
            Check(BloomEnd(recipient) > 0 && Ratio(recipient) == .30f, "direct 026 and propagated 130 coexist");
            var frozen = suspended.CaptureSuspension();
            context = suspended.SpawnContext;
            suspended.ReleaseForSuspension(frozen);
            yield return new WaitForSeconds(.28f);
            Check(SaveService.TrySaveActiveRun(out _), "write the 130 cooldown to the actual Normal slot");
            Check(Cooldown() > 3 && Cooldown() < 4, "saved value is remaining rather than absolute time");
            RemoveFromPanel(owner);
            Check(!inv.ContainsItem(Item) && inv.ContainsItem(Nerve), "F8 removes only 130");
            Equal(.30f, Ratio(recipient), "F8 removal leaves the 026 source");
            Check(BloomEnd(recipient) == 0 && !Resume(frozen, context).StatusEffects.IsSlowed,
                "F8 retires both active and chunk-suspended propagation");
            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "same-process Continue restores the actual Normal slot");
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Nerve) && Cooldown() > 3 && Cooldown() < 4,
                "same-process Continue restores 130, 026 and the remaining cooldown");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Setup(owner);
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Nerve), "fresh MainMenu Continue restores 130 and 026");
            Check(Cooldown() > 2.5 && Cooldown() < 4, "fresh process restores 130 cooldown remainder");
            var recipient = Target(.65f);
            var donor = Target(0, 8);
            Slow(donor);
            Kill(donor);
            Check(!recipient.StatusEffects.IsSlowed, "fresh Continue respects the remainder");
            while (Cooldown() > 0d) yield return null;
            donor = Target(0, 8);
            Slow(donor);
            Kill(donor);
            Equal(.15f, Ratio(recipient), "fresh Continue allows the next spread after cooldown");
            inv.RestoreSavedItems(new[] { new SavedItemStateData { itemId = Item } });
            Check(Cooldown() == 0 && !recipient.StatusEffects.IsSlowed, "legacy item row starts ready and old propagation is retired");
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
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
            // Isolate the real Q's donor hitbox so direct 026 cannot reach the displayed recipients.
            Set(attack, "meleeAttackBoxSize", new Vector3(.8f, 3, .8f));
            Set(attack, "meleeAttackOffset", 2f);
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(row => row.monsterDefinition != null
                && row.monsterDefinition.tier == MonsterTier.Normal && row.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            InputSettings original = InputSystem.settings;
            InputSettings settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("130 field Q");
            try
            {
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Nerve, Item } : new[] { Nerve });
                    Set(attack, "lastMeleeTime", double.NegativeInfinity);
                    Vector3 point = origin + Vector3.right * .85f;
                    var donor = FieldEnemy(point, map, rule, catalog, 8);
                    var first = FieldEnemy(point + Vector3.forward * 1.05f, map, rule, catalog);
                    var second = FieldEnemy(point + Vector3.right * 1.25f, map, rule, catalog);
                    var outside = FieldEnemy(point + new Vector3(1.18f, 0f, -1.10f), map, rule, catalog);
                    Inflict(donor, 3);
                    Check(!donor.IsDead && HasDirectSlow(donor), "normal W applies 026 to the field donor");
                    string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(dir);
                    var affected = new[] { first, second, outside };
                    for (int frame = 0; frame < 103; frame++)
                    {
                        if (frame == 8) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
                        if (frame == 9) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (frame == 13)
                        {
                            Check(donor.IsDead, "actual Q input defeats the slowed field donor");
                            Check(affected.All(foe => !HasDirectSlow(foe)), "actual Q does not give direct 026 to any displayed recipient");
                            Equal(equipped ? .15f : 0f, Ratio(first), "field first recipient ratio");
                            Equal(equipped ? .15f : 0f, Ratio(second), "field second recipient ratio");
                            Equal(0f, Ratio(outside), "field outside target stays unslowed");
                            int slowed = affected.Count(foe => foe.StatusEffects.IsSlowed);
                            Check(slowed == (equipped ? 2 : 0), $"field propagated recipients {slowed}, equipped={equipped}");
                        }
                        if (frame == 87)
                            Check(affected.All(foe => !foe.StatusEffects.IsSlowed), "field propagation wears off naturally");
                        if (frame % 3 != 0) continue;
                        var screen = ScreenCapture.CaptureScreenshotAsTexture();
                        try { File.WriteAllBytes(Path.Combine(dir, (frame / 3).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                        finally { UnityEngine.Object.Destroy(screen); }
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

        private static EnemyController FieldEnemy(Vector3 point, BiomeManager map, EnemySpawnRuleConfig rule,
            MonsterBalanceCatalog catalog, int hp = 150)
        {
            point.y = map.GetGroundHeight(point) + rule.heightOffset;
            var obj = new GameObject("130 field fixture");
            fixtures.Add(obj);
            var enemy = obj.AddComponent<EnemyController>();
            var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                catalog.progression, 0);
            enemy.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(map)));
            enemy.SetAiSuppressed(true);
            enemy.SuppressExperienceReward = true;
            enemy.GetComponent<EnemyContactDamage>().SetDamageActive(false);
            enemy.Stats.SetBaseStat(CharacterStatType.MaxHealth, hp, true);
            return enemy;
        }

        private static void Setup(PlayerController owner)
        {
            Begin(owner);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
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
            Get<InputField>(panel, "searchField").text = "냉포 발아체";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
        }

        private static EnemyController Target(float side, int hp = 1000, bool elite = false, bool boss = false)
        {
            Vector3 point = Center + Vector3.right * side;
            var obj = new GameObject("130 Hub fixture");
            fixtures.Add(obj);
            var target = obj.AddComponent<EnemyController>();
            var rule = new EnemySpawnRuleConfig { name = "130 Hub fixture", maxHealth = hp, isElite = elite,
                expReward = 0, moveSpeed = 9, enableContactDamage = false, separationDistance = 0 };
            target.ConfigureWithContext(null, rule, point, point,
                new EnemySpawnContext(null, null, boss ? EnemyEncounterRole.Boss : EnemyEncounterRole.Field));
            target.SetAiSuppressed(true);
            target.SuppressExperienceReward = true;
            Physics.SyncTransforms();
            return target;
        }

        private static EnemyController Resume(EnemyRuntimeSnapshot snapshot, EnemySpawnContext context)
        {
            var obj = new GameObject("130 resumed target");
            obj.SetActive(false);
            fixtures.Add(obj);
            var target = obj.AddComponent<EnemyController>();
            target.PrepareSuspendedRestore(null, snapshot, context);
            Check(target.PublishSuspendedRestore(), "chunk publishes the restored fixture");
            return target;
        }

        private static void Kill(EnemyController target)
        {
            target.TakeDamage(5000, Seed.WithEffect("direct"));
            target.gameObject.SetActive(false);
        }
        private static void Slow(EnemyController target, float ratio = .30f, float duration = 8f)
            => target.StatusEffects.ApplyMoveSpeedSlow(ratio, duration, Seed);
        private static float Ratio(EnemyController target) => target.StatusEffects.ActiveSlowRatio;
        private static double Cooldown() => inv.CaptureSavedItems().Single(item => item.itemId == Item).coldBloomCooldownRemaining;
        private static bool HasDirectSlow(EnemyController target)
            => (bool)Call(target.StatusEffects, "HasNonPropagatedSlow", Time.timeAsDouble);
        private static double BloomEnd(EnemyController target)
        {
            var courses = Get<IEnumerable>(target.StatusEffects, "slows").Cast<object>();
            foreach (var course in courses)
            {
                var source = Get<object>(course, "Owner");
                if (source != null && Get<bool>(source, "IsPropagatedSlow")) return Get<double>(course, "End");
            }
            return 0d;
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
