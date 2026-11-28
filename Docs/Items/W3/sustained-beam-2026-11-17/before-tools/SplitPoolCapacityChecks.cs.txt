using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NecrocisEditor
{
    // Isolated Edit Mode capacity regression; full split spawning is tested in SplitCombatChecks.
    public static class SplitPoolCapacityChecks
    {
        [Serializable] private sealed class Report
        {
            public string status, failure;
            public int parents, children, finalPoolCount;
            public bool capacityApiPresent;
        }
        public static void Run()
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            if (!Application.isBatchMode || !File.Exists(Path.Combine(root, ".w0-isolated-project.json")))
                throw new InvalidOperationException("Marked isolated batch project required.");
            var args = Environment.GetCommandLineArgs();
            int argument = Array.IndexOf(args, "-splitPoolReport");
            if (argument < 0 || argument + 1 >= args.Length) throw new ArgumentException("-splitPoolReport required");
            string output = Path.GetFullPath(args[argument + 1]);
            if (output.StartsWith(Path.Combine(root, "Assets") + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new ArgumentException("Report must be outside Assets.");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = new Report();
            var held = new List<GameObject>();
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Hub.unity", OpenSceneMode.Single);
                var pool = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<PlayerProjectilePool>(true)).Single();
                var ensure = typeof(PlayerProjectilePool).GetMethod("EnsureInactiveCapacity", BindingFlags.Instance | BindingFlags.Public);
                report.capacityApiPresent = ensure != null;
                for (int i = 0; i < 4; i++) if (Take(pool, held)) report.parents++;
                for (int i = 0; i < 4; i++)
                {
                    // The same fixture can demonstrate the pre-fix shortage without requiring the new API to compile.
                    if (ensure != null && !(bool)ensure.Invoke(pool, new object[] { 2 }))
                        throw new InvalidOperationException("Split pair capacity could not be prepared.");
                    for (int child = 0; child < 2; child++) if (Take(pool, held)) report.children++;
                }
                report.finalPoolCount = pool.PooledCount;
                if (report.parents != 4 || report.children != 8)
                    throw new InvalidOperationException("Four live parents require eight children; actual children=" + report.children);
                report.status = "PASS";
            }
            catch (Exception error) { report.status = "FAIL"; report.failure = error.ToString(); }
            finally { foreach (var go in held) if (go != null) go.SetActive(false); }
            File.WriteAllText(output, JsonUtility.ToJson(report, true));
            EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
        }
        private static bool Take(PlayerProjectilePool pool, List<GameObject> held)
        {
            var go = pool.GetPooledObject();
            if (go == null) return false;
            go.SetActive(true); held.Add(go); return true;
        }
    }
}
