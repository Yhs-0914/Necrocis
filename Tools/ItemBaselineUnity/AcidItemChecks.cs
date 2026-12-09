// Actual input, time, combat, lifecycle and rendered checks in a marked disposable project only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NecrocisEditor
{
    public static class AcidItemChecks
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        [Serializable] private sealed class Marker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class Hit { public double time; public float damage; public string effect; }
        [Serializable] private sealed class Case { public string name; public int hits, frame, puddles; public double time; public float hp; public float[] damage; }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, projectRoot, saveRoot, graphicsDevice;
            public string scope = "Actual MainMenu/Hub acid016-018 ownership, direct/derived hit routes, fractional damage, lifetime, restore and optional real URP renders. Controlled fixtures; not a natural encounter balance approval.";
            public int menuFrame, hubFrame, finalFrame, tierAssertions, comboAssertions, comboCases, acquisitionOrders, saveOrders, skillCases, temporalCases;
            public string[] rewardConflictExample;
            public List<string> checks = new List<string>(), consoleErrors = new List<string>(), captures = new List<string>();
            public List<Case> cases = new List<Case>();
        }
        private sealed class Probe : IEnemyDamageGate
        {
            public readonly List<Hit> hits = new List<Hit>();
            public Action onHit;
            public DamageBlockReason EvaluateDamage(EnemyController target, float damage, HealthDeltaPreview preview)
            {
                hits.Add(new Hit { time = Time.timeAsDouble, damage = damage, effect = preview.Source.EffectId });
                var callback = onHit; onHit = null; callback?.Invoke();
                return DamageBlockReason.None;
            }
        }
        private sealed class Target : IDisposable
        {
            public EnemyController enemy;
            public readonly Probe probe = new Probe();
            private readonly IDisposable lease;
            public Target(Vector3 point, int maxHealth = 50000)
            {
                var go = new GameObject("SustainedBeamTarget"); go.transform.position = point;
                enemy = go.AddComponent<EnemyController>();
                enemy.Configure(null, new EnemySpawnRuleConfig { name = "Acid fixture", maxHealth = maxHealth, expReward = 0, moveSpeed = 0, attackDamage = 0 }, point, point);
                lease = enemy.BindDamageGate(probe);
            }
            public void Dispose() { lease.Dispose(); if (enemy != null) { enemy.gameObject.SetActive(false); UnityEngine.Object.Destroy(enemy.gameObject); } }
        }
        private static Report report;
        private static string reportPath, saveRoot, captureDir;
        private static bool active, finishing, previousOptionsEnabled;
        private static bool? previousFocus;
        private static EnterPlayModeOptions previousOptions;
        private static double deadline, beginAt;
        private static int phase, frame, hubFrame, routineFrame;
        private static float oldCaptureDelta;
        private static IEnumerator routine;
        private static AcidItemFrameDriver frameDriver;
        private static double caseDeadline;
        private static Keyboard keyboard;
        private static InputSettings originalInputSettings, fixtureInputSettings;
        private static PlayerController player;
        private static PlayerStats stats;
        private static PlayerItemManager inventory;
        private static PlayerItemCombatEffects effects;
        private static PlayerAttack attack;
        private static Transform muzzle;
        private static Target near, far;
        private static readonly Vector3 Origin = new Vector3(3000, 20, 3000);
        private static readonly string[] Ids = { "acid_leak", "acidic_rupture", "acid_cyst" };
        private static readonly float[] Radii = {1.5f,2f,2.5f};
        private static readonly int[] Caps = {1,2,2};
        [Serializable] private sealed class ItemBundle { public List<SavedItemStateData> items; }
        private static bool Published => Environment.GetCommandLineArgs().Contains("-acidPublished");
        private static readonly HashSet<string> voidLaunches = new HashSet<string>();
        private static readonly Dictionary<string, float> splitLaunches = new Dictionary<string, float>();
        private static Camera captureCamera;
        private static RenderTexture captureTarget;

        public static void Run()
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string markerPath = Path.Combine(root, ".w0-isolated-project.json");
            if (!Application.isBatchMode || !File.Exists(markerPath)) throw new InvalidOperationException("Marked isolated batch project required.");
            var marker = JsonUtility.FromJson<Marker>(File.ReadAllText(markerPath));
            if (Path.GetFullPath(marker.projectRoot) != root || Path.GetFullPath(marker.sourceRoot) == root) throw new InvalidOperationException("Invalid isolate marker.");
            reportPath = Path.GetFullPath(Argument("-acidReport") ?? "output/sustained-beam.json");
            foreach (string folder in new[] { "Assets", "Packages", "ProjectSettings" })
                if (reportPath.StartsWith(Path.Combine(root, folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal)) throw new InvalidOperationException("Report must be outside game files.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            captureDir = Argument("-acidVisualDir");
            if (captureDir != null) Directory.CreateDirectory(captureDir);
            saveRoot = Path.Combine(root, "tmp", "sustained-saves-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisSustainedChecks"; PlayerSettings.productName = "Beam_" + Guid.NewGuid().ToString("N");
            report = new Report { projectRoot = root, saveRoot = saveRoot, graphicsDevice = SystemInfo.graphicsDeviceType.ToString() };
            active = true; finishing = false; phase = 0; routineFrame = -1;
            previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled; previousOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true; EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            previousFocus = GameplayFocusOwner.TestFocusOverride; GameplayFocusOwner.TestFocusOverride = true;
            SaveService.UseStorageRootForTests(saveRoot); Application.runInBackground = true;
            oldCaptureDelta = Time.captureDeltaTime;
            EditorApplication.update += Tick; EditorApplication.playModeStateChanged += PlayState; Application.logMessageReceived += Log;
            deadline = EditorApplication.timeSinceStartup + 300;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single); beginAt = EditorApplication.timeSinceStartup + 2;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void IsolateStorage() { if (active) SaveService.UseStorageRootForTests(saveRoot); }
        private static void Tick()
        {
            if (!active || finishing) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Sustained beam checks timed out.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0 && EditorApplication.timeSinceStartup >= beginAt) EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 0) { frame = Time.frameCount; phase = 1; return; }
                if (phase == 1)
                {
                    if (Time.frameCount < frame + 5) return;
                    var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>(); if (menu == null || menu.NewGameButton == null || menu.NormalDifficultyButton == null) return;
                    report.menuFrame = Time.frameCount; menu.NewGameButton.onClick.Invoke(); menu.NormalDifficultyButton.onClick.Invoke(); phase = 2; return;
                }
                if (phase == 2) { if (SceneManager.GetActiveScene().name != "Hub") return; hubFrame = Time.frameCount; phase = 3; return; }
                if (phase == 3)
                {
                    if (Time.frameCount < hubFrame + 30) return;
                    report.hubFrame = hubFrame; Setup(); routine = Cases(); phase = 4;
                    frameDriver = new GameObject("AcidItemFrameDriver").AddComponent<AcidItemFrameDriver>();
                    frameDriver.Advance = AdvanceRoutine;
                }

            }
            catch (Exception error) { Stop(error.ToString()); }
        }
        private static void AdvanceRoutine()
        {
            if (!active || finishing || phase != 4) return;
            try
            {
                if (Time.frameCount == routineFrame) return;
                routineFrame = Time.frameCount;
                foreach (var p in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                {
                    if (Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.VoidCellChild)
                        voidLaunches.Add(p.GetInstanceID() + ":" + Get<uint>(p, "launchGeneration"));
                    if (Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.SplitChild)
                        splitLaunches[p.GetInstanceID() + ":" + Get<uint>(p, "launchGeneration")] = Get<float>(p, "damage");
                }
                if (!routine.MoveNext()) Stop(null);
                else if (Time.timeAsDouble > caseDeadline) throw new TimeoutException("Case clock expired: W=" + InputManager.Instance.RangedAttackAction.IsPressed() + " readable=" + InputManager.Instance.Gameplay.CanReadGameplay + " active=" + Get<bool>(attack, "sustainedBeamActive") + " release=" + Get<bool>(attack, "sustainedNeedsRelease") + " facing=" + player.GetLogicalFacingDirection() + " position=" + player.transform.position + " near=" + near.enemy.transform.position + " hits=" + near.probe.hits.Count + " lines=" + Lines().Count + " time=" + Time.timeAsDouble + " lastAttack=" + Get<double>(attack, "lastAttackTime"));
            }
            catch (Exception error) { Stop(error.ToString()); }
        }
        private static void Setup()
        {
            player = PlayerController.Instance; Check(player != null, "actual Hub player exists");
            stats = player.GetComponent<PlayerStats>(); inventory = player.GetComponent<PlayerItemManager>();
            effects = player.GetComponent<PlayerItemCombatEffects>(); attack = player.GetComponent<PlayerAttack>();
            var reward = SaveService.FindWorldReward(CampaignRewardRules.StarterRewardId); var ui = player.GetComponent<PlayerItemInventoryUI>();
            if (!reward.collected)
            {
                if (!ui.IsOpen) Invoke(ui, "TryOpenStartingReward");
                Invoke(ui, "SelectReward", Get<List<string>>(ui, "rewardOptions").First(inventory.CanAcquireItem));
            }
            Check(reward.collected && !ui.IsOpen && Time.timeScale > 0, "real starter selection resumes gameplay");
            originalInputSettings = InputSystem.settings;
            fixtureInputSettings = UnityEngine.Object.Instantiate(originalInputSettings);
            fixtureInputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            fixtureInputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = fixtureInputSettings;
            keyboard = InputSystem.AddDevice<Keyboard>("AcidFixture");
            InputManager.Instance.RangedAttackAction.actionMap.devices = new InputDevice[] { keyboard };
            Time.captureDeltaTime = 1f / 60f;
            player.transform.position = Origin;
            var body = player.GetComponent<Rigidbody>(); if (body != null) { body.isKinematic = false; body.constraints = RigidbodyConstraints.FreezeAll; }
            muzzle = new GameObject("SustainedBeamMuzzle").transform; muzzle.position = Origin;
            ConfigureAttack();
            near = new Target(Origin + Vector3.forward * 3); far = new Target(Origin + Vector3.forward * 7);
            Physics.SyncTransforms();
        }
        private static void ConfigureAttack()
        {
            Set(attack, "firePoint", muzzle); Set(attack, "projectileRange", 10f); Set(attack, "attackCooldown", .75f);
            Set(attack, "projectileSpawnOffset", 0f); Set(attack, "projectileSpawnHeight", 0f); Set(attack, "projectileSpawnExtraHeight", 0f); Set(attack, "beamHeightOffset", .75f);
            Set(attack, "rangedTargetMask", (LayerMask)(~0)); Set(attack,"meleeTargetMask",(LayerMask)(~0)); Set(player.GetComponent<PlayerClassSkillController>(),"enemyMask",(LayerMask)(~0)); Set(player, "lastMoveDirection", Vector3.forward);
            stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 100); stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            stats.RuntimeStats.SetCurrentHealth(stats.MaxHealth); Set(effects, "cellProliferationChance", 0f);
            Equal(100, PlayerCombatCalculator.GetBasicAttackDamage(stats), "controlled base damage100");
        }
        private static IEnumerable<string[]> Orders(string[] values)
        {
            if(values.Length==0){yield return Array.Empty<string>();yield break;}
            for(int i=0;i<values.Length;i++)
                foreach(var tail in Orders(values.Where((_,n)=>n!=i).ToArray()))
                    yield return new[]{values[i]}.Concat(tail).ToArray();
        }
        private static void CheckDefinitionsAndOwnership()
        {
            int first=report.checks.Count;
            foreach(float invalid in new[]{0f,-1f,float.NaN,float.PositiveInfinity})
            {
                bool rejected=false;try{new AcidItemCatalog.Definition("invalid","Invalid",1,invalid,1,4,1,.5f);}catch(ArgumentException){rejected=true;}
                Check(rejected,"invalid acid radius rejected "+invalid);
            }
            foreach(int invalid in new[]{0,-1})
            {
                bool rejected=false;try{new AcidItemCatalog.Definition("invalid","Invalid",1,1.5f,invalid,4,1,.5f);}catch(ArgumentException){rejected=true;}
                Check(rejected,"invalid acid field cap rejected "+invalid);
            }
            Check(ItemDefinitions.All.Count==108 && inventory.ItemEntries.Count==108,"catalog includes recovery stages (108 total)");
            string[] names={"산성 누출","산성 파열","위산 낭종"};
            string[] text={
                "Q/W/E/R 직접 적중·분열탄 적중 지점에 4초 산성 장판 (반경 1.5m, 최대 1개). 1초마다 장판별 0.5 피해, 근처 재적중은 지속시간만 갱신. 파생 공격 재발동 없음",
                "Q/W/E/R 직접 적중·분열탄 적중 지점에 4초 산성 장판 (반경 2m, 최대 2개). 1초마다 장판별 0.5 피해, 근처 재적중은 지속시간만 갱신. 파생 공격 재발동 없음",
                "Q/W/E/R 직접 적중·분열탄 적중 지점에 4초 산성 장판 (반경 2.5m, 최대 2개). 1초마다 장판별 0.5 피해, 근처 재적중은 지속시간만 갱신. 파생 공격 재발동 없음"};
            for(int tier=0;tier<3;tier++)
            {
                Check(AcidItemCatalog.TryGet(Ids[tier].ToUpperInvariant(),out var d),"case-insensitive acid catalog");
                Check(d.Id==Ids[tier] && d.Name==names[tier] && d.Tier==tier+1 && d.FamilyId=="acidic_rupture","stable family identity "+tier);
                Check(d.Description==text[tier],"independent text "+tier);
                Check(d.EnabledForRewards==(Published||tier==1),"publication flag matches validation phase "+tier);
                Check(ItemTierCatalog.TryGet(d.Id,out var shared)&&ReferenceEquals(d,shared),"shared family registry "+tier);
                Check(inventory.TryGetItemEntry(d.Id,out var entry)&&entry.Description==text[tier]&&entry.Icon!=null,"Hub description and sprite binding "+tier);
                if(tier!=1)Check(AssetDatabase.GetAssetPath(entry.Icon)=="Assets/Resources/ItemIcons/"+Ids[tier]+".png","Notion icon asset path "+tier);
                Reset(d.Id);Check(effects.HasAcidicRupture,"every acid stage enables acid capability "+tier);
                var puddle=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);CheckArea(puddle,tier,"tier "+tier);
                float deadline=Get<float>(puddle,"nextTickTime"),born=Get<float>(puddle,"startTime");
                Check(!inventory.TryAcquireItem(d.Id,out _),"same acid stage rejected");
                Check(Puddles().Length==1&&Puddles()[0]==puddle,"rejected acquisition keeps original field");
                Equal(deadline,Get<float>(puddle,"nextTickTime"),"rejected acquisition keeps next tick");
                Equal(born,Get<float>(puddle,"startTime"),"rejected acquisition does not refresh lifetime");
                for(int n=1;n<Caps[tier];n++)Check(effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position+Vector3.right*10*n)!=null,"fill available field slot");
                var retained=Puddles();
                Check(effects.ApplyAcidOnDirectSkillHit(Origin+Vector3.left*20)==null,"distant hit at cap is ignored");
                Check(retained.All(p=>p.gameObject.activeInHierarchy)&&Puddles().Length==Caps[tier],"cap cannot evict pending fields");
            }
            foreach(var order in Orders(Ids))
            {
                Reset();int highest=-1;AcidPuddle prior=null;
                foreach(string id in order)
                {
                    int candidate=Array.IndexOf(Ids,id);bool expected=candidate>highest;
                    bool accepted=inventory.TryAcquireItem(id,out _);Check(accepted==expected,"acid acquisition order "+string.Join(",",order)+" "+id);
                    if(expected){Check(prior==null||!prior.gameObject.activeInHierarchy,"upgrade removes former owned field");highest=candidate;prior=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);}
                    Check(inventory.AcquiredItems.Count(x=>Ids.Contains(x.ItemId))==1&&inventory.ContainsItem(Ids[highest]),"only highest acid stage remains");
                    CheckArea(prior,highest,"ordered field");
                }
                Check(inventory.RemoveItem(Ids[highest]),"remove highest acid");Check(Puddles().Length==0&&!effects.HasAcidicRupture,"removal retires all owned fields");report.acquisitionOrders++;
            }
            foreach(var order in Orders(new[]{Ids[2],"binding_mucus","focusing_organ","radial_tissue"}))
            {
                Reset();foreach(string id in order)Acquire(id);
                Equal(39,effects.CaptureBeamProfile().ScaleDamage(100),"acid does not alter piercing/beam conversion");
                Equal(.45f,effects.CaptureSplitProfile().ChildDamageRatio,"acid leaves split ratio");
                var held=inventory.AcquiredItems.Where(x=>x.ItemId!=Ids[2]).ToArray();
                CheckArea(effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position),2,"cross-family acid");
                inventory.RemoveItem(Ids[2]);Check(Puddles().Length==0&&held.All(inventory.AcquiredItems.Contains),"acid removal preserves other acquisitions");report.acquisitionOrders++;
            }
            foreach(var order in Orders(Ids))
            {
                Reset(Ids[1]);var old=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);
                var states=order.Select(id=>new SavedItemStateData{itemId=id}).Concat(new[]{
                    new SavedItemStateData{itemId="luminous_tissue"},new SavedItemStateData{itemId="focusing_organ"},
                    new SavedItemStateData{itemId="split_fragment"},new SavedItemStateData{itemId="split_tissue"},
                    new SavedItemStateData{itemId="dilute_mucus"},new SavedItemStateData{itemId="piercing_mucus"},
                    new SavedItemStateData{itemId="dense_muscle"},new SavedItemStateData{itemId="dense_muscle"}}).ToList();
                inventory.RestoreSavedItems(Roundtrip(states));
                Check(!old.gameObject.activeInHierarchy && Puddles().Length==0,"inventory restore retires live old areas");
                Check(inventory.ItemCount==6 && inventory.ContainsItem(Ids[2]) && inventory.ContainsItem("focusing_organ")
                    && inventory.ContainsItem("split_tissue") && inventory.ContainsItem("piercing_mucus"),"mixed save restores highest stage independently and repeated stats");
                CheckArea(effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position),2,"restored acid stage");
                report.saveOrders++;
            }
            report.rewardConflictExample=CampaignRewardRules.ChooseStarterOffers(new[]{"dilute_mucus","piercing_mucus","binding_mucus"},Array.Empty<string>(),1).ToArray();
            Check(report.rewardConflictExample.Length==1,"former three-stage same-family draft now occupies one slot");
            for(int owned=-1;owned<3;owned++)for(int seed=0;seed<32;seed++)
            {
                var ownedIds=owned<0?Array.Empty<string>():new[]{Ids[owned]};
                var expected=Ids.Where((id,tier)=>(Published||tier==1)&&tier>owned).ToHashSet();
                foreach(var offers in new[]{
                    CampaignRewardRules.ChooseStarterOffers(Ids,ownedIds,seed),
                    CampaignRewardRules.ChooseOffers(Ids,ownedIds,null,seed),
                    CampaignRewardRules.RefreshOffers(Ids,Ids,ownedIds,null,seed)})
                    Check(offers.All(expected.Contains),"reward excludes unpublished and same/lower acid stages "+owned+"/"+seed);
            }
            foreach(var family in new[]{
                new[]{"dilute_mucus","piercing_mucus","binding_mucus"},
                new[]{"luminous_tissue","beam_organ","focusing_organ"},
                new[]{"split_fragment","split_tissue","radial_tissue"},Ids})
            for(int seed=0;seed<64;seed++)
            {
                Check(CampaignRewardRules.ChooseStarterOffers(family,null,seed).Count==1,"starter limits one slot per family");
                Check(CampaignRewardRules.ChooseOffers(family,null,null,seed).Count==1,"normal rewards limit one slot per family");
                var refreshed=CampaignRewardRules.RefreshOffers(family,family,null,null,seed);
                string highest=family==Ids&&!Published?Ids[1]:family[2];
                Check(refreshed.Count==1&&refreshed[0]==highest,"legacy duplicate family choices retain highest eligible stage");
            }
            var catalog=ItemDefinitions.All.Select(x=>x.ItemId).ToArray();
            for(int seed=0;seed<128;seed++)
            {
                var starter=CampaignRewardRules.ChooseStarterOffers(catalog,null,seed);
                var regular=CampaignRewardRules.ChooseOffers(catalog,null,null,seed);
                foreach(var offers in new[]{starter,regular})
                {
                    Check(offers.Count==3&&offers.Distinct().Count()==3,"full catalog still supplies three distinct offers");
                    var families=offers.Select(id=>ItemTierCatalog.TryGet(id,out var d)?d.FamilyId:null).Where(x=>x!=null).ToArray();
                    Check(families.Distinct().Count()==families.Length,"all published families obey one-slot rule");
                    Check(CampaignRewardRules.RefreshOffers(offers,catalog,null,null,seed+1).SequenceEqual(offers),"valid saved draft remains stable");
                }
            }
            var legacyDraft=CampaignRewardRules.RefreshOffers(new[]{Ids[0],Ids[2],"dense_muscle"},catalog,null,null,9);
            Check(legacyDraft.Count==3&&legacyDraft.Contains("dense_muscle"),"legacy duplicate draft is refilled from available unrelated choices");
            if(Published)Check(legacyDraft.Contains(Ids[2])&&!legacyDraft.Contains(Ids[0]),"legacy acid duplicate keeps018 and discards016");
            report.tierAssertions=report.checks.Count-first;
        }

        private static void CheckCombatCombinations()
        {
            int first=report.checks.Count;
            string[] pierce={null,"dilute_mucus","piercing_mucus","binding_mucus"};
            string[] beam={null,"luminous_tissue","beam_organ","focusing_organ"};
            string[] split={null,"split_fragment","split_tissue","radial_tissue"};
            for(int tier=0;tier<3;tier++)for(int pi=0;pi<4;pi++)for(int bi=0;bi<4;bi++)for(int si=0;si<4;si++)
            foreach(bool reverse in new[]{false,true})
            {
                var ids=new[]{Ids[tier],pierce[pi],beam[bi],split[si]}.Where(x=>x!=null).ToArray();
                Reset(reverse?ids.Reverse().ToArray():ids);Invoke(attack,"RangedAttack");
                if(bi==0)
                {
                    var parent=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.Normal);
                    HitProjectile(parent,near);if(pi>0)HitProjectile(parent,far);
                }
                int count=(bi>0||pi>0)?Caps[tier]:1;
                Check(Puddles().Length==count,"combination field count "+tier+"/"+pi+"/"+bi+"/"+si+"/"+reverse);
                foreach(var p in Puddles()){CheckArea(p,tier,"combination");Equal(Origin.y+.05f,p.transform.position.y,"impact field is on target floor rather than projectile height");}
                if(si>0)
                {
                    var child=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).First(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild);
                    ClearFields();using(var remote=new Target(Origin+Vector3.right*8))
                    {
                        HitProjectile(child,remote);Check(Puddles().Length==1,"split child is an allowed acid origin");CheckArea(Puddles()[0],tier,"split-created");
                    }
                }
                report.comboCases++;
            }
            Reset(Ids[1],"toxic_mucosa","void_cell");Set(effects,"voidCellChance",1f);
            // The isolated combat fixtures sit beyond the Hub map. Keep the
            // physical projectile test while supplying the fixture's open path.
            var mapPath = PlayerWorldBindings.HasProjectilePath;
            try
            {
                PlayerWorldBindings.HasProjectilePath = (from, to, radius) => true;
                effects.NotifyBasicAttackPerformed(100,~0,20,Vector3.forward);
            }
            finally { PlayerWorldBindings.HasProjectilePath = mapPath; }
            var shot=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.VoidCellChild);
            HitProjectile(shot,near);Check(Puddles().Length==0,"void child cannot create acid");Check(!near.enemy.StatusEffects.IsPoisoned,"void cannot apply direct-hit poison");
            Reset(Ids[1],"toxic_mucosa","explosive_blood_cell");using(var adjacent=new Target(near.enemy.transform.position+Vector3.right))
            {
                effects.ApplyBeamExplosion(near.enemy.transform.position,near.enemy,100);
                Check(adjacent.probe.hits.Count>0&&Puddles().Length==0,"real item explosion hits without acid");
                Check(!adjacent.enemy.StatusEffects.IsPoisoned,"item explosion cannot apply direct-hit poison");
            }
            foreach(var origin in new[]{ItemHitOrigin.VoidProjectile,ItemHitOrigin.IndirectItem})
            {
                Reset(Ids[2]);effects.ApplyCommonOnHitEffects(near.enemy,100,near.enemy.transform.position,null,origin);
                Check(Puddles().Length==0,"excluded origin "+origin);
            }
            Reset(Ids[0]);near.enemy.transform.position=Origin+Vector3.forward*PlayerCombatCalculator.GetBasicAttackRange(Get<float>(attack,"meleeAttackOffset"),stats);Physics.SyncTransforms();Invoke(attack,"MeleeAttack");Check(near.probe.hits.Count>0&&Puddles().Length>0,"actual Q melee route creates acid");
            for(int tier=0;tier<3;tier++)
            {
                Reset(Ids[tier]);var field=effects.ApplyAcidOnDirectSkillHit(Origin);
                near.enemy.transform.position=Origin+Vector3.right*(Radii[tier]-.01f);
                far.enemy.transform.position=Origin+Vector3.right*(Radii[tier]+.01f);
                Invoke(field,"ApplyTickDamage");Check(near.probe.hits.Count==1&&far.probe.hits.Count==0,"radius inside/outside anchor boundary "+tier);
                far.enemy.transform.position=Origin+Vector3.right*Radii[tier];Invoke(field,"ApplyTickDamage");
                Check(far.probe.hits.Count==1,"exact radius boundary included "+tier);
            }
            Reset("piercing_mucus");Invoke(attack,"RangedAttack");
            var inFlight=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.Normal);
            Acquire(Ids[0]);HitProjectile(inFlight,near);CheckArea(Puddles().Single(),0,"acid acquired after projectile launch");
            Acquire(Ids[2]);HitProjectile(inFlight,far);CheckArea(Puddles().Single(),2,"in-flight projectile sees current upgraded acid");
            inventory.RemoveItem(Ids[2]);using(var third=new Target(Origin+Vector3.forward*9)){HitProjectile(inFlight,third);Check(Puddles().Length==0,"in-flight projectile cannot emit removed acid");}
            Reset(Ids[1],"toxic_mucosa");effects.ApplyCommonOnHitEffects(near.enemy,100,near.enemy.transform.position,directHit:new DamageResult(true,100));
            inventory.RemoveItem(Ids[1]);Check(Puddles().Length==0&&near.enemy.StatusEffects.IsPoisoned&&inventory.ContainsItem("toxic_mucosa"),"acid removal leaves another item's status effect intact");
            Reset(Ids[1]);var a=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);
            var source=Get<HealthEffectSource>(a,"damageSource");var other=HealthEffectSource.ForOwner(new object(),"unrelated-half");
            near.enemy.TakeDamage(.5f,other);Invoke(a,"ApplyTickDamage");
            Equal(.5f,near.enemy.Stats.DamageRemainder(source),"acid half is pending");
            inventory.RemoveItem(Ids[1]);Equal(0,near.enemy.Stats.DamageRemainder(source),"removal clears only retired acid remainder");
            Equal(.5f,near.enemy.Stats.DamageRemainder(other),"unrelated source remainder survives acid removal");
            near.enemy.TakeDamage(.5f,other);Equal(49999,near.enemy.Stats.CurrentHealth,"unrelated half continues correctly");

            Reset(Ids[1]);a=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);
            effects.ApplyAcidOnDirectSkillHit(far.enemy.transform.position);
            AcidPuddle replacement=null;
            near.probe.onHit=()=>{Acquire(Ids[2]);replacement=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);};
            Set(a,"nextTickTime",Time.time);Invoke(a,"Update");
            Check(replacement!=null&&Puddles().Length==1,"reentrant upgrade clears former fields and creates one new field");
            CheckArea(replacement,2,"replacement created inside damage callback");
            Equal(Time.time+1,Get<float>(replacement,"nextTickTime"),"old tick cannot consume replacement first tick");
            Reset(Ids[1]);a=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);
            InputContextLease pause=null;
            try
            {
                near.probe.onHit=()=>pause=InputManager.Instance.Contexts.Register(new object(),10000,true);
                Set(a,"nextTickTime",Time.time-1f);Invoke(a,"Update");
                Check(Time.timeScale==0&&near.probe.hits.Count==1,"pause opened during a tick stops later overdue ticks");
            }
            finally{pause?.Dispose();}
            Invoke(a,"Update");Check(near.probe.hits.Count==2,"pending acid tick resumes once after pause");
            Reset(Ids[1]);using(var fragile=new Target(Origin+Vector3.left*.3f,1))using(var survivor=new Target(Origin+Vector3.right*.3f))
            {
                var field=effects.ApplyAcidOnDirectSkillHit(Origin);
                Invoke(field,"ApplyTickDamage");Invoke(field,"ApplyTickDamage");
                Check(fragile.enemy.IsDead,"acid kills the first tick recipient");
                Equal(49999,survivor.enemy.Stats.CurrentHealth,"a death removing the first active enemy cannot skip the next recipient");
            }
            report.comboAssertions=report.checks.Count-first;
        }

        private static IEnumerator SkillCases()
        {
            var skills=player.GetComponent<PlayerClassSkillController>();
            foreach(string name in new[]{"ExecuteWarriorSkill1Cleave","ExecuteMageSkill1"})
            {
                Reset(Ids[1]);
                if(name=="ExecuteWarriorSkill1Cleave")SetConfig(skills,"warriorSkill1","range",10f);
                else SetConfig(skills,"mageSkill1","radius",10f);
                Invoke(skills,name);Check(Puddles().Length>0,"direct E skill creates acid: "+name);report.skillCases++;yield return null;
            }
            Reset(Ids[1]);SetConfig(skills,"mageSkill2","detonationDelay",.1f);
            skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteMageSkill2",near.enemy));
            while(Puddles().Length==0)yield return null;
            CheckArea(Puddles()[0],1,"Mage R delayed direct hit");report.skillCases++;
            Reset(Ids[1]);SetConfig(skills,"warriorSkill1","range",10f);SetConfig(skills,"warriorSkill2","searchRange",.01f);
            skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteWarriorSkill2Dash"));
            while(Puddles().Length==0)yield return null;
            CheckArea(Puddles()[0],1,"Warrior R direct hit");report.skillCases++;
            Reset(Ids[1]);Invoke(skills,"ExecuteArcherSkill1FanShot");
            var arrow=UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).First();
            arrow.transform.position=near.enemy.transform.position;Physics.SyncTransforms();Invoke(arrow,"TryApplyHit",near.enemy.GetComponent<Collider>());
            Check(Puddles().Length==1&&near.enemy.StatusEffects.IsPoisoned,"Archer E direct arrow creates acid and keeps skill poison");report.skillCases++;
            ClearFields();ClearShots();int before=near.probe.hits.Count;double deadline=Time.timeAsDouble+1.2;
            while(Time.timeAsDouble<deadline)yield return null;
            Check(near.probe.hits.Count>before&&Puddles().Length==0,"skill poison deals damage without recursive acid");
            Reset(Ids[1]);SetConfig(skills,"archerSkill2","virusExplosionRadius",5f);
            var poison=near.enemy.GetComponent<EnemyStatusEffectController>()??near.enemy.gameObject.AddComponent<EnemyStatusEffectController>();poison.Initialize(near.enemy);poison.ApplyPoison(4,1,1,HealthEffectSource.ForOwner(skills,"test-preexisting-poison"));
            using(var neighbor=new Target(near.enemy.transform.position+Vector3.right*3))
            {
                skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteArcherSkill2"));
                while(UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).Length==0)yield return null;
                arrow=UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).First();
                arrow.transform.position=near.enemy.transform.position;Physics.SyncTransforms();Invoke(arrow,"TryApplyHit",near.enemy.GetComponent<Collider>());
                Check(Puddles().Length==1&&neighbor.probe.hits.Count>0,"Archer R direct arrow creates one area; conditional virus explosion creates none");report.skillCases++;
                ClearShots();skills.StopAllCoroutines();
            }
        }

        private static IEnumerator Cases()
        {
            CheckDefinitionsAndOwnership();CheckCombatCombinations();
            var skill=SkillCases();while(skill.MoveNext())yield return skill.Current;
            for(int tier=0;tier<3;tier++)
            {
                Reset(Ids[tier]);var area=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);CheckArea(area,tier,"timed tier");
                Capture("tier"+(tier+1)+"-spawn");double first=Time.timeAsDouble;
                while(Time.timeAsDouble<first+.7)yield return null;
                Check(near.probe.hits.Count==0,"no immediate damage before first1second tick");
                while(Time.timeAsDouble<first+1.08)yield return null;
                Check(near.probe.hits.Count==1,"first acid tick at one second");Equal(.5f,near.probe.hits[0].damage,"fixed tick amount");
                Capture("tier"+(tier+1)+"-tick");Record("tier"+tier+"-first-tick");
                while(Time.timeAsDouble<first+4.08)yield return null;
                Check(Puddles().Length==0&&near.probe.hits.Count==4,"four ticks then natural expiry");
                Equal(49998,near.enemy.Stats.CurrentHealth,"four half ticks deal two HP");Capture("tier"+(tier+1)+"-expired");report.temporalCases++;
            }
            Reset(Ids[1]);Vector3 center=near.enemy.transform.position;
            var left=effects.ApplyAcidOnDirectSkillHit(center+Vector3.left*1.1f);
            var right=effects.ApplyAcidOnDirectSkillHit(center+Vector3.right*1.1f);
            Check(left!=right&&Puddles().Length==2,"two distinct overlapping fields");
            Check(Get<HealthEffectSource>(left,"damageSource")==Get<HealthEffectSource>(right,"damageSource"),"same acquisition shares fractional source");
            while(near.probe.hits.Count<2)yield return null;
            Equal(49999,near.enemy.Stats.CurrentHealth,"overlap .5+.5 commits one HP on first tick");Capture("overlap");Record("overlap-first");report.temporalCases++;

            Reset(Ids[0]);var p=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);float born=Time.time,next=Get<float>(p,"nextTickTime");
            while(Time.time<born+.95f)yield return null;float refreshed=Time.time;
            Check(effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position)==p,"nearby hit refreshes same field");
            Equal(next,Get<float>(p,"nextTickTime"),"refresh preserves first tick deadline");
            while(Time.time<born+4.1f)yield return null;
            Check(p.gameObject.activeInHierarchy,"refreshed field survives original four-second expiry");Capture("refreshed-past-original-expiry");
            while(Time.time<refreshed+4.08f)yield return null;
            Check(!p.gameObject.activeInHierarchy,"refreshed field expires four seconds after refresh");report.temporalCases++;

            Reset(Ids[0]);p=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);
            while(near.probe.hits.Count<1)yield return null;
            var halfSource=Get<HealthEffectSource>(p,"damageSource");
            Vector3 outside=near.enemy.transform.position+Vector3.right*2;near.enemy.transform.position=outside;
            var enemyBody=near.enemy.GetComponent<Rigidbody>();if(enemyBody!=null)enemyBody.position=outside;Physics.SyncTransforms();
            while(p.gameObject.activeInHierarchy)yield return null;
            Record("partial-expiry-observation");
            Equal(.5f,near.enemy.Stats.DamageRemainder(halfSource),"fraction survives natural field expiry for the same acquisition; hits="+near.probe.hits.Count+" hp="+near.enemy.Stats.CurrentHealth+" position="+near.enemy.transform.position+" retired="+near.enemy.LogicalLife.IsRetired);
            p=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);while(near.probe.hits.Count<2)yield return null;
            Equal(49999,near.enemy.Stats.CurrentHealth,"later field completes earlier half damage");report.temporalCases++;

            Reset(Ids[1],"beam_organ","active_fiber");stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed,2);
            SetKeys();yield return null;yield return null;SetKeys(Key.W);
            while(Puddles().Length==0)yield return null;p=Puddles()[0];next=Get<float>(p,"nextTickTime");
            while(Time.time<next+1.1f)yield return null;
            var acidHits=near.probe.hits.Where(h=>h.effect.Contains("/puddle")).ToArray();
            Check(acidHits.Length>=2,"rapid held beam refresh does not postpone acid ticks");Check(Puddles().Length<=2,"held beam respects shared cap");Record("held-beam-refresh");
            SetKeys();yield return null;yield return null;report.temporalCases++;

            Reset("luminous_tissue","cell_proliferation");Set(effects,"cellProliferationChance",1f);
            Invoke(attack,"RangedAttack");Check(Puddles().Length==0,"no acid before acquisition during reservation");
            Acquire(Ids[2]);double wait=Time.timeAsDouble+.7;while(Time.timeAsDouble<wait)yield return null;
            Check(Puddles().Length==2,"reserved beam uses current acid ownership at impact");
            foreach(var field in Puddles())CheckArea(field,2,"reserved beam current acid");
            report.temporalCases++;

            Reset(Ids[2]);p=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);Capture("before-remove");
            inventory.RemoveItem(Ids[2]);Check(Puddles().Length==0,"item removal immediately clears fields");Capture("after-remove");
            Acquire(Ids[1]);p=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);
            Check(SaveService.TrySaveActiveRun(out string error),"save live acid: "+error);
            SaveService.UseStorageRootForTests(saveRoot);Check(SaveService.TryContinue(GameDifficulty.Normal,out error),"continue acid save: "+error);
            Check(SaveService.TryRestorePendingSession(out var biome,out error),"restore acid save: "+error);
            Check(Puddles().Length==0&&inventory.ContainsItem(Ids[1]),"restore keeps tier and cancels old non-saved field");
            ConfigureAttack();CheckArea(effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position),1,"fresh field after restore");report.temporalCases++;

            Reset(Ids[2]);p=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);
            Scene original=SceneManager.GetActiveScene(),temporary=SceneManager.CreateScene("AcidBoundary_"+Guid.NewGuid().ToString("N"));SceneManager.SetActiveScene(temporary);
            yield return null;yield return null;Check(Puddles().Length==0,"scene boundary clears owned acid");
            SceneManager.SetActiveScene(original);var unload=SceneManager.UnloadSceneAsync(temporary);while(!unload.isDone)yield return null;
            p=effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);effects.enabled=false;Check(Puddles().Length==0,"owner disable clears fields");effects.enabled=true;report.temporalCases++;
            Reset(Ids[1]);effects.ApplyAcidOnDirectSkillHit(near.enemy.transform.position);
            var coordinator=player.GetComponent<PlayerDamageCoordinator>();var health=player.GetComponent<Health>();
            coordinator.Bind(null,stats,null,effects);coordinator.ApplyBypassDamage(stats.MaxHealth+1,HealthEffectSource.ForOwner(stats,"acid-owner-death"));
            Check(stats.IsDead,"actual owner death reached");yield return null;yield return null;
            Check(Puddles().Length==0,"owner death clears acid without leaving active fields");
            coordinator.Bind(player,stats,health,effects);health.ResetHealth();report.temporalCases++;
            Reset();CaptureIcons();
        }
        private static void Reset(params string[] ids)
        {
            caseDeadline = Time.timeAsDouble + 10;
            attack.StopAllCoroutines(); Invoke(attack, "StopSustainedBeam", false); inventory.ClearAllItems();
            var skills=player.GetComponent<PlayerClassSkillController>(); skills.StopAllCoroutines(); Invoke(skills,"ResetCooldownState");
            ClearShots(); near?.Dispose(); far?.Dispose();
            player.transform.position=Origin; ConfigureAttack();
            near=new Target(Origin+Vector3.forward*3);far=new Target(Origin+Vector3.forward*7);
            Set(attack,"lastAttackTime",float.NegativeInfinity);Set(attack,"lastBasicAttackEventTime",double.NegativeInfinity);Set(attack,"sustainedNeedsRelease",false);
            foreach(string id in ids)Acquire(id); Physics.SyncTransforms();
        }
        private static AcidPuddle[] Puddles() => UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None).Where(p=>p.gameObject.activeInHierarchy).ToArray();
        private static void ClearFields() { foreach(var p in Puddles()) RuntimePool.Release(p.gameObject); }
        private static void ClearShots()
        {
            foreach(var p in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))p.gameObject.SetActive(false);
            foreach(var p in UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None))p.gameObject.SetActive(false);
        }
        private static void CheckArea(AcidPuddle p,int tier,string label)
        {
            Check(p!=null,label+" exists");Equal(Radii[tier],Get<float>(p,"radius"),label+" radius");
            Equal(.5f,Get<float>(p,"tickDamage"),label+" fixed half damage");Equal(1,Get<float>(p,"tickInterval"),label+" interval");
            Equal(4,Get<float>(p,"lifeDuration"),label+" duration");
            Equal(1,p.transform.localScale.x,label+" root remains in world units");
            Check(Vector3.Dot(Get<SpriteRenderer>(p,"visualRenderer").transform.forward,Vector3.up)<-.99f,label+" sprite lies on ground");
            var surface=Get<SpriteRenderer>(p,"visualRenderer");
            Check(surface.sprite.name=="Acid pool" && p.GetComponentInChildren<LineRenderer>()==null,label+" simple green pool");
            Equal(2*Radii[tier],surface.transform.localScale.x*surface.sprite.bounds.size.x,label+" displayed diameter");

        }
        private static void HitProjectile(Projectile p,Target target)
        {p.transform.position=target.enemy.transform.position;Physics.SyncTransforms();Invoke(p,"HandleHit",target.enemy.GetComponent<Collider>());}
        private static void SetConfig(object controller,string field,string setting,object value)
        {var config=Get<object>(controller,field);Set(config,setting,value);Set(controller,field,config);}
        private static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,Private).Invoke(o,args);
        private static List<SavedItemStateData> Roundtrip(List<SavedItemStateData> value)
            => JsonUtility.FromJson<ItemBundle>(JsonUtility.ToJson(new ItemBundle{items=value})).items;
        private static List<Component> Lines() => ((IEnumerable)Get<object>(attack, "sustainedVisuals")).Cast<Component>().ToList();
        private static void SetKeys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        private static void Record(string name) => report.cases.Add(new Case { name = name, hits = near.probe.hits.Count, hp = near.enemy.Stats.CurrentHealth, puddles = Puddles().Length, damage = near.probe.hits.Select(x => x.damage).ToArray(), time = Time.timeAsDouble, frame = Time.frameCount });
        private static void CaptureIcons()
        {
            if(captureDir==null)return;
            var icons=new List<GameObject>();
            try
            {
                for(int i=0;i<3;i++)
                {
                    inventory.TryGetItemEntry(Ids[i],out var entry);var go=new GameObject(Ids[i]+"-icon");icons.Add(go);
                    go.layer=31;go.transform.position=Origin+new Vector3((i-1)*3,1,3);go.transform.rotation=Quaternion.Euler(90,0,0);
                    var sr=go.AddComponent<SpriteRenderer>();sr.sprite=entry.Icon;sr.sortingOrder=6000;
                    go.transform.localScale=Vector3.one*TextureSpriteCache.GetUniformScaleForWorldSize(entry.Icon,2.5f);
                }
                Capture("item-icons",false);
            }
            finally{foreach(var icon in icons)UnityEngine.Object.Destroy(icon);}
        }
        private static void Capture(string name,bool showTargets=true)
        {
            if(captureDir==null)return;
            Check(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"graphics available "+name);
            if(captureCamera==null)
            {
                captureCamera=new GameObject("AcidCaptureCamera").AddComponent<Camera>();captureCamera.enabled=false;captureCamera.orthographic=true;captureCamera.orthographicSize=6;
                captureCamera.clearFlags=CameraClearFlags.SolidColor;captureCamera.backgroundColor=new Color(.06f,.07f,.09f);captureCamera.cullingMask=1<<31;
                captureCamera.transform.position=Origin+new Vector3(0,24,3);captureCamera.transform.rotation=Quaternion.Euler(90,0,0);
                captureTarget=new RenderTexture(960,720,24);captureTarget.Create();
            }
            foreach(var p in Puddles())foreach(var t in p.GetComponentsInChildren<Transform>())t.gameObject.layer=31;
            var sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/Images/enemy/B세포 IDLE (1).png");
            foreach(var t in new[]{near,far})if(showTargets&&t.enemy.transform.Find("AcidTargetMarker")==null)
            {
                var go=new GameObject("AcidTargetMarker");go.transform.SetParent(t.enemy.transform,false);go.transform.localPosition=new Vector3(0,.6f,0);go.transform.rotation=Quaternion.Euler(90,0,0);go.layer=31;
                var sr=go.AddComponent<SpriteRenderer>();sr.sprite=sprite;sr.sortingOrder=5000;
            }
            RenderPipeline.SubmitRenderRequest(captureCamera,new UniversalRenderPipeline.SingleCameraRequest{destination=captureTarget});
            var previous=RenderTexture.active;var texture=new Texture2D(960,720,TextureFormat.RGBA32,false);
            try
            {
                RenderTexture.active=captureTarget;texture.ReadPixels(new Rect(0,0,960,720),0,0);texture.Apply();
                var colors=texture.GetPixels32();var bg=colors[0];Check(colors.Count(c=>Math.Abs(c.r-bg.r)+Math.Abs(c.g-bg.g)+Math.Abs(c.b-bg.b)>12)>50,"nonempty rendered acid scene "+name);
                string file=Path.Combine(captureDir,name+".png");File.WriteAllBytes(file,texture.EncodeToPNG());report.captures.Add(file);
            }
            finally{RenderTexture.active=previous;UnityEngine.Object.Destroy(texture);}
        }
        private static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Private).GetValue(o);
        private static void Set(object o, string name, object value) => o.GetType().GetField(name, Private).SetValue(o, value);
        private static void Invoke(object o, string name, params object[] args) => o.GetType().GetMethod(name, Private).Invoke(o, args);
        private static void Acquire(string id) => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " " + reason);
        private static void Equal(float expected, float actual, string label) => Check(Math.Abs(expected - actual) < .0001f, label + " expected=" + expected + " actual=" + actual);
        private static void Check(bool value, string label) { if (!value) throw new InvalidOperationException(label); report.checks.Add(label); }
        private static string Argument(string name) { var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        private static void Log(string message, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) report.consoleErrors.Add(type + ": " + message + "\n" + stack); }
        private static void Stop(string error)
        {
            if (finishing) return; finishing = true; report.failure = error; report.finalFrame = Time.frameCount;
            if (frameDriver != null) { frameDriver.Advance = null; UnityEngine.Object.Destroy(frameDriver.gameObject); }
            Time.timeScale = 1; Time.captureDeltaTime = oldCaptureDelta;
            if (keyboard != null) { InputSystem.RemoveDevice(keyboard); keyboard = null; }
            if (originalInputSettings != null) InputSystem.settings = originalInputSettings;
            if (fixtureInputSettings != null) UnityEngine.Object.Destroy(fixtureInputSettings);
            near?.Dispose(); far?.Dispose(); if (attack != null) { attack.StopAllCoroutines(); Invoke(attack, "StopSustainedBeam", false); }
            if (captureCamera != null) UnityEngine.Object.Destroy(captureCamera.gameObject);
            if (captureTarget != null) { captureTarget.Release(); UnityEngine.Object.Destroy(captureTarget); }
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; else Finish();
        }
        private static void PlayState(PlayModeStateChange state) { if (finishing && state == PlayModeStateChange.EnteredEditMode) Finish(); }
        private static void Finish()
        {
            active = false; EditorApplication.update -= Tick; EditorApplication.playModeStateChanged -= PlayState; Application.logMessageReceived -= Log;
            EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled; EditorSettings.enterPlayModeOptions = previousOptions; GameplayFocusOwner.TestFocusOverride = previousFocus;
            report.status = report.failure == null && report.consoleErrors.Count == 0 ? "PASS" : "FAIL";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true)); SaveService.ResetStaticStateForTests(); EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
        }
    }
    [DefaultExecutionOrder(30000)]
    public sealed class AcidItemFrameDriver : MonoBehaviour
    {
        public Action Advance;
        private void LateUpdate() => Advance?.Invoke();
    }

}
