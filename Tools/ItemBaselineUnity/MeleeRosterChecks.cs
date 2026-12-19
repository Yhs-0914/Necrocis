// Run with HubItemPlayMode and HubCombatFixture in a marked disposable project.
// Press Q through the input system, then repeat the same attack routine from eight sides.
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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;
using Object = UnityEngine.Object;

namespace NecrocisEditor
{
    public static class MeleeRosterChecks
    {
        [Serializable] private sealed class Row
        {
            public string region, id, label, tier, variant, capture, beforeCapture;
            public bool custom, input, slash, walkable;
            public float before, after, slashY, distance, missLoss;
            public List<float> losses = new List<float>();
        }

        [Serializable] private sealed class Report : HubItemReport
        {
            public List<Row> rows = new List<Row>();
            public List<string> failures = new List<string>();
        }

        private static readonly BiomeType[] Regions =
            { BiomeType.Intestine, BiomeType.Stomach, BiomeType.Liver, BiomeType.Lung };
        private static Report report;
        private static Keyboard keyboard;
        private static RenderTexture rt;
        private static Texture2D image;
        private static string output;
        private static FinalBossArena finalArena;

        public static void Run() => Start(false);
        public static void RunFinal() => Start(true);

        private static void Start(bool final)
        {
            report = new Report();
            finalArena = null;
            HubItemPlayMode.Run("meleeRoster", report, p => Cases(p, final), allowGameView: true);
        }

        private static void Note(string text) => File.AppendAllText(Path.Combine(output, "trace.txt"), text + "\n");

        private static IEnumerator Cases(PlayerController owner, bool final)
        {
            Begin(owner);
            Reset();
            output = Path.GetDirectoryName(HubItemPlayMode.ReportPath);
            var original = InputSystem.settings;
            var config = Object.Instantiate(original);
            config.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            config.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = config;
            keyboard = InputSystem.AddDevice<Keyboard>("Melee roster controls");
            Time.captureDeltaTime = 1f / 30;
            if (Environment.GetCommandLineArgs().Contains("-meleeCapture"))
            {
                rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
                image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            }
            try
            {
                Equal(2.5f, Get<float>(attack, "meleeSlashHeightOffset"), "actual Hub slash height");
                var run = final ? FinalArena() : Fields();
                while (run.MoveNext()) yield return run.Current;
                if (!final)
                {
                    var expected = AssetDatabase.FindAssets("t:MonsterDefinition",
                        new[] { "Assets/_Project/Data/MonsterBalance/Definitions" })
                        .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g)).monsterId);
                    var missing = expected.Except(report.rows.Select(r => r.id)).ToArray();
                    Check(!missing.Any(), "all monster definitions exercised, missing " + string.Join(",", missing));
                }
                Check(report.failures.Count == 0, "Q failures " + string.Join(", ", report.failures));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                Object.Destroy(config);
                if (rt != null) { rt.Release(); Object.Destroy(rt); Object.Destroy(image); }
            }
        }

        private static string Capture(string suffix)
        {
            if (rt == null) return null;
            var cam = DontStarveCamera.GetActiveCamera();
            var previous = RenderTexture.active;
            float aspect = cam.aspect;
            try
            {
                cam.aspect = 16f / 9;
                RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                image.Apply(false);
                string file = report.rows.Count.ToString("D2") + suffix + ".jpg";
                File.WriteAllBytes(Path.Combine(output, file), image.EncodeToJPG(95));
                return file;
            }
            finally { RenderTexture.active = previous; cam.aspect = aspect; }
        }

        private static void Face(Vector3 direction)
        {
            player.FaceDirection(Mathf.Abs(direction.x) > .1f
                ? (direction.x > 0 ? PlayerController.Direction.Right : PlayerController.Direction.Left)
                : (direction.z > 0 ? PlayerController.Direction.Up : PlayerController.Direction.Down));
            Set(player, "lastMoveDirection", direction);
            Set(player, "movement", Vector3.zero);
        }

        private static void Aim(EnemyController e, Vector3 direction, float distance)
        {
            if (finalArena != null && e.IsBossEncounter)
            {
                var half = e.GetComponent<Collider>().bounds.extents;
                float edge = Mathf.Min(half.x / Mathf.Max(.001f, Mathf.Abs(direction.x)),
                    half.z / Mathf.Max(.001f, Mathf.Abs(direction.z)));
                distance += edge;
            }
            var p = e.transform.position - direction * distance;
            p.y = player.transform.position.y;
            player.SpawnAt(p);
            Face(direction);
            Physics.SyncTransforms();
        }

        private static void PlaceForInput(EnemyController e, Row row)
        {
            row.walkable = false;
            if (finalArena != null)
            {
                foreach (var direction in new[] { Vector3.forward, Vector3.right, Vector3.left, Vector3.back })
                {
                    Aim(e, direction, 1.48f);
                    if (!finalArena.IsWalkable(player.transform.position, new Vector2(.55f, .42f))) continue;
                    row.walkable = true;
                    return;
                }
            }
            if (finalArena == null)
            {
                // Start the real Q outside the body, including oversized enemy colliders.
                var b = e.GetComponent<Collider>().bounds;
                var receiving = e.GetComponent<EnemyReceivingShape>();
                if (receiving != null && receiving.HasCustom)
                {
                    for (int k = 0; k < receiving.ShapeCount; k++)
                        if (receiving.IsEnabled(k, ~0)) { b = receiving.GetBounds(k); break; }
                }
                var start = b.center - Vector3.right * (b.extents.x + 1.18f);
                start.y = player.transform.position.y;
                var cell = BiomeManager.Active.WorldToGrid(start);
                row.walkable = BiomeManager.Active.IsWalkable(cell.x, cell.y);
                player.SpawnAt(start);
                Face(Vector3.right);
                Physics.SyncTransforms();
                return;
            }
            Aim(e, Vector3.right, 1.48f);
        }

        private static float Health(EnemyController e) => e == null || e.IsDead || e.Stats == null ? 0 : e.Stats.CurrentHealth;

        private static IEnumerator Probe(EnemyController e, string region, string variant, string finalId = null)
        {
            var def = e.Config.monsterDefinition;
            var shape = e.GetComponent<EnemyReceivingShape>();
            var row = new Row { region = region, variant = variant, id = finalId ?? def?.monsterId ?? e.Config.name,
                label = e.Config.name, tier = finalId == null ? def?.tier.ToString() : "Final",
                custom = shape != null && shape.HasCustom };
            report.rows.Add(row);
            string tag = row.id + "/" + variant;
            Note("start " + row.id + " " + variant + " " + e.transform.position);
            e.SetAiSuppressed(true);
            e.SuppressExperienceReward = true;
            e.GetComponent<EnemyContactDamage>()?.SetDamageActive(false);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 1);
            player.HealthComponent.GrantTemporaryInvincibility(120);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            PlaceForInput(e, row);
            for (int i = 0; i < 21; i++) yield return null;
            PlaceForInput(e, row);
            DontStarveCamera.Instance.SnapToTarget();
            row.before = Health(e);
            Check(row.before > 1, "live target with sufficient HP " + tag);
            row.beforeCapture = Capture("-before");
            double previous = Get<double>(attack, "lastMeleeTime");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q));
            yield return null;
            row.input = Get<double>(attack, "lastMeleeTime") > previous;
            row.after = Health(e);
            var visual = Object.FindFirstObjectByType<BasicMeleeSlashVisual>();
            row.slash = visual != null && visual.GetComponent<SpriteRenderer>().enabled;
            if (visual != null) row.slashY = visual.transform.position.y - player.transform.position.y;
            var delta = e.transform.position - player.transform.position;
            row.distance = new Vector2(delta.x, delta.z).magnitude;
            row.capture = Capture("");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            if (!row.input || !row.slash || Mathf.Abs(row.before - row.after - 1) > .001f || Mathf.Abs(row.slashY - 2.5f) > .01f)
                report.failures.Add(tag + ":input");
            // The remaining checks exercise the actual hit volume without waiting for cooldown.
            for (int i = 0; i < 8 && !e.IsDead; i++)
            {
                var direction = Quaternion.AngleAxis(i * 45, Vector3.up) * Vector3.right;
                Aim(e, direction, 1.48f);
                e.Stats.SetCurrentHealth(row.before);
                float hp = Health(e);
                Call(attack, "MeleeAttack");
                float loss = hp - Health(e);
                row.losses.Add(loss);
                if (Mathf.Abs(loss - 1) > .001f) report.failures.Add(tag + ":side" + i);
            }
            Aim(e, Vector3.right, 12);
            float distant = Health(e);
            Call(attack, "MeleeAttack");
            row.missLoss = distant - Health(e);
            if (row.missLoss != 0 || row.losses.Count != 8) report.failures.Add(tag + ":bounds");
            Note(JsonUtility.ToJson(row));
            File.WriteAllText(Path.Combine(output,"progress.json"), JsonUtility.ToJson(report));
            yield return null;
        }

        private static IEnumerator Fields()
        {
            foreach (var region in Regions)
            {
                SceneLoader.Instance.LoadBiome(region);
                while (SceneManager.GetActiveScene().name != SceneLoader.GetSceneName(region) || SceneLoader.Instance.IsLoading)
                    yield return null;
                for (int i = 0; i < 45; i++) yield return null;
                var biome = BiomeManager.Active;
                Check(biome != null && biome.BiomeType == region, "active biome " + region);
                var spawn = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>(
                    $"Assets/_Project/Data/BiomeConfigs/{region}EnemySpawnConfig.asset");
                var elite = AssetDatabase.LoadAssetAtPath<BiomeEliteSpawnConfig>(
                    $"Assets/_Project/Data/BiomeElites/{region}BiomeEliteSpawnConfig.asset");
                foreach (var sp in Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) sp.enabled = false;
                foreach (var sp in Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) sp.enabled = false;
                foreach (var hazard in Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
                var arena = Object.FindFirstObjectByType<MidBossArenaController>();
                Check(arena != null, "native arena " + region);
                var boss = Get<EnemyController>(arena, "activeBoss");
                Check(boss != null && boss.IsBossEncounter, "native boss " + region);
                arena.enabled = false;
                foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
                    if (e != null && !e.IsBossEncounter) e.gameObject.SetActive(false);
                var entry = player.transform.position;
                var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -2, 4);
                player.SpawnAt(lane);
                foreach (var rule in spawn.GetEnemySpawnRules().Concat(elite.monsters))
                {
                    var pos = lane + Vector3.right * 1.48f;
                    pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
                    var e = EnemyController.Acquire(null, "Melee_" + rule.name, EnemyController.GetPoolArchetypeId(rule));
                    e.ConfigureWithContext(null, rule, pos, pos, EnemySpawnContextFactory.CaptureForBiome(biome, rule, pos));
                    var test = Probe(e, region.ToString(), "field");
                    while (test.MoveNext()) yield return test.Current;
                    if (rule.splitsOnDeath)
                    {
                        HeavyQ(e, e.Stats.MaxHealth * 2);
                        EnemyController[] children = Array.Empty<EnemyController>();
                        for (int f = 0; f < 180; f++)
                        {
                            children = EnemyController.ActiveEnemyControllers.Where(child => child != null &&
                                child.name.Contains("_Split_") && child.Config.name == rule.splitEnemyName).ToArray();
                            foreach (var child in children) child.SetAiSuppressed(true);
                            if (children.Length == rule.splitCount) break;
                            yield return null;
                        }
                        Check(children.Length == rule.splitCount, "split count " + children.Length);
                        // Place both first. Otherwise Q against the first child can kill the second one.
                        for (int i = 0; i < children.Length; i++)
                        {
                            var point = pos + Vector3.right * (i * 2.5f);
                            children[i].SetPositionFromExternalPattern(point);
                            children[i].transform.position = point;
                        }
                        Physics.SyncTransforms();
                        for (int i = 0; i < children.Length; i++)
                        {
                            var child = children[i];
                            Check(Health(child) > 0, "live split child " + i);
                            test = Probe(child, region.ToString(), "split" + (i + 1));
                            while (test.MoveNext()) yield return test.Current;
                            child.ReleaseToPool();
                        }
                    }
                    else if (e != null && e.gameObject.activeSelf) e.ReleaseToPool();
                }

                Call(arena, "RevealBossVisuals");
                if (region == BiomeType.Intestine)
                {
                    var pattern = boss.GetComponent<IntestineBossPattern>();
                    pattern.SpawnParasites(lane + Vector3.right * 2f);
                    var summons = Get<List<EnemyController>>(pattern, "activeSummons");
                    var test = Probe(summons.First(), region.ToString(), "summon");
                    while (test.MoveNext()) yield return test.Current;
                    foreach (var summon in summons.ToArray()) if (summon != null) summon.gameObject.SetActive(false);
                }
                var actors = new List<EnemyController>();
                if (region == BiomeType.Lung) boss.GetComponentInParent<LungBossPattern>().ForEachEncounterBoss(actors.Add);
                else actors.Add(boss);
                Check(actors.Count == (region == BiomeType.Lung ? 2 : 1), region + " boss actor count");
                foreach (var actor in actors)
                {
                    var pos = lane + Vector3.right * 1.48f;
                    pos.y = biome.GetGroundHeight(pos) + actor.Config.heightOffset;
                    var old = actor.transform.position;
                    actor.SetPositionFromExternalPattern(pos);
                    actor.transform.position = pos;
                    Physics.SyncTransforms();
                    var test = Probe(actor, region.ToString(), "boss" + (actors.IndexOf(actor)+1));
                    while (test.MoveNext()) yield return test.Current;
                    actor.SetPositionFromExternalPattern(old);
                    actor.transform.position = old;
                }
                var next = boss;
                switch (region)
                {
                    case BiomeType.Intestine: boss.GetComponent<IntestineBossPattern>().ForcePhase2ForDebug(); break;
                    case BiomeType.Stomach: boss.GetComponent<StomachBossPattern>().ForcePhase2ForDebug(); break;
                    case BiomeType.Liver: boss.GetComponent<LiverBossPattern>().ForcePhase2ForDebug(); break;
                    case BiomeType.Lung:
                        next = actors[1];
                        Call(boss.GetComponentInParent<LungBossPattern>(), "EnterPhase2", next);
                        break;
                }
                var nextPos = lane + Vector3.right * 1.48f;
                nextPos.y = biome.GetGroundHeight(nextPos) + next.Config.heightOffset;
                next.SetPositionFromExternalPattern(nextPos);
                next.transform.position = nextPos;
                Physics.SyncTransforms();
                var phase2 = Probe(next, region.ToString(), "phase2");
                while (phase2.MoveNext()) yield return phase2.Current;
            }
        }

        private static void CheckBlocked(EnemyController target, string phase)
        {
            int contacts = 0;
            void Accepted(EnemyController enemy) => contacts++;
            target.DamageAccepted += Accepted;
            float hp = Health(target);
            Aim(target, Vector3.forward, 1.2f);
            try { Call(attack, "MeleeAttack"); }
            finally { target.DamageAccepted -= Accepted; }
            Check(contacts == 1 && Health(target) == hp, phase + " one Q contact, zero HP loss");
            Note(phase + " Q contacts=" + contacts + " HP loss=" + (hp - Health(target)));
        }

        private static void HeavyQ(EnemyController target, float damage)
        {
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, damage);
            Aim(target, Vector3.forward, 1.2f);
            Call(attack, "MeleeAttack");
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 1);
        }

        private static IEnumerator FinalArena()
        {
            foreach (var region in Regions) GameManager.Instance.CollectRelic(region);
            Check(SceneLoader.Instance.LoadFinalBoss(), "enter actual final arena");
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_FINAL_BOSS || SceneLoader.Instance.IsLoading)
                yield return null;
            var one = Object.FindFirstObjectByType<FinalBossPhaseOneController>();
            while (one == null)
            {
                yield return null;
                one = Object.FindFirstObjectByType<FinalBossPhaseOneController>();
            }
            finalArena = one.GetComponent<FinalBossArena>();
            var map = finalArena.GetComponent<ProceduralMap.MapGenerator>();
            while (!map.IsReady) yield return null;
            bool entered = false;
            for (int z = finalArena.RoomArea.yMin + 8; z < finalArena.RoomArea.yMax - 2 && !entered; ++z)
                for (int x = finalArena.RoomArea.xMin + 2; x < finalArena.RoomArea.xMax - 2 && !entered; ++x)
                {
                    var point = new Vector3(x + .5f, finalArena.SpawnPosition.y, z + .5f);
                    if (!finalArena.IsWalkable(point, new Vector2(.55f, .42f))) continue;
                    player.SpawnAt(point);
                    entered = true;
                }
            Check(entered, "cross the entry trigger");
            while (!one.IsEncounterStarted) yield return null;
            one.PauseSpawningForTest();
            player.HealthComponent.GrantTemporaryInvincibility(120);
            for (int i = 0; i < 25; i++) yield return null;

            var types = Get<List<EnemySpawnRuleConfig>>(one, "commonRules");
            var groups = Get<Dictionary<BiomeType, List<EnemySpawnRuleConfig>>>(one, "exclusiveRules");
            foreach (var rule in types.Concat(groups.Values.SelectMany(x => x)))
            {
                var e = (EnemyController)Call(one, "SpawnEnemy", rule, BiomeType.None, "FinalBoss_Common_" + rule.name);
                Check(e != null, "spawn final minion " + rule.name);
                var test = Probe(e, "Final", "minion");
                while (test.MoveNext()) yield return test.Current;
                e.ReleaseToPool();
            }
            Check(one.Pillars.Count == 4, "all four pillars");
            foreach (var pillar in one.Pillars.ToArray())
            {
                var e = pillar.DamageTarget;
                var test = Probe(e, "Final", "pillar", "pillar." + pillar.Biome);
                while (test.MoveNext()) yield return test.Current;
                bool last = one.DestroyedPillarCount == 3;
                // Only the first three seals spawn a boss. Invoke the same factory for the fourth possible order.
                if (last) Call(one, "SpawnWeakenedMidBoss", pillar.Biome);
                else HeavyQ(e, e.Stats.MaxHealth * 2);
                var boss = EnemyController.ActiveEnemyControllers.FirstOrDefault(a => a != null &&
                    a.name.Contains(pillar.Biome + "_WeakenedMidBoss"));
                Check(boss != null, "spawn weakened " + pillar.Biome);
                test = Probe(boss, "Final", "weakened", "weak." + pillar.Biome);
                while (test.MoveNext()) yield return test.Current;
                boss.ReleaseToPool();
                if (last) HeavyQ(e, e.Stats.MaxHealth * 2);
                Check(pillar.IsDestroyed, "Q broke " + pillar.Biome + " seal");
            }
            FinalBossPhaseTwoController two;
            while ((two = one.GetComponent<FinalBossPhaseTwoController>()) == null || !two.IsActive ||
                two.BossDamageTarget == null) yield return null;
            two.StopAllCoroutines();
            var target = two.BossDamageTarget;
            Set(two, "reflecting", false);
            var probe = Probe(target, "Final", "stationary", "brain.phase2");
            while (probe.MoveNext()) yield return probe.Current;
            Set(two, "reflecting", true);
            CheckBlocked(target, "reflecting");
            Set(two, "reflecting", false);
            HeavyQ(target, target.Stats.MaxHealth * .7f);
            var three = two.PhaseThree;
            Check(three != null && three.IsDetaching, "Q reached phase 3 threshold");
            CheckBlocked(target, "detaching");
            while (three.IsDetaching) yield return null;
            three.StopAllCoroutines();
            Set(three, "attacking", true);
            probe = Probe(target, "Final", "mobile", "brain.phase3");
            while (probe.MoveNext()) yield return probe.Current;
            var shape = target.GetComponent<EnemyReceivingShape>();
            Check(shape != null && shape.HasCustom, "mobile receiving parts");
            for (int i = 0; i < shape.ShapeCount; i++)
            {
                if (!shape.IsEnabled(i, ~0)) continue;
                var center = shape.GetBounds(i).center;
                center.y = player.transform.position.y;
                player.SpawnAt(center - Vector3.right);
                Face(Vector3.right);
                Physics.SyncTransforms();
                float hp = Health(target);
                Call(attack, "MeleeAttack");
                Equal(1, hp - Health(target), "one Q loss aiming at part " + i);
            }
        }
    }
}
