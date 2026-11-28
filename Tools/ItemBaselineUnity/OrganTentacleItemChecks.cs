using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class OrganTentacleItemChecks
    {
        private const string Id = "organ_tentacle", Eye = "mutant_eye", Heat = "overheated_organ";
        private const string Blast = "explosive_blood_cell", Repeat = "cell_proliferation", Rear = "laryngeal_nerve";
        private static readonly Vector3 Center = Origin + new Vector3(.5f, 0, .5f);
        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores;
            public List<float> remainingAtSave = new List<float>();
            public List<double> restoredFirstStrikeSeconds = new List<double>();
        }
        private static Report report;
        private static object Clock => Get<object>(Get<object>(effects, "timed"), "tentacleClock");
        private static SavedItemStateData Saved() => inv.CaptureSavedItems().Single(s => s.itemId == Id);
        private static void Start(params string[] ids)
        {
            Reset(ids);
            player.SpawnAt(Center);
            player.FaceDirection(PlayerController.Direction.Up);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
        }
        // Test matrices advance only this clock to a deadline. Field and disk cases use the live game clock.
        private static void Tick(bool due = true)
        {
            if (due) Set(Clock, "nextStrike", Time.timeAsDouble);
            Physics.SyncTransforms();
            Call(effects, "UpdateTentacleAutoAttack");
        }
        private static EnemyController At(float x,float z) => Enemy(Center + new Vector3(x,0,z));
        private static bool FromTentacle(HealthEffectSource s) => s.EffectId.Contains("item/"+Id+"/") && s.EffectId.EndsWith("/strike");
        private static int Strikes(Gate g) => g.Hits.Count(h=>FromTentacle(h.source));
        private static void ClockCases()
        {
            Start(Id);
            Check(!inv.TryAcquireItem(Id,out _),"duplicate 054 refused");
            Equal(1.2f,Saved().organTentacleSecondsRemaining,"fresh cooldown");
            var clock = Clock;
            Call(clock,"SetOwned",true,100d,1.2f,new SavedItemStateData());
            bool Due(double time) => (bool)Call(clock,"TakeDueStrike",time);
            Check(!Due(101.1999) && Due(101.2) && !Due(101.2),"inclusive first deadline, paid once");
            Check(Due(105.9) && !Due(105.9) && !Due(105.9999) && Due(106d),"late frame emits once, original phase retained");
            var e=At(1,0);var g=new Gate();
            using(e.BindDamageGate(g))
            {
                Set(clock,"nextStrike",Time.timeAsDouble-3.3);Tick(false);Tick(false);
                Check(Strikes(g)==1,"one actual attack after a multi-period stall");
                Equal(.3f,Saved().organTentacleSecondsRemaining,"next original phase after stall");
            }
            Start(Id);Tick();var late=At(2,0);var gate=new Gate();
            using(late.BindDamageGate(gate)){Tick(false);Check(gate.Hits.Count==0,"empty sweep consumed");Tick();}
            Check(Strikes(gate)==1,"target after empty sweep waits until next deadline");
            Set(Clock,"nextStrike",Time.timeAsDouble+.37);Acquire(Eye);Equal(.37f,Saved().organTentacleSecondsRemaining,"partner pickup keeps timer");
            inv.RemoveItem(Eye);Equal(.37f,Saved().organTentacleSecondsRemaining,"partner removal keeps timer");
            effects.enabled=false;Check(inv.RemoveItem(Id),"discard while facade disabled");Acquire(Id);
            Equal(1.2f,Saved().organTentacleSecondsRemaining,"reacquisition starts full period even while disabled");
        }
        private static void TargetRules()
        {
            Start(Id);
            var far=At(4,0);var left=At(-2,0);var right=At(2,0);
            var gf=new Gate();var gl=new Gate();var gr=new Gate();var order=new List<int>();
            gf.Callback=_=>order.Add(0);gl.Callback=_=>order.Add(1);gr.Callback=_=>order.Add(2);
            using(far.BindDamageGate(gf))using(left.BindDamageGate(gl))using(right.BindDamageGate(gr))
            {
                Tick();Check(order.SequenceEqual(new[]{1,2}),"nearest pair, equal distance by logical spawn order");
                order.Clear();far.transform.position=Center+Vector3.forward;
                Tick();Check(order.SequenceEqual(new[]{0,1}),"next sweep re-ranks current positions");
                order.Clear();far.gameObject.SetActive(false);right.transform.position=Center+Vector3.right*4.501f;
                left.transform.position=Center+Vector3.up*7+Vector3.left*4.5f;
                Tick();Check(order.SequenceEqual(new[]{1}),"4.5 inclusive; 4.501 excluded; only horizontal distance counts");
                order.Clear();left.transform.position=Center;
                Tick();Check(order.SequenceEqual(new[]{1}),"overlapping center remains eligible");
            }
            Start(Id);var behind=At(0,2);var front=At(3,0);var side=At(-3.5f,0);
            var a=new Gate();var b=new Gate();var c=new Gate();
            var wall=Wall(Center+Vector3.forward,new Vector3(.8f,20,.15f));
            using(behind.BindDamageGate(a))using(front.BindDamageGate(b))using(side.BindDamageGate(c))
            {
                Tick();Check(Strikes(a)==0 && Strikes(b)==1 && Strikes(c)==1,"near target behind solid wall excluded");
                wall.isTrigger=true;Tick();Check(Strikes(a)==1 && Strikes(b)==2 && Strikes(c)==1,"nonblocking trigger, two nearest");
            }
            Start(Id);
            var map=new GameObject("054 grid visibility fixture");
            var grid=map.AddComponent<ReflectionGridFixture>();
            var active=typeof(BiomeManager).GetProperty("Active",BindingFlags.Static|BindingFlags.Public);
            var old=BiomeManager.Active;
            try
            {
                active.SetValue(null,grid);
                Set(grid,"minHeightLevel",2);
                Set(grid,"maxHeightLevel",2);
                Set(grid,"heightStep",.75f);
                grid.AddRuntimeBlockedCells(new[]{new Vector2Int(120,122)});
                behind=At(0,3);front=At(-3.4f,0);a=new Gate();b=new Gate();
                using(behind.BindDamageGate(a))using(front.BindDamageGate(b))Tick();
                Check(a.Hits.Count==0 && Strikes(b)==1,"unwalkable terrain hides target without wall collider");
                var grounded = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Single(r=>r.name=="OrganTentacleStrike");
                Vector3 root = grounded.transform.position;
                Equal(1.5f,root.y,"strike originates on raised terrain even with elevated actor pivot");
                player.SpawnAt(Center + Vector3.forward * 2);
                front.transform.position += Vector3.left;
                Check(grounded.transform.position == root && !grounded.transform.IsChildOf(player.transform)
                    && !grounded.transform.IsChildOf(front.transform),"impact stays planted when caster and target move");
            }
            finally { active.SetValue(null,old);UnityEngine.Object.Destroy(map); }
        }
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void DamageAndSkills()
        {
            foreach (float power in new[]{0f,.2f,1f,10f,37.5f,100f})
            {
                Start(Id);player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,power);
                var target=At(1,0);var g=new Gate();
                using(target.BindDamageGate(g))Tick();
                Equal(Mathf.Max(.1f,power*.3f),g.Hits.Single().damage,"actual 30% attack power with .1 floor");
            }
            Start(Id,Eye);
            var close=At(0,1);var q=new Gate();Physics.SyncTransforms();
            using(close.BindDamageGate(q))Call(attack,"MeleeAttack");
            Equal(12.5f,q.Hits.Single().damage,"054 imposes no penalty on Q including 053");
            Call(attack,"RangedAttack");Equal(12.5f,Get<float>(Shots().Single(),"damage"),"no W penalty including 053");
            using(close.BindDamageGate(q))Tick();Equal(3,q.Hits.Last().damage,"053 flat basic bonus not applied to tentacle");
            Start(Id);close=At(0,1);q=new Gate();
            using(close.BindDamageGate(q))Call(attack,"MeleeAttack");
            Equal(10,q.Hits.Single().damage,"Q base 10");
            Call(attack,"RangedAttack");Equal(10,Get<float>(Shots().Single(),"damage"),"W base 10");
        }
        private static void StatAndTargetModifiers()
        {
            foreach(string partner in new[]{"dense_muscle","hardened_muscle","heart_sniper","bio_resonance"})
            foreach(var ids in Orders(new[]{Id,partner}))
            {
                Start(ids);
                var target = At(2,0);
                var gate = new Gate();
                float power = partner=="dense_muscle"?11f:partner=="hardened_muscle"?12f:10f;
                Equal(power,player.Stats.AttackPower,"equipped flat stat on actual player");
                float expected = power*.3f*(partner=="heart_sniper"?1.25f:1f);
                using(target.BindDamageGate(gate))
                {
                    Tick(); Tick();
                    Equal(expected,gate.Hits[0].damage,"target conditions follow 30% base");
                    Equal(expected*(partner=="bio_resonance"?1.1f:1f),gate.Hits[1].damage,"second resolved hit handles per-target resonance");
                    inv.RemoveItem(partner);
                    Tick();Equal(3f,gate.Hits.Last().damage,"next strike reads current stat and ownership");
                }
                report.acquisitionOrders++;
            }
        }
        private static void Partners()
        {
            var partners=Piercing.Concat(Beams).Concat(Splits).Concat(Walls).Concat(Poisons).Concat(Bleeds)
                .Concat(new[]{"cooling_nerve","freezing_nerve","frost_ganglion","acid_leak","acidic_rupture","acid_cyst","double_core","triple_core","homing_cell","hypertrophy_cell",Rear,Blast,Repeat,Heat,Eye});
            foreach(var partner in partners)
            foreach(var ids in Orders(new[]{Id,partner}))
            {
                Start(ids);
                var first=At(-1,0);var second=At(1.5f,0);var third=At(2,0);
                var g=new Gate();var h=new Gate();var outside=new Gate();
                using(first.BindDamageGate(g))using(second.BindDamageGate(h))using(third.BindDamageGate(outside))Tick();
                Check(Strikes(g)==1 && Strikes(h)==1 && outside.Hits.Count==0,"two separate contacts, no derived splash "+partner);
                Equal(3,g.Hits.Single().damage,"source-specific strike damage "+partner);
                Check(Shots().Length==0,"automatic strike creates no projectile");
                var status=first.StatusEffects;
                Check(status==null || !status.IsPoisoned && !status.IsBleeding && !status.IsSlowed,"indirect strike does not apply direct-hit statuses");
                Check(!UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None).Any(),"no acid puddle from indirect strike");
                if(partner==Heat) Check(inv.CaptureSavedItems().Single(s=>s.itemId==Heat).overheatStacks==0,"054 does not charge 052");
                Check(inv.RemoveItem(partner),"remove partner");using(first.BindDamageGate(g))Tick();
                Check(Strikes(g)==2,"054 still works after partner removal");
                Check(inv.RemoveItem(Id),"remove 054");using(first.BindDamageGate(g))Tick(false);
                Check(Strikes(g)==2,"removed 054 cannot attack");
                report.acquisitionOrders++;
            }
        }
        private static IEnumerator RepeatAndPause()
        {
            Start(Id,Repeat);float chance=Get<float>(effects,"cellProliferationChance");
            Set(effects,"cellProliferationChance",1f);
            try
            {
                var e=At(1,0);var g=new Gate();using(e.BindDamageGate(g))
                {
                    Tick();yield return new WaitForSeconds(.60f);
                    Check(Strikes(g)==1 && Shots().Length==0,"even guaranteed 050 does not repeat a tentacle strike");
                    float left=Saved().organTentacleSecondsRemaining;float scale=Time.timeScale;
                    try
                    {
                        Time.timeScale=0;for(int i=0;i<8;i++) yield return null;
                        Equal(left,Saved().organTentacleSecondsRemaining,"pause freezes remaining delay");
                        Set(Clock,"nextStrike",Time.timeAsDouble);Tick(false);Check(Strikes(g)==1,"due strike held during pause");
                    }
                    finally{Time.timeScale=scale;}
                    Tick(false);Check(Strikes(g)==2,"due strike released once on resume");
                }
            }
            finally{Set(effects,"cellProliferationChance",chance);}
        }
        private static void InStrikeChanges()
        {
            foreach(bool reload in new[]{false,true})
            {
                Start(Id);
                if(reload)Check(SaveService.TrySaveActiveRun(out var saved),"save prior to synchronous restore "+saved);
                var e=At(1,0);var other=At(2,0);var g=new Gate();var h=new Gate();
                g.Callback=source=>{
                    Equal(1.2f,Saved().organTentacleSecondsRemaining,"next deadline committed before first hit");
                    if(reload)
                    {
                        SaveService.UseStorageRootForTests(report.saveRoot);
                        Check(SaveService.TryContinue(GameDifficulty.Normal,out var err) && SaveService.TryRestorePendingSession(out _,out err),"restore within strike "+err);
                    }
                    else { inv.RemoveItem(Id);Acquire(Id); }
                };
                using(e.BindDamageGate(g))using(other.BindDamageGate(h))Tick();
                Check(Strikes(g)==1 && h.Hits.Count==0,"previous ownership/session cannot hit a second target");
                Check(!UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Any(r=>r.name=="OrganTentacleStrike"),
                    "former acquisition visual retired before restore or reacquisition");
                Equal(1.2f,Saved().organTentacleSecondsRemaining,"new owner clock survives in-flight callback");
            }
        }
        private static IEnumerator Disk()
        {
            foreach(var ids in new[]{new[]{Id},new[]{Id,Eye},new[]{Eye,Id},new[]{Id,Blast,Heat},new[]{Heat,Blast,Id},new[]{Eye},Array.Empty<string>()})
            {
                Start(ids);
                bool has=ids.Contains(Id);
                yield return new WaitForSeconds(.43f);
                float remaining=has?Saved().organTentacleSecondsRemaining:0;
                if(has)Check(remaining>.7f && remaining<.8f,"partly elapsed actual scaled time");
                Check(SaveService.TrySaveActiveRun(out var error),"write Normal slot "+error);
                inv.ClearAllItems();Acquire(Id);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"read Normal slot "+error);
                Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(ids),"disk restores exact order");
                player.SpawnAt(Center);player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10f);
                if(has)Equal(remaining,Saved().organTentacleSecondsRemaining,"restore partial cooldown");
                var target=At(2,0);var gate=new Gate();double begin=Time.timeAsDouble;
                using(target.BindDamageGate(gate))yield return new WaitForSeconds(has?1.07f:1.3f);
                if(has)
                {
                    Check(Strikes(gate)==1,"one real automatic attack after restore");
                    double delay=gate.Hits.Single().time-begin;
                    Check(Math.Abs(delay-remaining)<.035,"disk first attack matches saved remaining time");
                    Equal(3,gate.Hits.Single().damage,"restored strike damage");
                    report.remainingAtSave.Add(remaining);report.restoredFirstStrikeSeconds.Add(delay);
                }
                else Check(gate.Hits.Count==0,"unowned Normal slot never attacks");
                report.diskRestores++;
            }
            Start(Id);
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Id}});
            Equal(1.2f,Saved().organTentacleSecondsRemaining,"legacy slot without timer starts at full period");
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Id,hasOrganTentacleTimer=true,organTentacleSecondsRemaining=0}});
            var e=At(1,0);var g=new Gate();using(e.BindDamageGate(g)){Tick(false);Tick(false);}
            Check(Strikes(g)==1,"saved zero means due exactly once");
        }
        public static void Run()
        {
            report=new Report();HubItemPlayMode.Run("tentacleItem",report,Cases);
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);Vector3 original=owner.transform.position;
            try
            {
                ClockCases();TargetRules();DamageAndSkills();StatAndTargetModifiers();Partners();InStrikeChanges();
                var pause=RepeatAndPause();while(pause.MoveNext())yield return pause.Current;
                var disk=Disk();while(disk.MoveNext())yield return disk.Current;
            }
            finally{Reset();owner.SpawnAt(original);}
        }
    }
}
