using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class ColonyMonsterRosterChecks
    {
        [Serializable]
        private class Row
        {
            public string biome, id, name, tier, body, donor, hostBody, capture, conversionCapture;
            public float fullHp, bindLoss, speedBefore, speedAfter, freeStep, slowStep, allyLoss, width, height,
                allyWidth, allyHeight, markerGap;
            public bool bound, visible, killed, infected, allyConnected;
            public Vector2 boundPixel, hostPixel, boundPixelSize, hostPixelSize;
            public float edgeCenter, edgeHitbox, freePatternStep, slowPatternStep;
            public bool edgeBound, failedRollStayedEmpty;
            public float allyApproach;
        }
        [Serializable]
        private class Report : HubItemReport
        {
            public List<Row> rows = new List<Row>();
        }
        private static Report r;
        private static readonly BiomeType[] Biomes = { BiomeType.Intestine, BiomeType.Stomach, BiomeType.Liver,
                                                       BiomeType.Lung };
        private static string folder;
        private static readonly BindingFlags Any =
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static SpriteRenderer Body(EnemyController e) =>
            (SpriteRenderer) typeof(EnemyController).GetProperty("StatusBody", Any).GetValue(e);
        private static Bounds ArtBounds(Sprite sprite) => (Bounds) typeof(EnemyController)
                                                              .Assembly.GetType("Necrocis.EnemyStatusSpriteBounds")
                                                              .GetMethod("Get", Any)
                                                              .Invoke(null, new object[] { sprite });
        private static PlayerBioSummon[] Allies() => UnityEngine.Object
                                                         .FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None)
                                                         .Where(x => x.Kind == PlayerBioSummon.SummonKind.InfectedHost)
                                                         .ToArray();
        private static EnemyController Spawn(EnemySpawnRuleConfig rule, Vector3 pos, BiomeManager biome)
        {
            pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
            var e = EnemyController.Acquire(null, "Roster_" + rule.name, EnemyController.GetPoolArchetypeId(rule));
            e.ConfigureWithContext(null, rule, pos, pos, EnemySpawnContextFactory.CaptureForBiome(biome, rule, pos));
            e.SetAiSuppressed(true);
            e.SuppressExperienceReward = true;
            e.GetComponent<EnemyContactDamage>().enabled = false;
            return e;
        }
        private static void Shoot(EnemyController e)
        {
            e.TryTakeDamage(e.Stats.CurrentHealth + 10000, player.GetHealthEffectSource("basic/melee"));
        }
        // Use the first actual item roll just below or above 15%, independent of pre-defeat VFX randomness.
        private static void ShootAtRoll(EnemyController e, bool success)
        {
            var rng = UnityEngine.Random.state;
            var original = EnemyDefeatBindings.PlayerKillReaction;
            int seed = 0;
            for (; seed < 100000; seed++)
            {
                UnityEngine.Random.InitState(seed);
                float roll = UnityEngine.Random.value;
                if (success ? roll >= .145f && roll < .15f : roll >= .15f && roll < .155f)
                    break;
            }
            Check(seed < 100000, "found boundary roll");
            EnemyDefeatBindings.PlayerKillReaction = (target, allow) =>
            {
                if (target == e)
                    UnityEngine.Random.InitState(seed);
                original(target, allow);
            };
            try
            {
                Shoot(e);
            }
            finally
            {
                EnemyDefeatBindings.PlayerKillReaction = original;
                UnityEngine.Random.state = rng;
            }
        }
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("roster", r, Cases, allowGameView: true);
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset("infected_host", "tentacle_colony");
            folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "images");
            Directory.CreateDirectory(folder);
            var previousChance = Get<float>(effects, "infectedHostChance");
            Near(.15f, previousChance, "ordinary game infection chance");
            Set(effects, "infectedHostChance", 1f); // Isolate tier eligibility from chance.
            float oldStep = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 40;
            try
            {
                foreach (var region in Biomes)
                {
                    SceneLoader.Instance.LoadBiome(region);
                    while (SceneManager.GetActiveScene().name != SceneLoader.GetSceneName(region) ||
                           SceneLoader.Instance.IsLoading)
                        yield return null;
                    for (int i = 0; i < 45; i++)
                        yield return null;
                    var biome = BiomeManager.Active;
                    Check(biome != null && biome.BiomeType == region, "active biome " + region);
                    var spawn = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/" +
                                                                                region + "EnemySpawnConfig.asset");
                    var elite = AssetDatabase.LoadAssetAtPath<BiomeEliteSpawnConfig>(
                        "Assets/_Project/Data/BiomeElites/" + region + "BiomeEliteSpawnConfig.asset");
                    var rules = spawn.GetEnemySpawnRules().Concat(elite.monsters).ToArray();
                    var donor = rules.First(x => x.monsterDefinition.tier == MonsterTier.Normal);
                    foreach (var e in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
                        e.enabled = false;
                    foreach (var e in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(
                                 FindObjectsSortMode.None))
                        e.enabled = false;
                    var arena = UnityEngine.Object.FindFirstObjectByType<MidBossArenaController>();
                    Check(arena != null, "native boss arena " + region);
                    var boss = Get<EnemyController>(arena, "activeBoss");
                    Check(boss != null && boss.IsBossEncounter, "arena spawned boss " + region);
                    arena.enabled = false;
                    foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
                        if (e != null && !e.IsBossEncounter)
                            e.gameObject.SetActive(false);
                    var entry = owner.transform.position;
                    var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -2, 5);
                    owner.SpawnAt(lane);
                    owner.HealthComponent.GrantTemporaryInvincibility(120);
                    DontStarveCamera.Instance.SnapToTarget();
                    foreach (var rule in rules)
                    {
                        var enemy = Spawn(rule, lane + Vector3.right * 2, biome);
                        var it =
                            CheckPair(enemy, rule, rule.monsterDefinition.tier == MonsterTier.Normal ? rule : donor,
                                      lane, biome, false);
                        while (it.MoveNext())
                            yield return it.Current;
                    }
                    Call(arena, "RevealBossVisuals");
                    var pos = lane + Vector3.right * 2;
                    pos.y = biome.GetGroundHeight(pos) + boss.Config.heightOffset;
                    boss.SetPositionFromExternalPattern(pos);
                    boss.transform.position = pos;
                    Physics.SyncTransforms();
                    boss.SetAiSuppressed(true);
                    var b = CheckPair(boss, boss.Config, donor, lane, biome, true);
                    while (b.MoveNext())
                        yield return b.Current;
                }
                SceneLoader.Instance.ReturnToHub();
                while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading)
                    yield return null;
            }
            finally
            {
                Set(effects, "infectedHostChance", previousChance);
                Time.captureDeltaTime = oldStep;
            }
        }

        private static float WalkStep(EnemyController e)
        {
            var rb = e.GetComponent<Rigidbody>();
            Vector3 p = rb.position;
            Call(e, "SetDestination", p + Vector3.right * 3);
            e.MoveTowardDestination(.25f);
            var diff = rb.position - p;
            diff.y = 0;
            return diff.magnitude;
        }

        private static float RegionalMovementStep(EnemyController e, BiomeType region)
        {
            // Dispatch only the phase-I locomotion routine on the encounter's live component.
            // Attacks and transitions remain paused while comparing the same path and time step.
            var rb = e.GetComponent<Rigidbody>();
            Vector3 before = rb.position;
            if (region == BiomeType.Lung)
                Call(e.GetComponentInParent<LungBossPattern>(), "MoveBrotherPhase1", 0, e);
            else
            {
                object pattern = region == BiomeType.Intestine ? (object)e.GetComponent<IntestineBossPattern>()
                                 : region == BiomeType.Liver   ? (object)e.GetComponent<LiverBossPattern>()
                                                               : e.GetComponent<StomachBossPattern>();
                bool wasActive = Get<bool>(pattern, "encounterActive");
                Set(pattern, "encounterActive", true);
                try
                {
                    Call(pattern, "LateUpdate");
                }
                finally
                {
                    Set(pattern, "encounterActive", wasActive);
                }
            }
            var step = rb.position - before;
            step.y = 0;
            return step.magnitude;
        }

        private static IEnumerator CheckPair(EnemyController e, EnemySpawnRuleConfig rule,
                                             EnemySpawnRuleConfig donorRule, Vector3 lane, BiomeManager biome,
                                             bool boss)
        {
            foreach (var stray in EnemyController.ActiveEnemyControllers.ToArray())
                if (stray != null && stray != e && !stray.IsBossEncounter && !stray.IsDead)
                    stray.gameObject.SetActive(false);
            Reset("infected_host", "tentacle_colony");
            var stats = player.Stats.RuntimeStats;
            stats.SetBaseStat(CharacterStatType.AttackPower, 10);
            var row = new Row { biome = biome.BiomeType.ToString(),
                                id = rule.monsterDefinition.monsterId,
                                name = rule.name,
                                tier = rule.monsterDefinition.tier.ToString(),
                                donor = donorRule.name,
                                fullHp = e.Stats.CurrentHealth };
            r.rows.Add(row);
            var body = Body(e);
            if (body != null && body.sprite != null)
            {
                var bounds = ArtBounds(body.sprite);
                row.body = body.sprite.name;
                row.width = body.transform.TransformVector(Vector3.right * bounds.size.x).magnitude;
                row.height = body.transform.TransformVector(Vector3.up * bounds.size.y).magnitude;
            }
            row.speedBefore = e.Stats.MoveSpeed;
            row.freeStep = WalkStep(e);
            if (boss)
            {
                row.freePatternStep = RegionalMovementStep(e, biome.BiomeType);
                // The pooled bosses use Rigidbody interpolation. Synchronize their staged pose
                // before a same-frame query based on Transform positions.
                e.transform.position = e.GetComponent<Rigidbody>().position;
                player.SpawnAt(e.transform.position - Vector3.right * 2);
                Physics.SyncTransforms();
            }
            Coroutine capture = null;
            if (row.id == "normal.stomachoverfedsac" || row.id == "elite.s-01")
                capture = player.StartCoroutine(CaptureFight(row.id));
            Call(effects, "ApplyTentacleBind");
            row.bound = e.StatusEffects.IsSlowed;
            row.speedAfter = e.Stats.MoveSpeed;
            row.bindLoss = row.fullHp - e.Stats.CurrentHealth;
            row.slowStep = WalkStep(e);

            var art = e.transform.Find("TentacleColonyBind");
            row.visible = art != null && art.gameObject.activeInHierarchy;
            Check(row.bound && row.visible && Mathf.Approximately(e.StatusEffects.ActiveSlowRatio, .5f),
                  "active 076 slow and visual on " + row.id);
            Near(row.speedBefore * .5f, row.speedAfter, "076 speed " + row.id);
            if (boss)
            {
                row.slowPatternStep = RegionalMovementStep(e, biome.BiomeType);
                Check(row.freePatternStep > .001f, "regional boss pattern locomotion moves " + row.id);
                Near(row.freePatternStep * .5f, row.slowPatternStep, "native regional locomotion halved " + row.id,
                     .0004f);
            }
            Check(row.freeStep > .001f, "walk moved " + row.id);
            Near(row.freeStep * .5f, row.slowStep, "controlled ordinary walk " + row.id, .001f);
            Near(1, row.bindLoss, "actual bind HP loss " + row.id);
            yield return new WaitForSeconds(.34f);
            yield return new WaitForEndOfFrame();
            row.capture = row.id + "-bound.jpg";
            Frame(Body(e), out row.boundPixel, out row.boundPixelSize);
            Capture(row.capture);
            // One nearby ordinary donor guarantees an ally while preserving the target's own damage gate.
            var donor = Spawn(donorRule, e.transform.position - Vector3.right * 3.0f, biome);
            var expectedBody = donor.Config.idleSprites?.FirstOrDefault() ?? Body(donor)?.sprite;
            Shoot(donor);
            var ally = Allies().Single();
            foreach (var stray in EnemyController.ActiveEnemyControllers.ToArray())
                if (stray != null && stray != e && stray != donor && !stray.IsBossEncounter && !stray.IsDead)
                    stray.gameObject.SetActive(false);
            var allyBody = ally.transform.Find("InfectedBody").GetComponent<SpriteRenderer>();
            Check(expectedBody != null && allyBody.sprite == expectedBody,
                  "ally uses the defeated normal monster's sprite " + row.donor);
            row.hostBody = allyBody.sprite.name;
            var ab = ArtBounds(allyBody.sprite);
            row.allyWidth = allyBody.transform.TransformVector(Vector3.right * ab.size.x).magnitude;
            row.allyHeight = allyBody.transform.TransformVector(Vector3.up * ab.size.y).magnitude;
            row.markerGap = Vector3.Dot(allyBody.transform.Find("AllyChevron").position -
                                            allyBody.transform.TransformPoint(new Vector3(ab.center.x, ab.max.y)),
                                        allyBody.transform.up);
            float hp = e.Stats.CurrentHealth;
            // For fragile normal monsters keep the native HP pool and use a separate identical actor for conversion if
            // needed.
            var allyBorn = ally.transform.position;
            double deadline = Time.timeAsDouble + 1.5;
            while (Time.timeAsDouble < deadline && e != null && e.gameObject.activeInHierarchy && !e.IsDead &&
                   e.Stats.CurrentHealth == hp)
                yield return null;
            row.allyLoss = e != null && e.Stats != null ? hp - e.Stats.CurrentHealth : hp;
            row.allyConnected = row.allyLoss > 0;
            var travel = ally.transform.position - allyBorn;
            travel.y = 0;
            row.allyApproach = travel.magnitude;
            Check(row.allyApproach > .5f, "ally physically closes distance " + row.id);
            Near(3, row.allyLoss, "actual allied strike " + row.id);
            inv.RemoveItem("infected_host");
            Acquire("infected_host");
            if (!boss && (e == null || !e.gameObject.activeInHierarchy || e.IsDead))
                e = Spawn(rule, lane + Vector3.right * 2, biome);
            if (boss)
            {
                // Inspect the established XZ anchor rule on wide enemies near its exterior boundary.
                inv.RemoveItem("tentacle_colony");
                Acquire("tentacle_colony");
                Vector3 original = player.transform.position;
                Vector3 probe = e.transform.position + Vector3.right * 5.75f;
                probe.y = biome.GetGroundHeight(probe) + .2f;
                player.SpawnAt(probe);
                row.edgeCenter =
                    new Vector2(probe.x - e.transform.position.x, probe.z - e.transform.position.z).magnitude;
                row.edgeHitbox = HorizontalDistance(e, probe);
                Call(effects, "ApplyTentacleBind");
                row.edgeBound = e.StatusEffects.IsSlowed;
                Check(row.edgeCenter > 5.5f && !row.edgeBound, "outside anchor does not bind " + row.id);
                player.SpawnAt(original);
            }
            if (rule.monsterDefinition.tier == MonsterTier.Normal)
            {
                Set(effects, "infectedHostChance", .15f);
                var miss = Spawn(rule, lane - Vector3.right * 1.5f, biome);
                ShootAtRoll(miss, false);
                row.failedRollStayedEmpty = (miss.IsDead || !miss.gameObject.activeInHierarchy) && Allies().Length == 0;
                Check(row.failedRollStayedEmpty, "above-threshold roll rejected " + row.id);
                if (miss.gameObject.activeSelf)
                    miss.ReleaseToPool();
                ShootAtRoll(e, true);
                Set(effects, "infectedHostChance", 1f);
            }
            else
                Shoot(e);
            row.killed = e == null || !e.gameObject.activeInHierarchy || e.IsDead;
            row.infected = Allies().Length != 0;
            Check(row.killed, "actual credited defeat " + row.id);
            Check(row.infected == (rule.monsterDefinition.tier == MonsterTier.Normal), "074 eligibility " + row.id);
            if (row.infected)
            {
                yield return new WaitForSeconds(.42f);
                yield return new WaitForEndOfFrame();
                var rendered = Allies().Single().transform.Find("InfectedBody").GetComponent<SpriteRenderer>();
                Check(rendered.gameObject.activeInHierarchy && rendered.sprite != null &&
                          rendered.transform.Find("AllyChevron").GetComponent<SpriteRenderer>().enabled,
                      "converted silhouette and friendly marker " + row.id);
                Frame(rendered, out row.hostPixel, out row.hostPixelSize);
                row.conversionCapture = row.id + "-converted.jpg";
                Capture(row.conversionCapture);
            }
            inv.RemoveItem("infected_host");
            if (!boss && e != null && e.gameObject.activeSelf)
                e.ReleaseToPool();
            if (donor != null && donor.gameObject.activeSelf)
                donor.ReleaseToPool();
            if (capture != null)
                player.StopCoroutine(capture);
            // Do not re-enable an arena or its remaining group actors while advancing scenes.
        }
        private static float HorizontalDistance(EnemyController e, Vector3 point)
        {
            var shape = e.GetComponent<EnemyReceivingShape>();
            float min = float.PositiveInfinity;
            void Include(Bounds b)
            {
                Vector3 p = b.ClosestPoint(new Vector3(point.x, b.center.y, point.z));
                min = Mathf.Min(min, new Vector2(p.x - point.x, p.z - point.z).magnitude);
            }
            if (shape != null && shape.HasCustom)
            {
                for (int i = 0; i < shape.ShapeCount; i++)
                    if (shape.IsEnabled(i, ~0))
                        Include(shape.GetBounds(i));
            }
            else
                Include(e.GetComponent<Collider>().bounds);
            return min;
        }
        private static void Frame(SpriteRenderer body, out Vector2 center, out Vector2 size)
        {
            Check(body != null && body.sprite != null && body.enabled && body.gameObject.activeInHierarchy,
                  "renderable body");
            var b = ArtBounds(body.sprite);
            var cam = DontStarveCamera.GetActiveCamera();
            Vector3 a = cam.WorldToScreenPoint(body.transform.TransformPoint(b.min));
            Vector3 z = cam.WorldToScreenPoint(body.transform.TransformPoint(b.max));
            center = new Vector2((a.x + z.x) * .5f, Screen.height - (a.y + z.y) * .5f);
            size = new Vector2(Mathf.Abs(a.x - z.x), Mathf.Abs(a.y - z.y));
        }
        private static void Near(float a, float b, string label,
                                 float tolerance = .002f) => Check(Mathf.Abs(a - b) <= tolerance,
                                                                   label + " " + a + " / " + b);
        private static IEnumerator CaptureFight(string monsterId)
        {
            Directory.CreateDirectory(Path.Combine(folder, monsterId));
            for (int frame = 0; ; frame++)
            {
                yield return new WaitForEndOfFrame();
                if (frame % 2 == 0)
                    Capture(Path.Combine(monsterId, (frame / 2).ToString("D3") + ".jpg"));
            }
        }

        private static void Capture(string file)
        {
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, file), shot.EncodeToJPG(92));
            UnityEngine.Object.Destroy(shot);
        }
    }
}
