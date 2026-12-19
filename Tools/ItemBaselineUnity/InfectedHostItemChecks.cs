using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class InfectedHostItemChecks
    {
        private const string Host = "infected_host", Barrier = "bio_barrier", Contract = "blood_contract",
            Chain = "electric_neural_network", Buff = "macrophage";
        [Serializable] private class Report : HubItemReport
        {
            public int probabilityTrials, successfulRolls, acquisitionOrders, slotOrders;
            public float activeSeconds;
        }
        private static Report report;
        private static PlayerBioSummon[] Allies => UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None)
            .Where(x => x.Kind == PlayerBioSummon.SummonKind.InfectedHost).ToArray();
        private static void Start(params string[] ids)
        {
            Reset(ids);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
        }
        private static EnemyController Mob(Vector3 position, float hp)
        {
            var e = Enemy(position);
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, hp, true);
            return e;
        }
        private static void Kill(EnemyController e) => e.TakeDamage(e.Stats.CurrentHealth, player.GetHealthEffectSource("basic/melee"));
        private static int Kills => inv.CaptureSavedItems().Single(x => x.itemId == Contract).bloodContractKillProgress;

        public static void Run() { report = new Report(); HubItemPlayMode.Run("hostItem",report, Cases); }
        public static void Continue()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-hostSave");
            if (i < 0) throw new ArgumentException("Specify -hostSave");
            HubItemPlayMode.Run("hostContinue", new Report(), Continued, continueFrom:args[i + 1]);
        }

        private static void CheckRewards()
        {
            string[] catalog = { Barrier, Host, "platelet_membrane", "active_fiber" };
            for (int seed=0; seed<32; seed++)
            {
                Check(!CampaignRewardRules.ChooseStarterOffers(catalog,null,seed).Contains(Barrier), "072 absent from starter");
                Check(!CampaignRewardRules.ChooseOffers(catalog,null,Barrier,seed).Contains(Barrier), "072 absent from preferred drop");
                var refreshed = CampaignRewardRules.RefreshOffers(new[]{Barrier,Host},catalog,null,Barrier,seed);
                Check(refreshed.Count == 3 && refreshed.Contains(Host) && !refreshed.Contains(Barrier), "old unclaimed 072 offer replaced");
            }
            var ui = player.GetComponent<PlayerItemInventoryUI>();
            Check(!ui.RequestReward(new[]{Barrier}, _=>{}), "direct stale 072 reward rejected");
            Check(ui.RequestReward(new[]{Barrier,Host}, _=>{}), "mixed reward opens");
            Get<Transform>(ui,"cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Host) && !inv.ContainsItem(Barrier), "only 074 card acquired");
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner); Start(); CheckRewards();
            Equal(.15f, Get<float>(effects,"infectedHostChance"), "production chance");
            var rolls = UnityEngine.Random.state;
            try
            {
                var ordinary = Mob(Origin,5);
                for (int seed=0; seed<512; seed++)
                {
                    UnityEngine.Random.InitState(seed);
                    var state = UnityEngine.Random.state;
                    bool expected = UnityEngine.Random.value < .15f;
                    UnityEngine.Random.state = state;
                    effects.NotifyEnemyDefeatedByPlayer(ordinary);
                    var allies = Allies;
                    Check(allies.Length == (expected ? 1 : 0), "real defeat hook roll " + seed);
                    if (expected) { allies[0].ReleaseToPool(); report.successfulRolls++; }
                    report.probabilityTrials++;
                }
                Set(effects,"infectedHostChance",0f);
                effects.NotifyEnemyDefeatedByPlayer(ordinary);
                Check(Allies.Length==0,"zero chance never summons");
                // Make the following eligibility, timing, and recursion cases deterministic.
                Set(effects,"infectedHostChance",1f);
                ordinary.Config.isElite = true;
                effects.NotifyEnemyDefeatedByPlayer(ordinary);
                Check(Allies.Length == 0,"elite excluded");
                ordinary.Config.isElite = false;
                ordinary.name = "Test_MidBoss";
                effects.NotifyEnemyDefeatedByPlayer(ordinary);
                Check(Allies.Length == 0,"boss excluded");
                foreach (var order in Orders(new[]{Host,Contract,Chain,Buff}))
                {
                    Start(order);
                    var first = Mob(Origin,1);
                    var secondary = Mob(Origin+Vector3.right,1);
                    float power=player.Stats.AttackPower;
                    Kill(first);
                    Check(first.IsDead && secondary.IsDead && Kills == 2,"credit primary and chain kills: " + first.IsDead + "/" + secondary.IsDead + "/" + Kills);
                    var ally = Allies.Single();
                    Equal(power*.3f,Get<float>(ally,"damage"),"host snapshots power before kill buff");
                    Check(player.Stats.AttackPower > power, "kill buff applies for later hosts");
                    report.acquisitionOrders++;
                }
                Start(Host, Contract, "tentacle_colony");
                var bound = Mob(player.transform.position + Vector3.right, 1);
                Call(effects, "ApplyTentacleBind");
                Check(bound.IsDead && Kills == 1 && Allies.Length == 0, "companion bind kill credited without host roll");
                var timing = CheckCombat();
                while(timing.MoveNext()) yield return timing.Current;

                foreach (var order in Orders(new[]{Host,Contract,"active_fiber"}))
                {
                    Start(order);
                    Kill(Mob(Origin,1));
                    Check(Allies.Length==1,"live host before saving");
                    Save();
                    Load();
                    Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order) && Kills==1 && Allies.Length==0,
                        "actual restore keeps item order and kill progress, clears live hosts");
                    Kill(Mob(Origin,1));
                    Check(Allies.Length==1 && Kills==2,"fresh proc after restore");
                    report.slotOrders++;
                }
                Start(Barrier,Host,Contract); // Legacy already-owned 072 alongside 074.
                Kill(Mob(Origin,1));
                Check(Allies.Length == 1 && Kills==1, "cold-slot fixture saved with living host");
                SaveService.RememberWorldReward(new WorldRewardSaveData {
                    id="074-legacy-box", biome=BiomeType.Intestine, itemChoices=new List<string>{Barrier,"platelet_membrane"}
                });
                Save();
            }
            finally { Set(effects,"infectedHostChance",.15f); UnityEngine.Random.state=rolls; }
        }

        private static IEnumerator CheckCombat()
        {
            Start(Host,Contract);
            Time.captureDeltaTime=1f/32;
            var weak = Mob(Origin+Vector3.right*2,1);
            var next = Mob(Origin+Vector3.right*4,30);
            var gate = new Gate();
            double born = Time.timeAsDouble;
            Kill(Mob(Origin,1));
            var ally = Allies.Single();
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,20);
            using(next.BindDamageGate(gate))
            {
                while(Time.timeAsDouble < born+2.5) yield return null;
                Check(weak.IsDead && Kills==2 && Allies.Length==1, "ally kills count but cannot infect recursively");
                Check(ally.transform.position.x>Origin.x+1,"ally chases and retargets");
                Check(gate.Hits.Count>0 && gate.Hits.All(x=>x.damage==3),"existing ally uses original attack power");
                var secondKill=Mob(Origin,1); Kill(secondKill);
                var two=Allies;
                Check(two.Length==2 && two.Contains(ally),"second host acquired");
                Equal(6,Get<float>(two.Single(x=>x!=ally),"damage"),"new host snapshots increased power");
                Kill(Mob(Origin,1));
                Check(Allies.Length==2 && Allies.All(two.Contains),"full cap keeps both original allies");
                while(ally.gameObject.activeSelf && Time.timeAsDouble < born+6.2) yield return null;
                report.activeSeconds=(float)(Time.timeAsDouble-born);
                Check(!ally.gameObject.activeSelf && Math.Abs(report.activeSeconds-6)<.065, "first ally expires at six seconds");
                var hits=gate.Hits.Where(x=>x.damage==3).ToArray();
                Check(hits.Length>=3 && hits.Zip(hits.Skip(1),(a,b)=>b.time-a.time).All(dt=>Math.Abs(dt-1)<.04),"one-second melee cadence");
                Check(inv.RemoveItem(Host) && Allies.Length==0,"removing 074 immediately retires remaining host");
            }

            Start(Host);
            var pausedTarget=Mob(Origin+Vector3.right*.5f,10);
            Kill(Mob(Origin,1));
            float scale=Time.timeScale;
            Time.timeScale=0;
            try
            {
                for (int i=0; i<5; i++) yield return null;
                Equal(10, pausedTarget.Stats.CurrentHealth,"no first swing during paused frames");
            }
            finally {Time.timeScale=scale;}
            yield return new WaitForSeconds(.2f);
            Equal(7, pausedTarget.Stats.CurrentHealth,"first swing on resume");

            Start(Host);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,0);
            var target=Mob(Origin+Vector3.right*.5f,4);
            Kill(Mob(Origin,1));
            Equal(0,Get<float>(Allies.Single(),"damage"),"zero power snapshots zero damage");
            yield return new WaitForSeconds(1.2f);
            Equal(4,target.Stats.CurrentHealth,"zero power never damages target");
        }

        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why),"write isolated slot "+why);
        private static void Load()
        {
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),"read saved slot "+why);
        }
        private static IEnumerator Continued(PlayerController owner)
        {
            Begin(owner);
            Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(new[]{Barrier,Host,Contract}),"existing 072 and 074 retained in cold Continue");
            Check(Allies.Length==0 && Kills==1,"old host not respawned on load");
            Equal(.15f, Get<float>(effects,"infectedHostChance"), "production chance after restart");
            var oldBox=SaveService.FindWorldReward("074-legacy-box");
            Check(oldBox != null && oldBox.itemChoices.SequenceEqual(new[] { "platelet_membrane" }),
                "072 removed from the unopened box while keeping its valid neighbor");
            Check(inv.RemoveItem(Barrier),"remove legacy ownership to test exclusion independent of ownership");
            var refreshed=WorldItemRewardChoice.Prepare(oldBox,inv,owner,Barrier);
            Check(refreshed.itemChoices.Count==3 && refreshed.itemChoices.Contains("platelet_membrane") &&
                !refreshed.itemChoices.Contains(Barrier),"pickup refresh replaces stale 072 and retains its valid neighbor");
            var source = Mob(Origin,1);
            for(int i=0; i<128 && Allies.Length==0; i++)
            {
                UnityEngine.Random.InitState(i);
                Kill(source);
                if (Allies.Length==0) source=Mob(Origin,1);
            }
            Check(Allies.Length==1,"new eligible kill can summon at the normal 15% after Continue");
            yield break;
        }
    }
}
