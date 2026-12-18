// Diagnostic only: copy into a marked disposable project's Editor/W0 folder.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NecrocisEditor
{
    public static class SplitCombatChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] private sealed class IsolationMarker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class ChildObservation
        {
            public string label, itemId;
            public int count;
            public float expectedDamage, actualDamage, expectedRange, actualRange;
        }
        [Serializable] private sealed class PoolObservation
        {
            public string label;
            public int before, after, activeParents, activeChildren, activeVoidChildren;
        }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, saveRoot;
            public string scope = "Actual isolated MainMenu-to-Hub split family combat. Actual pool children, live target conditions/status effects, projectile hit/wall/return paths and RangedAttack beams; controlled positions/times, not natural-flight or visual QA.";
            public int menuFrame, hubFrame, finalFrame, scenarios, profiles, projectileOrders, boomerangOrders, beamOrders, childCases, basisCases, flightCases, poolCases, delayedCases;
            public int executionCases, liveEffectRemovalCases, statusVisualBindings;
            public bool headless = true;
            public List<string> checks = new List<string>();
            public List<ChildObservation> children = new List<ChildObservation>();
            public List<PoolObservation> pools = new List<PoolObservation>();
            public List<string> consoleErrors = new List<string>();
        }
        private static Report report;
        private static string reportPath, saveRoot;
        private static double deadline, beginPlayAt;
        private static int phase, initialFrame, hubFrame;
        private static bool active, finishing, previousOptionsEnabled;
        private static EnterPlayModeOptions previousOptions;
        private static bool? previousFocusOverride;
        private static double delayedWallStart;

        public static void Run()
        {
            string projectRoot = RequireIsolatedCopy();
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Begin checks in Edit Mode.");
            reportPath = Path.GetFullPath(Argument("-splitCombatReport") ?? "output/split-combat-checks.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets")) || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", "split-combat-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisSplitCombatChecks";
            PlayerSettings.productName = "SplitCombatChecks_" + Guid.NewGuid().ToString("N");
            report = new Report { unityVersion = Application.unityVersion, projectRoot = projectRoot, saveRoot = saveRoot };
            phase = 0; active = true; finishing = false;
            previousFocusOverride = GameplayFocusOwner.TestFocusOverride;
            GameplayFocusOwner.TestFocusOverride = true;
            SaveService.UseStorageRootForTests(saveRoot);
            previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            previousOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            Application.logMessageReceived += ObserveLog;
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.update += Tick;
            deadline = EditorApplication.timeSinceStartup + 600;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single);
            beginPlayAt = EditorApplication.timeSinceStartup + 2;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void IsolateStorage() { if (active) SaveService.UseStorageRootForTests(saveRoot); }
        private static void Tick()
        {
            if (!active || finishing) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Split combat checks timed out.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0
                        && EditorApplication.timeSinceStartup >= beginPlayAt) EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 4) { AdvanceDelayedChecks(); return; }
                if (phase == 0) { initialFrame = Time.frameCount; phase = 1; return; }
                if (phase == 1)
                {
                    if (Time.frameCount < initialFrame + 5) return;
                    var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
                    if (menu == null || menu.NewGameButton == null || menu.NormalDifficultyButton == null) return;
                    Check(SceneManager.GetActiveScene().name == "MainMenu", "actual MainMenu scene is active");
                    Check(!SaveService.HasContinueSave(GameDifficulty.Normal), "fresh isolated save has no continue slot");
                    report.menuFrame = Time.frameCount;
                    menu.NewGameButton.onClick.Invoke();
                    Check(menu.DifficultyOverlay.activeSelf, "New Game opens difficulty selection");
                    menu.NormalDifficultyButton.onClick.Invoke(); phase = 2; return;
                }
                if (phase == 2)
                {
                    if (SceneManager.GetActiveScene().name != "Hub") return;
                    hubFrame = Time.frameCount; phase = 3; return;
                }
                if (Time.frameCount < hubFrame + 30) return;
                report.hubFrame = hubFrame; report.finalFrame = Time.frameCount;
                Check(report.finalFrame >= hubFrame + 30, "Hub advances at least 30 frames");
                var players = UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                Check(players.Length == 1, "exactly one active player");
                Check(SaveService.HasActiveSession && !SaveService.IsRestorePending, "Normal session restoration completed");
                ExecuteChecks(players[0]);
                phase = 4; delayedIndex = 0; StartDelayedCase();
            }
            catch (Exception error) { Stop(error.ToString()); }
        }
        private sealed class DamageProbe : IEnemyDamageGate
        {
            public readonly List<float> Values = new List<float>();
            public readonly List<HealthEffectSource> Sources = new List<HealthEffectSource>();
            public DamageBlockReason Block;
            public Action OnHit;
            public DamageBlockReason EvaluateDamage(EnemyController target, float damage, HealthDeltaPreview preview)
            {
                Values.Add(damage); Sources.Add(preview.Source);
                var callback = OnHit; OnHit = null; callback?.Invoke();
                return Block;
            }
        }
        private sealed class Target : IDisposable
        {
            public readonly EnemyController Enemy;
            public readonly DamageProbe Probe = new DamageProbe();
            public readonly Dictionary<HealthEffectSource, decimal> ExpectedBySource = new Dictionary<HealthEffectSource, decimal>();
            public int CheckedCalls;
            public float StartHealth = 2000f;
            private readonly IDisposable lease;
            public Target(Vector3 position, bool elite = false)
            {
                var go = new GameObject("SplitCombatTarget"); go.transform.position = position;
                Enemy = go.AddComponent<EnemyController>();
                Enemy.Configure(null, new EnemySpawnRuleConfig { name = "SplitCombatTarget", maxHealth = 2000, expReward = 0, moveSpeed = 0, attackDamage = 0, isElite = elite }, position, position);
                lease = Enemy.BindDamageGate(Probe);
                Equal(2000, Enemy.Stats.CurrentHealth, "beam target starts at 2000 HP");
            }
            public Collider Collider => Enemy.GetComponent<Collider>();
            public void Dispose()
            {
                lease.Dispose();
                if (Enemy != null) { Enemy.gameObject.SetActive(false); UnityEngine.Object.Destroy(Enemy.gameObject); }
            }
        }
        private sealed class AttackFixture : IDisposable
        {
            public readonly Vector3 Origin, Direction, Right;
            private readonly GameObject firePointObject;
            private readonly Transform oldFirePoint;
            private readonly Vector3 oldPlayerPosition;
            private readonly float oldRange, oldOffset, oldHeight, oldExtra, oldBeamHeight, oldBaseAttack, oldChance, oldDelay;
            private readonly float oldUnstableMin, oldUnstableMax, oldUnstableThreshold;
            private readonly LayerMask oldMask;
            private readonly bool movedPlayer;
            public AttackFixture(bool nearPlayer = false, Vector3? testOrigin = null)
            {
                oldPlayerPosition = player.transform.position;
                Origin = testOrigin ?? new Vector3(300 + ++fixtureLocation * 50, 20, 100);
                Direction = player.GetLogicalFacingDirection(); Direction = new Vector3(Direction.x, 0, Direction.z).normalized;
                if (Direction.sqrMagnitude < .0001f) Direction = Vector3.forward;
                Right = Vector3.Cross(Vector3.up, Direction);
                movedPlayer = nearPlayer;
                if (nearPlayer) player.transform.position = Origin;
                firePointObject = new GameObject("SplitCombatFirePoint"); firePointObject.transform.position = Origin;
                oldFirePoint = Get<Transform>(attack, "firePoint"); oldRange = Get<float>(attack, "projectileRange");
                oldOffset = Get<float>(attack, "projectileSpawnOffset"); oldHeight = Get<float>(attack, "projectileSpawnHeight");
                oldExtra = Get<float>(attack, "projectileSpawnExtraHeight"); oldBeamHeight = Get<float>(attack, "beamHeightOffset");
                oldMask = Get<LayerMask>(attack, "rangedTargetMask"); oldBaseAttack = stats.RuntimeStats.GetBaseValue(CharacterStatType.AttackPower);
                oldChance = Get<float>(effects, "cellProliferationChance"); oldDelay = Get<float>(attack, "cellProliferationDelay");
                oldUnstableMin = Get<float>(effects, "unstableCellMinProjectileSpeedMultiplier");
                oldUnstableMax = Get<float>(effects, "unstableCellMaxProjectileSpeedMultiplier");
                oldUnstableThreshold = Get<float>(effects, "unstableCellSlowThreshold");
                Set(attack, "firePoint", firePointObject.transform); Set(attack, "projectileRange", 40f); Set(attack, "projectileSpawnOffset", 0f);
                Set(attack, "projectileSpawnHeight", 0f); Set(attack, "projectileSpawnExtraHeight", 0f); Set(attack, "beamHeightOffset", .75f);
                Set(attack, "rangedTargetMask", (LayerMask)(~0)); Set(effects, "cellProliferationChance", 0f);
                Set(attack, "cellProliferationDelay", .5f); stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 100);
                Equal(100, PlayerCombatCalculator.GetBasicAttackDamage(stats), "real basic attack has controlled 100 base damage");
            }
            public void Dispose()
            {
                attack.StopAllCoroutines();
                Set(attack, "firePoint", oldFirePoint); Set(attack, "projectileRange", oldRange); Set(attack, "projectileSpawnOffset", oldOffset);
                Set(attack, "projectileSpawnHeight", oldHeight); Set(attack, "projectileSpawnExtraHeight", oldExtra); Set(attack, "beamHeightOffset", oldBeamHeight);
                Set(attack, "rangedTargetMask", oldMask); Set(attack, "cellProliferationDelay", oldDelay); Set(effects, "cellProliferationChance", oldChance);
                Set(effects, "unstableCellMinProjectileSpeedMultiplier", oldUnstableMin);
                Set(effects, "unstableCellMaxProjectileSpeedMultiplier", oldUnstableMax);
                Set(effects, "unstableCellSlowThreshold", oldUnstableThreshold);
                stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, oldBaseAttack);
                if (movedPlayer) player.transform.position = oldPlayerPosition;
                UnityEngine.Object.Destroy(firePointObject);
            }
        }

        private static readonly string[] SplitIds = { "split_fragment", "split_tissue", "radial_tissue" };
        private static readonly decimal[] Ratios = { .20m, .35m, .45m };
        private static readonly string[] BeamIds = { "luminous_tissue", "beam_organ", "focusing_organ" };
        private static PlayerController player;
        private static PlayerStats stats;
        private static PlayerItemManager inventory;
        private static PlayerItemCombatEffects effects;
        private static PlayerAttack attack;
        private static Health health;
        private static PlayerProjectilePool pool;
        private static int fixtureLocation;
        private static uint sourceGeneration;

        private sealed class Shot : IDisposable
        {
            public readonly Projectile Projectile;
            private readonly bool pooled;
            public Shot(Vector3 origin, Projectile.SpawnKind kind = Projectile.SpawnKind.Normal, GameObject reuse = null)
            {
                pooled = reuse != null;
                var go = reuse ?? new GameObject("SplitCombatProjectile"); go.transform.position = origin; go.SetActive(true);
                Projectile = go.GetComponent<Projectile>() ?? go.AddComponent<Projectile>();
                Projectile.LaunchWithItemContext(Vector3.forward, 100, ~0, 20, effects, kind,
                    HealthEffectSource.ForOwner(Projectile, "split-combat-parent", ++sourceGeneration));
            }
            public void Dispose()
            {
                if (Projectile == null) return;
                Projectile.gameObject.SetActive(false);
                if (!pooled) UnityEngine.Object.Destroy(Projectile.gameObject);
            }
        }
        private static void ExecuteChecks(PlayerController actualPlayer)
        {
            player=actualPlayer; stats=player.GetComponent<PlayerStats>(); inventory=player.GetComponent<PlayerItemManager>();
            effects=player.GetComponent<PlayerItemCombatEffects>(); attack=player.GetComponent<PlayerAttack>(); health=player.GetComponent<Health>();
            pool=PlayerProjectilePool.Instance;
            Check(stats!=null && inventory!=null && effects!=null && attack!=null && health!=null && pool!=null && pool.IsPrefabAssigned, "actual Hub split bindings and pool exist");
            Check(inventory.ItemCount==0,"fresh Hub has no items"); CompleteStarterReward();
            CheckPoolPressure();
            for(int tier=0;tier<3;tier++)
            {
                CheckProfile(tier);
                foreach(bool reverse in new[]{false,true}) { CheckPiercing(tier,reverse); CheckBoomerang(tier,reverse); }
                CheckReturnOnly(tier); CheckWall(tier); CheckChildCompatibility(tier);
                for(int beam=0;beam<3;beam++) foreach(bool reverse in new[]{false,true}) CheckBeam(tier,beam,reverse);
                CheckMultiBeam(tier);
            }
            CheckDamageBasis(); CheckChildExecution(); CheckLiveEffectRemoval(); CheckVoidIsolation(); CheckFlightSnapshots(); CheckBeamCallbackSnapshot(); CheckReentrantHits(); CheckPoolCapacity(); CheckFullPoolPrimaryAndVoid(); CheckReuse();
            Reset();
        }
        private static Vector3 Origin() => new Vector3(300+ ++fixtureLocation*50,20,100);
        private static List<Projectile> Children()
            => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                .Where(p=>p.gameObject.activeInHierarchy && Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild).ToList();
        private static List<Projectile> PoolProjectiles()
            => Get<List<GameObject>>(pool,"pooledObjects").Where(g=>g!=null).Select(g=>g.GetComponent<Projectile>()).Where(p=>p!=null).ToList();
        private static void ClearProjectiles()
        {
            if(pool==null)return;
            foreach(var p in PoolProjectiles())p.gameObject.SetActive(false);
        }
        private static void ClearPuddles()
        {
            foreach(var p in UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None))p.gameObject.SetActive(false);
        }
        private static int AcidCount() => UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None).Length;
        private static float Remaining(Projectile p) => (float)typeof(Projectile).GetMethod("GetRemainingRange",Fields).Invoke(p,null);
        private static void Hit(Projectile projectile,Target target,decimal? expected,string label)
        {
            projectile.transform.position=target.Enemy.transform.position; Physics.SyncTransforms();
            Invoke(projectile,"HandleHit",target.Collider);
            if(expected.HasValue)Expect(target,new[]{expected.Value},label);
        }
        private static void Expect(Target target,decimal[] expected,string label)
        {
            int count=target.Probe.Values.Count-target.CheckedCalls;
            Check(count==expected.Length,label+" direct requests expected="+expected.Length+" actual="+count);
            for(int i=0;i<expected.Length;i++)
            {
                int index=target.CheckedCalls+i;
                Equal((float)expected[i],target.Probe.Values[index],label+" emitted damage");
                var source=target.Probe.Sources[index]; target.ExpectedBySource.TryGetValue(source,out decimal previous);
                target.ExpectedBySource[source]=previous+expected[i];
            }
            target.CheckedCalls=target.Probe.Values.Count;
            decimal whole=0;
            foreach(var entry in target.ExpectedBySource)
            {
                decimal floor=decimal.Floor(entry.Value); whole+=floor;
                Equal((float)(entry.Value-floor),target.Enemy.Stats.DamageRemainder(entry.Key),label+" fractional remainder");
            }
            Equal(Math.Max(0,target.StartHealth-(float)whole),target.Enemy.Stats.CurrentHealth,label+" actual HP");
        }
        private static void AssertPair(List<Projectile> children,int tier,float nominal,float range,Vector3 origin,Vector3 forward,HealthEffectSource source,string label)
        {
            Check(children.Count==2,label+" creates exactly two children");
            float expected=(float)((decimal)nominal*Ratios[tier]);
            var dirs=new[]{Quaternion.Euler(0,90,0)*forward,Quaternion.Euler(0,-90,0)*forward};
            var seen=new HashSet<int>();
            foreach(var child in children)
            {
                Equal(expected,Get<float>(child,"damage"),label+" captured child damage");
                Equal(range*.65f,Get<float>(child,"launchRange"),label+" child range is supplied range times .65");
                Check(Vector3.Distance(child.transform.position,origin)<.0001f,label+" child spawn origin");
                Vector3 direction=Get<Vector3>(child,"moveDirection");
                int side=Vector3.Dot(direction,dirs[0])>.9999f?0:Vector3.Dot(direction,dirs[1])>.9999f?1:-1;
                Check(side>=0 && seen.Add(side),label+" unique left/right90degree direction");
                Check(Get<HealthEffectSource>(child,"damageSource")==source,label+" captured source identity");
                Check(Get<int>(child,"maxHitCount")==1 && Get<int>(child,"remainingBounces")==0,label+" child single hit and no bounce");
                Check(!Get<SplitAttackProfile>(child,"splitProfile").Enabled,label+" child cannot capture recursive split");
                report.children.Add(new ChildObservation{label=label,itemId=SplitIds[tier],count=2,expectedDamage=expected,actualDamage=Get<float>(child,"damage"),expectedRange=range*.65f,actualRange=Get<float>(child,"launchRange")});
            }
        }
        private static void CheckProfile(int tier)
        {
            Reset(SplitIds[tier]); var profile=effects.CaptureSplitProfile();
            Check(profile.Enabled && profile.ItemId==SplitIds[tier],"effective split profile tier "+tier);
            Equal((float)Ratios[tier],profile.ChildDamageRatio,"approved child ratio tier "+tier);
            Equal((float)(100m*Ratios[tier]),profile.ScaleDamage(100),"split scaling tier "+tier);
            report.profiles++;
        }
        private static void CheckPiercing(int tier,bool reverse)
        {
            Reset(reverse?new[]{"binding_mucus",SplitIds[tier]}:new[]{SplitIds[tier],"binding_mucus"});
            var origin=Origin();var source=effects.CaptureSplitProfile().Source;
            using(var a=new Target(origin))using(var b=new Target(origin+Vector3.forward*3))using(var c=new Target(origin+Vector3.forward*6))using(var shot=new Shot(origin))
            {
                float range=Remaining(shot.Projectile);Hit(shot.Projectile,a,100,"piercing first");
                var pair=Children();AssertPair(pair,tier,100,range,origin,Vector3.forward,source,"pierce split "+tier+" reverse "+reverse);
                Hit(shot.Projectile,b,90,"piercing second");Hit(shot.Projectile,c,81,"piercing third");
                Check(Children().Count==2,"piercing later hits do not create more pairs");
            }
            report.projectileOrders++;report.scenarios++;
        }
        private static void BeginReturn(Projectile p)
        {
            Set(p,"traveledDistance",100f);Invoke(p,"UpdateBoomerangState");
            Check(Get<bool>(p,"returning"),"actual return transition resets hit pass");
        }
        private static void CheckBoomerang(int tier,bool reverse)
        {
            Reset(reverse?new[]{"reflux_organ","binding_mucus",SplitIds[tier]}:new[]{SplitIds[tier],"binding_mucus","reflux_organ"});
            var origin=Origin();var source=effects.CaptureSplitProfile().Source;
            using(var a=new Target(origin))using(var b=new Target(origin+Vector3.forward*3))using(var shot=new Shot(origin))
            {
                float range=Remaining(shot.Projectile);Hit(shot.Projectile,a,130,"boomerang outbound first");
                AssertPair(Children(),tier,130,range,origin,Vector3.forward,source,"boomerang split "+tier);
                Hit(shot.Projectile,b,130,"boomerang outbound second");BeginReturn(shot.Projectile);Hit(shot.Projectile,a,78,"boomerang return");
                Check(Children().Count==2,"return does not reset split allowance");
            }
            report.boomerangOrders++;report.scenarios++;
        }
        private static void CheckReturnOnly(int tier)
        {
            Reset(SplitIds[tier],"binding_mucus","reflux_organ");var origin=Origin();var source=effects.CaptureSplitProfile().Source;
            using(var a=new Target(origin))using(var shot=new Shot(origin))
            {
                BeginReturn(shot.Projectile);Vector3 direction=Get<Vector3>(shot.Projectile,"moveDirection");float range=Remaining(shot.Projectile);
                Hit(shot.Projectile,a,130,"first accepted hit is return pass");
                AssertPair(Children(),tier,130,range,origin,direction,source,"return first split basis "+tier);
            }
            report.basisCases++;report.scenarios++;
        }
        private static void CheckWall(int tier)
        {
            Reset(SplitIds[tier],"binding_mucus","vascular_reflection");var origin=Origin();
            using(var a=new Target(origin))using(var b=new Target(origin+Vector3.right*4))using(var shot=new Shot(origin))
            {
                Hit(shot.Projectile,a,100,"pre-wall first split");Check(Children().Count==2,"pre-wall pair");
                var wall=new GameObject("SplitCombatWall");
                try
                {
                    var position=origin+Vector3.right*10;shot.Projectile.transform.position=position;
                    wall.transform.position=position+Vector3.forward*2;wall.AddComponent<BoxCollider>().size=new Vector3(5,5,.25f);Physics.SyncTransforms();
                    Invoke(shot.Projectile,"AdvanceReflectingFlight",4f);
                    Check(Get<Vector3>(shot.Projectile,"moveDirection").z<0,"actual wall collision reflects parent");
                    Hit(shot.Projectile,b,90,"wall keeps captured pierce and split allowance");Check(Children().Count==2,"wall does not reset split allowance");
                }
                finally{wall.SetActive(false);UnityEngine.Object.Destroy(wall);}
            }
            report.scenarios++;
        }
        private static void CheckChildCompatibility(int tier)
        {
            Reset(SplitIds[tier]); var origin = Origin(); List<Projectile> pair;
            using (var parent = new Target(origin)) using (var shot = new Shot(origin))
            {
                Hit(shot.Projectile, parent, 100, "compatibility parent before conditional items are acquired");
                pair = Children(); Check(pair.Count == 2, "compatibility pair exists before live item acquisition");
            }
            foreach (var id in new[] { "binding_mucus", "reflux_organ", "homing_cell", "vascular_reflection",
                "heart_sniper", "bio_resonance", "toxic_mucosa", "hemorrhage_organ", "freezing_nerve", "acidic_rupture", "explosive_blood_cell" }) Acquire(id);
            using (var full = new Target(origin + Vector3.right * 5))
            using (var nearby = new Target(origin + Vector3.right * 5.5f))
            {
                var bodySprite = PrepareStatusVisualFixture(full);
                full.Enemy.Stats.SetBaseStat(CharacterStatType.MoveSpeed, 10);
                Vector3 childDirection = Get<Vector3>(pair[0], "moveDirection");
                Invoke(pair[0], "Update");
                Check(Vector3.Dot(childDirection, Get<Vector3>(pair[0], "moveDirection")) > .9999f
                    && !Get<bool>(pair[0], "returning"), "child update still excludes homing and return trajectory");
                Check(Get<int>(pair[0], "maxHitCount") == 1 && Get<int>(pair[0], "remainingBounces") == 0,
                    "child still has one direct hit and no wall bounce despite those items");
                decimal first = 100m * Ratios[tier] * 1.25m;
                // Neither child can establish 058 on an unfocused recipient.
                decimal second = first;
                Hit(pair[0], full, first, "child applies its own current heart-sniper condition tier " + tier);
                Hit(pair[1], full, second, "second child preserves empty resonance focus tier " + tier);
                Check(Children().Count == 0, "allowed on-hit effects do not permit recursive splitting");
                Check(nearby.Probe.Values.Count == 0, "child has no immediate own explosion into nearby target");
                var status = full.Enemy.GetComponent<EnemyStatusEffectController>();
                Check(status != null && status.IsPoisoned && status.IsBleeding && status.IsFrozenVisualActive,
                    "split children apply poison, bleed and slow");
                Equal(7, full.Enemy.Stats.MoveSpeed, "child slow applies the existing 30-percent movement reduction");
                Equal((float)(second * .15m), status.GetPoisonTickDamage(effects.GetItemHealthEffectSource("toxic_mucosa", "poison")), "poison uses the actual modified child hit");
                Equal((float)(second * .15m), status.GetBleedTickDamage(effects.GetItemHealthEffectSource("hemorrhage_organ", "bleed")), "bleed uses the actual modified child hit");
                CheckStatusVisualBindings(full, bodySprite);
                var puddles = UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None);
                Check(puddles.Length > 0, "split child creates an acid puddle through the normal on-hit path");
                var renderer = Get<SpriteRenderer>(puddles[0], "visualRenderer");
                Check(renderer != null && renderer.enabled && renderer.sprite != null, "existing acid sprite renderer is bound and enabled");
                report.statusVisualBindings++;
                float before = full.Enemy.Stats.CurrentHealth;
                Hit(pair[0], full, null, "inactive child cannot hit again");
                Equal(before, full.Enemy.Stats.CurrentHealth, "a child remains single-hit after applying statuses");
            }
            ClearPuddles(); report.childCases++; report.scenarios++;
        }
        private static Sprite PrepareStatusVisualFixture(Target target)
        {
            var renderer = target.Enemy.GetComponentsInChildren<SpriteRenderer>(true)
                .FirstOrDefault(value => !value.gameObject.name.Contains("Overlay"));
            if (renderer == null) renderer = target.Enemy.gameObject.AddComponent<SpriteRenderer>();
            // Reuse an existing project sprite in memory; no game art is created or replaced.
            if (renderer.sprite == null) renderer.sprite = Resources.Load<Sprite>("AttackVisuals/basic_ranged_projectile");
            Check(renderer.sprite != null, "visual fixture has an existing project sprite reference");
            return renderer.sprite;
        }
        private static void CheckStatusVisualBindings(Target target, Sprite sourceSprite)
        {
            var overlay = target.Enemy.GetComponent<EnemyStatusVisualOverlay>();
            Check(overlay != null && overlay.enabled, "existing status overlay component is active");
            Invoke(overlay, "LateUpdate");
            var poison = Get<SpriteRenderer>(overlay, "poisonOverlay");
            Check(poison.enabled && poison.sprite == sourceSprite, "combined state uses the green body");
            var wake = target.Enemy.transform.Find("ColdWake").GetComponent<LineRenderer>();
            Check(!wake.enabled && wake.positionCount == 0, "stationary split-hit target has no recent route");
            Check(Get<LineRenderer>(overlay,"bleedMark").enabled,"visible blood drop");
            report.statusVisualBindings += 3;
        }
        private static void CheckBeam(int tier,int beam,bool reverse)
        {
            Reset(reverse?new[]{BeamIds[beam],"binding_mucus","reflux_organ",SplitIds[tier]}:new[]{SplitIds[tier],"reflux_organ","binding_mucus",BeamIds[beam]});
            using(var fixture=new AttackFixture())
            using(var far=new Target(fixture.Origin+fixture.Direction*16))using(var near=new Target(fixture.Origin+fixture.Direction*4))using(var middle=new Target(fixture.Origin+fixture.Direction*9))
            {
                var targets=new[]{far,near,middle};var source=effects.CaptureSplitProfile().Source;float nominal=new[]{30f,37.5f,45f}[beam];
                Physics.SyncTransforms();Vector3 origin=fixture.Origin+Vector3.up*.75f,end=origin+fixture.Direction*40;
                var query=Physics.OverlapBox((origin+end)*.5f,new Vector3(.8f,3.3f,20.8f),Quaternion.LookRotation(fixture.Direction),~0,QueryTriggerInteraction.Collide);
                EnemyController expectedFirst=query.Select(c=>c.GetComponentInParent<EnemyController>()).First(e=>targets.Any(t=>t.Enemy==e));
                EnemyController firstProcessed=null;foreach(var target in targets)target.Probe.OnHit=()=>{if(firstProcessed==null)firstProcessed=target.Enemy;};
                Invoke(attack,"RangedAttack");
                foreach(var target in targets)Expect(target,new[]{(decimal)nominal},"beam direct cap "+beam);
                Check(firstProcessed==expectedFirst,"all beam stages preserve the approved first-processed physics order");
                AssertPair(Children(),tier,nominal,40,firstProcessed.transform.position,fixture.Direction,source,"beam split "+tier+"/"+beam+" reverse "+reverse);
            }
            report.beamOrders++;report.scenarios++;
        }
        private static void CheckMultiBeam(int tier)
        {
            Reset(SplitIds[tier],"beam_organ","double_core","laryngeal_nerve");
            using(var f=new AttackFixture())using(var front=new Target(f.Origin+f.Direction*8))using(var back=new Target(f.Origin-f.Direction*8))
            {
                Physics.SyncTransforms();Invoke(attack,"RangedAttack");Expect(front,new[]{17.5m,17.5m},"double-core beam front");Expect(back,new[]{18.75m},"backward beam");
                var children=Children();Check(children.Count==6,"two front lines and one back line produce three independent pairs");
                Check(children.Count(p=>Math.Abs(Get<float>(p,"damage")-(float)(17.5m*Ratios[tier]))<.00001f)==4,"four front-line children");
                Check(children.Count(p=>Math.Abs(Get<float>(p,"damage")-(float)(18.75m*Ratios[tier]))<.00001f)==2,"two back-line children");
            }
            report.scenarios++;
        }
        private static void CheckDamageBasis()
        {
            Reset(SplitIds[1],"heart_sniper");var o=Origin();var source=effects.CaptureSplitProfile().Source;
            using(var target=new Target(o))using(var childTarget=new Target(o+Vector3.right*5))using(var shot=new Shot(o))
            {
                Hit(shot.Projectile,target,125,"parent target-specific bonus");
                AssertPair(Children(),1,100,20,o,Vector3.forward,source,"split excludes parent target-specific multiplier");
                Hit(Children()[0],childTarget,43.75m,"parent125 yields base child35, then that child's own sniper condition yields43.75");
            }
            Reset(SplitIds[1]);o=Origin();source=effects.CaptureSplitProfile().Source;
            using(var target=new Target(o))using(var shot=new Shot(o))
            {
                target.Enemy.Stats.SetCurrentHealth(1);target.StartHealth=1;Hit(shot.Projectile,target,100,"overkill parent nominal request");
                AssertPair(Children(),1,100,20,o,Vector3.forward,source,"split does not use one remaining HP");
            }
            Reset(SplitIds[1]);o=Origin();source=effects.CaptureSplitProfile().Source;
            using(var target=new Target(o))using(var shot=new Shot(o))
            {
                target.Probe.Block=DamageBlockReason.Immune;Hit(shot.Projectile,target,null,"immune parent still qualifies");
                Check(target.Probe.Values.Count==1,"immune parent received one request");Equal(2000,target.Enemy.Stats.CurrentHealth,"immune target HP unchanged");
                AssertPair(Children(),1,100,20,o,Vector3.forward,source,"split uses nominal request despite immunity");
            }
            report.basisCases+=3;report.scenarios+=3;
        }
        private static List<Projectile> CreateTierTwoPair(Vector3 origin, string label)
        {
            using (var parent = new Target(origin)) using (var shot = new Shot(origin))
            {
                Hit(shot.Projectile, parent, 100, label + " parent");
                var pair = Children();
                Check(pair.Count == 2, label + " creates the expected pair before execution is acquired");
                foreach (var child in pair) Equal(35, Get<float>(child, "damage"), label + " captured child base");
                return pair;
            }
        }
        private static void CheckChildExecution()
        {
            foreach (int kind in new[] { 0, 1, 2 })
            {
                Reset(SplitIds[1]);
                var origin = Origin();
                var pair = CreateTierTwoPair(origin, "execution branch " + kind);
                Acquire("execution_instinct");
                float chance = Get<float>(effects, "executionInstinctChance");
                Set(effects, "executionInstinctChance", 1f);
                try
                {
                    using (var target = new Target(origin + Vector3.right * 5, elite: kind == 1))
                    {
                        if (kind == 2) target.Enemy.SetEncounterRole(EnemyEncounterRole.Boss);
                        Check(kind == 0 ? !target.Enemy.IsElite && !target.Enemy.IsBossEncounter
                            : kind == 1 ? target.Enemy.IsElite : target.Enemy.IsBossEncounter,
                            "execution target classification is explicit for branch " + kind);
                        target.Enemy.Stats.SetCurrentHealth(100); target.StartHealth = 100;
                        Hit(pair[0], target, null, "child execution branch " + kind);
                        Expect(target, kind == 0 ? new[] { 35m, 65m } : new[] { 35m, 17.5m },
                            kind == 0 ? "nonlethal child hit is followed by normal-enemy execution"
                                : "elite/boss child hit adds 50 percent without full execution");
                        var expectedSource = effects.GetItemHealthEffectSource("execution_instinct", kind == 0 ? "execution" : "bonus");
                        Check(target.Probe.Sources.Count == 2 && target.Probe.Sources[1] == expectedSource,
                            "execution follow-up uses its own existing effect source");
                        // 084 applies a separate 17.5 hit. The fractional remainder stays in its source ledger.
                        Equal(kind == 0 ? 0 : 48, target.Enemy.Stats.CurrentHealth, "execution branch final HP " + kind);
                        Check(Children().Count == 1, "execution creates no recursive split children");
                    }
                }
                finally { Set(effects, "executionInstinctChance", chance); }
                report.executionCases++; report.childCases++; report.scenarios++;
            }
        }
        private static void CheckLiveEffectRemoval()
        {
            Reset(SplitIds[1]);
            var origin = Origin();
            var pair = CreateTierTwoPair(origin, "live conditional removal");
            var ids = new[] { "heart_sniper", "bio_resonance", "toxic_mucosa", "hemorrhage_organ", "freezing_nerve", "acidic_rupture", "execution_instinct" };
            foreach (var id in ids) Acquire(id);
            foreach (var id in ids) Check(inventory.RemoveItem(id), "remove before split-child impact: " + id);
            using (var first = new Target(origin + Vector3.right * 5))
            using (var second = new Target(origin + Vector3.left * 5))
            {
                Hit(pair[0], first, 35m, "already launched child uses current ownership after effect removal");
                var status = first.Enemy.GetComponent<EnemyStatusEffectController>();
                Check(status == null || (!status.IsPoisoned && !status.IsBleeding && !status.IsFrozenVisualActive),
                    "removed on-hit effects do not remain attached to a flying split child");
                Check(AcidCount() == 0, "removed acid effect creates no puddle");
                Acquire("heart_sniper");
                Hit(pair[1], second, 43.75m, "next child impact sees reacquired current target condition");
                Check(Children().Count == 0, "live effect changes do not alter one-hit/no-resplit behavior");
            }
            report.liveEffectRemovalCases++; report.childCases++; report.scenarios++;
        }
        private static void CheckVoidIsolation()
        {
            Reset("void_cell","toxic_mucosa","hemorrhage_organ","freezing_nerve","acidic_rupture","heart_sniper",SplitIds[1]);
            using(var f=new AttackFixture(true, HubRoom.Instance.GetPlayerSpawnPosition()))using(var target=new Target(f.Origin+f.Direction*4))
            {
                float configuredChance = Get<float>(effects, "voidCellChance");
                try
                {
                    Set(effects, "voidCellChance", 1f);
                    Physics.SyncTransforms();
                    effects.NotifyBasicAttackPerformed(100f, ~0, 20f, f.Direction);
                }
                finally { Set(effects, "voidCellChance", configuredChance); }
                var child=PoolProjectiles().Single(p=>p.gameObject.activeInHierarchy && Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.VoidCellChild);
                Hit(child,target,87.5m,"void child retains its original target-specific bonus");
                var status=target.Enemy.GetComponent<EnemyStatusEffectController>();
                Check(status!=null && !status.IsPoisoned && !status.IsBleeding && !status.IsSlowed,"void child excludes item poison, bleed and slow");
                Check(AcidCount()==0,"approved acid policy excludes void child while retaining other statuses");Check(Children().Count==0,"void child still cannot split");
            }
            ClearPuddles();report.childCases++;report.scenarios++;
        }
        private static void CheckFlightSnapshots()
        {
            foreach(int mode in new[]{0,1,2})
            {
                Reset(mode==2?Array.Empty<string>():new[]{SplitIds[0]});var o=Origin();var old=effects.CaptureSplitProfile();
                using(var target=new Target(o))using(var shot=new Shot(o))
                {
                    if(mode==0)Acquire(SplitIds[2]);else if(mode==1)Check(inventory.RemoveItem(SplitIds[0]),"remove split during flight");else Acquire(SplitIds[2]);
                    Hit(shot.Projectile,target,100,"flight snapshot mode "+mode);
                    if(mode==2)Check(Children().Count==0,"newly acquired split cannot affect already launched naked projectile");
                    else AssertPair(Children(),0,100,20,o,Vector3.forward,old.Source,"old split profile survives upgrade/removal mode "+mode);
                }
                ClearProjectiles();
                using(var next=new Target(o+Vector3.right*4))using(var shot=new Shot(o))
                {Hit(shot.Projectile,next,100,"next projectile after change");Check(Children().Count==(mode==1?0:2),"next projectile sees current split ownership");if(mode!=1)Equal(45,Get<float>(Children()[0],"damage"),"next projectile uses tier3");}
                report.flightCases++;report.scenarios++;
            }
        }
        private static void CheckBeamCallbackSnapshot()
        {
            Reset(SplitIds[0],"beam_organ");
            using(var f=new AttackFixture())using(var a=new Target(f.Origin+f.Direction*4))using(var b=new Target(f.Origin+f.Direction*8))
            {
                var source=effects.CaptureSplitProfile().Source;a.Probe.OnHit=()=>Acquire(SplitIds[2]);b.Probe.OnHit=()=>{if(!inventory.ContainsItem(SplitIds[2]))Acquire(SplitIds[2]);};
                Physics.SyncTransforms();Invoke(attack,"RangedAttack");
                Check(Children().Count==2,"callback upgrade does not duplicate beam split");foreach(var child in Children()){Equal(5,Get<float>(child,"damage"),"current beam retains captured tier1 ratio");Check(Get<HealthEffectSource>(child,"damageSource")==source,"current beam retains captured source");}
            }
            report.flightCases++;report.scenarios++;
        }
        private static void CheckPoolPressure()
        {
            Reset(SplitIds[2],"binding_mucus","double_core","triple_core");int before=pool.PooledCount;
            using(var f=new AttackFixture())
            {
                Invoke(attack,"RangedAttack");var parents=PoolProjectiles().Where(p=>p.gameObject.activeInHierarchy && Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.Normal).ToList();
                Check(parents.Count==4,"actual double+triple core launches four parents");
                var targets=new List<Target>();try{for(int i=0;i<4;i++){var t=new Target(f.Origin+Vector3.forward*(4+i*2));targets.Add(t);Hit(parents[i],t,50,"pool-pressure parent "+i);}}
                finally{foreach(var t in targets)t.Dispose();}
                Check(parents.All(p=>p.gameObject.activeInHierarchy),"four piercing parents remain active after first hits");Check(Children().Count==8,"all four parents produce both children without silent pool loss");Check(pool.PooledCount>=12,"pool supports twelve simultaneous parents/children");
                report.pools.Add(new PoolObservation{label="fourparents-eightchildren",before=before,after=pool.PooledCount,activeParents=4,activeChildren=8});
            }
            report.poolCases++;report.scenarios++;
        }
        private static void CheckReentrantHits()
        {
            Reset(SplitIds[0], "binding_mucus");
            var origin = Origin(); var source = effects.CaptureSplitProfile().Source;
            using (var first = new Target(origin)) using (var second = new Target(origin + Vector3.forward * 3))
            using (var terminal = new Target(origin + Vector3.forward * 6)) using (var shot = new Shot(origin))
            {
                first.Probe.OnHit = () =>
                {
                    Hit(shot.Projectile, second, null, "reentrant second target");
                    Hit(shot.Projectile, terminal, null, "reentrant terminal target");
                    Check(second.Probe.Values.Count == 0 && terminal.Probe.Values.Count == 0,
                        "same-flight nested hits are ignored until the first hit completes");
                };
                Hit(shot.Projectile, first, 100, "first hit owns the split before callbacks");
                AssertPair(Children(), 0, 100, 20, origin, Vector3.forward, source,
                    "reentry cannot steal origin or split damage from the first hit");
                Hit(shot.Projectile, second, 90, "ordinary second hit after reentry guard releases");
                Hit(shot.Projectile, terminal, 81, "ordinary terminal hit after reentry guard releases");
                Check(Children().Count == 2, "nested attempts and later hits still emit only one pair");
            }
            report.scenarios++;

            Reset(SplitIds[0]); origin = Origin();
            using (var first = new Target(origin)) using (var next = new Target(origin + Vector3.forward * 4))
            using (var shot = new Shot(origin))
            {
                first.Probe.OnHit = () =>
                {
                    Acquire(SplitIds[2]); Acquire("binding_mucus");
                    shot.Projectile.LaunchWithItemContext(Vector3.forward, 200, ~0, 20, effects,
                        Projectile.SpawnKind.Normal, HealthEffectSource.ForOwner(shot.Projectile, "relaunched-parent", ++sourceGeneration));
                };
                Hit(shot.Projectile, first, 100, "terminal old flight relaunches in its damage callback");
                Check(shot.Projectile.gameObject.activeInHierarchy && Children().Count == 0,
                    "old terminal cleanup and split emission do not affect the newly launched flight");
                source = effects.CaptureSplitProfile().Source;
                Hit(shot.Projectile, next, 200, "new flight first hit");
                AssertPair(Children(), 2, 200, 20, next.Enemy.transform.position, Vector3.forward, source,
                    "relaunched flight receives its own split profile and one pair");
            }
            report.scenarios++;
        }
        private static void CheckPoolCapacity()
        {
            for(int free=0;free<=2;free++)
            {
                Reset(SplitIds[1]);int before=pool.PooledCount;var all=PoolProjectiles();int blockers=all.Count-free;
                for(int i=0;i<blockers;i++){all[i].gameObject.SetActive(true);all[i].LaunchWithItemContext(Vector3.forward,1,~0,20,null,Projectile.SpawnKind.Normal);}
                var profile=effects.CaptureSplitProfile();effects.SpawnCapturedSplitProjectiles(Origin(),Vector3.forward,100,~0,20,profile);
                Check(Children().Count==2,"split pair capacity with free="+free);Check(pool.PooledCount==before+Math.Max(0,2-free),"grow only missing inactive slots free="+free);
                report.pools.Add(new PoolObservation{label="available-slots-"+free,before=before,after=pool.PooledCount,activeParents=blockers,activeChildren=2});
                report.poolCases++;report.scenarios++;
            }
        }
        private static List<Projectile> HoldEntirePool(Vector3 origin)
        {
            var held = PoolProjectiles();
            for (int i = 0; i < held.Count; i++)
            {
                held[i].transform.position = origin + Vector3.right * (50 + i * 2);
                held[i].gameObject.SetActive(true);
                held[i].LaunchWithItemContext(Vector3.forward, 1, ~0, 20, null, Projectile.SpawnKind.Normal);
            }
            Check(pool.InactiveCount == 0, "fixture holds every existing pool entry active");
            return held;
        }

        private static void CheckFullPoolPrimaryAndVoid()
        {
            Reset(SplitIds[0], "binding_mucus");
            using (var fixture = new AttackFixture())
            using (var target = new Target(fixture.Origin + fixture.Direction * 6))
            {
                var held = HoldEntirePool(fixture.Origin);
                int before = pool.PooledCount;
                var splitSource = effects.CaptureSplitProfile().Source;
                Invoke(attack, "RangedAttack");
                var fresh = PoolProjectiles().Where(p => !held.Contains(p) && p.gameObject.activeInHierarchy).ToArray();
                Check(fresh.Length == 1 && pool.PooledCount == before + 1,
                    "actual ranged attack grows one normal parent when the entire pool is occupied");
                var parent = fresh[0];
                Check(Get<Projectile.SpawnKind>(parent, "spawnKind") == Projectile.SpawnKind.Normal,
                    "full-pool W still creates a normal projectile");
                float range = Remaining(parent);
                Vector3 direction = Get<Vector3>(parent, "moveDirection");
                Hit(parent, target, 100, "full-pool normal parent reaches its first target");
                AssertPair(Children(), 0, 100, range, target.Enemy.transform.position, direction, splitSource,
                    "full-pool normal attack retains both split children");
                Check(pool.PooledCount == before + 3 && held.All(p => p.gameObject.activeInHierarchy)
                    && parent.gameObject.activeInHierarchy,
                    "normal parent and two children add three slots without stealing held actors");
                report.pools.Add(new PoolObservation
                {
                    label = "full-pool-actual-W-and-split", before = before, after = pool.PooledCount,
                    activeParents = held.Count + 1, activeChildren = 2
                });
            }
            report.poolCases++; report.scenarios++;

            Reset("void_cell", "heart_sniper", "toxic_mucosa");
            using (var fixture = new AttackFixture(true, HubRoom.Instance.GetPlayerSpawnPosition()))
            using (var target = new Target(fixture.Origin + fixture.Direction * 4))
            {
                var held = HoldEntirePool(fixture.Origin);
                int before = pool.PooledCount;
                float chance = Get<float>(effects, "voidCellChance");
                try
                {
                    Set(effects, "voidCellChance", 1f);
                    Physics.SyncTransforms();
                    effects.NotifyBasicAttackPerformed(100, ~0, 20, fixture.Direction);
                    var fresh = PoolProjectiles().Where(p => !held.Contains(p) && p.gameObject.activeInHierarchy).ToArray();
                    Check(fresh.Length == 1 && pool.PooledCount == before + 1,
                        "actual void-cell trigger grows one slot at full capacity");
                    Check(Get<Projectile.SpawnKind>(fresh[0], "spawnKind") == Projectile.SpawnKind.VoidCellChild,
                        "expanded void projectile retains its separate origin tag");
                    Check(held.All(p => p.gameObject.activeInHierarchy), "full-pool void creation does not steal held actors");
                    report.pools.Add(new PoolObservation
                    {
                        label = "full-pool-actual-void", before = before, after = pool.PooledCount,
                        activeParents = held.Count, activeChildren = 0, activeVoidChildren = 1
                    });
                    Hit(fresh[0], target, 87.5m, "expanded void child keeps 70-percent damage and heart-sniper modifier");
                    var status = target.Enemy.GetComponent<EnemyStatusEffectController>();
                    Check(status != null && !status.IsPoisoned, "expanded void child still excludes direct-hit poison");
                }
                finally { Set(effects, "voidCellChance", chance); }
            }
            report.poolCases++; report.scenarios++;
        }

        private static void CheckReuse()
        {
            Reset(SplitIds[2]);var profile=effects.CaptureSplitProfile();effects.SpawnCapturedSplitProjectiles(Origin(),Vector3.forward,100,~0,20,profile);var reused=Children()[0].gameObject;
            reused.SetActive(false);Reset();
            using(var target=new Target(Origin()))using(var shot=new Shot(target.Enemy.transform.position,Projectile.SpawnKind.Normal,reused))
            {Check(Get<Projectile.SpawnKind>(shot.Projectile,"spawnKind")==Projectile.SpawnKind.Normal,"pool reuse resets child tag");Hit(shot.Projectile,target,100,"reused normal projectile");Check(Children().Count==0,"reused normal projectile has no stale split profile");}
            report.poolCases++;report.scenarios++;
        }

        private static int delayedIndex,delayedStage;
        private static float delayedStart;
        private static AttackFixture delayedFixture;
        private static readonly List<Target> delayedTargets=new List<Target>();
        private static HealthEffectSource reservedSource;
        private static void DisableAfter(Target target,int moreCalls)
        {
            int end=target.Probe.Values.Count+moreCalls;Action callback=null;
            callback=()=>{if(target.Probe.Values.Count>=end)target.Collider.enabled=false;else target.Probe.OnHit=callback;};
            target.Probe.OnHit=callback;
        }
        private static void StartDelayedCase()
        {
            if(delayedIndex>=6){Reset();Stop(null);return;}
            Check(Time.timeScale>0,"actual scaled time running for split reservation");delayedWallStart=EditorApplication.timeSinceStartup;
            Reset(delayedIndex==2?new[]{"luminous_tissue","cell_proliferation"}:new[]{"luminous_tissue","cell_proliferation",SplitIds[0]});
            delayedFixture=new AttackFixture();Set(effects,"cellProliferationChance",1f);reservedSource=effects.CaptureSplitProfile().Source;
            delayedTargets.Add(new Target(delayedFixture.Origin+delayedFixture.Direction*8));delayedTargets.Add(new Target(delayedFixture.Origin-delayedFixture.Direction*8));
            DisableAfter(delayedTargets[0],1);Physics.SyncTransforms();Invoke(attack,"RangedAttack");
            Check(Children().Count==(delayedIndex==2?0:2),"initial beam split count case "+delayedIndex);ClearProjectiles();
            if(delayedIndex==0)Acquire(SplitIds[2]);
            if(delayedIndex==1)Check(inventory.RemoveItem(SplitIds[0]),"remove split after beam reservation");
            if(delayedIndex==2)Acquire(SplitIds[2]);
            if(delayedIndex==3){Acquire("double_core");Acquire("laryngeal_nerve");}
            if(delayedIndex==4){Check(inventory.RemoveItem("luminous_tissue"),"remove beam after split reservation");Check(inventory.RemoveItem("cell_proliferation"),"remove proliferation after reservation");Check(inventory.RemoveItem(SplitIds[0]),"remove split after full reservation");}
            if(delayedIndex==5)Acquire("focusing_organ");
            delayedStart=Time.time;delayedStage=0;
        }
        private static void AdvanceDelayedChecks()
        {
            if(EditorApplication.timeSinceStartup-delayedWallStart>20)throw new TimeoutException("Split reservation clock stalled at scale="+Time.timeScale);
            float elapsed=Time.time-delayedStart;
            if(delayedStage==0 && elapsed>=.25f)
            {
                Check(Children().Count==0,"no split children before reserved .5second attack");
                foreach(var t in delayedTargets)t.Collider.enabled=true;
                DisableAfter(delayedTargets[0],delayedIndex==3?2:1);if(delayedIndex==3)DisableAfter(delayedTargets[1],1);
                Physics.SyncTransforms();delayedStage=1;
            }
            if(delayedStage==1 && elapsed>=.7f)
            {
                var children=Children();int expectedCount=delayedIndex==2?0:delayedIndex==3?6:2;
                Check(children.Count==expectedCount,"reserved split pair count case "+delayedIndex);
                foreach(var child in children)
                {
                    Check(Get<HealthEffectSource>(child,"damageSource")==reservedSource,"reserved split keeps original source case "+delayedIndex);
                    float expected=delayedIndex==3? (Vector3.Dot(child.transform.position-delayedFixture.Origin,delayedFixture.Direction)>0?1.96f:2.1f) :2.8f;
                    Equal(expected,Get<float>(child,"damage"),"reserved split retains tier1 ratio with live composition case "+delayedIndex);
                }
                ClearProjectiles();delayedStage=2;
            }
            if(delayedStage==2 && elapsed>=1.2f)
            {
                Check(Children().Count==0,"reserved attack cannot recursively reserve new split pairs");report.delayedCases++;report.scenarios++;
                CleanupDelayed();delayedIndex++;StartDelayedCase();
            }
        }
        private static void CleanupDelayed()
        {
            foreach(var t in delayedTargets)t.Dispose();delayedTargets.Clear();delayedFixture?.Dispose();delayedFixture=null;ClearProjectiles();
        }
        private static void CompleteStarterReward()
        {
            var reward = SaveService.FindWorldReward(CampaignRewardRules.StarterRewardId);
            var ui = player.GetComponent<PlayerItemInventoryUI>();
            Check(reward != null && ui != null, "actual Hub starter reward and inventory UI exist");
            if (!reward.collected)
            {
                if (!ui.IsOpen) Invoke(ui, "TryOpenStartingReward");
                Check(ui.IsOpen, "actual mandatory starter choice is open");
                var choices = Get<List<string>>(ui, "rewardOptions");
                string choice = choices.First(inventory.CanAcquireItem);
                Invoke(ui, "SelectReward", choice);
                Check(reward.collected && !ui.IsOpen, "actual starter button callback claims reward and closes its pause lease");
                inventory.ClearAllItems();
                health.ResetHealth();
            }
            Check(Time.timeScale > 0f, "real starter selection resumes scaled gameplay time");
        }

        private static void Reset(params string[] ids)
        {
            attack?.StopAllCoroutines(); ClearProjectiles(); ClearPuddles(); inventory.ClearAllItems(); health.ResetHealth();
            foreach (var id in ids) Acquire(id);
        }
        private static void Acquire(string id) => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " reason=" + reason);
        private static void Set(object instance, string field, object value) => instance.GetType().GetField(field, Fields).SetValue(instance, value);
        private static T Get<T>(object instance, string field)
        {
            var info = instance.GetType().GetField(field, Fields);
            if (info == null) throw new MissingFieldException(instance.GetType().FullName, field);
            return (T)info.GetValue(instance);
        }
        private static void Invoke(object instance, string method, params object[] args)
            => instance.GetType().GetMethod(method, Fields).Invoke(instance, args);
        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            report.checks.Add(message);
        }
        private static void Equal(float expected, float actual, string label)
            => Check(!float.IsNaN(actual) && !float.IsInfinity(actual) && Math.Abs(expected - actual) < .00001f,
                label + " expected=" + expected.ToString("R", CultureInfo.InvariantCulture) + " actual=" + actual.ToString("R", CultureInfo.InvariantCulture));
        private static string RequireIsolatedCopy()
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string markerPath = Path.Combine(root, ".w0-isolated-project.json");
            if (!Application.isBatchMode || !File.Exists(markerPath)) throw new InvalidOperationException("Marked isolated batch project required.");
            var marker = JsonUtility.FromJson<IsolationMarker>(File.ReadAllText(markerPath));
            if (marker == null || string.IsNullOrEmpty(marker.sourceRoot) || string.IsNullOrEmpty(marker.projectRoot)
                || Path.GetFullPath(marker.projectRoot) != root || Path.GetFullPath(marker.sourceRoot) == root)
                throw new InvalidOperationException("Invalid isolation marker.");
            return root;
        }
        private static bool Within(string candidate, string parent)
            => candidate == parent || candidate.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
        private static void ObserveLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                report.consoleErrors.Add(type + ": " + message + "\n" + stack);
        }
        private static void Stop(string failure)
        {
            if (finishing) return;
            if (EditorApplication.isPlaying) report.finalFrame = Time.frameCount;
            CleanupDelayed();
            report.failure = failure; finishing = true;
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; else Finish();
        }
        private static void OnPlayState(PlayModeStateChange state)
        { if (finishing && state == PlayModeStateChange.EnteredEditMode) Finish(); }
        private static void Finish()
        {
            active = false;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayState;
            Application.logMessageReceived -= ObserveLog;
            EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled;
            EditorSettings.enterPlayModeOptions = previousOptions;
            GameplayFocusOwner.TestFocusOverride = previousFocusOverride;
            report.status = report.failure != null || report.consoleErrors.Count != 0 ? "FAIL" : "PASS";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            SaveService.ResetStaticStateForTests();
            EditorApplication.Exit(report.failure == null && report.consoleErrors.Count == 0 ? 0 : 1);
        }
    }
}
