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
    public static class SerumLeechChecks
    {
        private const string Item = PlayerItemIds.SerumLeechId;
        private const string Poison = "toxic_mucosa";
        private const string Bleed = "hemorrhage_organ";
        private const string Acid = "acidic_rupture";
        private static readonly HealthEffectSource Seed = HealthEffectSource.ForOwner(typeof(SerumLeechChecks), "condition");
        private static CharacterStats Hp => player.Stats.RuntimeStats;

        public static void Run() => HubItemPlayMode.Run("serum129", new HubItemReport(), owner => Drive(Cases(owner)));

        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-serum129PriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -serum129PriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 129 report.");
            HubItemPlayMode.Run("serum129Continue", new HubItemReport(),
                owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }

        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("serum129Visual", new HubItemReport(), owner => Drive(Visual(owner)), allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Setup(owner);
            Reset();
            var row = inv.ItemEntries.Single(item => item.ItemId == Item);
            Check(inv.ItemEntries.Count == 105 && row.Icon != null && row.Icon == Resources.Load<Sprite>("ItemIcons/" + Item),
                "Hub registers 129 with its own sprite");
            Check(row.CardDescription.Contains("6명") && row.CardDescription.Contains("체력 +1")
                && row.Description.Contains("모두") && row.Description.Contains("12초"), "card and details match the contract");
            string[] catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Item) == CampaignRewardRole.Survival
                && CampaignRewardRules.ChooseOffers(catalog, null, Item, 3).Contains(Item)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Item }, Item, 3).Contains(Item), "129 is a unique survival reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Item }, _ => { }), "real reward panel opens with 129");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Item) && !inv.TryAcquireItem(Item, out _), "reward grants one copy");
            yield return new WaitForSeconds(.25f);
            SetMissing(3);
            float startingHp = Hp.CurrentHealth;

            foreach (int kinds in new[] { 0, 1, 2 })
            {
                var target = Target();
                if ((kinds & 1) != 0) ApplyPoison(target);
                if ((kinds & 2) != 0) ApplyBleed(target);
                Melee();
                Check(target.IsDead && State().serumLeechKillProgress == 0, "only both statuses count, mask=" + kinds);
                target.gameObject.SetActive(false);
            }
            var splash = Target(8);
            ApplyBoth(splash);
            splash.TakeDamage(1, Seed);
            splash.TakeFloodDamage(20);
            Check(splash.IsDead && State().serumLeechKillProgress == 0, "environmental finish does not count after a player tagged it");
            splash.gameObject.SetActive(false);
            var immune = Target();
            ApplyBoth(immune);
            var gate = new Gate { Block = DamageBlockReason.Immune };
            using (immune.BindDamageGate(gate)) Melee();
            Check(!immune.IsDead && State().serumLeechKillProgress == 0, "blocked hit is not a defeat");
            immune.gameObject.SetActive(false);

            var reused = Target();
            ApplyBoth(reused);
            void ClearOnDamage(EnemyController enemy, float _) => enemy.StatusEffects.ResetEffects();
            reused.DamageTaken += ClearOnDamage;
            var firstLife = reused.LogicalLife;
            Melee();
            reused.DamageTaken -= ClearOnDamage;
            Check(reused.IsDead && !reused.StatusEffects.IsPoisoned && State().serumLeechKillProgress == 1,
                "capture lethal Q statuses before damage callbacks clear them");
            Call(effects, "NotifyResolvedEnemyDefeat", reused, true, firstLife);
            Check(State().serumLeechKillProgress == 1, "the same logical enemy cannot count twice");
            Vector3 point = reused.transform.position;
            reused.ConfigureWithContext(null, reused.Config, point, point, new EnemySpawnContext(null, null));
            reused.SetAiSuppressed(true);
            reused.SuppressExperienceReward = true;
            reused.Stats.SetBaseStat(CharacterStatType.MaxHealth, 8, true);
            ApplyBoth(reused);
            Physics.SyncTransforms();
            Melee();
            Check(reused.IsDead && !ReferenceEquals(firstLife, reused.LogicalLife) && State().serumLeechKillProgress == 2,
                "a fresh enemy using the same component counts separately");
            reused.gameObject.SetActive(false);

            foreach (bool poisonKills in new[] { true, false })
            {
                var target = Target(1);
                if (poisonKills) { ApplyPoison(target, .2f, .2f, 3); ApplyBleed(target); }
                else { ApplyPoison(target); ApplyBleed(target, .2f, .2f, 3); }
                yield return new WaitForSeconds(.27f);
                Check(target.IsDead && State().serumLeechKillProgress == (poisonKills ? 3 : 4),
                    "a lethal final scheduled status tick counts, poison=" + poisonKills);
                target.gameObject.SetActive(false);
            }
            Acquire(Acid);
            var ground = Target(1);
            ApplyBoth(ground);
            var field = effects.ApplyAcidOnDirectSkillHit(ground.transform.position);
            Check(field != null, "real 017 acid field is active");
            yield return new WaitForSeconds(2.13f);
            Check(ground.IsDead && State().serumLeechKillProgress == 5, "the ground field's lethal tick counts as the fifth victim");
            ground.gameObject.SetActive(false);
            inv.RemoveItem(Acid);
            Equal(startingHp, Hp.CurrentHealth, "five valid victims grant no healing");

            bool reentered = false;
            void DuringHeal(CharacterStats _, CharacterHealthChangedEventArgs info)
            {
                if (reentered || info.CurrentValue <= info.PreviousValue) return;
                reentered = true;
                KillBoth();
            }
            Hp.HealthChanged += DuringHeal;
            double recoveryAt = Time.timeAsDouble;
            try { KillBoth(); }
            finally { Hp.HealthChanged -= DuringHeal; }
            Equal(startingHp + 1, Hp.CurrentHealth, "sixth distinct victim restores exactly one HP");
            Check(reentered && State().serumLeechKillProgress == 0 && State().serumLeechPauseRemaining > 11.95,
                "the recovery publishes a fresh cycle before a synchronous nested defeat");
            KillBoth();
            Check(State().serumLeechKillProgress == 0, "kills during the pause do not accumulate");
            double remaining = State().serumLeechPauseRemaining;
            float scale = Time.timeScale;
            try
            {
                Time.timeScale = 0;
                for (int i = 0; i < 10; i++) yield return null;
                Check(Math.Abs(remaining - State().serumLeechPauseRemaining) < .001, "the gameplay pause freezes the 12-second clock");
            }
            finally { Time.timeScale = scale; }
            while (Time.timeAsDouble < recoveryAt + 11.8) yield return null;
            KillBoth();
            Check(State().serumLeechKillProgress == 0, "kills just before 12 seconds still do not count");
            while (Time.timeAsDouble < recoveryAt + 12.05) yield return null;
            KillBoth();
            Check(State().serumLeechKillProgress == 1 && State().serumLeechPauseRemaining == 0,
                "a new distinct kill counts once the 12 seconds have ended");

            Reset(Item);
            SetMissing(0);
            for (int i = 0; i < 7; i++) KillBoth();
            Check(State().serumLeechKillProgress == 6 && State().serumLeechPauseRemaining == 0, "full HP banks one earned recovery");
            SetMissing(2);
            float missingHp = Hp.CurrentHealth;
            var clean = Target();
            Melee();
            clean.gameObject.SetActive(false);
            Equal(missingHp, Hp.CurrentHealth, "a clean defeat does not consume banked healing");
            KillBoth();
            Equal(missingHp + 1, Hp.CurrentHealth, "next qualifying defeat uses banked healing");

            foreach (var order in new[] { new[] { Item, Poison, Bleed }, new[] { Bleed, Poison, Item } })
            {
                Reset(order);
                SetMissing(2);
                var target = Target();
                Inflict(target, 3);
                Check(!target.IsDead && target.StatusEffects.IsPoisoned && target.StatusEffects.IsBleeding,
                    "normal W applies 024 and 029 in " + string.Join("/", order));
                Melee();
                Check(target.IsDead && State().serumLeechKillProgress == 1, "subsequent real Q counts with either acquisition order");
            }

            Reset(Item, Poison, Bleed);
            SetMissing(3);
            for (int i = 0; i < 4; i++) KillBoth();
            Check(SaveService.TrySaveActiveRun(out _), "save four collected victims to the real Normal slot");
            RemoveFromPanel(owner);
            Check(!inv.ContainsItem(Item) && inv.ContainsItem(Poison) && inv.ContainsItem(Bleed), "F8 removes only 129");
            var removed = new SavedItemStateData { itemId = Item };
            effects.CapturePersistentItemState(removed);
            Check(removed.serumLeechKillProgress == 0 && removed.serumLeechPauseRemaining == 0, "F8 clears both owned counters");
            Acquire(Item);
            KillBoth();
            Check(State().serumLeechKillProgress == 1, "manual reacquisition starts a new count");
            Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                "same-process Continue restores the actual saved Normal slot");
            Check(State().serumLeechKillProgress == 4, "same-process Continue restores four collected victims");
            float restoredHp = Hp.CurrentHealth;
            KillBoth();
            Equal(restoredHp, Hp.CurrentHealth, "increment from four to five does not heal");
            KillBoth();
            Equal(restoredHp + 1, Hp.CurrentHealth, "restored count completes on the sixth");
            yield return new WaitForSeconds(.48f);
            Check(SaveService.TrySaveActiveRun(out _), "save the active pause into the Normal slot for fresh Continue");
            Check(State().serumLeechPauseRemaining > 11 && State().serumLeechPauseRemaining < 12, "saved pause is remaining gameplay time");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Setup(owner);
            Check(inv.ContainsItem(Item) && inv.ContainsItem(Poison) && inv.ContainsItem(Bleed), "fresh MainMenu Continue restores 129, 024 and 029");
            double remaining = State().serumLeechPauseRemaining;
            Check(remaining > 9 && remaining < 12, "fresh process restores the saved pause remainder");
            KillBoth();
            Check(State().serumLeechKillProgress == 0, "fresh Continue blocks accumulation while pause is active");
            while (State().serumLeechPauseRemaining > 0d) yield return null;
            KillBoth();
            Check(State().serumLeechKillProgress == 1, "fresh Continue resumes accumulation after the remaining time");
            inv.RestoreSavedItems(new[] { new SavedItemStateData { itemId = Item } });
            Check(State().serumLeechKillProgress == 0 && State().serumLeechPauseRemaining == 0, "legacy item rows start with zero counters");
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
            Hp.SetBaseStat(CharacterStatType.AttackPower, 20);
            var config = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var rule = config.GetEnemySpawnRules().First(row => row.monsterDefinition != null
                && row.monsterDefinition.tier == MonsterTier.Normal && row.monsterDefinition.contact.enabled);
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            InputSettings original = InputSystem.settings;
            InputSettings settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("129 field Q");
            try
            {
                foreach (bool equipped in new[] { false, true })
                {
                    Reset(equipped ? new[] { Poison, Bleed, Item } : new[] { Poison, Bleed });
                    SetMissing(3);
                    Set(attack, "lastMeleeTime", double.NegativeInfinity);
                    float before = Hp.CurrentHealth;
                    Vector3 point = origin + Vector3.right * .85f;
                    point.y = map.GetGroundHeight(point) + rule.heightOffset;
                    EnemyController target = null;
                    for (int i = 0; i < 6; i++)
                    {
                        var obj = new GameObject("129 field victim " + (i + 1));
                        fixtures.Add(obj);
                        target = obj.AddComponent<EnemyController>();
                        var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                            catalog.progression, 0);
                        target.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(map)));
                        target.SetAiSuppressed(true);
                        target.SuppressExperienceReward = true;
                        target.GetComponent<EnemyContactDamage>().SetDamageActive(false);
                        target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 8, true);
                        Inflict(target, 3);
                        Check(!target.IsDead && target.StatusEffects.IsPoisoned && target.StatusEffects.IsBleeding, "normal W gives a field victim both statuses");
                        if (i == 5) break;
                        Melee();
                        Check(target.IsDead, "first five field victims die to Q");
                        target.gameObject.SetActive(false);
                    }
                    Equal(before, Hp.CurrentHealth, "five field victims grant no healing");
                    if (equipped) Check(State().serumLeechKillProgress == 5, "field has five saved-in-run victims before final Q");
                    string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), equipped ? "with-item" : "control");
                    Directory.CreateDirectory(dir);
                    for (int frame = 0; frame < 64; frame++)
                    {
                        if (frame == 9) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
                        if (frame == 10) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (frame == 15)
                        {
                            Check(target.IsDead, "actual Q input defeats the sixth dual-status field victim");
                            float healed = Hp.CurrentHealth - before;
                            Equal(equipped ? 1 : 0, healed, $"field healed HP {healed:F0}, equipped={equipped}");
                            if (equipped) Check(State().serumLeechPauseRemaining > 11.8, "field defeat starts the accumulation pause");
                        }
                        if (frame % 2 != 0) continue;
                        var screen = ScreenCapture.CaptureScreenshotAsTexture();
                        try { File.WriteAllBytes(Path.Combine(dir, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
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

        private static void Setup(PlayerController owner)
        {
            Begin(owner);
            Hp.SetBaseStat(CharacterStatType.AttackPower, 20);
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
            Get<InputField>(panel, "searchField").text = "혈청 흡착체";
            Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
            Call(panel, "HidePanel");
        }

        private static void Melee() => Call(attack, "MeleeAttack");
        private static void SetMissing(float amount) => Hp.SetCurrentHealth(Hp.MaxHealth - amount);
        private static SavedItemStateData State() => inv.CaptureSavedItems().Single(item => item.itemId == Item);
        private static EnemyController Target(int hp = 8)
        {
            var target = Enemy(Origin + Vector3.forward * 2);
            target.SuppressExperienceReward = true;
            target.Stats.SetBaseStat(CharacterStatType.MaxHealth, hp, true);
            return target;
        }
        private static void ApplyPoison(EnemyController target, float duration = 10, float interval = 10, float damage = 1)
            => target.StatusEffects.ApplyPoison(duration, interval, damage, Seed.WithEffect("poison"));
        private static void ApplyBleed(EnemyController target, float duration = 10, float interval = 10, float damage = 1)
            => target.StatusEffects.ApplyBleed(duration, interval, damage, Seed.WithEffect("bleed"));
        private static void ApplyBoth(EnemyController target)
        {
            ApplyPoison(target);
            ApplyBleed(target);
        }
        private static void KillBoth()
        {
            var target = Target();
            ApplyBoth(target);
            target.TakeDamage(100, Seed.WithEffect("direct"));
            target.gameObject.SetActive(false);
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
