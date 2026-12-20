// Read-only Editor checks. Copy into an isolated project's Editor/W0 folder.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Necrocis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NecrocisEditor
{
    public static class DescriptionValueChecks
    {
        private const float ExecutionThreshold = 0.10f;
        private const string HubPath = "Assets/_Project/Scenes/Hub.unity";
        private const string FallbackPath = "Assets/_Project/Art/Generated/FinalBoss/FinalBossPlayerFallback.prefab";
        private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [Serializable] private sealed class IsolationMarker
        {
            public string sourceRoot = string.Empty;
            public string projectRoot = string.Empty;
        }
        [Serializable] private sealed class Manifest
        {
            public int schemaVersion = 1;
            public int expectedApprovedFieldCount;
            public List<ApprovedField> approvedFields = new List<ApprovedField>();
            public List<UnmappedField> unmappedFields = new List<UnmappedField>();
        }
        [Serializable] private sealed class ApprovedField
        {
            public string field = string.Empty;
            public double targetValue = double.NaN;
            public string itemId = string.Empty;
            public string approvedDescription = string.Empty;
        }
        [Serializable] private sealed class UnmappedField
        {
            public string field = string.Empty;
            public double expectedHubValue = double.NaN;
        }
        [Serializable] private sealed class ValueResult
        {
            public string field, itemId, approvedDescription;
            public double expected, hubSerialized, fallbackSerialized;
        }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, manifestPath;
            public string scope = "Read-only Edit Mode serialized values, in-memory catalog normalization, selected getters and deterministic HP-threshold queries. Not full combat or UI rendering.";
            public bool assetsUnchanged;
            public int approvedFieldCount, unmappedFieldCount;
            public List<string> checks = new List<string>();
            public List<string> failures = new List<string>();
            public List<string> diagnostics = new List<string>();
            public List<ValueResult> values = new List<ValueResult>();
        }

        public static void Run()
        {
            string projectRoot = RequireIsolatedCopy();
            string mapPath = RequiredArgument("-descriptionMap");
            string reportPath = Path.GetFullPath(Argument("-descriptionReport") ?? "output/description-values.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets"))
                || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Description reports cannot be written inside project assets/settings.");

            var report = new Report
            {
                unityVersion = Application.unityVersion,
                projectRoot = projectRoot,
                manifestPath = Path.GetFullPath(mapPath)
            };
            string hubHash = FileHash(HubPath), fallbackHash = FileHash(FallbackPath);
            try
            {
                var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(report.manifestPath));
                ValidateManifest(manifest);
                report.approvedFieldCount = manifest.approvedFields.Count;
                report.unmappedFieldCount = manifest.unmappedFields.Count;
                CheckRejectedManifests(manifest.approvedFields[0], report);

                Scene scene = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
                var effects = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlayerItemCombatEffects>(true)).ToArray();
                Require(effects.Length == 1, "Hub contains exactly one item-effect component");
                var hub = effects[0];
                var manager = hub.GetComponent<PlayerItemManager>();
                Require(manager != null, "Hub item manager is on the same authored player");
                Require(manager.ItemEntries.Select(entry => entry.ItemId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == manager.ItemEntries.Count,
                    "serialized Hub entry IDs are unique");
                var fallbackRoot = AssetDatabase.LoadAssetAtPath<GameObject>(FallbackPath);
                Require(fallbackRoot != null, "fallback prefab loads");
                var fallbackComponents = fallbackRoot.GetComponentsInChildren<PlayerItemCombatEffects>(true);
                Require(fallbackComponents.Length == 1, "fallback contains exactly one item-effect component");
                var fallback = fallbackComponents[0];
                var hubObject = new SerializedObject(hub);
                var fallbackObject = new SerializedObject(fallback);
                hubObject.Update();
                fallbackObject.Update();

                // RebuildCatalog is the real normalization path; only this loaded scene instance changes.
                // No SetDirty/SaveScene/SaveAssets call is made, and source file hashes are checked below.
                ItemGameplayBindings.Register();
                manager.RebuildCatalog();
                foreach (var field in manifest.approvedFields)
                {
                    var definition = ItemDefinitions.All.Single(entry => string.Equals(entry.ItemId, field.itemId, StringComparison.OrdinalIgnoreCase));
                    Check(string.Equals(definition.LegacyDescription, field.approvedDescription, StringComparison.Ordinal),
                        "approved description remains unchanged: " + field.itemId, report);
                    var entries = manager.ItemEntries.Where(entry => string.Equals(entry.ItemId, field.itemId, StringComparison.OrdinalIgnoreCase)).ToArray();
                    Require(entries.Length == 1, "approved item is present exactly once in Hub: " + field.itemId);
                    Check(entries[0].DescriptionMode == ItemDescriptionMode.Custom, "normalized description is Custom: " + field.itemId, report);
                    Check(string.Equals(entries[0].Description, field.approvedDescription, StringComparison.Ordinal),
                        "normalized Hub description matches approved text: " + field.itemId, report);
                    var value = new ValueResult
                    {
                        field = field.field,
                        itemId = field.itemId,
                        approvedDescription = field.approvedDescription,
                        expected = field.targetValue,
                        hubSerialized = ReadNumeric(hubObject, field.field),
                        fallbackSerialized = ReadNumeric(fallbackObject, field.field)
                    };
                    report.values.Add(value);
                    Equal(value.expected, value.hubSerialized, "Hub approved value: " + field.field, report);
                    Equal(value.expected, value.fallbackSerialized, "fallback approved value: " + field.field, report);
                }
                foreach (var field in manifest.unmappedFields)
                    Equal(field.expectedHubValue, ReadNumeric(hubObject, field.field), "unmapped Hub value preserved: " + field.field, report);

                CheckGetters(hub, manifest, report);
                CheckExecutionThreshold(hub, report);
                CheckExecutionAutoDescription(report);
            }
            catch (Exception error)
            {
                report.failure = error.ToString();
                report.failures.Add("Check execution failed: " + error.Message);
            }
            finally
            {
                report.assetsUnchanged = FileHash(HubPath) == hubHash && FileHash(FallbackPath) == fallbackHash;
                Check(report.assetsUnchanged, "Hub and fallback files unchanged by checks", report);
                report.status = report.failures.Count == 0 ? "PASS" : "FAIL";
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
                Debug.Log("[DescriptionValueChecks] " + report.status + ": " + report.checks.Count + " checks, " + report.failures.Count + " failures");
                EditorApplication.Exit(report.failures.Count == 0 ? 0 : 1);
            }
        }

        private static void ValidateManifest(Manifest manifest)
        {
            Require(manifest != null && manifest.schemaVersion == 1, "manifest schemaVersion must be 1");
            Require(manifest.approvedFields != null && manifest.approvedFields.Count > 0, "manifest approvedFields cannot be empty");
            Require(manifest.expectedApprovedFieldCount == 0 || manifest.expectedApprovedFieldCount == manifest.approvedFields.Count,
                "manifest approved count mismatch");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in manifest.approvedFields)
            {
                Require(field != null && !string.IsNullOrWhiteSpace(field.field), "mapping field required");
                Require(names.Add(field.field), "duplicate mapping field: " + field.field);
                ValidateNumericField(field.field, field.targetValue);
                Require(!string.IsNullOrWhiteSpace(field.itemId) && ItemDefinitions.TryGet(field.itemId, out _), "unknown item ID: " + field.itemId);
                Require(!string.IsNullOrWhiteSpace(field.approvedDescription), "approved description required: " + field.itemId);
            }
            if (manifest.unmappedFields == null) manifest.unmappedFields = new List<UnmappedField>();
            foreach (var field in manifest.unmappedFields)
            {
                Require(field != null && !string.IsNullOrWhiteSpace(field.field), "unmapped field required");
                Require(names.Add(field.field), "field cannot be both approved/unmapped or repeated: " + field.field);
                ValidateNumericField(field.field, field.expectedHubValue);
            }
        }

        private static void ValidateNumericField(string name, double value)
        {
            Require(!double.IsNaN(value) && !double.IsInfinity(value), "finite numeric target required: " + name);
            var field = typeof(PlayerItemCombatEffects).GetField(name, InstanceFields);
            Require(field != null && field.IsDefined(typeof(SerializeField), false)
                && (field.FieldType == typeof(int) || field.FieldType == typeof(float)), "unsupported/missing serialized field: " + name);
            if (field.FieldType == typeof(int))
                Require(value == Math.Truncate(value) && value >= int.MinValue && value <= int.MaxValue, "int target is not integral/in range: " + name);
        }

        private static double ReadNumeric(SerializedObject value, string name)
        {
            var property = value.FindProperty(name);
            Require(property != null, "SerializedProperty missing: " + name);
            if (property.propertyType == SerializedPropertyType.Integer) return property.intValue;
            if (property.propertyType == SerializedPropertyType.Float) return property.doubleValue;
            throw new InvalidOperationException("Unsupported SerializedProperty type: " + name);
        }

        private static void CheckGetters(PlayerItemCombatEffects effects, Manifest manifest, Report report)
        {
            var expected = manifest.approvedFields.ToDictionary(row => row.field, row => row.targetValue);
            Getter("doubleShotDamageMultiplier", () => effects.GetForwardProjectileDamageMultiplier(2));
            Getter("tripleShotDamageMultiplier", () => effects.GetForwardProjectileDamageMultiplier(3));
            Getter("backShotDamageMultiplier", () => effects.GetBackShotDamageMultiplier());
            Getter("boomerangRepeatHitDamageMultiplier", () => effects.GetBoomerangRepeatHitDamageMultiplier());
            Getter("splitDamageMultiplier", () => effects.GetSplitDamageMultiplier());
            Getter("cellProliferationDamageMultiplier", () => effects.CellProliferationDamageMultiplier);
            void Getter(string field, Func<float> read)
            {
                if (expected.TryGetValue(field, out double value)) Equal(value, read(), "runtime getter consumes approved value: " + field, report);
            }
        }

        private static void CheckExecutionThreshold(PlayerItemCombatEffects effects, Report report)
        {
            var below = typeof(PlayerItemCombatEffects).GetMethod("IsEnemyBelowHealthRatio", InstanceFields);
            var above = typeof(PlayerItemCombatEffects).GetMethod("IsEnemyAboveHealthRatio", InstanceFields);
            var statsField = typeof(EnemyController).GetField("stats", InstanceFields);
            Require(below != null && above != null && statsField != null, "actual enemy health-ratio query entrypoints exist");
            var owner = new GameObject("DescriptionValueChecks.Threshold") { hideFlags = HideFlags.HideAndDontSave };
            owner.SetActive(false);
            try
            {
                var enemy = owner.AddComponent<EnemyController>();
                var stats = owner.GetComponent<CharacterStats>() ?? owner.AddComponent<CharacterStats>();
                statsField.SetValue(enemy, stats);
                stats.ConfigureBaseStats(new CharacterStatValue(CharacterStatType.MaxHealth, 100));
                foreach (int health in new[] { 9, 10, 11 })
                {
                    stats.SetCurrentHealth(health);
                    float normalized = stats.CurrentHealth / stats.MaxHealth;
                    report.diagnostics.Add("below HP=" + stats.CurrentHealth.ToString("R", CultureInfo.InvariantCulture)
                        + " max=" + stats.MaxHealth.ToString("R", CultureInfo.InvariantCulture)
                        + " storedRatio=" + normalized.ToString("R", CultureInfo.InvariantCulture)
                        + " ratioBits=" + BitConverter.ToInt32(BitConverter.GetBytes(normalized), 0).ToString("X8")
                        + " thresholdBits=" + BitConverter.ToInt32(BitConverter.GetBytes(ExecutionThreshold), 0).ToString("X8")
                        + " compareTo=" + normalized.CompareTo(ExecutionThreshold)
                        + " doubleRatio=" + ((double)stats.CurrentHealth / stats.MaxHealth).ToString("R", CultureInfo.InvariantCulture));
                    bool actual = (bool)below.Invoke(effects, new object[] { enemy, ExecutionThreshold });
                    Check(actual == (health < 10), "execution below 10% boundary at HP=" + health, report);
                }
                foreach (int health in new[] { 59, 60, 61 })
                {
                    stats.SetCurrentHealth(health);
                    float normalized = stats.CurrentHealth / stats.MaxHealth;
                    report.diagnostics.Add("above HP=" + stats.CurrentHealth.ToString("R", CultureInfo.InvariantCulture)
                        + " max=" + stats.MaxHealth.ToString("R", CultureInfo.InvariantCulture)
                        + " storedRatio=" + normalized.ToString("R", CultureInfo.InvariantCulture)
                        + " ratioBits=" + BitConverter.ToInt32(BitConverter.GetBytes(normalized), 0).ToString("X8")
                        + " thresholdBits=" + BitConverter.ToInt32(BitConverter.GetBytes(0.60f), 0).ToString("X8")
                        + " compareTo=" + normalized.CompareTo(0.60f)
                        + " doubleRatio=" + ((double)stats.CurrentHealth / stats.MaxHealth).ToString("R", CultureInfo.InvariantCulture));
                    bool actual = (bool)above.Invoke(effects, new object[] { enemy, 0.60f });
                    Check(actual == (health >= 60), "heart-sniper at-least60% boundary at HP=" + health, report);
                }
                foreach (int maximum in new[] { 1600, 1000000 })
                {
                    stats.ConfigureBaseStats(new CharacterStatValue(CharacterStatType.MaxHealth, maximum));
                    int tenPercent = maximum / 10;
                    int sixtyPercent = maximum * 6 / 10;
                    foreach (int delta in new[] { -1, 0, 1 })
                    {
                        stats.SetCurrentHealth(tenPercent + delta);
                        bool actualBelow = (bool)below.Invoke(effects, new object[] { enemy, ExecutionThreshold });
                        Check(actualBelow == (delta < 0), "strict 10% max=" + maximum + " deltaHP=" + delta, report);
                        stats.SetCurrentHealth(sixtyPercent + delta);
                        bool actualAbove = (bool)above.Invoke(effects, new object[] { enemy, 0.60f });
                        Check(actualAbove == (delta >= 0), "inclusive60% max=" + maximum + " deltaHP=" + delta, report);
                    }
                }
                Check(!(bool)below.Invoke(effects, new object[] { enemy, float.NaN }), "below query keeps NaN comparison false", report);
                Check(!(bool)above.Invoke(effects, new object[] { enemy, float.NaN }), "above query keeps NaN comparison false", report);
                stats.ConfigureBaseStats(new CharacterStatValue(CharacterStatType.MaxHealth, 0));
                Check(!(bool)below.Invoke(effects, new object[] { enemy, ExecutionThreshold }), "below query rejects zero MaxHealth", report);
                Check(!(bool)above.Invoke(effects, new object[] { enemy, 0.60f }), "above query rejects zero MaxHealth", report);
                Check(!(bool)below.Invoke(effects, new object[] { null, ExecutionThreshold }), "below query rejects null target", report);
                Check(!(bool)above.Invoke(effects, new object[] { null, 0.60f }), "above query rejects null target", report);
            }
            finally { UnityEngine.Object.DestroyImmediate(owner); }
        }

        private static void CheckExecutionAutoDescription(Report report)
        {
            var values = (ItemDescriptionValues)Activator.CreateInstance(typeof(ItemDescriptionValues), true);
            foreach (var pair in new Dictionary<string, float>
            {
                { "executionInstinctHealthThreshold", ExecutionThreshold },
                { "executionInstinctChance", 0.20f },
                { "executionInstinctBossDamageMultiplier", 1.5f }
            })
            {
                var property = typeof(ItemDescriptionValues).GetProperty(pair.Key, InstanceFields);
                Require(property != null, "description value property exists: " + pair.Key);
                property.SetValue(values, pair.Value);
            }
            var describe = typeof(ItemDescriptionReadModel).GetMethod("DescribeEffect", BindingFlags.Static | BindingFlags.NonPublic);
            Require(describe != null, "actual Auto description formatter exists");
            string text = (string)describe.Invoke(null, new object[] { PlayerItemIds.ExecutionInstinctId, values });
            Check(text != null && text.Contains("10% 미만") && !text.Contains("이하"), "Auto description uses the same strict threshold", report);
            Check(text != null && text.Contains("20% 확률") && text.Contains("50%를 추가"),
                "Auto description shows the approved proc chance and boss bonus", report);
        }

        private static void CheckRejectedManifests(ApprovedField valid, Report report)
        {
            ApprovedField Copy() => new ApprovedField { field = valid.field, targetValue = valid.targetValue, itemId = valid.itemId, approvedDescription = valid.approvedDescription };
            var duplicate = Copy();
            Reject(new Manifest { approvedFields = new List<ApprovedField> { duplicate, Copy() } }, "duplicate field mapping");
            var unknownField = Copy(); unknownField.field = "notARealSerializedItemField";
            Reject(new Manifest { approvedFields = new List<ApprovedField> { unknownField } }, "unknown field mapping");
            var unknownId = Copy(); unknownId.itemId = "not_a_real_item_id";
            Reject(new Manifest { approvedFields = new List<ApprovedField> { unknownId } }, "unknown item mapping");
            var missingTarget = Copy(); missingTarget.targetValue = double.NaN;
            Reject(new Manifest { approvedFields = new List<ApprovedField> { missingTarget } }, "missing/non-finite target");
            void Reject(Manifest invalid, string message)
            {
                bool rejected = false;
                try { ValidateManifest(invalid); }
                catch (InvalidOperationException) { rejected = true; }
                Check(rejected, "manifest guard: " + message, report);
            }
        }

        private static string RequireIsolatedCopy()
        {
            Require(Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode, "isolated batch Edit Mode required");
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string markerPath = Path.Combine(root, ".w0-isolated-project.json");
            Require(File.Exists(markerPath), "isolated project marker missing");
            var marker = JsonUtility.FromJson<IsolationMarker>(File.ReadAllText(markerPath));
            Require(marker != null && !string.IsNullOrEmpty(marker.sourceRoot) && !string.IsNullOrEmpty(marker.projectRoot)
                && Path.GetFullPath(marker.projectRoot) == root && Path.GetFullPath(marker.sourceRoot) != root, "isolated project marker invalid");
            return root;
        }
        private static bool Within(string value, string directory)
            => value == directory || value.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        private static string RequiredArgument(string name)
        {
            string value = Argument(name);
            Require(!string.IsNullOrWhiteSpace(value), name + " is required");
            return value;
        }
        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
        private static string FileHash(string file)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(file))).Replace("-", string.Empty);
        }
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        private static void Check(bool condition, string message, Report report)
        {
            if (condition) report.checks.Add(message);
            else report.failures.Add(message);
        }
        private static void Equal(double expected, double actual, string message, Report report)
        {
            double tolerance = Math.Max(0.000001, Math.Abs(expected) * 0.000001);
            Check(!double.IsNaN(actual) && !double.IsInfinity(actual) && Math.Abs(expected - actual) <= tolerance,
                message + " expected=" + expected.ToString("R", CultureInfo.InvariantCulture) + " actual=" + actual.ToString("R", CultureInfo.InvariantCulture), report);
        }
    }
}
