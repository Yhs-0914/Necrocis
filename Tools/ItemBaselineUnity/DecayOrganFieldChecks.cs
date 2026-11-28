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
    public static class DecayOrganFieldChecks
    {
        private const string Id = "decay_organ";
        [Serializable]
        private class Frame
        {
            public int frame;
            public double elapsed, seconds;
            public float distance, targetHealth;
            public bool combat;
        }
        [Serializable]
        private class Contact
        {
            public string attack;
            public int frame;
            public double elapsed;
            public float damage, hpLost;
        }
        [Serializable]
        private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public double preRoll, firstCap, savedOutside, restoredOutside;
            public List<Frame> frames = new List<Frame>();
            public List<Contact> hits = new List<Contact>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("decayField", report, RunTrials, allowGameView: true);
        }

        private static IEnumerator RunTrials(PlayerController owner)
        {
            Begin(owner);
            Reset();
            float originalFixed = Time.fixedDeltaTime;
            Time.captureDeltaTime = Time.fixedDeltaTime = 1f / 60;
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                             .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
                yield return null;
            for (int i = 0; i < 60; i++)
                yield return null;
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            report.entryHeightAboveTerrain = entry.y - biome.GetGroundHeight(entry);
            var lane = FindFlatFieldLane(biome, entry, report.entryHeightAboveTerrain, -10, 10);
            foreach (var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
                s.enabled = false;
            foreach (var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
                s.enabled = false;
            foreach (var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
                h.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
                if (e != null)
                    e.gameObject.SetActive(false);
            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                           .GetEnemySpawnRules()
                           .First(r => r.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var camera = DontStarveCamera.GetActiveCamera();
            camera.orthographicSize = 7.5f;
            var original = InputSystem.settings;
            var settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("DecayField");
            try
            {
                var start = lane + Vector3.right * 6f;
                owner.SpawnAt(start);
                owner.FaceDirection(PlayerController.Direction.Right);
                var stats = owner.Stats.RuntimeStats;
                stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
                stats.SetCurrentHealth(10);
                stats.SetBaseStat(CharacterStatType.AttackPower, 10);
                stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
                yield return new WaitForSeconds(2);
                var mouth = FieldMuzzle(owner);
                var pos = mouth;
                pos.x = owner.transform.position.x + 1.6f;
                pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
                EnemyController FieldEnemy(string name, Vector3 position, float hp)
                {
                    var obj = new GameObject(name);
                    fixtures.Add(obj);
                    var foe = obj.AddComponent<EnemyController>();
                    foe.Configure(null, rule, position, position,
                                  new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                                                            catalog.progression, 0));
                    foe.SetAiSuppressed(true);
                    foe.SuppressExperienceReward = true;
                    foe.Stats.SetCurrentHealth(hp);
                    return foe;
                }
                var target = FieldEnemy("065 field BCell", pos, 100);
                target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
                target.ChangeState(EnemyChaseState.Instance);
                var ui = owner.GetComponent<PlayerItemInventoryUI>();
                Check(ui.RequestReward(new[] { Id },
                                       _ =>
                                       {}),
                      "open 065 reward");
                Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Check(inv.ContainsItem(Id) && !ui.IsOpen, "selected actual 065 reward");
                double Elapsed() => inv.CaptureSavedItems().Single(x => x.itemId == Id).decayOrganElapsedSeconds;
                Time.fixedDeltaTime = Time.captureDeltaTime = .25f;
                while (Elapsed() < 86d)
                    yield return null;
                report.preRoll = Elapsed();
                Time.captureDeltaTime = Time.fixedDeltaTime = 1f / 60;
                string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(folder);
                int tick = 0;
                double begin = Time.timeAsDouble;
                Contact last = null;
                var gate = new Gate();
                void HealthChanged(CharacterStats _, CharacterHealthChangedEventArgs e)
                {
                    if (last != null && e.PreviousValue > e.CurrentValue)
                        last.hpLost += e.PreviousValue - e.CurrentValue;
                }
                target.Stats.HealthChanged += HealthChanged;
                using (target.BindDamageGate(gate))
                {
                    gate.Callback = source =>
                    {
                        string id = source.EffectId;
                        if (!id.Contains("basic/melee") && !id.Contains("basic/ranged"))
                            throw new InvalidOperationException(id);
                        last = new Contact { attack = id.Contains("melee") ? "Q" : "W", frame = tick, elapsed = Elapsed(),
                                             damage = gate.Hits.Last().damage };
                        report.hits.Add(last);
                    };
                    try
                    {
                        for (tick = 0; tick < 642; tick++)
                        {
                            if (tick == 210)
                            {
                                report.savedOutside = Elapsed();
                                Check(SaveService.TrySaveActiveRun(out var why), "save outside combat in biome " + why);
                            }
                            if (tick == 250)
                            {
                                SaveService.UseStorageRootForTests(report.saveRoot);
                                Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                                          SaveService.TryRestorePendingSession(out _, out why),
                                      "actual biome continue " + why);
                                // Use the same controlled attack power on both sides of the run restore.
                                stats.SetBaseStat(CharacterStatType.AttackPower, 10);
                                report.restoredOutside = Elapsed();
                                Check(Math.Abs(report.restoredOutside - report.savedOutside) < .00002,
                                      "offline and out-of-combat time did not advance");
                            }
                            if (tick == 522)
                            {
                                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                                Time.fixedDeltaTime = Time.captureDeltaTime = .25f;
                                while (Elapsed() < 540)
                                    yield return null;
                                report.firstCap = Elapsed();
                                Time.fixedDeltaTime = Time.captureDeltaTime = 1f / 60;
                            }
                            bool q = tick == 9 || tick == 377 || tick == 454 || tick == 540;
                            bool w = tick == 44 || tick == 382 || tick == 490 || tick == 585;
                            var keys = tick >= 60 && tick < 160    ? new KeyboardState(Key.LeftArrow)
                                       : tick >= 272 && tick < 372 ? new KeyboardState(Key.RightArrow)
                                       : q                         ? new KeyboardState(Key.Q)
                                       : w                         ? new KeyboardState(Key.W)
                                                                   : new KeyboardState();
                            InputSystem.QueueStateEvent(keyboard, keys);
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            var delta = target.transform.position - owner.transform.position;
                            delta.y = 0;
                            report.frames.Add(new Frame { frame = tick, seconds = Time.timeAsDouble - begin, elapsed = Elapsed(),
                                                          distance = delta.magnitude, combat = (bool)Call(effects, "IsInCombat"),
                                                          targetHealth = target.Stats.CurrentHealth });
                            if (tick % 2 == 0)
                            {
                                var texture = ScreenCapture.CaptureScreenshotAsTexture();
                                File.WriteAllBytes(Path.Combine(folder, (tick / 2).ToString("D3") + ".jpg"), texture.EncodeToJPG(93));
                                UnityEngine.Object.Destroy(texture);
                            }
                        }
                    }
                    finally
                    {
                        target.Stats.HealthChanged -= HealthChanged;
                    }
                }
                Check(report.hits.Select(h => h.attack).SequenceEqual(new[] { "Q", "W", "Q", "W", "Q", "W", "Q", "W" }),
                      "all eight real key presses hit same BCell: " + string.Join(",", report.hits.Select(h => h.attack)));
                for (int i = 0; i < 8; i++)
                    Equal(i < 4 ? 10f : i < 6 ? 10.5f : 13f, report.hits[i].damage, "actual Q/W damage " + i);
                Check(report.frames.Skip(165).Take(105).All(v => !v.combat && Math.Abs(v.elapsed - report.savedOutside) < .00002),
                      "outside radius no progress through save and continue");
                Check(report.frames.Last().elapsed == 540 && report.frames.Last().combat, "still in combat after reaching cap");
                Check(Mathf.Abs(owner.transform.position.y - biome.GetGroundHeight(owner.transform.position) -
                                report.entryHeightAboveTerrain) < .01f,
                      "native player height");
            }
            finally
            {
                Time.fixedDeltaTime = originalFixed;
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
            }
            Reset();
            SceneLoader.Instance.ReturnToHub();
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading)
                yield return null;
        }
    }
}
