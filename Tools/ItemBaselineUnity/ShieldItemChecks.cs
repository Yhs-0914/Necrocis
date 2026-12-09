using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static partial class ShieldItemChecks
    {
        [Serializable] private sealed class Report : HubItemReport
        {
            public int tierOrders, mixedOrders, diskRestores, legacyOrders;
            public List<string> timing = new List<string>();
        }

        private static readonly string[] Ids = {"clot_membrane", "platelet_membrane", "aggregated_platelets"};
        private static readonly int[] Capacity = {1, 1, 2};
        private static readonly int[] Interval = {28, 20, 20};
        private const string Armor = "exoskeleton", Skin = "reflective_skin";
        private static Report report;
        private static bool Published => Environment.GetCommandLineArgs().Contains("-shieldPublished");

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("shield", report, Cases);
        }

        private static SavedItemStateData State(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);

        private static void Expect(string id, float shield, float wait, string label)
        {
            var state = State(id);
            Equal(shield, state.plateletMembraneShield, label + " remaining shield");
            Equal(wait, state.plateletMembraneCooldownRemaining, label + " remaining cooldown");
        }

        private static void StartCase(params string[] ids)
        {
            Reset(ids);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 20, true);
            player.HealthComponent.ResetHealth();
        }

        private static DamageResult HitPlayer(EnemyController enemy, float amount, bool endInvincibility = true)
        {
            if (endInvincibility) Call(player.HealthComponent, "StopInvincibilityRoutine");
            return player.TryTakeDamage(new EnemyDamageRequest(amount, enemy));
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Time.captureDeltaTime = .25f;
            CheckCatalogAndOrders();
            CheckDamageOrder();
            CheckTransfers();
            var timer = CheckTimers();
            while (timer.MoveNext()) yield return timer.Current;
            Time.captureDeltaTime = .125f;
            var saves = CheckSaveFiles();
            while (saves.MoveNext()) yield return saves.Current;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var images = CheckVisuals();
                while (images.MoveNext()) yield return images.Current;
            }
            Reset();
        }

        private static void CheckCatalogAndOrders()
        {
            Check(inv.ItemEntries.Count == 108, "Hub catalog 108");
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 64; seed++)
            {
                var first = CampaignRewardRules.ChooseStarterOffers(Ids, null, seed);
                Check(first.Count == 1, "one shield-family starter offer"); seen.Add(first[0]);
                var upgrade = CampaignRewardRules.ChooseOffers(Ids, new[]{Ids[1]}, null, seed);
                Check(Published ? upgrade.SequenceEqual(new[]{Ids[2]}) : upgrade.Count == 0, "only published upgrade is offered");
            }
            Check(seen.SetEquals(Published ? Ids : new[]{Ids[1]}), "actual reward draws cover enabled stages");
            for (int tier = 0; tier < 3; tier++)
            {
                string id = Ids[tier];
                Check(inv.TryGetItemEntry(id, out var entry) && entry.Icon != null, "real card and icon " + id);
                Check(entry.Description.Contains("보호막 " + Capacity[tier] + " 충전")
                    && entry.Description.Contains(Interval[tier] + "초 후 전량"), "description " + id);
                Check(CampaignRewardRules.Role(id) == CampaignRewardRole.Survival, "defense reward role " + id);
            }
            foreach (var order in Orders(Ids))
            {
                StartCase();
                int highest = -1;
                float expected = Capacity[Array.IndexOf(Ids,order[0])];
                foreach (string id in order)
                {
                    int tier = Array.IndexOf(Ids,id);
                    bool upgrade = tier > highest;
                    Check(inv.TryAcquireItem(id, out _) == upgrade, "only higher shield stage accepted");
                    highest = Math.Max(highest, tier);
                    Check(inv.ItemCount == 1 && inv.ContainsItem(Ids[highest]), "single highest stage");
                    Expect(Ids[highest],expected,0,"initial fill or transferred shield");
                }
                report.tierOrders++;
            }
        }

        private static void CheckDamageOrder()
        {
            for (int tier = 0; tier < Ids.Length; tier++)
            foreach (var order in Orders(new[]{Ids[tier],Armor,Skin}))
            {
                StartCase(order);
                var enemy = Enemy(Origin);
                var gate = new Gate();
                using (enemy.BindDamageGate(gate))
                {
                    float before = player.Stats.CurrentHealth;
                    var hit = HitPlayer(enemy,4);
                    float lost = 3-Capacity[tier];
                    Equal(lost, hit.HpApplied,"4 incoming, 25% reduction, shield, whole HP loss");
                    Equal(before-lost,player.Stats.CurrentHealth,"actual health");
                    Equal(lost*.75f, gate.Hits.Single().damage,"75% of committed HP loss");
                    Expect(Ids[tier],0,Interval[tier],"last shield starts cooldown immediately");
                }
                report.mixedOrders++;
            }
            StartCase(Ids[1],Armor,Skin);
            var target=Enemy(Origin); var probe=new Gate();
            using(target.BindDamageGate(probe))
            {
                var blocked=HitPlayer(target,1);
                Check(blocked.HpBlock==DamageBlockReason.Absorbed && probe.Hits.Count==0,"0.75 absorbed, no reflection");
                Expect(Ids[1],.25f,0,"partial shield");
                var half=HitPlayer(target,1);
                Equal(0,half.HpApplied,"last .25 absorbed, .5 pending");
                Equal(.5f,player.Stats.RuntimeStats.DamageRemainder(target.GetHealthEffectSource("attack")),"half damage in attacker's ledger");
                Check(probe.Hits.Count==0,"pending HP loss does not reflect");
                var next=HitPlayer(target,2f/3f);
                Equal(1,next.HpApplied,"pending halves settle one HP");
                Equal(.75f,probe.Hits.Single().damage,"single fractional reflection");
            }
            StartCase(Ids[0],Skin);
            target=Enemy(Origin);
            for(int i=0;i<10;i++)
                Check(HitPlayer(target,.1f).HpBlock==DamageBlockReason.Absorbed,"ten tenths are exactly absorbed");
            Expect(Ids[0],0,28,"decimal depletion boundary");
            StartCase(Ids[0],Skin);target=Enemy(Origin);
            Call(player.HealthComponent, "BeginRevivalProtection");
            Check(HitPlayer(target,5,false).HpBlock==DamageBlockReason.Invincible,"invulnerability before shield");
            Expect(Ids[0],1,0,"blocked hit preserves protection");
        }

        private static void CheckTransfers()
        {
            foreach(var pair in new[]{(0,1),(0,2),(1,2)})
            {
                string old=Ids[pair.Item1], next=Ids[pair.Item2];
                StartCase(old);
                HitPlayer(Enemy(Origin),.75f);
                Acquire(next);
                Expect(next,.25f,0,"fraction carried, no top-up");
                for(int i=0;i<2;i++)
                {
                    float wait=i==0?Interval[pair.Item1]:7.25f;
                    inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=old,plateletMembraneCooldownRemaining=wait}});
                    Acquire(next);
                    Expect(next,0,Math.Min(wait,Interval[pair.Item2]),"waiting upgrade keeps shorter duration");
                }
            }
            ShieldItemCatalog.TryGet(Ids[1], out var middle);
            var deterministic = new PlateletMembraneRuntime();
            deterministic.SetStage(middle, 13.873, null);
            deterministic.Absorb(1, 13.873);
            deterministic.RechargeIfDue(33.872999);
            Equal(0, deterministic.Shield, "one microsecond before due stays empty");
            double dueAt = 13.873 + 20;
            double sameFrame = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(dueAt) - 1);
            Equal(0, deterministic.Absorb(1, sameFrame), "one double ULP at the deadline cannot skip a charged hit");

            StartCase(Ids[1]);
            var attacker=Enemy(Origin);
            HitPlayer(attacker,1);
            var timed=Get<object>(effects,"timed");
            var runtime=Get<PlateletMembraneRuntime>(timed,"shieldRuntime");
            Set(runtime,"readyAt",Time.timeAsDouble);
            Acquire(Ids[2]);
            Expect(Ids[2],1,0,"due outgoing 032 settles one before 033 transfer");
            HitPlayer(attacker,1);
            Set(runtime,"readyAt",Time.timeAsDouble);
            var hit=HitPlayer(attacker,1.25f);
            Check(hit.HpBlock==DamageBlockReason.Absorbed,"exact deadline before Update absorbs same-frame hit");
            Expect(Ids[2],.75f,0,"033 refilled two before exact-time hit");
            HitPlayer(attacker,.75f);
            Set(runtime,"readyAt",Time.timeAsDouble);
            Expect(Ids[2],2,0,"exact-deadline capture saves earned shield");
            Check(inv.RemoveItem(Ids[2]),"remove shield");
            Check(!effects.HasPlateletMembrane && runtime.Stage==null,"removal retires timer and balance");
            Acquire(Ids[0]);Expect(Ids[0],1,0,"new acquisition after removal");
            HitPlayer(attacker,.75f);
            effects.enabled = false;
            Check(inv.RemoveItem(Ids[0]), "remove while facade disabled");
            Check(!effects.HasPlateletMembrane, "disabled removal clears shield ownership");
            Acquire(Ids[0]);
            Expect(Ids[0],1,0,"same stage reacquired after a disabled removal starts full");
        }

        private static IEnumerator CheckTimers()
        {
            for (int tier=0;tier<Ids.Length;tier++)
            {
                string id=Ids[tier];int seconds=Interval[tier];
                StartCase(id);var enemy=Enemy(Origin);
                HitPlayer(enemy,.25f);
                yield return new WaitForSeconds(seconds+.5f);
                Expect(id,Capacity[tier]-.25f,0,"partial shield never refills from elapsed time");
                HitPlayer(enemy,Capacity[tier]-.25f);
                double start=Time.timeAsDouble;
                Expect(id,0,seconds,"timer starts on depletion");
                yield return new WaitForSeconds(1f);
                float before=State(id).plateletMembraneCooldownRemaining;
                HitPlayer(enemy,.25f);
                Expect(id,0,before,"taking damage while empty cannot restart timer");
                using(InputManager.Instance.Contexts.Register(new object(),10000,true))
                {
                    double pause=Time.timeAsDouble;
                    for(int i=0;i<6;i++)yield return null;
                    Check(Time.timeAsDouble==pause,"gameplay pause freezes recharge");
                    Expect(id,0,before,"pause preserves time remaining");
                }
                var runtime = Get<PlateletMembraneRuntime>(Get<object>(effects,"timed"),"shieldRuntime");
                double scheduled = Get<double>(runtime,"readyAt") - start;
                Check(Math.Abs(scheduled - seconds) < 1e-9, "scheduled from the actual depletion time");
                double lastEmpty = 0;
                while (State(id).plateletMembraneShield == 0)
                {
                    lastEmpty = Time.timeAsDouble - start;
                    Check(lastEmpty < seconds - 1e-9, "no missed recharge on a due frame");
                    yield return null;
                }
                double observed = Time.timeAsDouble - start;
                Check(observed >= seconds - 1e-9 && observed < seconds + Time.captureDeltaTime + 1e-9,
                    "first available frame crosses the scheduled deadline");
                Expect(id,Capacity[tier],0,"full recharge at deadline");
                report.timing.Add(FormattableString.Invariant($"{id}: due {scheduled:F9}s, last empty {lastEmpty:F9}s, first charged {observed:F9}s"));
            }
        }

        private static IEnumerator CheckSaveFiles()
        {
            for(int tier=0;tier<Ids.Length;tier++)
            foreach(bool empty in new[]{false,true})
            {
                string id=Ids[tier];
                StartCase(id,Armor,Skin);
                var enemy=Enemy(Origin);
                float expected=empty?0:Capacity[tier]-.75f;
                HitPlayer(enemy,empty?4:1);
                if(empty)
                {
                    double saveAt = Time.timeAsDouble + Interval[tier] - 8.375;
                    while (saveAt - Time.timeAsDouble > 1e-9) yield return null;
                }
                float wait=empty?8.375f:0;
                Expect(id,expected,wait,"before writing save file");
                Check(SaveService.TrySaveActiveRun(out var error),"write actual slot "+error);
                SaveService.UseStorageRootForTests(report.saveRoot);
                bool observed=false;
                void SeeRestored(PlayerItemManager _, PlayerItemManager.AcquiredPlayerItem acquired)
                {
                    if(acquired.ItemId!=id)return;
                    observed=true;Expect(id,expected,wait,"restoration callback sees saved balance, no transient free charge");
                }
                inv.ItemAcquired+=SeeRestored;
                try
                {
                    Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"continue saved Normal session "+error);
                }
                finally { inv.ItemAcquired-=SeeRestored; }
                Check(observed && inv.ItemCount==3 && inv.ContainsItem(Armor) && inv.ContainsItem(Skin),"three items restored");
                Expect(id,expected,wait,"after real save restore");
                if (empty)
                {
                    double due = Time.timeAsDouble + wait;
                    while (due - Time.timeAsDouble > 1e-9)
                    {
                        Equal(0, State(id).plateletMembraneShield, "restored empty shield cannot recharge early");
                        yield return null;
                    }
                    Expect(id,Capacity[tier],0,"restored remaining 8.375 seconds elapse once");
                }
                else
                {
                    HitPlayer(enemy,1f/6f);
                    Expect(id,expected-.125f,0,"restored balance absorbs next hit after armor");
                }
                report.diskRestores++;
            }
            foreach(var order in Orders(Ids))
            {
                var rows=order.Select(id=>new SavedItemStateData{itemId=id,plateletMembraneShield=id==Ids[2]?.375f:1}).ToArray();
                inv.RestoreSavedItems(rows);
                Check(inv.ItemCount==1 && inv.ContainsItem(Ids[2]),"mixed save restores highest stage");
                Expect(Ids[2],.375f,0,"highest stage owns its own saved balance");report.legacyOrders++;
            }
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Ids[1],plateletMembraneShield=.5f,plateletMembraneCooldownRemaining=19}});
            Expect(Ids[1],.5f,0,"legacy 032 partial shield ignores stale timer");
            // Restore with the facade asleep and a stale cached stage. A subscriber may spend
            // the restored shield; later cache rebuilds and the final restoration pass must not refill it.
            effects.enabled=false;
            void SpendInCallback(PlayerItemManager _, PlayerItemManager.AcquiredPlayerItem item)
            {
                if(item.ItemId!=Ids[1])return;
                Expect(Ids[1],.625f,0,"disabled facade restores incoming state before callbacks");
                effects.ProcessIncomingDamage(.25f);
            }
            inv.ItemAcquired+=SpendInCallback;
            try { inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Ids[1],plateletMembraneShield=.625f},new SavedItemStateData{itemId=Skin}}); }
            finally { inv.ItemAcquired-=SpendInCallback; }
            Expect(Ids[1],.375f,0,"callback spend survives the rest of the restore transaction");
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Ids[1]}});
            Expect(Ids[1],1,0,"old ID-only save is ready to charge");
        }
    }
}
