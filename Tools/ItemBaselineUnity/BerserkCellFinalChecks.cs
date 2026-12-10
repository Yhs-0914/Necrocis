using System;
using System.Collections;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
public static class BerserkCellFinalChecks
{
    const string Id = "berserk_cell";
    [Serializable]
    sealed class Report : HubItemReport
    {
        public bool late;
        public double beforeSeal, seal, phaseTwo, phaseThree;
    }
    public static void Run()
    {
        var r = new Report { late = Environment.GetCommandLineArgs().Contains("-lateBerserk") };
        HubItemPlayMode.Run(r.late ? "berserkFinalLate" : "berserkFinal", r, owner => Combat(owner, r));
    }
    static double Left() => inv.CaptureSavedItems().FirstOrDefault(v => v.itemId == Id)?.berserkCellSecondsRemaining ??
                            0;
    static IEnumerator Combat(PlayerController owner, Report r)
    {
        Begin(owner);
        Reset();
        if (!r.late)
            Acquire(Id);
        foreach (var biome in new[] { BiomeType.Intestine, BiomeType.Stomach, BiomeType.Liver, BiomeType.Lung })
            GameManager.Instance.CollectRelic(biome);
        Check(SceneLoader.Instance.LoadFinalBoss(), "load final encounter with four relics");
        while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_FINAL_BOSS || SceneLoader.Instance.IsLoading)
            yield return null;
        var arena = FinalBossArena.Instance;
        while (arena == null)
        {
            yield return null;
            arena = FinalBossArena.Instance;
        }
        var map = arena.GetComponent<ProceduralMap.MapGenerator>();
        while (!map.IsReady)
            yield return null;
        var one = arena.GetComponent<FinalBossPhaseOneController>();
        Check(one != null && !one.IsEncounterStarted, "untouched entrance before seal fight");
        r.beforeSeal = Left();
        Check(r.beforeSeal == 0, "final scene arrival is not the start");
        owner.HealthComponent.GrantTemporaryInvincibility(120);
        Vector3? enter = null;
        for (int z = arena.RoomArea.yMin + 8; z < arena.RoomArea.yMax - 2 && !enter.HasValue; z++)
            for (int x = arena.RoomArea.xMin + 2; x < arena.RoomArea.xMax - 2 && !enter.HasValue; x++)
            {
                var p = new Vector3(x + .5f, arena.SpawnPosition.y, z + .5f);
                if (arena.IsWalkable(p, new Vector2(.55f, .42f)))
                    enter = p;
            }
        Check(enter.HasValue, "walkable point inside final encounter");
        owner.SpawnAt(enter.Value);
        while (!one.IsEncounterStarted)
            yield return null;
        if (r.late)
            Acquire(Id);
        r.seal = Left();
        Check(r.late ? r.seal == 0 : r.seal > 14.8 && r.seal <= 15, "first seal wave respects ownership at start");
        double began = Time.timeAsDouble - (r.late ? 0 : 15 - r.seal);
        yield return new WaitForSeconds(2);
        one.DestroyAllPillarsForTest();
        FinalBossPhaseTwoController two = null;
        while (two == null || !two.IsActive || two.BossDamageTarget == null)
        {
            yield return null;
            two = one.GetComponent<FinalBossPhaseTwoController>();
        }
        r.phaseTwo = Left();
        double expected = r.late ? 0 : Math.Max(0, 15 - (Time.timeAsDouble - began));
        Check(Math.Abs(expected - r.phaseTwo) < .05, "phase two keeps original deadline");
        two.StopAllCoroutines();
        var boss = two.BossDamageTarget;
        boss.TakeDamage(boss.Stats.MaxHealth * .7f, owner.GetHealthEffectSource("basic/melee"));
        Check(two.PhaseThree != null && two.PhaseThree.IsDetaching, "HP threshold entered real phase three");
        r.phaseThree = Left();
        Check(Math.Abs(r.phaseTwo - r.phaseThree) < .05, "phase three never grants another duration");
    }
}
}
