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
    public static partial class WallReflectionChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] private sealed class IsolationMarker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class Report
        {
            public string status, failure, unityVersion, projectRoot, saveRoot;
            public int menuFrame, hubFrame, finalFrame, acquisitionOrders, savedOrders, sessionRestores, beamPairs, projectileCombinations, flightCases;
            public List<string> checks = new List<string>();
            public List<string> consoleErrors = new List<string>();
            public List<string> captures = new List<string>();
        }
        private static Report report;
        private static string reportPath, saveRoot;
        private static double deadline, beginPlayAt;
        private static int phase, initialFrame, hubFrame;
        private static bool active, finishing, previousOptionsEnabled;
        private static EnterPlayModeOptions previousOptions;

        public static void Run()
        {
            string projectRoot = RequireIsolatedCopy();
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Begin checks in Edit Mode.");
            reportPath = Path.GetFullPath(Argument("-wallReport") ?? "output/wall-reflection-checks.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets")) || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", "wall-reflection-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisWallReflectionChecks";
            PlayerSettings.productName = "WallReflectionChecks_" + Guid.NewGuid().ToString("N");
            report = new Report { unityVersion = Application.unityVersion, projectRoot = projectRoot, saveRoot = saveRoot };
            phase = 0; active = true; finishing = false;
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
            deadline = EditorApplication.timeSinceStartup + 240;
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
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Piercing combat checks timed out.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0
                        && EditorApplication.timeSinceStartup >= beginPlayAt) EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 4) return;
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
                phase = 4;
                players[0].StartCoroutine(Drive(Cases(players[0])));
            }
            catch (Exception error) { Stop(error.ToString()); }
        }

        private static readonly string[] WallIds = { "elastic_vessel", "vascular_reflection", "layered_vessel" };
        private static readonly int[] Counts = { 1, 3, 4 };
        private static readonly decimal[] Bonuses = { .05m, .15m, .20m };
        private static readonly Vector3 Origin = new Vector3(120, 25, 120);
        private static PlayerItemManager inv;
        private static PlayerItemCombatEffects effects;
        private static PlayerAttack attack;
        private static PlayerController player;
        private static readonly List<GameObject> fixtures = new List<GameObject>();

        private static System.Collections.IEnumerator Drive(System.Collections.IEnumerator cases)
        {
            while (true)
            {
                object next;
                try
                {
                    if (!cases.MoveNext()) { Stop(null); yield break; }
                    next = cases.Current;
                }
                catch (Exception error) { Stop(error.ToString()); yield break; }
                yield return next;
            }
        }

        private static void Check(bool result, string label)
        {
            if (!result) throw new InvalidOperationException(label);
            report.checks.Add(label);
        }

        private static void Equal(float expected, float actual, string label)
            => Check(Mathf.Abs(expected - actual) < .0002f, label + " expected=" + expected + " actual=" + actual);

        private static T Get<T>(object obj, string name) => (T)obj.GetType().GetField(name, Fields).GetValue(obj);
        private static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Fields).SetValue(obj, value);
        private static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Fields).Invoke(obj, args);

        private static void Acquire(string id) => Check(inv.TryAcquireItem(id, out var reason), "acquire " + id + " " + reason);
        private static void Reset(params string[] ids)
        {
            foreach (var obj in fixtures) if (obj != null) { obj.SetActive(false); UnityEngine.Object.Destroy(obj); }
            fixtures.Clear();
            foreach (var p in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)) p.gameObject.SetActive(false);
            attack.StopAllCoroutines();
            inv.ClearAllItems();
            foreach (string id in ids) Acquire(id);
        }
        private static Projectile Shot(Vector3 origin, Vector3 direction, float range = 60, Projectile.SpawnKind kind = Projectile.SpawnKind.Normal)
        {
            var obj = PlayerProjectilePool.Instance.GetPooledObject();
            obj.transform.position = origin;
            obj.SetActive(true);
            var shot = obj.GetComponent<Projectile>();
            shot.Launch(direction, 100, (LayerMask)(~0), range, effects, kind);
            obj.GetComponent<ProjectileDirectionalSprite>().SetDirection(direction);
            Physics.SyncTransforms();
            return shot;
        }
        private static BoxCollider Wall(Vector3 center, Vector3 size)
        {
            var obj = new GameObject("Wall reflection fixture");
            fixtures.Add(obj);
            obj.transform.position = center;
            var wall = obj.AddComponent<BoxCollider>();
            wall.size = size;
            Physics.SyncTransforms();
            return wall;
        }
        private static EnemyController Enemy(Vector3 position)
        {
            var obj = new GameObject("Wall target");
            fixtures.Add(obj);
            obj.transform.position = position;
            var enemy = obj.AddComponent<EnemyController>();
            enemy.Configure(null, new EnemySpawnRuleConfig { name = "Wall target", maxHealth = 1000, expReward = 0, moveSpeed = 0 }, position, position);
            Physics.SyncTransforms();
            return enemy;
        }
        private static void Travel(Projectile shot, float distance)
        {
            Physics.SyncTransforms();
            Call(shot, "AdvanceReflectingFlight", distance);
        }
        private static IEnumerable<string[]> Orders(string[] ids)
        {
            if (ids.Length == 0) { yield return Array.Empty<string>(); yield break; }
            foreach (string id in ids)
                foreach (var rest in Orders(ids.Where(x => x != id).ToArray()))
                    yield return new[] { id }.Concat(rest).ToArray();
        }
        private static void VerifyOwnership()
        {
            Check(inv.ItemEntries.Count == 108, "Hub has 108 items");
            foreach (var order in Orders(WallIds))
            {
                Reset();
                int highest = -1;
                foreach (string id in order)
                {
                    int tier = Array.IndexOf(WallIds, id);
                    Check(inv.TryAcquireItem(id, out _) == (tier > highest), "highest stage wins " + string.Join("/",order));
                    highest = Math.Max(highest, tier);
                    Check(inv.ItemCount == 1 && effects.GetReflectionBounceCount() == Counts[highest], "one active stage and correct count");
                }
                report.acquisitionOrders++;
                var mixed = order.Select(id => new SavedItemStateData { itemId = id }).ToList();
                mixed.Add(new SavedItemStateData { itemId = "binding_mucus" });
                mixed.Add(new SavedItemStateData { itemId = "luminous_tissue" });
                mixed.Add(new SavedItemStateData { itemId = "split_tissue" });
                inv.RestoreSavedItems(mixed);
                Check(inv.ItemCount == 4 && inv.ContainsItem(WallIds[2]) && effects.GetReflectionBounceCount() == 4, "legacy mixed save normalizes highest wall");
                report.savedOrders++;
            }
            for (int t = 0; t < 3; t++)
            {
                Check(inv.TryGetItemEntry(WallIds[t], out var entry) && entry.Icon != null, "icon bound for " + WallIds[t]);
                Check(entry.Description.Contains(Counts[t]+"회") && entry.Description.Contains("+"+(int)(100*Bonuses[t])+"%"), "card count and beam percentage");
                foreach (var order in Orders(new[]{WallIds[t],"binding_mucus","focusing_organ","radial_tissue"}))
                {
                    Reset(order);
                    Check(inv.ItemCount == 4 && effects.GetReflectionBounceCount() == Counts[t], "four independent families");
                    Equal((float)(30m * (1.3m + Bonuses[t])), effects.CaptureBeamProfile().ScaleDamage(100), "pierce and wall additive");
                    Equal(.45f,effects.CaptureSplitProfile().ChildDamageRatio,"split unaffected by acquisition order");
                    report.acquisitionOrders++;
                }
            }
            var seen = new HashSet<string>();
            for(int seed=0;seed<64;seed++)
            {
                var starter = CampaignRewardRules.ChooseStarterOffers(WallIds, null, seed);
                var regular = CampaignRewardRules.ChooseOffers(WallIds, new[]{WallIds[0]}, null, seed);
                Check(starter.Count == 1 && regular.Count == 1 && regular[0] != WallIds[0], "eligible tiers occupy one reward slot");
                seen.Add(starter[0]);
            }
            Check(seen.SetEquals(WallIds), "all three wall stages are obtainable");
            var refreshed = CampaignRewardRules.RefreshOffers(WallIds, WallIds, null, null, 42);
            Check(refreshed.SequenceEqual(new[]{WallIds[2]}), "legacy duplicate offers keep highest eligible tier");
            for (int tier = 0; tier < WallIds.Length; tier++)
            {
                Reset(WallIds[tier],"piercing_mucus","beam_organ","split_tissue");
                var transient = Shot(Origin, Vector3.forward);
                Check(SaveService.TrySaveActiveRun(out string error), "save " + WallIds[tier] + " " + error);
                SaveService.UseStorageRootForTests(saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error), "restore real session file " + error);
                Check(inv.ItemCount == 4 && inv.ContainsItem(WallIds[tier]) && effects.GetReflectionBounceCount()==Counts[tier], "wall restored with three other families");
                Check(!transient.gameObject.activeInHierarchy, "in-place restore retires old flight");
                Check(inv.RemoveItem(WallIds[tier]) && inv.ItemCount == 3 && !effects.HasVascularReflection, "individual removal preserves other three families");
                report.sessionRestores++;
            }
        }
        private static void CheckTravel()
        {
            for (int t=0; t<3; t++)
            {
                Reset(WallIds[t]);
                var shot=Shot(Origin,Vector3.forward,100);
                Wall(Origin+2*Vector3.forward,new Vector3(8,4,.2f));
                Wall(Origin-2*Vector3.forward,new Vector3(8,4,.2f));
                var initial=shot.GetComponentInChildren<SpriteRenderer>().sprite;
                float deadline = Get<float>(shot,"deactivateTime");
                Travel(shot,2);
                Check(Get<int>(shot,"remainingBounces")==Counts[t]-1 && Get<Vector3>(shot,"moveDirection").z<0,"first impact consumes one bounce");
                Check(shot.GetComponentInChildren<SpriteRenderer>().sprite!=initial,"reflected bullet sprite turns");
                Equal(deadline,Get<float>(shot,"deactivateTime"),"wall never extends lifetime");
                Equal(2,Get<float>(shot,"traveledDistance"),"two units of path consumed");
                float radius = .65f * (float)Call(shot,"GetScaledHitCheckRadius");
                Equal(2*(1.9f-radius)-2,shot.transform.position.z-Origin.z,"distance to wall and unused step");
                for(int i=1;i<Counts[t];i++)
                {
                    float toward=Get<Vector3>(shot,"moveDirection").z;
                    float wallDistance=1.9f-radius-toward*(shot.transform.position.z-Origin.z);
                    Travel(shot,wallDistance+.1f);
                    Check(Get<int>(shot,"remainingBounces")==Counts[t]-i-1 && shot.gameObject.activeSelf,"last allowed bounce still alive");
                }
                Travel(shot,6);
                Check(!shot.gameObject.activeSelf,"next wall after exhaustion ends flight");
                report.flightCases++;
                Reset(WallIds[t]);shot=Shot(Origin,Vector3.forward,2.5f);
                Wall(Origin+2*Vector3.forward,new Vector3(8,4,.2f));
                Travel(shot,14);
                Check(!shot.gameObject.activeSelf,"range limit wins during single long frame");
                Equal(2*(1.9f-radius)-2.5f,shot.transform.position.z-Origin.z,"exact final position after range exhausted");
            }
            Reset(WallIds[0],"binding_mucus","split_tissue");
            var parent=Shot(Origin,Vector3.forward);
            var farther=Enemy(Origin+Vector3.forward*4);
            var near=Enemy(Origin+Vector3.forward*2);
            var wall=Wall(Origin+Vector3.forward*6,new Vector3(8,4,.2f));
            var rear=Enemy(Origin-Vector3.forward*3);
            var behind=Enemy(Origin+Vector3.forward*8);
            Travel(parent,18);
            Equal(900,near.Stats.CurrentHealth,"nearest enemy encountered before wall");
            Equal(910,farther.Stats.CurrentHealth,"second enemy hit with 009 attenuation");
            Equal(919,rear.Stats.CurrentHealth,"reflected path third enemy gets 81; earlier enemies not rehit");
            Equal(1000,behind.Stats.CurrentHealth,"untouched enemy behind wall");
            var children=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                .Where(x=>Get<Projectile.SpawnKind>(x,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
            Check(children.Length==2,"one split pair on the entire flight");
            foreach(var child in children)
            {
                Equal(35,Get<float>(child,"damage"),"split uses first hit nominal damage");
                Check(Get<int>(child,"remainingBounces")==0 && !Get<bool>(child,"reflectFlight"),"children do not inherit wall travel");
            }
            Reset(WallIds[0]);
            parent=Shot(Origin,Vector3.forward);
            Acquire(WallIds[2]);
            Check(Get<int>(parent,"remainingBounces")==1 && Get<int>(Shot(Origin,Vector3.left),"remainingBounces")==4,"in-flight upgrade affects next launch only");
            inv.RemoveItem(WallIds[2]);
            Check(Get<int>(parent,"remainingBounces")==1,"in-flight removal keeps captured budget");
            parent.gameObject.SetActive(false);
            var reused=Shot(Origin,Vector3.forward);
            Check(reused==parent && Get<int>(reused,"remainingBounces")==0 && !Get<bool>(reused,"reflectFlight"),"pool reuse clears wall contract");
            Acquire(WallIds[1]);
            Check(!Get<bool>(reused,"reflectFlight") && Get<int>(reused,"remainingBounces")==0,"previously launched ordinary shot does not acquire reflections mid-flight");
        }

        private static void CheckEdges()
        {
            Reset(WallIds[2]);
            var expired=Shot(Origin,Vector3.forward);
            var protectedEnemy=Enemy(Origin+Vector3.forward*.25f);
            Set(expired,"deactivateTime",Time.time-Time.deltaTime-1);
            Call(expired,"Update");
            Check(!expired.gameObject.activeSelf && protectedEnemy.Stats.CurrentHealth==1000,"expired flight cannot spend another frame hitting an overlapping enemy");

            Reset(WallIds[1]);
            var corridorShot=Shot(Origin,Vector3.forward);
            var corridorRadius=.65f*(float)Call(corridorShot,"GetScaledHitCheckRadius");
            Wall(Origin+Vector3.forward*2,new Vector3(6,5,.2f));
            Wall(Origin-Vector3.forward*2,new Vector3(6,5,.2f));
            float halfWidth=1.9f-corridorRadius;
            Travel(corridorShot,halfWidth*5+.3f);
            Check(corridorShot.gameObject.activeSelf && Get<int>(corridorShot,"remainingBounces")==0,"three contacts resolved in a single travel budget");
            Equal(halfWidth-.3f,corridorShot.transform.position.z-Origin.z,"third reflection uses only distance still available");

            Reset(WallIds[1]);
            var shot = Shot(Origin, Vector3.forward);
            var enemy = Enemy(Origin + Vector3.forward * 4);
            var body = enemy.GetComponent<Collider>();
            float radius = (float)Call(shot,"GetScaledHitCheckRadius");
            float y = Get<float>(shot,"hitCheckHeightOffset");
            float h = Get<float>(shot,"hitCheckVerticalHalfHeight");
            var first = Physics.CapsuleCastAll(Origin + Vector3.up*(y+h), Origin + Vector3.up*(y-h),radius,Vector3.forward,8)
                .First(hit => hit.collider == body);
            Wall(Origin + Vector3.forward*(first.distance + radius*.65f + .125f),new Vector3(5,5,.25f));
            Travel(shot,6);
            Equal(1000,enemy.Stats.CurrentHealth,"exact tie is won by the wall");
            Check(Get<int>(shot,"remainingBounces")==2,"only one wall contact in a tie");

            Reset(WallIds[1],"binding_mucus");
            shot=Shot(Origin,Vector3.forward);
            enemy=Enemy(Origin+Vector3.forward*4);
            var partObject=new GameObject("Explicit receiving surface");
            partObject.transform.SetParent(enemy.transform,false);
            partObject.transform.localPosition=Vector3.right*3;
            var part=partObject.AddComponent<BoxCollider>();
            part.isTrigger=true;
            EnemyReceivingShape.BindParts(enemy,new Collider[]{part});
            Travel(shot,6);
            Equal(1000,enemy.Stats.CurrentHealth,"movement body outside an explicit receiving region cannot consume a hit");
            var next=Shot(Origin,Vector3.forward);
            partObject.transform.localPosition=Vector3.zero;
            Travel(next,6);
            Equal(900,enemy.Stats.CurrentHealth,"sweep resolves actual custom receiving region before endpoint");

            Reset(WallIds[2]);
            shot=Shot(Origin,new Vector3(1,0,1));
            Wall(Origin+Vector3.forward*2,new Vector3(10,5,.25f));
            Wall(Origin+Vector3.right*2,new Vector3(.25f,5,10));
            Travel(shot,4);
            var direction=Get<Vector3>(shot,"moveDirection");
            Check(direction.x<0 && direction.z<0 && Get<int>(shot,"remainingBounces")==3,"two joined collider faces consume one corner bounce");

            Reset(WallIds[2]);
            var gridObject=new GameObject("Reflection walkability fixture");
            var grid=gridObject.AddComponent<ReflectionGridFixture>();
            var activeProperty=typeof(BiomeManager).GetProperty("Active",BindingFlags.Public|BindingFlags.Static);
            var prior=BiomeManager.Active;
            try
            {
                activeProperty.SetValue(null,grid);
                grid.AddRuntimeBlockedCells(new[]{new Vector2Int(122,120)});
                shot=Shot(Origin+new Vector3(.5f,0,.5f),Vector3.right);
                Wall(Origin+Vector3.right*4,new Vector3(.2f,5,5));
                Travel(shot,2.5f);
                Equal(121,shot.transform.position.x,"grid boundary is closer than the collider, full remaining path spent");
                Check(Get<int>(shot,"remainingBounces")==3,"grid bounce counted once");
                shot.gameObject.SetActive(false);
                shot=Shot(Origin+new Vector3(1.5f,0,.5f),Vector3.right);
                Travel(shot,.5f);
                Set(shot,"moveDirection",Vector3.right);
                Travel(shot,.25f);
                Equal(121.75f,shot.transform.position.x,"steering back into a touched grid boundary spends a new bounce at zero distance");
                Check(Get<int>(shot,"remainingBounces")==2,"grid seam does not lose the next collision");
                shot.gameObject.SetActive(false);
                grid.AddRuntimeBlockedCells(new[]{new Vector2Int(122,121),new Vector2Int(121,122)});
                shot=Shot(Origin+new Vector3(1.5f,0,1.5f),new Vector3(1,0,1));
                Travel(shot,1.1f);
                direction=Get<Vector3>(shot,"moveDirection");
                Check(direction.x<0&&direction.z<0&&Get<int>(shot,"remainingBounces")==3,"diagonal grid corner counts once");
            }
            finally { activeProperty.SetValue(null,prior); gridObject.SetActive(false); UnityEngine.Object.Destroy(gridObject); }
        }

        private static void CheckProjectileCombinations()
        {
            string[] pierce={"dilute_mucus","piercing_mucus","binding_mucus"};
            string[] split={"split_fragment","split_tissue","radial_tissue"};
            float[] childDamage={20,35,45};
            for(int t=0;t<3;t++) for(int p=0;p<3;p++) for(int s=0;s<3;s++)
            foreach(bool reverse in new[]{false,true})
            {
                string[] ids={WallIds[t],pierce[p],split[s]};
                Reset(reverse?ids.Reverse().ToArray():ids);
                var shot=Shot(Origin,Vector3.forward);
                var first=Enemy(Origin+Vector3.forward*2);
                var next=Enemy(Origin-Vector3.forward*2);
                Wall(Origin+Vector3.forward*5,new Vector3(6,5,.2f));
                Travel(shot,13);
                Equal(900,first.Stats.CurrentHealth,"first target hit once across both wall segments");
                Equal(p==2?910:925,next.Stats.CurrentHealth,"reflected segment retains pierce falloff");
                var children=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                    .Where(x=>Get<Projectile.SpawnKind>(x,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                Check(children.Length==2,"one split allowance consumed before wall");
                foreach(var child in children)
                {
                    Equal(childDamage[s],Get<float>(child,"damage"),"captured split tier on reflecting parent");
                    Check(!Get<bool>(child,"reflectFlight"),"split child excluded from wall movement");
                }
                report.projectileCombinations++;
            }
            Reset(WallIds[2],"homing_cell","reflux_organ","binding_mucus");
            var parent=Shot(Origin,Vector3.forward);
            var enemy=Enemy(Origin+Vector3.right*3+Vector3.forward*2);
            Set(parent,"ownerTransform",player.transform);
            Call(parent,"ApplyHoming",1f);
            Check(Get<Vector3>(parent,"moveDirection").x>0,"homing steers prior to wall query");
            player.transform.position=Origin+Vector3.back*8;
            Set(parent,"traveledDistance",effects.GetBoomerangReturnDistance(60f));
            Call(parent,"UpdateBoomerangState");
            Check(Get<Vector3>(parent,"moveDirection").z<-.99f && Get<bool>(parent,"returning"),"return steering supersedes homing");
            Wall(Origin+Vector3.back*2,new Vector3(5,5,.2f));
            Travel(parent,2.4f);
            Check(Get<Vector3>(parent,"moveDirection").z>0 && Get<int>(parent,"remainingBounces")==3,"returning projectile spends its own bounce");
            enemy.transform.position=parent.transform.position+Vector3.forward*3;
            Travel(parent,3.3f);
            Equal(870,enemy.Stats.CurrentHealth,"first contact on return keeps full damage and +30% piercing conversion");
            Reset(WallIds[2],"split_fragment");
            parent=Shot(Origin,Vector3.forward);
            Wall(Origin+Vector3.forward*2,new Vector3(5,5,.2f));
            Travel(parent,2.1f);
            Check(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length==1,"wall alone does not spend split allowance");
            var hit=Enemy(Origin+Vector3.back*2);
            Travel(parent,4);
            Check(hit.Stats.CurrentHealth==900 && UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Length==2,
                "first enemy after the bounce spawns exactly two children");
        }

        private static System.Collections.IEnumerator CheckBeams()
        {
            string[] beams={"luminous_tissue","beam_organ","focusing_organ"};
            decimal[] bases={20,25,30};
            var stats=player.GetComponent<PlayerStats>();
            stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,100);
            stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed,1);
            var muzzle=new GameObject("Wall beam muzzle");
            muzzle.transform.position=Origin;
            Set(attack,"firePoint",muzzle.transform);Set(attack,"projectileRange",15f);
            Set(attack,"projectileSpawnOffset",0f);Set(attack,"projectileSpawnHeight",0f);Set(attack,"projectileSpawnExtraHeight",0f);
            Set(attack,"beamHeightOffset",.75f);Set(attack,"rangedTargetMask",(LayerMask)(~0));Set(player,"lastMoveDirection",Vector3.forward);
            for(int b=0;b<3;b++)for(int t=0;t<3;t++)
            foreach(bool reverse in new[]{false,true})
            {
                var ids=new[]{WallIds[t],beams[b],"piercing_mucus","reflux_organ","split_tissue"};
                Reset(reverse?ids.Reverse().ToArray():ids);
                var enemy=Enemy(Origin+Vector3.forward*3);
                var far=Enemy(Origin+Vector3.forward*6);
                decimal hit=bases[b]*(1.4m+Bonuses[t]);
                Call(attack,"RangedAttack");
                Equal(1000-(float)decimal.Floor(hit),enemy.Stats.CurrentHealth,"combined beam per-tick damage");
                Equal(enemy.Stats.CurrentHealth,far.Stats.CurrentHealth,"full beam directly hits both targets");
                var children=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                    .Where(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                Check(children.Length==2,"beam splits once per line");
                foreach(var child in children)
                {
                    Equal((float)(hit*.35m),Get<float>(child,"damage"),"beam bonus scales split child base");
                    Check(!Get<bool>(child,"reflectFlight"),"beam split child has no wall path");
                }
                report.beamPairs++;
            }
            Reset(WallIds[0],"luminous_tissue","cell_proliferation");
            var reservedTarget=Enemy(Origin+Vector3.forward*4);
            Set(effects,"cellProliferationChance",1f);
            Call(attack,"RangedAttack");Acquire(WallIds[2]);
            yield return new WaitForSeconds(.65f);
            // 21 initial damage; queued 21 * .7 = 14.7, using a separate damage source.
            Equal(965,reservedTarget.Stats.CurrentHealth,"reserved beam keeps the original wall bonus");
            inv.RemoveItem("cell_proliferation");
            Call(attack,"RangedAttack");
            Equal(941,reservedTarget.Stats.CurrentHealth,"following pulse uses new +20% bonus");

            Reset(WallIds[1],"luminous_tissue");
            var heldTarget=Enemy(Origin+Vector3.forward*4);
            var oldSettings=UnityEngine.InputSystem.InputSystem.settings;
            var settings=UnityEngine.Object.Instantiate(oldSettings);
            settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            UnityEngine.InputSystem.InputSystem.settings=settings;
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            var map=InputManager.Instance.RangedAttackAction.actionMap;
            var oldDevices=map.devices;map.devices=new UnityEngine.InputSystem.InputDevice[]{keyboard};
            float oldDelta=Time.captureDeltaTime;Time.captureDeltaTime=1f/60;
            try
            {
                Set(attack,"sustainedNeedsRelease",false);Set(attack,"lastAttackTime",float.NegativeInfinity);
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                for(int i=0;i<35;i++)yield return null;
                Equal(931,heldTarget.Stats.CurrentHealth,"held W for 35 frames gives three 23-damage periods");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                for(int i=0;i<20;i++)yield return null;
                Equal(931,heldTarget.Stats.CurrentHealth,"release stops beam conversion and damage");
            }
            finally
            {
                Time.captureDeltaTime=oldDelta;map.devices=oldDevices;
                UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                UnityEngine.InputSystem.InputSystem.settings=oldSettings;UnityEngine.Object.Destroy(settings);
            }
        }
        private static System.Collections.IEnumerator Cases(PlayerController owner)
        {
            player=owner;
            inv=owner.GetComponent<PlayerItemManager>(); effects=owner.GetComponent<PlayerItemCombatEffects>(); attack=owner.GetComponent<PlayerAttack>();
            var ui=owner.GetComponent<PlayerItemInventoryUI>();
            if (!SaveService.FindWorldReward(CampaignRewardRules.StarterRewardId).collected)
            {
                if (!ui.IsOpen) Call(ui,"TryOpenStartingReward");
                var options=Get<List<string>>(ui,"rewardOptions");Call(ui,"SelectReward",options.First(inv.CanAcquireItem));
            }
            Check(Time.timeScale>0,"real Hub advanced after starter reward");
            VerifyOwnership();
            CheckTravel();
            CheckEdges();
            CheckProjectileCombinations();
            var beams=CheckBeams();
            while(beams.MoveNext())yield return beams.Current;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var visuals = CheckVisuals();
                while (visuals.MoveNext()) yield return visuals.Current;
            }
            Reset();
            yield return null;
        }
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
            report.status = report.failure != null || report.consoleErrors.Count != 0 ? "FAIL" : "PASS";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            GameplayFocusOwner.TestFocusOverride = null;
            SaveService.ResetStaticStateForTests();
            EditorApplication.Exit(report.failure == null && report.consoleErrors.Count == 0 ? 0 : 1);
        }
    }
}

namespace NecrocisEditor
{
    // Exercise the production grid traversal with a deterministic walkability map.
    public sealed class ReflectionGridFixture : Necrocis.BiomeManager
    {
        protected override void Awake() { mapWidth = mapHeight = 200; chunkSize = 10; tileSize = 1; }
        protected override void Start() { }
        protected override void GenerateObjectsForChunk(Necrocis.Chunk chunk) { }
        protected override Necrocis.TileSample SampleBaseTile(int x, int z) => new Necrocis.TileSample { walkable = true };
        protected override UnityEngine.Tilemaps.TileBase GetTileAsset(Necrocis.BiomeTileType type) => null;
    }
}
