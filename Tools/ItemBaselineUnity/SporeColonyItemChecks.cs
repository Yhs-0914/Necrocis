using System;
using System.Collections;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class SporeColonyItemChecks
    {
        private const string Spore = "spore_colony", Host = "infected_host", Contract = "blood_contract", Buff = "macrophage";
        [Serializable] private class Report : HubItemReport
        {
            public int combatOrders, slotOrders;
            public double firstSpawn, secondSpawn, liveSeconds, savedRemaining, continueRemaining;
        }
        private static Report report;
        private static readonly string[] ColdOrder = {Host, Contract, Spore};
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static PlayerBioSummon[] Summons(PlayerBioSummon.SummonKind kind) =>
            UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None).Where(x=>x.Kind==kind).ToArray();
        private static PlayerBioSummon[] Spores => Summons(PlayerBioSummon.SummonKind.Spore);
        private static PlayerBioSummon[] Hosts => Summons(PlayerBioSummon.SummonKind.InfectedHost);
        private static double Now => Time.timeAsDouble;
        private static SavedItemStateData Row(string id) => inv.CaptureSavedItems().Single(x=>x.itemId==id);
        private static double Wait => Row(Spore).sporeSpawnSecondsRemaining;
        private static void Near(double expected,double actual,string label) =>
            Check(Math.Abs(expected-actual)<.0002,label+" expected="+expected+" actual="+actual);
        private static void Start(params string[] ids)
        {
            Reset();
            Stats.SetBaseStat(CharacterStatType.AttackPower,5);
            foreach(string id in ids) Acquire(id);
        }
        private static EnemyController Target(Vector3 pos,float hp)
        {
            var e=Enemy(pos); e.Stats.SetBaseStat(CharacterStatType.MaxHealth,hp,true); return e;
        }
        private static void Kill(EnemyController e) => e.TakeDamage(e.Stats.CurrentHealth,player.GetHealthEffectSource("basic/melee"));
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why),"write Normal slot "+why);
        private static void Load()
        {
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),"apply disk slot "+why);
        }
        public static void Run(){report=new Report();HubItemPlayMode.Run("sporeItem",report,Cases);}
        public static void Continue()
        {
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-sporeSave");
            if(i<0)throw new ArgumentException("Specify -sporeSave");
            report=new Report();HubItemPlayMode.Run("sporeContinue",report,Continued,continueFrom:args[i+1]);
        }
        private static IEnumerator NextSpore()
        {
            double deadline=Now+Wait+.25;
            while(Spores.Length==0 && Now<deadline)yield return null;
            Check(Spores.Length==1,"exactly one live spore on schedule");
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            var priorStep=Time.captureDeltaTime;
            Time.captureDeltaTime=.125f;
            float priorChance=Get<float>(effects,"infectedHostChance");
            try
            {
                Start();
                yield return new WaitForSeconds(9);
                Acquire(Spore);double start=Now;
                Near(8,Wait,"fresh pickup after idle session");
                while(Now+1e-7<start+4)yield return null;
                Acquire("active_fiber");
                Near(4,Wait,"unrelated acquisition preserves the clock");
                float oldScale=Time.timeScale;Time.timeScale=0;
                try{for(int i=0;i<5;i++)yield return null;Near(4,Wait,"pause freezes clock");}
                finally{Time.timeScale=oldScale;}
                while(Now+1e-7<start+8){Check(Spores.Length==0,"no early spore at "+(Now-start));yield return null;}
                var next=NextSpore();while(next.MoveNext())yield return next.Current;
                report.firstSpawn=Now-start; Near(8,report.firstSpawn,"first natural spawn at eight");
                var first=Spores.Single();double born=Now;
                while(first.gameObject.activeSelf && Now<born+6.25)yield return null;
                report.liveSeconds=Now-born;Near(6,report.liveSeconds,"unspent spore expires at six");
                next=NextSpore();while(next.MoveNext())yield return next.Current;
                report.secondSpawn=Now-start;Near(16,report.secondSpawn,"second spawn on original cadence");
                Check(inv.RemoveItem(Spore) && Spores.Length==0,"removal retires live spore");
                Acquire(Spore);Near(8,Wait,"reacquisition starts full interval");
                Check(!inv.TryAcquireItem(Spore,out _),"unique colony cannot stack");

                Set(effects,"infectedHostChance",1f); // Guarantee positive-control opportunities for 074.
                foreach(var order in Orders(new[]{Spore,Host,Contract,Buff}))
                {
                    Start(order);start=Now;
                    while(Now+1e-7<start+7)yield return null;
                    Kill(Target(Origin,1));Kill(Target(Origin+Vector3.forward,1));
                    var allies=Hosts;
                    Check(allies.Length==2,"two infected hosts before periodic spawn");
                    float power=Stats.AttackPower;
                    next=NextSpore();while(next.MoveNext())yield return next.Current;
                    var unit=Spores.Single();
                    Near(power,Get<float>(unit,"damage"),"spawn snapshots current power including earlier kill buffs");
                    Check(Hosts.Length==2 && Hosts.All(allies.Contains),"spore uses neither infected host slot");
                    Stats.SetBaseStat(CharacterStatType.AttackPower,20);
                    var a=Target(unit.transform.position+Vector3.right*.1f,30);
                    var b=Target(unit.transform.position+Vector3.right*.6f,30);
                    var hit=new Gate();using(a.BindDamageGate(hit)){yield return null;yield return null;}
                    Check(!unit.gameObject.activeSelf && hit.Hits.Count==1,"one contact consumes spore once");
                    Near(power,hit.Hits.Single().damage,"later power change not applied to live spore");
                    Near(30,b.Stats.CurrentHealth,"adjacent target receives no splash");
                    report.combatOrders++;
                }
                var special=CombatEdges();while(special.MoveNext())yield return special.Current;
                foreach(var order in Orders(new[]{Spore,Host,Contract}))
                {
                    Start(order);next=NextSpore();while(next.MoveNext())yield return next.Current;
                    yield return new WaitForSeconds(1.5f);
                    Check(Spores.Length==1,"saved in mid-lifetime");double wait=Wait;
                    Save();inv.ClearAllItems();Load();
                    Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order) && Spores.Length==0,"cold inventory order, no transient spore");
                    Near(wait,Wait,"actual saved remainder");start=Now;
                    next=NextSpore();while(next.MoveNext())yield return next.Current;
                    Near(wait,Now-start,"next birth after restored remainder");
                    report.slotOrders++;
                }
                inv.RemoveItem(Spore);
                inv.RestoreSavedItems(new[]{JsonUtility.FromJson<SavedItemStateData>("{\"itemId\":\"spore_colony\"}")});
                Near(8,Wait,"old item row with no timer starts at eight");
                inv.RestoreSavedItems(new[]{new SavedItemStateData {itemId=Spore, hasSporeSpawnTimer=true, sporeSpawnSecondsRemaining=0}});
                Near(0,Wait,"due saved tick is not a missing timer");
                next=NextSpore();while(next.MoveNext())yield return next.Current;
                Check(Spores.Length==1 && Wait>7.8, "due tick emitted exactly once");
                Start(ColdOrder);next=NextSpore();while(next.MoveNext())yield return next.Current;
                double t=Now;
                while(Now+1e-7<t+4.75)yield return null;
                report.savedRemaining=Wait;Near(3.25,Wait,"saved known partial cycle");
                Check(Spores.Length==1,"cold slot written with a living creature");
                Save();

            }
            finally {Set(effects,"infectedHostChance",priorChance);Time.captureDeltaTime=priorStep;}
        }
        private static IEnumerator CombatEdges()
        {
            Start(Spore,Host,Contract);
            var next=NextSpore();while(next.MoveNext())yield return next.Current;
            var unit=Spores.Single();
            var weak=Target(unit.transform.position,1);
            float oldScale=Time.timeScale;Time.timeScale=0;
            try {for(int i=0;i<3;i++)yield return null;Check(!weak.IsDead && unit.gameObject.activeSelf,"paused overlapping contact does not hit");}
            finally {Time.timeScale=oldScale;}
            yield return null;yield return null;
            Check(weak.IsDead && Hosts.Length==0 && Row(Contract).bloodContractKillProgress==1,"spore kill credited once, cannot create host");
            Start(Spore);Stats.SetBaseStat(CharacterStatType.AttackPower,0);
            next=NextSpore();while(next.MoveNext())yield return next.Current;
            unit=Spores.Single();var target=Target(unit.transform.position,10);
            Near(0, Get<float>(unit,"damage"), "zero power has no damage floor");
            var zero = new Gate();
            using (target.BindDamageGate(zero)) { yield return null; yield return null; }
            Check(zero.Hits.Count==0,"zero-power contact submits no positive damage");
            Near(10,target.Stats.CurrentHealth,"zero attack power sends zero damage");
            Check(!unit.gameObject.activeSelf,"zero-power contact consumes spore");
            Stats.SetBaseStat(CharacterStatType.AttackPower,.5f);
            var fractional = new Gate();
            using (target.BindDamageGate(fractional))
            {
                for(int i=0;i<2;i++)
                {
                    double deadline=Now+Wait+2;
                    while(fractional.Hits.Count<=i && Now<deadline)yield return null;
                    Check(fractional.Hits.Count==i+1 && fractional.Hits[i].damage==.5f,"one half-point impact from each spore");
                    Near(i==0?10:9,target.Stats.CurrentHealth,"same target accumulates two half-point impacts");
                }
            }
        }
        private static IEnumerator Continued(PlayerController owner)
        {
            Begin(owner);Time.captureDeltaTime=.03125f;
            Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(ColdOrder),"new process restores exact order");
            Check(Spores.Length==0 && Hosts.Length==0,"no old creatures after main-menu Continue");
            report.continueRemaining=Wait;
            if (Environment.GetCommandLineArgs().Contains("-legacySpore"))
                Check(Wait>7 && Wait<=8,"old slot with no timer starts a fresh eight-second cycle");
            else
                Check(Wait>0 && Wait<=3.25,"partly elapsed timer in new process");
            double start=Now,remaining=Wait;
            var next=NextSpore();while(next.MoveNext())yield return next.Current;
            Check(Math.Abs((Now-start)-remaining)<.04,"first resumed spore follows saved deadline");
            var target=Target(Spores.Single().transform.position,20);
            yield return null;yield return null;
            Near(20-Stats.AttackPower,target.Stats.CurrentHealth,"new spore fully functional after Continue");
            Near(8-(Now-start-remaining),Wait,"resumed cadence after first impact");
        }
    }
}
