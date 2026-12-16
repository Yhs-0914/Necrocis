using System;
using System.Collections;
using System.Collections.Generic;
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
    public static class PressurePouchChecks
    {
        private const string Pouch = PlayerItemIds.PressurePouchId;
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private const string Mucus = PlayerItemIds.FrictionMucusId;
        private const string Fiber = PlayerItemIds.AfterimageFiberId;
        private const string Joint = PlayerItemIds.ElasticJointId;

        private sealed class Cliff : IEnemyWorldQueries
        {
            private readonly float edge;
            internal Cliff(float edge) => this.edge = edge;
            public bool HasTerrain => true;
            public bool IsValidCell(Vector2Int cell) => true;
            public bool IsWalkableCell(Vector2Int cell) => true;
            public Vector2Int WorldToCell(Vector3 point) => new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.z));
            public Vector3 CellToWorld(Vector2Int cell) => new Vector3(cell.x, 0f, cell.y);
            public float GetGroundHeight(Vector3 position) => position.z < edge ? -2f : 0f;
            public float GetGroundHeight(Vector2Int cell) => GetGroundHeight(CellToWorld(cell));
            public bool CanEnemyMove(Vector3 from, Vector3 to, Vector2 half) => true;
            public bool IsPlayerInsideLockedEncounter(Vector3 position) => false;
        }

        public static void Run() => HubItemPlayMode.Run("pouch", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-pouchPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -pouchPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 115 report.");
            HubItemPlayMode.Run("pouchContinue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("pouchVisual", new HubItemReport(), Visual, allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Vector3 spawn = owner.transform.position;
            var entry = inv.ItemEntries.Single(item => item.ItemId == Pouch);
            Check(inv.ItemEntries.Count == 105, "Hub contains 105 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Pouch), "115 uses the original catalog sprite");
            Check(entry.CardDescription.Contains("3m") && entry.CardDescription.Contains("반경 밖") && entry.CardDescription.Contains("3초"),
                "115 card shows range, displacement and cooldown");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Pouch) == CampaignRewardRole.Utility
                && CampaignRewardRules.ChooseOffers(catalog, null, Pouch, 7).Contains(Pouch)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Pouch }, Pouch, 7).Contains(Pouch), "115 is a unique utility reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Pouch }, _ => { }), "real reward card opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Pouch) && !inv.TryAcquireItem(Pouch, out _), "reward grants one copy");

            var isolated = new Vector3(0f, 25f, 0f);
            owner.SpawnAt(isolated);
            var edge = Target(isolated + Vector3.right * 3f);
            var outside = Target(isolated + Vector3.left * 3.01f);
            var coincident = Target(isolated);
            var elite = Target(isolated + Vector3.forward * .75f, elite: true);
            var boss = Target(isolated - Vector3.forward * .75f, role: EnemyEncounterRole.Boss);
            var locked = Target(isolated - Vector3.right * .6f);
            locked.SetPatternPositionLocked(true);
            owner.FaceDirection(PlayerController.Direction.Right);
            PulseNow();
            Equal(3.2f, Position(edge).x, "the exact 3m edge receives the outward push");
            Equal(-3.01f, Position(outside).x, "outside the 3m edge stays put");
            Equal(3.2f, Position(coincident).x, "coincident enemy is pushed along facing");
            Equal(.75f, Position(elite).z, "elite is excluded");
            Equal(-.75f, Position(boss).z, "encounter boss is excluded");
            Equal(-.6f, Position(locked).x, "position-locked enemy is excluded");
            Equal(1000f, edge.Stats.CurrentHealth, "push deals no damage");
            Reset(Pouch);
            var beforeWall = Target(isolated + Vector3.right * .65f);
            Wall(isolated + new Vector3(1.42f, .35f, 0f), new Vector3(.12f, 1.6f, .65f));
            var occluded = Target(isolated + Vector3.forward * .84f);
            Wall(isolated + new Vector3(0f, .35f, .4f), new Vector3(.24f, 1.6f, .08f));
            var cliff = Target(isolated + Vector3.back * .68f, world: new Cliff(-1f));
            PulseNow();
            float wallPush = Position(beforeWall).x - .65f;
            Check(wallPush > .1f && wallPush < .5f, $"collider sweep shortens the push to {wallPush:F3}m");
            Equal(.84f, Position(occluded).z, "a wall between player and enemy stops the pressure");
            Check(Position(cliff).z <= -.94f && Position(cliff).z >= -1.0001f, "lower ledge ends the push on the original floor");

            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                yield return new WaitForSeconds(.7f);
                Reset(Pouch);
                var destination = spawn + Vector3.right * 3.05f + Vector3.forward * .55f;
                var target = Target(destination);
                yield return StartDash(keyboard, spawn);
                Equal(destination.z, Position(target).z, "Space start does not push");
                Check(Remaining() == 0, "start does not spend cooldown");
                Check(owner.BeginBossDisplacement(), "forced movement interrupts the normal dash");
                owner.EndBossDisplacement();
                yield return new WaitForSeconds(.22f);
                Check(Remaining() == 0, "an interrupted dash spends no cooldown");
                yield return StartDash(keyboard, spawn);
                yield return FinishDash();
                Check(DistanceFromPlayer(target) > 3f && Remaining() > 2.9, "native dash completion pushes past 3m and starts the cooldown");
                var retained = Target(destination);
                var before = Position(retained);
                yield return StartDash(keyboard, spawn);
                yield return FinishDash();
                Check(Vector3.Distance(Position(retained), before) < .001f && Remaining() < 2.92, "next dash during cooldown cannot push or refresh it");
                yield return new WaitForSeconds(3f);
                yield return StartDash(keyboard, spawn);
                yield return FinishDash();
                Check(Vector3.Distance(Position(retained), before) > .54f, "dash works again after cooldown");
                Reset(Pouch);
                yield return StartDash(keyboard, spawn);
                yield return FinishDash();
                Check(Remaining() > 2.9, "completion starts the cooldown with no targets");

                foreach (var order in new[] { new[] { Pouch, Sole, Mucus, Fiber, Joint }, new[] { Joint, Fiber, Mucus, Sole, Pouch } })
                {
                    Reset(order);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
                    target = Target(destination);
                    var slowed = Target(spawn + Vector3.forward * 2f);
                    yield return StartDash(keyboard, spawn);
                    Equal(7.5f, slowed.Stats.MoveSpeed, "112 works at dash start in " + string.Join("/", order));
                    yield return FinishDash();
                    Equal(13f, owner.MoveSpeed, "111 still starts its walking buff at dash completion");
                    Check(DistanceFromPlayer(target) > 3f, "115 pushes at dash completion");
                    Check(inv.CaptureSavedItems().Single(item => item.itemId == Joint).elasticJointCooldownRemaining == 0,
                        "dash doesn't arm 114's walking bonus");
                    Inflict(target, 20);
                    yield return new WaitForSeconds(.19f);
                    Equal(970f, target.Stats.CurrentHealth, "113 echoes the first direct hit after the same dash");
                }
                double saved = Remaining();
                Check(saved > 2.6 && SaveService.TrySaveActiveRun(out _), "save the Normal slot during cooldown");
                var panel = owner.GetComponent<PlayerItemTestPanel>();
                Call(panel, "ShowPanel");
                Get<InputField>(panel, "searchField").text = Pouch;
                Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                Call(panel, "HidePanel");
                Check(!inv.ContainsItem(Pouch) && new[] { Sole, Mucus, Fiber, Joint }.All(inv.ContainsItem), "F8 removes only 115");
                yield return StartDash(keyboard, spawn);
                yield return FinishDash();
                Check(GameObject.Find("PressurePouchPulse") == null, "dash after removal emits no pulse");
                Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                    "same-process restore opens the actual Normal slot");
                Check(Math.Abs(saved - Remaining()) < .04, "save restores remaining 115 cooldown");
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(new[] { Pouch, Sole, Mucus, Fiber, Joint }.All(inv.ContainsItem), "fresh MainMenu Continue restores all five items");
            double left = Remaining();
            Check(left > 0 && left < 3, "fresh process restores the remaining cooldown");
            Check(GameObject.Find("PressurePouchPulse") == null, "no previous pulse survives the restart");
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                Vector3 spawn = owner.transform.position;
                yield return new WaitForSeconds((float)left + .07f);
                var destination = spawn + Vector3.right * 3.05f + Vector3.forward * .55f;
                var target = Target(destination);
                yield return StartDash(keyboard, spawn);
                yield return FinishDash();
                Check(DistanceFromPlayer(target) > 3f, "restored 115 pushes on a new dash");
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            Reset(Pouch);
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(.75f);
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var origin = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -3, 10);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(origin + Vector3.right * 2.1f);
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 4.1f;
            owner.SpawnAt(origin);
            owner.FaceDirection(PlayerController.Direction.Right);
            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(r => r.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var balance = new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
            Vector3 destination = origin + Vector3.right * 3.3f + Vector3.forward * .72f;
            destination.y = biome.GetGroundHeight(destination) + rule.heightOffset;
            var foe = new GameObject("115 field BCell").AddComponent<EnemyController>();
            foe.ConfigureWithContext(null, rule, destination, destination, new EnemySpawnContext(balance, BiomeWorldQueries.ForBiome(biome)));
            foe.SetAiSuppressed(true);
            foe.GetComponent<EnemyContactDamage>()?.SetDamageActive(false);
            var keyboard = AddKeyboard(out var original, out var settings);
            try
            {
                var frames = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(frames);
                Set(owner, "lastDashTime", float.NegativeInfinity);
                bool sawPulse = false;
                for (int frame = 0; frame < 52; frame++)
                {
                    Keys(keyboard, frame == 8 ? new[] { Key.Space } : Array.Empty<Key>());
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    var pulse = GameObject.Find("PressurePouchPulse");
                    if (pulse != null && !sawPulse)
                    {
                        Vector3 delta = pulse.transform.position - owner.transform.position;
                        delta.y = 0;
                        Check(delta.sqrMagnitude < .001f, "pressure ring is centered at the actual landing point");
                        sawPulse = true;
                    }
                    if (frame % 2 != 0) continue;
                    var screen = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(frames, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                    finally { UnityEngine.Object.Destroy(screen); }
                }
                Check(sawPulse && GameObject.Find("PressurePouchPulse") == null, "field ring expands and disappears");
                float push = Vector3.Distance(Position(foe), destination);
                Check(push > .1f, $"visible normal enemy was pushed {push:F3}m in Intestine");
                CheckArenaBoundary(biome, origin);
            }
            finally { ReleaseKeyboard(keyboard, original, settings); }
        }

        private static float DistanceFromPlayer(EnemyController target)
        {
            Vector3 offset = Position(target) - player.GetComponent<Rigidbody>().position;
            offset.y = 0f;
            return offset.magnitude;
        }

        private static void CheckArenaBoundary(BiomeManager biome, Vector3 origin)
        {
            Vector2Int cell = biome.WorldToGrid(origin + Vector3.right * 7f);
            Vector3 center = biome.GridToWorld(cell.x, cell.y);
            float border = center.x - biome.TileSize * .5f;
            Vector3 start = new Vector3(border - .54f, center.y, center.z);
            var enemy = Target(start);
            var arena = new GameObject("115 locked boundary fixture").AddComponent<MidBossArenaController>();
            try
            {
                Set(arena, "biome", biome);
                Set(arena, "arenaConfig", new MidBossArenaConfig());
                Set(arena, "arenaLocked", true);
                Get<List<Vector2Int>>(arena, "blockedBoundaryCells").Add(cell);
                Check(!EncounterSpatialQueries.CanPlayerTraverse(start, start + Vector3.right * .55f, Vector2.one * .35f),
                    "the locked mid-boss boundary rejects the full push");
                Call(enemy, "ApplyBoundedKnockback", start - Vector3.right * .45f, Vector3.right, .55f, player.transform);
                float clipped = Position(enemy).x - start.x;
                Check(clipped > .04f && clipped < .21f, $"knockback stops before the locked boundary ({clipped:F3}m)");
            }
            finally { arena.gameObject.SetActive(false); UnityEngine.Object.Destroy(arena.gameObject); }
        }

        private static EnemyController Target(Vector3 point, bool elite = false, EnemyEncounterRole role = EnemyEncounterRole.Field,
            IEnemyWorldQueries world = null)
        {
            var go = new GameObject("115 target");
            fixtures.Add(go);
            var enemy = go.AddComponent<EnemyController>();
            enemy.ConfigureWithContext(null, new EnemySpawnRuleConfig { name = "115 target", maxHealth = 1000,
                expReward = 0, moveSpeed = 10, isElite = elite, enableContactDamage = false }, point, point,
                new EnemySpawnContext(null, world, role));
            enemy.SetAiSuppressed(true);
            Physics.SyncTransforms();
            return enemy;
        }
        private static Vector3 Position(EnemyController target) => target.GetComponent<Rigidbody>().position;
        private static double Remaining() => inv.CaptureSavedItems().Single(item => item.itemId == Pouch).pressurePouchCooldownRemaining;
        private static void PulseNow() => Call(effects, "ReleasePressurePouch", Time.timeAsDouble);
        private static IEnumerator StartDash(Keyboard keyboard, Vector3 origin)
        {
            player.SpawnAt(origin);
            player.FaceDirection(PlayerController.Direction.Right);
            Set(player, "lastDashTime", float.NegativeInfinity);
            yield return null;
            Keys(keyboard, Key.Space);
            yield return null;
            Keys(keyboard);
            Check(Get<bool>(player, "isDashing"), "Space starts an ordinary dash");
        }
        private static IEnumerator FinishDash()
        {
            double deadline = Time.timeAsDouble + 1;
            while (Get<bool>(player, "isDashing") && Time.timeAsDouble < deadline) yield return null;
            Check(!Get<bool>(player, "isDashing"), "ordinary dash finishes");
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
        private static void Keys(Keyboard keyboard, params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        private static Keyboard AddKeyboard(out InputSettings original, out InputSettings settings)
        {
            original = InputSystem.settings;
            settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            return InputSystem.AddDevice<Keyboard>("115 dash checks");
        }
        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings original, InputSettings settings)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
}
