using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
public static class BerserkCellFieldChecks
{
    const string Id = "berserk_cell";
    [Serializable]
    sealed class Frame
    {
        public string stage;
        public double time, remaining;
        public float power, move, w, hp;
        public int hits;
    }
    [Serializable]
    sealed class Report : HubItemReport
    {
        public List<Frame> frames = new List<Frame>();
        public List<float> damage = new List<float>();
        public List<double> hits = new List<double>();
        public double activeDuration;
        public float walkBefore, walkActive;
    }
    public static void Run()
    {
        var r = new Report();
        HubItemPlayMode.Run("berserkField", r, owner => Record(owner, r), allowGameView: true);
    }
    static double Remaining() => inv.CaptureSavedItems().Single(v => v.itemId == Id).berserkCellSecondsRemaining;
    public static void RunMovement()
    {
        var r = new Report();
        HubItemPlayMode.Run("berserkWalk", r, owner => Walk(owner, r), allowGameView: true);
    }
    static IEnumerator Walk(PlayerController owner, Report r)
    {
        Begin(owner);
        Reset(Id);
        var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                         .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
        portal.TryEnterPortal(owner.gameObject);
        while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
            yield return null;
        for (int n = 0; n < 45; n++)
            yield return null;
        var biome = BiomeManager.Active;
        var entry = owner.transform.position;
        var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -8, 8);
        foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
            e.gameObject.SetActive(false);
        var original = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(original);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var board = InputSystem.AddDevice<Keyboard>("085 movement");
        float oldStep = Time.captureDeltaTime, oldFixed = Time.fixedDeltaTime;
        var rb = owner.GetComponent<Rigidbody>();
        Vector3 Position() =>
            owner.GetComponent<CharacterController>() == null && rb != null ? rb.position : owner.transform.position;
        try
        {
            Time.fixedDeltaTime = Time.captureDeltaTime = .02f;
            for (int i = 0; i < 2; i++)
            {
                owner.SpawnAt(lane - Vector3.right * 4);
                InputSystem.QueueStateEvent(board, new KeyboardState());
                yield return new WaitForSeconds(.16f);
                if (i == 1)
                    WorldProgressBindings.Encounters.BeginBossCombat(BiomeType.Intestine);
                Check(i == 0 ? Remaining() == 0 : Remaining() > 14.9, "walk trial starts in correct 085 state");
                InputSystem.QueueStateEvent(board, new KeyboardState(Key.RightArrow));
                yield return new WaitForSeconds(.16f);
                yield return new WaitForEndOfFrame();
                double start = Time.fixedTimeAsDouble;
                float x = Position().x;
                for (int n = 0; n < 25; n++)
                {
                    yield return null;
                    yield return new WaitForEndOfFrame();
                }
                float actual = (Position().x - x) / (float)(Time.fixedTimeAsDouble - start);
                if (i == 0)
                    r.walkBefore = actual;
                else
                    r.walkActive = actual;
                Check(Math.Abs(actual - owner.MoveSpeed) < .015, "native horizontal walking speed " + actual);
            }
            Check(Math.Abs((r.walkActive - r.walkBefore) - .5) < .02, "actual movement gain is +0.5 m/s");
        }
        finally
        {
            InputSystem.RemoveDevice(board);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
            Time.fixedDeltaTime = oldFixed;
            Time.captureDeltaTime = oldStep;
        }
    }
    static IEnumerator Record(PlayerController owner, Report r)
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
        var arena = UnityEngine.Object.FindFirstObjectByType<MidBossArenaController>();
        var boss = Get<EnemyController>(arena, "activeBoss");
        Check(boss != null && boss.IsBossEncounter && !arena.IsLocked, "live dormant intestine encounter");
        foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
            if (e != boss)
                e.gameObject.SetActive(false);
        foreach (var sp in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
            sp.enabled = false;
        foreach (var sp in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
            sp.enabled = false;
        foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
            hazard.enabled = false;
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 4);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
        owner.HealthComponent.GrantTemporaryInvincibility(60);
        var ui = owner.GetComponent<PlayerItemInventoryUI>();
        while (!InputManager.Instance.Contexts.CanOpenAuxiliary || Time.timeScale <= 0)
            yield return null;
        Check(ui.RequestReward(new[] { Id },
                               _ =>
                               {}),
              "real 085 reward opened");
        Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
        Check(inv.ContainsItem(Id) && !ui.IsOpen, "085 selected before combat");
        var home = boss.transform.position;
        void Place(Vector3 pos)
        {
            pos.y = biome.GetGroundHeight(pos) + boss.Config.heightOffset;
            boss.SetPositionFromExternalPattern(pos);
            boss.transform.position = pos;
            Physics.SyncTransforms();
        }
        Place(owner.transform.position + Vector3.right * 17);
        var cam = DontStarveCamera.GetActiveCamera();
        float zoom = cam.orthographicSize, step = Time.captureDeltaTime;
        cam.orthographicSize = 5.7f;
        DontStarveCamera.Instance.SnapToTarget();
        var original = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(original);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var keyboard = InputSystem.AddDevice<Keyboard>("085 native combat inputs");
        var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
        Directory.CreateDirectory(dir);
        var gate = new Gate();
        double start = Time.timeAsDouble;
        void Capture(string stage)
        {
            var view = attack.ReadBasicAttackDisplay();
            r.frames.Add(new Frame { stage = stage, time = Time.timeAsDouble - start, remaining = Remaining(),
                                     power = owner.Stats.AttackPower, move = owner.MoveSpeed, w = view.RangedInterval,
                                     hp = boss.Stats.CurrentHealth, hits = gate.Hits.Count });
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(dir, (r.frames.Count - 1).ToString("D3") + ".jpg"), tex.EncodeToJPG(90));
            UnityEngine.Object.Destroy(tex);
        }
        try
        {
            Time.captureDeltaTime = .0250001f;
            for (int n = 0; n < 40; n++)
            {
                yield return null;
                yield return new WaitForEndOfFrame();
                if (n % 2 == 0)
                    Capture("approach");
            }
            Check(!arena.IsLocked && Remaining() == 0, "hidden boss inside 18m does not start 085");
            var playerPos = home + Vector3.left * 3.6f;
            playerPos.y = biome.GetGroundHeight(playerPos) + owner.transform.position.y -
                          biome.GetGroundHeight(owner.transform.position);
            owner.SpawnAt(playerPos);
            owner.FaceDirection(PlayerController.Direction.Right);
            DontStarveCamera.Instance.SnapToTarget();
            Place(home);
            if (!arena.IsLocked)
                Call(arena, "TryActivateFromCollider", owner.GetComponent<Collider>());
            Check(arena.IsLocked, "native player entry sealed arena");
            int intro = 0;
            while (Get<bool>(arena, "bossIntroPlaying") && intro < 600)
            {
                Check(Remaining() == 0, "085 remains unused during intro");
                yield return null;
                yield return new WaitForEndOfFrame();
                if (intro++ % 2 == 0 && Get<bool>(arena, "bossIntroPlaying"))
                    Capture("intro");
            }
            Check(intro > 0 && Remaining() > 14.9, "intro completion starts full fifteen seconds");
            var pattern = boss.GetComponent<IntestineBossPattern>();
            if (pattern != null)
                pattern.SetEncounterActive(false);
            boss.SetAiSuppressed(true);
            boss.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
            boss.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
            boss.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
            Place(FieldMuzzle(owner) + Vector3.right * 2.9f);
            Set(attack, "lastAttackTime", double.NegativeInfinity);
            double began = Time.timeAsDouble - (15 - Remaining());
            using (boss.BindDamageGate(gate))
            {
                for (int n = 0; n < 698; n++)
                {
                    InputSystem.QueueStateEvent(keyboard, n % 2 == 0 ? new KeyboardState(Key.W) : new KeyboardState());
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (n % 2 == 0)
                        Capture(Remaining() > 0 ? "active" : "expired");
                }
            }
            r.damage.AddRange(gate.Hits.Select(h => h.damage));
            r.hits.AddRange(gate.Hits.Select(h => h.time - began));
            Check(r.damage.Count(x => Math.Abs(x - 4.5f) < .001) >= 18 &&
                      r.damage.Count(x => Math.Abs(x - 4f) < .001) >= 2,
                  "native W lands during and after buff");
            var active = r.frames.Where(f => f.stage == "active").ToArray();
            var after = r.frames.Where(f => f.stage == "expired").ToArray();
            r.activeDuration = after.First().time - (began - start);
            Check(Math.Abs(r.activeDuration - 15) < .08, "buff expires at fifteen seconds");
            Check(active.All(f => Math.Abs(f.power - 4.5f) < .001 && Math.Abs(f.w - .6f) < .001) &&
                      after.All(f => Math.Abs(f.power - 4) < .001 && Math.Abs(f.w - .75f) < .001),
                  "attack and cadence on and off");
            Check(Math.Abs(active.First().move - after.First().move - .5f) < .001, "move speed returns to baseline");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
            cam.orthographicSize = zoom;
            Time.captureDeltaTime = step;
        }
    }
}
}
