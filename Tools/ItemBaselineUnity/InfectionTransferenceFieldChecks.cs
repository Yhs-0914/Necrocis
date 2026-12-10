using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class InfectionTransferenceFieldChecks
    {
        private const string Infection = "infection_transference", Chain = "electric_neural_network";

        [Serializable]
        private sealed class Frame
        {
            public double elapsed, infectionLeft, chainLeft, buffSeconds;
            public int buffStacks;
            public float currentAttack, currentSpeed;
            public int speedStacks;
            public double speedSeconds;
            public int stage, infected, primaryKills, infectionTicks, electricHits;
            public int[] pods;
            public int flights, bursts;
            public bool blueArc;
            public float[] hp;
        }
        [Serializable]
        private sealed class Report : HubItemReport
        {
            public List<Frame> frames = new List<Frame>();
            public List<double> primaryKills = new List<double>(), infectionDeaths = new List<double>(),
                                electricDischarges = new List<double>();
            public float attackPower, baseSpeed, cappedWalkDistance, ordinaryWalkDistance;
            public float[] firstTickAmounts, directShots;
            public int dischargedAfterDelayedKill, combinedFrames;
        }

        public static void Run() => Start(false);
        public static void RunMacrophage() => Start(true);

        public static void RunGluttonous() => Start(true, true);

        private static void Start(bool trackMacrophage, bool trackGluttonous = false)
        {
            var report = new Report();
            HubItemPlayMode.Run(trackGluttonous ? "glutField" : trackMacrophage ? "macroField" : "infectionField", report,
                owner => Record(report, owner, trackMacrophage, trackGluttonous), allowGameView: true);
        }

        private static IEnumerator Record(Report r, PlayerController owner, bool trackMacrophage, bool trackGluttonous)
        {
            Begin(owner);
            Reset();
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                             .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
                yield return null;
            for (int i = 0; i < 45; i++)
                yield return null;
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -5, 7);
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
                spawner.enabled = false;
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(
                         FindObjectsSortMode.None))
                spawner.enabled = false;
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(
                         FindObjectsSortMode.None))
                hazard.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
                e.gameObject.SetActive(false);

            owner.SpawnAt(lane);
            owner.FaceDirection(PlayerController.Direction.Right);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
            r.attackPower = owner.Stats.AttackPower;
            r.baseSpeed = owner.MoveSpeed;
            owner.HealthComponent.GrantTemporaryInvincibility(20);
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 4 });
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            var pickups = trackGluttonous ? new[] { Chain, Infection, "macrophage", "gluttonous_organ" } : trackMacrophage ? new[] { Chain, Infection, "macrophage" } : new[] { Chain, Infection };
            foreach (var id in pickups)
            {
                for (int i = 0;
                     i < 120 && (Time.timeScale <= 0 || InputManager.Instance.Contexts.CanOpenAuxiliary != true); i++)
                    yield return null;
                Check(ui.RequestReward(new[] { id },
                                       _ =>
                                       {}),
                      "actual field reward " + id + " open=" + ui.IsOpen + " scale=" + Time.timeScale +
                          " acquirable=" + inv.CanAcquireItem(id));
                Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Check(inv.ContainsItem(id) && !ui.IsOpen, "selected field reward " + id);
            }
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var rules = AssetDatabase
                            .LoadAssetAtPath<EnemySpawnConfig>(
                                "Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                            .GetEnemySpawnRules()
                            .ToDictionary(rule => rule.name);
            Vector3 epicenter = FieldMuzzle(owner) + Vector3.right * 2;
            EnemyController Spawn(string species, float dx, float dz, int woundedHP = 0)
            {
                var rule = rules[species];
                var pos = epicenter + new Vector3(dx, 0, dz);
                pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
                var e = new GameObject("078 " + species).AddComponent<EnemyController>();
                e.Configure(null, rule, pos, pos,
                            new MonsterBalanceRuntime(rule.monsterDefinition,
                                                      catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                                                      catalog.progression, 0));
                e.SuppressExperienceReward = true;
                e.SetAiSuppressed(true);
                e.GetComponent<EnemyContactDamage>().enabled = false;
                if (woundedHP > 0)
                    e.Stats.SetCurrentHealth(woundedHP);
                return e;
            }
            var src = effects.GetItemHealthEffectSource(Infection, "poison");
            var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
            Directory.CreateDirectory(dir);
            DontStarveCamera.Instance.SnapToTarget();
            yield return new WaitForSeconds(.5f);
            float oldStep = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 32;
            double start = Time.timeAsDouble;
            var seen = new List<Gate>();
            var leases = new List<IDisposable>();
            Gate Watch(EnemyController e)
            {
                var gate = new Gate();
                seen.Add(gate);
                leases.Add(e.BindDamageGate(gate));
                return gate;
            }
            var direct = new List<Gate>();
            EnemyController Primary()
            {
                var e = Spawn("BCell", 0, 0);
                if (trackMacrophage) direct.Add(Watch(e));
                e.Defeated +=
                    _ => r.primaryKills.Add(Time.timeAsDouble - start);
                return e;
            }
            void Shot() => Call(attack, "RangedAttack");
            var stage = 1;
            var relay = Spawn("BCell", .2f, 1.4f, 1);
            var a = Spawn("Macrophage", -1.65f, 2.05f, 2);
            var b = Spawn("IntestineVillusHand", -3.5f, 1.25f);
            var c = Spawn("IntestineKnottedEel", 1.65f, -1.5f);
            var ensemble = new[] { a, b, c };
            var gates = ensemble.Select(Watch).ToArray();
            Watch(relay);
            Primary();
            a.Defeated +=
                _ => r.infectionDeaths.Add(Time.timeAsDouble - start);
            EnemyController primeNeighbor = null, lateVictim = null, witness = null;
            Gate witnessGate = null;
            int electricHits = 0;
            var previousInput = InputSystem.settings;
            InputSettings testInput = null;
            Keyboard keyboard = null;
            float previousFixedStep = Time.fixedDeltaTime;
            float startX = 0f;
            try
            {
                if (trackGluttonous)
                {
                    testInput = UnityEngine.Object.Instantiate(previousInput);
                    testInput.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    testInput.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    InputSystem.settings = testInput;
                    keyboard = InputSystem.AddDevice<Keyboard>("080 movement comparison");
                    Time.fixedDeltaTime = Time.captureDeltaTime;
                }
                int frameCount = trackGluttonous ? 743 : trackMacrophage ? 626 : 403;
                for (int n = 0; n < frameCount; n++)
                {
                    if (n == 14 || n == 184 || n == 308 || (trackMacrophage && n == 449) || (trackGluttonous && (n == 500 || n == 560)))
                        Shot();
                    if (n == 141)
                    {
                        Check(relay.IsDead && a.IsDead && r.infectionDeaths.Count == 1,
                              "first electric kill and delayed infection kill");
                        Check(gates.All(g => g.Hits.Any(h => h.source == src)),
                              "three survivors received infection ticks");
                        r.firstTickAmounts =
                            gates.SelectMany(g => g.Hits).Where(h => h.source == src).Select(h => h.damage).ToArray();
                        Check(r.firstTickAmounts.Length == 8 && r.firstTickAmounts.All(x => x == .5f),
                              "three+three+two real ticks of 0.5");
                        Check(b.Stats.DamageRemainder(src) == .5f && c.Stats.DamageRemainder(src) == .5f,
                              "two surviving targets retain their fractions");
                        foreach (var e in new[] { relay, a, b, c })
                            if (e != null)
                                e.gameObject.SetActive(false);
                        stage = 2;
                        primeNeighbor = Spawn("NKCell", -5.35f, 1);
                        Watch(primeNeighbor);
                        ensemble = new[] { primeNeighbor };
                        Primary();
                    }
                    if (n == 277)
                    {
                        Check(primeNeighbor != null && !primeNeighbor.StatusEffects.IsPoisoned,
                              "77 can reach outside 78 radius");
                        primeNeighbor.gameObject.SetActive(false);
                        stage = 3;
                        lateVictim = Spawn("IntestineKnottedEel", .2f, 1.7f, 1);
                        lateVictim.Defeated +=
                            _ => r.infectionDeaths.Add(Time.timeAsDouble - start);
                        witness = Spawn("Macrophage", -4.7f, 2.5f, trackMacrophage ? 1 : 0);
                        Watch(lateVictim);
                        witnessGate = Watch(witness);
                        ensemble = new[] { lateVictim, witness };
                        Primary();
                    }
                    if (trackMacrophage && n == 430)
                    {
                        Check(witness.IsDead, "electrical last hit nested inside the delayed infection kill");
                        stage = 4;
                        ensemble = new[]{Primary()};
                    }
                    if (trackGluttonous && (n == 478 || n == 538)) ensemble = new[]{Primary()};
                    if (trackGluttonous)
                    {
                        if (n == 649)
                        {
                            owner.SpawnAt(lane);
                            DontStarveCamera.Instance.SnapToTarget();
                        }
                        if (n == 579 || n == 672)
                        {
                            startX = owner.GetComponent<Rigidbody>().position.x;
                            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
                        }
                        if (n == 587 || n == 680)
                            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        if (n == 595) r.cappedWalkDistance = owner.GetComponent<Rigidbody>().position.x - startX;
                        if (n == 688) r.ordinaryWalkDistance = owner.GetComponent<Rigidbody>().position.x - startX;
                    }
                    yield return new WaitForEndOfFrame();
                    int count = seen.Sum(g => g.Hits.Count(h => h.source.EffectId.Contains(Chain)));
                    if (count > electricHits)
                        r.electricDischarges.Add(Time.timeAsDouble - start);
                    electricHits = count;
                    var meshes = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                        .Where(renderer => renderer.enabled).ToArray();
                    var saved = inv.CaptureSavedItems();
                    var buff = trackMacrophage ? saved.Single(s => s.itemId == "macrophage") : null;
                    var gluttony = trackGluttonous ? saved.Single(s => s.itemId == "gluttonous_organ") : null;
                    r.frames.Add(new Frame {
                        elapsed = Time.timeAsDouble - start, stage = stage,
                        buffStacks = buff?.macrophageStacks ?? 0, buffSeconds = buff?.macrophageSecondsRemaining ?? 0,
                        currentAttack = owner.Stats.AttackPower, currentSpeed = owner.MoveSpeed,
                        speedStacks = gluttony?.gluttonousOrganStacks ?? 0, speedSeconds = gluttony?.gluttonousOrganSecondsRemaining ?? 0d,
                        infectionLeft = saved.Single(s => s.itemId == Infection).infectionTransferCooldownRemaining,
                        chainLeft = saved.Single(s => s.itemId == Chain).electricChainCooldownRemaining,
                        infected =
                            ensemble.Count(e => e != null && !e.IsDead && e.StatusEffects.GetPoisonTickDamage(src) > 0),
                        primaryKills = r.primaryKills.Count,
                        infectionTicks = seen.Sum(g => g.Hits.Count(h => h.source == src)), electricHits = electricHits,
                        pods = ensemble.Select(VisibleCysts).ToArray(),
                        flights = meshes.Count(m => m.name == "InfectionPowderFlight"),
                        bursts = meshes.Count(m => m.name == "InfectionCystBurst"),
                        blueArc = meshes.Where(m => m.name == "ElectricChainFlash").Any(m =>
                            m.GetComponent<MeshFilter>().sharedMesh.colors32.Any(color => color.r == 64 && color.g == 118 && color.a > 0)),
                        hp = ensemble.Select(e => e == null ? 0 : e.Stats.CurrentHealth).ToArray()
                    });
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, (r.frames.Count - 1).ToString("D3") + ".jpg"),
                                       shot.EncodeToJPG(92));
                    UnityEngine.Object.Destroy(shot);
                }
                r.combinedFrames = r.frames.Count(f => f.stage == 1 && f.flights == 3 && f.blueArc);
                Check(r.combinedFrames > 0, "visible native powder to all three survivors while the blue arc is rendered");
                var firstFight = r.frames.Where(f => f.stage == 1).ToArray();
                Check(firstFight.Any(f => f.pods.SequenceEqual(new[]{3,3,3})), "nine visible gold cyst sprites after transfer");
                Check(firstFight.Any(f => f.pods.SequenceEqual(new[]{2,2,2}) && f.bursts == 3 && f.infectionTicks == 3),
                    "first fractional tick bursts one cyst on each target");
                Check(firstFight.Any(f => f.pods.SequenceEqual(new[]{0,1,1}) && f.bursts == 3 && f.infectionTicks == 6),
                    "second tick includes the final burst on the dying target");
                Check(firstFight.Any(f => f.pods.All(n => n == 0) && f.bursts == 2 && f.infectionTicks == 8),
                    "last two survivors lose their last cyst on the third tick");
                Check(r.frames.Where(f=>f.stage==2).All(f=>f.pods.All(n=>n==0) && f.flights==0 && f.bursts==0),
                    "electric-only stage has no infection artwork");
                Check(r.frames.Any(f=>f.stage==3 && f.bursts>0 && f.blueArc), "lethal rupture shares a frame with the new chain");
                Check(r.primaryKills.Count == (trackGluttonous ? 6 : trackMacrophage ? 4 : 3) && r.electricDischarges.Count == 3 && r.infectionDeaths.Count == 2,
                      "direct W kills, three discharges and two infection kills");
                Check(witnessGate.Hits.Count == 1 && witnessGate.Hits[0].source.EffectId.Contains(Chain) &&
                          witnessGate.Hits[0].damage == 1,
                      "fresh electricity reaches uninfected witness");
                r.dischargedAfterDelayedKill = witnessGate.Hits.Count;
                if (trackMacrophage)
                {
                    r.directShots = direct.Select(g => g.Hits.Single().damage).ToArray();
                    Check(r.frames.All(f => Math.Abs(f.currentAttack - (r.attackPower + f.buffStacks * .2)) < .002),
                        "real attack stat matches the visible stack count in every recorded frame");
                    Frame At(double time) => r.frames.First(f => f.elapsed >= time - .000001);
                    Check(At(r.primaryKills[0]).buffStacks == 1 && At(r.infectionDeaths[0]).buffStacks == 2,
                        "W plus simultaneous 77 last hit grants one; first delayed 78 kill grants the second");
                    Check(At(r.primaryKills[1]).buffStacks == 3 && At(r.primaryKills[2]).buffStacks == 4 &&
                        At(r.infectionDeaths[1]).buffStacks == 5, "delayed infection and its nested electricity reach exactly five");
                    var refreshed = At(r.primaryKills[3]);
                    Check(refreshed.buffStacks == 5 && Math.Abs(refreshed.buffSeconds-5)<.002 &&
                        At(r.primaryKills[3]-.09).buffSeconds < 3, "cap stays five and the whole timer refreshes on fourth W kill");
                    Check(At(r.primaryKills.Last()+4.9).buffStacks == 5 && r.frames.Last().buffStacks == 0 &&
                        r.frames.Last().currentAttack == r.attackPower, "five stacks disappear together after the final five seconds");
                }
                if (trackGluttonous)
                {
                    Frame At(double time) => r.frames.First(f => f.elapsed >= time - .000001);
                    Check(r.frames.All(f=>Math.Abs(f.currentSpeed-r.baseSpeed-f.speedStacks*.5)<.002),
                        "all actual movement speeds match the flat 80 stacks");
                    Check(At(r.primaryKills[0]).speedStacks==1 && At(r.infectionDeaths[0]).speedStacks==2,
                        "W and nested electricity grant one speed stack, delayed infection gives one more");
                    var split = At(r.infectionDeaths[0]+3.13);
                    Check(split.speedStacks==0 && split.buffStacks==2,"80 expires while 79 continues");
                    var both = At(r.infectionDeaths[1]);
                    Check(both.speedStacks==2 && both.buffStacks==5 && both.speedSeconds>2.96 && both.buffSeconds>4.96,
                        "78 kill and its nested 77 last hit add one to each independent buff");
                    var cap = At(r.primaryKills[5]);
                    Check(cap.speedStacks==4 && cap.buffStacks==5 && cap.speedSeconds>2.96 && cap.buffSeconds>4.96,
                        "qualifying kill at both caps refreshes to three and five seconds");
                    Check(Math.Abs(r.cappedWalkDistance - (r.baseSpeed + 2f) * .25f) < .02f &&
                          Math.Abs(r.ordinaryWalkDistance - r.baseSpeed * .25f) < .02f,
                        "equal 0.25s of real movement at capped and expired speed: " + r.cappedWalkDistance + " / " + r.ordinaryWalkDistance);
                    Check(At(r.primaryKills[5]+3.13).speedStacks==0 && At(r.primaryKills[5]+3.13).buffStacks==5 &&
                        r.frames.Last().speedStacks==0 && r.frames.Last().buffStacks==0,"both caps expire independently");
                }
                Check(Math.Abs(r.electricDischarges.Last() - r.infectionDeaths.Last()) < .04,
                      "last discharge is caused by delayed infection kill");
                Check(r.frames.Any(f => f.stage == 1 && f.infected == 3) &&
                          r.frames.Any(f => f.stage == 3 && f.infected == 1 && f.chainLeft > 0),
                      "observed both the joint proc and independent cooldowns");
            }
            finally
            {
                foreach (var lease in leases)
                    lease.Dispose();
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (testInput != null)
                {
                    InputSystem.settings = previousInput;
                    UnityEngine.Object.Destroy(testInput);
                }
                Time.fixedDeltaTime = previousFixedStep;
                Time.captureDeltaTime = oldStep;
            }
        }
        internal static int VisibleCysts(EnemyController enemy)
        {
            if (enemy == null) return 0;
            var art = enemy.transform.Find("InfectionCysts");
            if (art == null || !art.gameObject.activeInHierarchy) return 0;
            return art.GetComponentsInChildren<SpriteRenderer>().Count(r => r.enabled && r.sprite != null &&
                r.sprite.name == "infection_cyst" && r.bounds.size.sqrMagnitude > .001f);
        }
    }
}
