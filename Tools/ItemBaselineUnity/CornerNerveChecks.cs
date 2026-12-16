using System;
using System.Collections;
using System.IO;
using System.Linq;
using Necrocis;
using ProceduralMap;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Tilemaps;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class CornerNerveChecks
    {
        private const string Nerve = PlayerItemIds.CornerNerveId;
        private const string Sole = PlayerItemIds.CiliatedSoleId;
        private const string Joint = PlayerItemIds.ElasticJointId;
        private const string Mucus = PlayerItemIds.FrictionMucusId;
        private const string Fiber = PlayerItemIds.AfterimageFiberId;
        private const string Pouch = PlayerItemIds.PressurePouchId;
        private const string Pad = PlayerItemIds.LandingPadId;
        private static readonly string[] Combo = { Nerve, Sole, Mucus, Fiber, Joint, Pouch, Pad };

        public static void Run() => HubItemPlayMode.Run("corner", new HubItemReport(), owner => Drive(Cases(owner)));
        public static void RunContinue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-cornerPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -cornerPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS" || string.IsNullOrEmpty(previous.saveRoot))
                throw new InvalidOperationException("Expected a passing local 117 report.");
            HubItemPlayMode.Run("cornerContinue", new HubItemReport(), owner => Drive(Continue(owner)), continueFrom: previous.saveRoot);
        }
        public static void RunVisual()
        {
            CiliatedSoleGameViewChecks.SetResolution();
            HubItemPlayMode.Run("cornerVisual", new HubItemReport(), Visual, allowGameView: true);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var entry = inv.ItemEntries.Single(item => item.ItemId == Nerve);
            Check(inv.ItemEntries.Count == 105, "Hub contains 105 items");
            Check(entry.Icon != null && entry.Icon == Resources.Load<Sprite>("ItemIcons/" + Nerve), "117 uses original catalog sprite");
            Check(entry.CardDescription.Contains("2m") && entry.CardDescription.Contains("+2"), "117 card matches range and speed");
            var catalog = inv.ItemEntries.Select(item => item.ItemId).ToArray();
            Check(CampaignRewardRules.Role(Nerve) == CampaignRewardRole.Utility
                && CampaignRewardRules.ChooseOffers(catalog, null, Nerve, 3).Contains(Nerve)
                && !CampaignRewardRules.ChooseOffers(catalog, new[] { Nerve }, Nerve, 3).Contains(Nerve), "117 is a unique utility reward");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Nerve }, _ => { }), "real 117 reward opens");
            yield return null;
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Nerve) && !inv.TryAcquireItem(Nerve, out _), "reward grants one copy");
            CheckMapEdges();

            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                yield return new WaitForSeconds(.7f);
                Vector3 origin = new Vector3(120, owner.transform.position.y, 120);
                owner.SpawnAt(origin);
                float baseSpeed = owner.MoveSpeed;
                var wall = AlongsideWall(origin, 2f);
                yield return null;
                Equal(baseSpeed, owner.MoveSpeed, "idle at a wall has no bonus");
                yield return Hold(keys, Key.RightArrow, .08f);
                Equal(baseSpeed + 2f, owner.MoveSpeed, "exact 2m gap is included");
                Vector3 start = owner.transform.position;
                double t = Time.fixedTimeAsDouble;
                for (int i = 0; i < 9; i++) yield return new WaitForFixedUpdate();
                float actual = (owner.transform.position.x - start.x) / (float)(Time.fixedTimeAsDouble - t);
                Check(Mathf.Abs(actual - (baseSpeed + 2f)) < .03f, $"physical motor speed is {actual:F3}");
                SetWallGap(wall, origin, 2.01f);
                yield return Hold(keys, Key.RightArrow, .08f);
                Equal(baseSpeed, owner.MoveSpeed, "2.01m gap is outside");
                SetWallGap(wall, origin, .48f);
                wall.isTrigger = true;
                yield return Hold(keys, Key.RightArrow, .08f);
                Equal(baseSpeed, owner.MoveSpeed, "trigger volume is excluded");
                wall.isTrigger = false;
                var body = wall.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                yield return Hold(keys, Key.RightArrow, .08f);
                Equal(baseSpeed + 2f, owner.MoveSpeed, "solid wall with a rigidbody is included");
                wall.gameObject.SetActive(false);
                yield return Rest(keys);
                owner.SpawnAt(origin);
                Physics.SyncTransforms();
                var floor = Wall(new Vector3(origin.x, owner.HitCollider.bounds.min.y - .32f, origin.z), new Vector3(7, .5f, 7));
                yield return Hold(keys, Key.RightArrow, .07f);
                Equal(baseSpeed, owner.MoveSpeed, "flat floor is excluded");
                floor.gameObject.SetActive(false);
                yield return Rest(keys);

                foreach (var order in new[] { Combo, Combo.Reverse().ToArray() })
                {
                    Reset(order);
                    owner.SpawnAt(origin);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 20);
                    AlongsideWall(origin, .42f);
                    yield return Hold(keys, Key.RightArrow, .57f);
                    yield return Hold(keys, Key.LeftArrow, .08f);
                    Equal(baseSpeed + 4f, owner.MoveSpeed, "114 and 117 add during walking in " + string.Join("/", order));
                    Vector3 dashOrigin = owner.transform.position;
                    var slowTarget = Enemy(dashOrigin + Vector3.back * 1.8f);
                    var pushPoint = dashOrigin - Vector3.right * 3f + Vector3.back * .57f;
                    var pushed = Enemy(pushPoint);
                    Set(owner, "lastDashTime", float.NegativeInfinity);
                    Keys(keys, Key.LeftArrow, Key.Space);
                    yield return null;
                    Check(Get<bool>(owner, "isDashing"), "native dash starts near the wall");
                    Equal(baseSpeed + 2f, owner.MoveSpeed, "117 clears on the dash start");
                    Equal(7.5f, slowTarget.Stats.MoveSpeed, "112 still slows at the dash origin");
                    double dashDeadline = Time.timeAsDouble + .55;
                    while (Get<bool>(owner, "isDashing") && Time.timeAsDouble < dashDeadline) yield return null;
                    Check(!Get<bool>(owner, "isDashing"), "native dash completes");
                    Check(new Vector2(pushPoint.x - pushed.GetComponent<Rigidbody>().position.x,
                            pushPoint.z - pushed.GetComponent<Rigidbody>().position.z).magnitude > .54f, "115 still pushes at dash completion");
                    yield return Hold(keys, Key.LeftArrow, .045f);
                    Equal(baseSpeed + 7f, owner.MoveSpeed, "111, 114 and 117 add during subsequent walking");
                    Inflict(pushed, 20);
                    yield return new WaitForSeconds(.17f);
                    Equal(970, pushed.Stats.CurrentHealth, "113 still adds the 10 HP immediate echo");
                    Check(inv.CaptureSavedItems().Single(x => x.itemId == Pad).landingPadCooldownRemaining == 0,
                        "wall walking and dash do not spend 116 protection");
                    yield return Rest(keys);
                }
                Reset(Nerve);
                owner.SpawnAt(origin);
                AlongsideWall(origin, .4f);
                yield return Hold(keys, Key.RightArrow, .1f);
                Check(owner.BeginBossDisplacement(), "forced displacement begins near wall");
                owner.SetBossDisplacementPosition(origin + Vector3.right);
                yield return Rest(keys);
                Equal(baseSpeed, owner.MoveSpeed, "forced displacement grants no passive bonus");
                owner.EndBossDisplacement();
                using (owner.MovementExecutions.TryAcquire(owner))
                {
                    yield return Hold(keys, Key.RightArrow, .1f);
                    Equal(baseSpeed, owner.MoveSpeed, "separate movement execution cannot trigger 117");
                }

                Reset(Combo);
                owner.SpawnAt(origin);
                AlongsideWall(origin, .4f);
                yield return Hold(keys, Key.RightArrow, .08f);
                Equal(baseSpeed + 2f, owner.MoveSpeed, "117 is active when saving near a wall");
                Check(SaveService.TrySaveActiveRun(out _), "real Normal slot saves ownership");
                var panel = owner.GetComponent<PlayerItemTestPanel>();
                Call(panel, "ShowPanel");
                Get<InputField>(panel, "searchField").text = Nerve;
                Get<Transform>(panel, "acquiredContent").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Get<GameObject>(panel, "panelObject").transform.Find("RemoveButton").GetComponent<Button>().onClick.Invoke();
                Call(panel, "HidePanel");
                Check(!inv.ContainsItem(Nerve) && Combo.Skip(1).All(inv.ContainsItem), "F8 removes only 117");
                yield return Hold(keys, Key.RightArrow, .08f);
                Equal(baseSpeed, owner.MoveSpeed, "removal prevents the speed bonus");
                yield return Rest(keys);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out _) && SaveService.TryRestorePendingSession(out _, out _),
                    "restore the actual Normal slot");
                Check(inv.ContainsItem(Nerve) && owner.MoveSpeed == baseSpeed, "restore keeps item but does not restore a stale wall buff");
                owner.SpawnAt(origin);
                yield return Hold(keys, Key.RightArrow, .07f);
                Equal(baseSpeed + 2f, owner.MoveSpeed, "wall walking recalculates the restored item");
                yield return Rest(keys);
            }
            finally { ReleaseKeyboard(keys, original, settings); }
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            Check(Combo.All(inv.ContainsItem), "fresh MainMenu Continue restores the seven movement items");
            float speed = owner.MoveSpeed;
            Vector3 origin = new Vector3(120, owner.transform.position.y, 120);
            owner.SpawnAt(origin);
            AlongsideWall(origin, .4f);
            yield return null;
            Equal(speed, owner.MoveSpeed, "fresh process has no stale bonus at rest");
            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                yield return Hold(keys, Key.RightArrow, .08f);
                Equal(speed + 2f, owner.MoveSpeed, "fresh process recalculates bonus beside wall");
            }
            finally { ReleaseKeyboard(keys, original, settings); }
        }

        private static void CheckMapEdges()
        {
            var grid = new GameObject("117 map edge test", typeof(Grid));
            fixtures.Add(grid);
            grid.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var tilemap = new GameObject("Base tilemap", typeof(Tilemap)).GetComponent<Tilemap>();
            tilemap.transform.SetParent(grid.transform, false);
            var map = grid.AddComponent<MapGenerator>();
            var cells = new GridData(12, 12);
            Set(map, "gridData", cells);
            Set(map, "baseTilemap", tilemap);
            Set(map, "useXZWorld", true);
            Vector2 half = Vector2.one * .25f;
            Check(map.IsNearSolidWall(tilemap.GetCellCenterWorld(new Vector3Int(1, 5, 0)), half, 2f),
                "outer map edge qualifies without a physical collider");
            Vector3 interior = tilemap.GetCellCenterWorld(new Vector3Int(5, 5, 0));
            Check(!map.IsNearSolidWall(interior, half, 2f), "ordinary interior floor is outside wall range");
            cells.GetCell(7, 5).IsVoid = true;
            Check(map.IsNearSolidWall(interior, half, 2f), "the edge of an authored void qualifies");
            grid.SetActive(false);
        }

        private static IEnumerator Visual(PlayerController owner)
        {
            Begin(owner);
            Reset(Nerve);
            SceneLoader.Instance.LoadBiome(BiomeType.Intestine);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            yield return new WaitForSeconds(.85f);
            var terrain = UnityEngine.Object.FindFirstObjectByType<BiomeRuntimeContext>();
            var map = UnityEngine.Object.FindFirstObjectByType<MapGenerator>();
            while (terrain == null || map == null || !terrain.IsReady)
            {
                yield return null;
                terrain = UnityEngine.Object.FindFirstObjectByType<BiomeRuntimeContext>();
                map = UnityEngine.Object.FindFirstObjectByType<MapGenerator>();
            }
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray()) enemy.gameObject.SetActive(false);
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            var motor = owner.GetComponent<ProceduralTerrainMotor>();
            var route = FindWallRoute(map, terrain, motor.TerrainHalfExtents, owner.transform.position);
            var follow = DontStarveCamera.Instance;
            owner.SpawnAt(route.start + route.direction * 1.9f);
            follow.SnapToTarget();
            follow.enabled = false;
            DontStarveCamera.GetActiveCamera().orthographicSize = 4.6f;
            owner.SpawnAt(route.start);
            float baseSpeed = owner.MoveSpeed;
            var keys = AddKeyboard(out var original, out var settings);
            try
            {
                bool walkedAtWall = false;
                var frames = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(frames);
                for (int frame = 0; frame < 52; frame++)
                {
                    if (frame == 8) Keys(keys, route.key);
                    if (frame == 24) Keys(keys);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (frame > 8 && frame < 24 && owner.MoveSpeed > baseSpeed && !walkedAtWall)
                    {
                        Equal(baseSpeed + 2f, owner.MoveSpeed, "active Intestine cliff gives +2 while walking");
                        walkedAtWall = true;
                    }
                    if (frame % 2 != 0) continue;
                    var screen = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(frames, (frame / 2).ToString("D3") + ".jpg"), screen.EncodeToJPG(94)); }
                    finally { UnityEngine.Object.Destroy(screen); }
                }
                Check(walkedAtWall, "native field keys activate 117 on the real cliff");
                Equal(baseSpeed, owner.MoveSpeed, "field stop clears the bonus");
            }
            finally { ReleaseKeyboard(keys, original, settings); }
        }

        private static (Vector3 start, Vector3 direction, Key key) FindWallRoute(MapGenerator map, BiomeRuntimeContext terrain,
            Vector2 half, Vector3 spawn)
        {
            var candidates = from x in Enumerable.Range(1, map.MapWidth - 2)
                             from z in Enumerable.Range(1, map.MapHeight - 2)
                             let p = map.GetCellCenterWorld(x, z)
                             orderby (p - spawn).sqrMagnitude
                             select p;
            var directions = new[] { (Vector3.right, Key.RightArrow), (Vector3.left, Key.LeftArrow),
                (Vector3.forward, Key.UpArrow), (Vector3.back, Key.DownArrow) };
            foreach (var point in candidates)
            {
                if (!map.IsNearSolidWall(point, half, .6f)) continue;
                foreach (var (direction, key) in directions)
                {
                    bool clear = Enumerable.Range(0, 10).All(i =>
                    {
                        Vector3 from = point + direction * (i * .3f);
                        Vector3 to = from + direction * .3f;
                        return map.IsNearSolidWall(from, half, .6f) && terrain.CanPlayerMove(from, to, half);
                    });
                    if (!clear) continue;
                    Vector3 start = point;
                    var motor = player.GetComponent<ProceduralTerrainMotor>();
                    start.y = Get<float>(motor, "baseWorldY") + terrain.GetHeightLevel(start) * Get<float>(motor, "heightStep");
                    Check(true, "located a walkable lane next to an actual rising cliff");
                    return (start, direction, key);
                }
            }
            throw new InvalidOperationException("No usable cliff-side route on the active map.");
        }

        private static BoxCollider AlongsideWall(Vector3 origin, float gap)
        {
            var box = Wall(origin, new Vector3(32f, 2f, .2f));
            SetWallGap(box, origin, gap);
            return box;
        }
        private static void SetWallGap(BoxCollider wall, Vector3 origin, float gap)
        {
            Physics.SyncTransforms();
            Bounds bounds = player.HitCollider.bounds;
            wall.transform.position = new Vector3(origin.x, bounds.min.y + .75f, origin.z + bounds.extents.z + gap + .1f);
            Physics.SyncTransforms();
        }
        private static IEnumerator Hold(Keyboard keys, Key key, float time)
        {
            Keys(keys, key);
            yield return new WaitForSeconds(time);
        }
        private static IEnumerator Rest(Keyboard keys)
        {
            Keys(keys);
            yield return new WaitForSeconds(.06f);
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
            return InputSystem.AddDevice<Keyboard>("117 wall walking checks");
        }
        private static void ReleaseKeyboard(Keyboard keyboard, InputSettings original, InputSettings settings)
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
}
