using System;
using System.Collections;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class InfectiousMucusChecks
    {
        private const string Mucus = PlayerItemIds.InfectiousMucusId;
        private const string Poison = PlayerItemIds.ToxicMucosaId;
        private const string Legacy = PlayerItemIds.InfectionTransferenceId;
        private static readonly HealthEffectSource Weak = HealthEffectSource.ForOwner(typeof(InfectiousMucusChecks), "weak");
        private static readonly HealthEffectSource Strong = HealthEffectSource.ForOwner(typeof(InfectiousMucusChecks), "strong");

        public static void Run() => HubItemPlayMode.Run("mucus121", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-mucus121PriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -mucus121PriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 121 report.");
            HubItemPlayMode.Run("mucus121Continue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("mucus121Visual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var entry = inv.ItemEntries.Single(item => item.ItemId == Mucus);
            Check(inv.ItemEntries.Count == 108, "Hub contains 108 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Mucus), "121 uses its catalog sprite");
            Check(entry.CardDescription.Contains("2m") && entry.CardDescription.Contains("3초"), "121 card shows range and cooldown");
            string[] catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Mucus) == CampaignRewardRole.Attack
                && CampaignRewardRules.ChooseOffers(catalog, null, Mucus, 3).Contains(Mucus)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Mucus }, Mucus, 3).Contains(Mucus), "121 is a unique attack reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Mucus }, _ => { }), "real 121 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Mucus) && !inv.TryAcquireItem(Mucus, out _), "reward grants one copy");
            yield return new WaitForSeconds(.25f);

            var donor = Enemy(Origin);
            var beyond = Enemy(Origin + Vector3.right * 2.01f);
            PoisonAndKill(donor);
            Check(!beyond.StatusEffects.IsPoisoned && Remaining() == 0, "2.01m excludes the only candidate and preserves cooldown");

            Reset(Mucus);
            donor = Enemy(Origin);
            var occupied = Enemy(Origin + Vector3.right * .4f);
            var recipient = Enemy(Origin + Vector3.right * 2f);
            var farther = Enemy(Origin + Vector3.forward * 2.01f);
            occupied.StatusEffects.ApplyPoison(5, .5f, 1, Weak);
            var gate = new Gate();
            using (recipient.BindDamageGate(gate))
            {
                double start = Time.timeAsDouble;
                donor.StatusEffects.ApplyPoison(2, .8f, 9, Weak);
                donor.StatusEffects.ApplyPoison(1.21f, .3f, 7, Strong);
                yield return new WaitForSeconds(.38f);
                Equal(993, donor.Stats.CurrentHealth, "donor already consumed one seven-damage tick");
                Kill(donor);
                Check(recipient.StatusEffects.IsPoisoned, "exactly 2m is eligible after a closer poisoned enemy is skipped");
                Check(!farther.StatusEffects.IsPoisoned && Remaining() > 2.99, "one recipient and three-second cooldown");
                Check(gate.Hits.Count == 0, "transfer deals no immediate tick");
                var cooldownDonor = Enemy(Origin + Vector3.right * 10);
                var cooldownTarget = Enemy(Origin + Vector3.right * 11);
                PoisonAndKill(cooldownDonor);
                Check(!cooldownTarget.StatusEffects.IsPoisoned, "another eligible defeat is blocked during cooldown");
                yield return new WaitForSeconds(1.04f);
                Check(gate.Hits.Count == 3 && gate.Hits.All(hit => hit.damage == 7f && IsTransfer(hit.source)),
                    "recipient gets exactly three seven-damage ticks from the stronger per-second course");
                for (int i = 0; i < gate.Hits.Count; i++)
                    Check(Math.Abs(gate.Hits[i].time - start - .3 * (i + 2)) < .035, $"original tick phase {i + 2}");
                Equal(979, recipient.Stats.CurrentHealth, "recipient loses exactly 21 HP");
                Check(!recipient.StatusEffects.IsPoisoned, "poison expires on the original deadline");
            }

            Reset(Mucus);
            donor = Enemy(Origin);
            recipient = Enemy(Origin + Vector3.right);
            farther = Enemy(Origin + Vector3.forward * 1.6f);
            PoisonAndKill(donor, 4.5f);
            Check(recipient.StatusEffects.IsPoisoned && !farther.StatusEffects.IsPoisoned, "nearest unpoisoned enemy alone receives a course");
            yield return new WaitForSeconds(3.06f);
            Check(Remaining() == 0 && recipient.StatusEffects.IsPoisoned, "longer inherited poison survives the cooldown");
            Kill(recipient);
            Check(!farther.StatusEffects.IsPoisoned && Remaining() == 0, "inherited poison cannot hop again after cooldown");
            donor = Enemy(Origin);
            PoisonAndKill(donor);
            Check(farther.StatusEffects.IsPoisoned && Remaining() > 2.99, "fresh poison can trigger immediately after the cooldown");

            Reset(Mucus);
            donor = Enemy(Origin);
            recipient = Enemy(Origin + Vector3.right);
            donor.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1, true);
            donor.StatusEffects.ApplyPoison(.41f, .2f, 1, Strong);
            yield return new WaitForSeconds(.29f);
            Check(donor.IsDead && recipient.StatusEffects.IsPoisoned, "poison can kill the donor and carry the still-unclaimed tick");
            yield return new WaitForSeconds(.22f);
            Equal(999, recipient.Stats.CurrentHealth, "lethal tick is never repeated on the next enemy");
            Reset(Mucus);
            donor = Enemy(Origin);
            recipient = Enemy(Origin + Vector3.right);
            donor.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1, true);
            donor.StatusEffects.ApplyPoison(.21f, .2f, 1, Strong);
            yield return new WaitForSeconds(.29f);
            Check(donor.IsDead && !recipient.StatusEffects.IsPoisoned && Remaining() == 0, "a last-tick kill has no remainder to transfer");
            Kill(Enemy(Origin));
            Check(!recipient.StatusEffects.IsPoisoned && Remaining() == 0, "a clean death creates no poison");

            foreach (var order in new[] { new[] { Mucus, Poison, Legacy }, new[] { Legacy, Poison, Mucus } })
            {
                Reset(order);
                donor = Enemy(Origin);
                recipient = Enemy(Origin + Vector3.right);
                gate = new Gate();
                using (recipient.BindDamageGate(gate))
                {
                    Inflict(donor, 20);
                    var source = effects.GetItemHealthEffectSource(Poison, "poison");
                    Equal(3, donor.StatusEffects.GetPoisonTickDamage(source), "ordinary W applies the real toxic mucosa source");
                    Kill(donor);
                    Check(Remaining() > 2.99, "121 claims the 023 course before the legacy kill poison in " + string.Join("/", order));
                    yield return new WaitForSeconds(1.08f);
                    Check(gate.Hits.Any(hit => IsTransfer(hit.source) && hit.damage == 3)
                        && gate.Hits.Any(hit => hit.source.EffectId.Contains(Legacy)), "078 kill poison keeps an independent course");
                    Check(inv.RemoveItem(Poison), "remove original poison tier");
                    int transferred = gate.Hits.Count(hit => IsTransfer(hit.source));
                    yield return new WaitForSeconds(1.07f);
                    Check(gate.Hits.Count(hit => IsTransfer(hit.source)) == transferred && recipient.StatusEffects.IsPoisoned,
                        "removing original tier retires inherited ticks while the legacy poison stays");
                }
                if (order[0] == Mucus) yield return new WaitForSeconds(3.05f); // Allow 078's five-second cooldown to finish.
            }

            foreach (var retirement in new[] { "none", "before suspension", "while suspended" })
            {
                Reset(Mucus, Poison);
                donor = Enemy(Origin);
                recipient = Enemy(Origin + Vector3.right);
                gate = new Gate();
                using (recipient.BindDamageGate(gate))
                {
                    Inflict(donor, 10);
                    Kill(donor);
                    yield return new WaitForSeconds(1.07f);
                }
                var transferred = gate.Hits.Single(hit => IsTransfer(hit.source)).source;
                Equal(.5f, recipient.Stats.DamageRemainder(transferred), "recipient owns its fractional HP remainder");
                if (retirement == "before suspension") Check(inv.RemoveItem(Mucus), "remove 121 in the same frame as suspension");
                var snapshot = recipient.CaptureSuspension();
                var context = recipient.SpawnContext;
                recipient.ReleaseForSuspension(snapshot);
                if (retirement == "while suspended") Check(inv.RemoveItem(Mucus), "remove 121 while the enemy is unloaded");
                yield return new WaitForSeconds(.22f);
                var obj = new GameObject("121 resumed recipient");
                obj.SetActive(false);
                fixtures.Add(obj);
                var resumed = obj.AddComponent<EnemyController>();
                resumed.PrepareSuspendedRestore(null, snapshot, context);
                Check(resumed.PublishSuspendedRestore(), "resume the actual suspended logical enemy");
                bool active = retirement == "none";
                Check(resumed.StatusEffects.IsPoisoned == active, "suspended transfer follows its acquisition token, removal=" + retirement);
                Equal(active ? .5f : 0, resumed.Stats.DamageRemainder(transferred), "suspended fractional damage follows transfer validity");
            }

            Reset(Mucus, Poison);
            donor = Enemy(Origin);
            recipient = Enemy(Origin + Vector3.right);
            PoisonAndKill(donor);
            double saved = Remaining();
            Check(saved > 2.99 && SaveService.TrySaveActiveRun(out _), "save remaining cooldown in the actual Normal slot");
            var panel = owner.GetComponent<PlayerItemTestPanel>();
            Call(panel, "ShowPanel");
            Get<InputField>(panel, "searchField").text = "전염 점액";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
            Check(!inv.ContainsItem(Mucus) && inv.ContainsItem(Poison) && !recipient.StatusEffects.IsPoisoned,
                "F8 removes only 121 and clears its transferred course");
            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "same-process Continue restores the actual Normal slot");
            Check(inv.ContainsItem(Mucus) && inv.ContainsItem(Poison) && Math.Abs(saved - Remaining()) < .04,
                "same-process Continue restores both items and remaining cooldown");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(inv.ContainsItem(Mucus) && inv.ContainsItem(Poison), "fresh MainMenu Continue restores 121 and the poison tier");
            double restored = Remaining();
            Check(restored > 1.8 && restored < 3, $"fresh process restores {restored:F3}s remaining cooldown");
            var nearby = Enemy(Origin + Vector3.right);
            PoisonAndKill(Enemy(Origin));
            Check(!nearby.StatusEffects.IsPoisoned, "restored cooldown blocks a real poisoned kill");
            yield return new WaitForSeconds((float)Remaining() + .04f);
            PoisonAndKill(Enemy(Origin));
            Check(nearby.StatusEffects.IsPoisoned && Remaining() > 2.99, "real transfer restarts after restored cooldown expires");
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
            DontStarveCamera.GetActiveCamera().orthographicSize = 3.5f;
            owner.SpawnAt(origin + Vector3.left * 2.2f);
            owner.FaceDirection(PlayerController.Direction.Right);
            var spawnConfig = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = spawnConfig.GetEnemySpawnRules().First(x => x.monsterDefinition != null
                && x.monsterDefinition.tier == MonsterTier.Normal && x.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            foreach (bool equipped in new[] { false, true })
            {
                Reset(equipped ? new[] { Poison, Mucus } : new[] { Poison });
                var donor = FieldEnemy(origin + Vector3.left * .4f + Vector3.forward * .12f, map, rule, catalog);
                var recipient = FieldEnemy(origin + Vector3.right * 1.1f + Vector3.forward * .12f, map, rule, catalog);
                var unrelated = FieldEnemy(origin + Vector3.right * 2.85f + Vector3.forward * .12f, map, rule, catalog);
                Inflict(donor, 10);
                yield return new WaitForSeconds(1.08f);
                Check(!donor.IsDead && donor.StatusEffects.IsPoisoned, "ordinary projectile hit establishes native poison before field kill");
                string directory = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                Directory.CreateDirectory(directory);
                float before = recipient.Stats.CurrentHealth;
                var gate = new Gate();
                using (recipient.BindDamageGate(gate))
                {
                    for (int frame = 0; frame < 76; frame++)
                    {
                        if (frame == 8)
                        {
                            Inflict(donor, 1000);
                            Check(donor.IsDead && recipient.StatusEffects.IsPoisoned == equipped,
                                $"actual projectile defeat and recipient status, equipped={equipped}");
                            Check(!unrelated.StatusEffects.IsPoisoned, "third field enemy outside 2m is unaffected");
                        }
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (frame % 2 != 0) continue;
                        var screen = ScreenCapture.CaptureScreenshotAsTexture();
                        try { File.WriteAllBytes(Path.Combine(directory, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                        finally { UnityEngine.Object.Destroy(screen); }
                    }
                }
                Check(gate.Hits.Count == (equipped ? 1 : 0) && gate.Hits.All(hit => IsTransfer(hit.source) && hit.damage == 1.5f),
                    $"first inherited tick queued by the original poison clock, equipped={equipped}");
                Equal(equipped ? 1 : 0, before - recipient.Stats.CurrentHealth, "actual field HP lost by the nearby enemy");
            }
        }

        private static EnemyController FieldEnemy(Vector3 point, BiomeManager map, EnemySpawnRuleConfig rule, MonsterBalanceCatalog catalog)
        {
            point.y = map.GetGroundHeight(point) + rule.heightOffset;
            var obj = new GameObject("121 field enemy");
            fixtures.Add(obj);
            var foe = obj.AddComponent<EnemyController>();
            var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                catalog.progression, 0);
            foe.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(map)));
            foe.SetAiSuppressed(true);
            foe.SuppressExperienceReward = true;
            foe.GetComponent<EnemyContactDamage>().SetDamageActive(false);
            foe.Stats.SetBaseStat(CharacterStatType.MaxHealth, 25, true);
            return foe;
        }

        private static bool IsTransfer(HealthEffectSource source) => source.EffectId == "transferred-poison";
        private static double Remaining() => inv.CaptureSavedItems().Single(item => item.itemId == Mucus).infectiousMucusCooldownRemaining;
        private static void PoisonAndKill(EnemyController enemy, float duration = 2)
        {
            enemy.StatusEffects.ApplyPoison(duration, .4f, 2, Strong);
            Kill(enemy);
        }
        private static void Kill(EnemyController enemy)
            => Check(enemy.TryTakeDamage(1000, HealthEffectSource.Legacy).Died, "real enemy defeat");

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
