using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class TentacleColonyItemChecks
    {
        private const string Bind="tentacle_colony", Host="infected_host", Spore="spore_colony", Contract="blood_contract";
        private static readonly string[] ColdOrder={Contract,Bind,Host};
        [Serializable] private class Report : HubItemReport
        {
            public int combatOrders,slotOrders;
            public double firstPulse,secondPulse,slowSeconds,savedRemaining,resumedRemaining;
        }
        private static Report r;
        private static double Now => Time.timeAsDouble;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static double Remaining => inv.CaptureSavedItems().Single(x=>x.itemId==Bind).tentacleBindSecondsRemaining;
        private static void Near(double wanted,double actual,string label)
            => Check(Math.Abs(actual-wanted)<.0002,label+" expected="+wanted+" actual="+actual);
        private static IEnumerator Until(double time)
        {
            while(Now+1e-7<time) yield return null;
        }
        private static void Start(params string[] order)
        {
            Reset(); Stats.SetBaseStat(CharacterStatType.AttackPower,10);
            foreach(string id in order) Acquire(id);
        }
        private static EnemyController Mob(float distance,float hp=30)
        {
            var e=Enemy(player.transform.position+Vector3.right*distance);
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth,hp,true);
            return e;
        }
        private static bool Art(EnemyController e)
        {
            var root=e.transform.Find("TentacleColonyBind");
            return root!=null && root.gameObject.activeInHierarchy;
        }
        private static void Save()=>Check(SaveService.TrySaveActiveRun(out var reason),"write Normal slot "+reason);
        private static void Load()
        {
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),"apply actual slot "+why);
        }
        public static void Run(){r=new Report();HubItemPlayMode.Run("bindItem",r,Cases);}
        public static void Continue()
        {
            var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-bindSave");
            if(i<0)throw new ArgumentException("Specify -bindSave");
            r=new Report();HubItemPlayMode.Run("bindContinue",r,Continued,continueFrom:args[i+1]);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);Time.captureDeltaTime=.05f;
            Start();yield return new WaitForSeconds(4);
            Acquire(Bind);double start=Now;
            Near(3,Remaining,"fresh three seconds after a long empty inventory");
            var first=Mob(1);var edge=Mob(5.5f);var outside=Mob(5.6f);
            var hits=new Gate();
            using(first.BindDamageGate(hits))
            {
                var wait=Until(start+1);while(wait.MoveNext())yield return wait.Current;
                Acquire("active_fiber");Near(2,Remaining,"unrelated acquisition preserves clock");
                float scale=Time.timeScale;Time.timeScale=0;
                try{for(int i=0;i<5;i++)yield return null; Near(2,Remaining,"pause freezes waiting");}finally{Time.timeScale=scale;}
                while(Now+1e-6<start+3){Check(hits.Hits.Count==0,"no early bind");yield return null;}
                Check(hits.Hits.Count==1 && edge.StatusEffects.IsSlowed && !outside.StatusEffects.IsSlowed,"inclusive radius and outside target");
                r.firstPulse=hits.Hits[0].time-start;Near(3,r.firstPulse,"first actual pulse");
                Near(5,first.Stats.MoveSpeed,"half speed"); Near(29,edge.Stats.CurrentHealth,"one damage at range boundary");
                Check(Art(first) && !first.StatusEffects.IsFrozenVisualActive && !first.StatusEffects.IsStunned,"tentacles are visible, cold and stun are absent");
                Time.timeScale=0;
                try { for(int i=0;i<5;i++)yield return null;Near(.5,first.StatusEffects.ActiveSlowRatio,"pause preserves active bind"); }finally{Time.timeScale=scale;}
                double applied=hits.Hits[0].time;
                while(first.StatusEffects.IsSlowed && Now-applied<1.3)yield return null;
                r.slowSeconds=Now-applied;Check(Math.Abs(r.slowSeconds-1.2)<.051,"1.2 seconds within frame precision");
                wait=Until(start+6.05);while(wait.MoveNext())yield return wait.Current;
                r.secondPulse=hits.Hits[1].time-start;Near(6,r.secondPulse,"second pulse on cadence");
            }

            var bounds=OtherSlowsAndCallbacks();while(bounds.MoveNext())yield return bounds.Current;
            float oldChance=Get<float>(effects,"infectedHostChance");Set(effects,"infectedHostChance",1f);
            try
            {
                foreach(var order in Orders(new[]{Bind,Host,Spore,Contract}))
                {
                    Start(order);
                    var a=Mob(1,1);var b=Mob(2);var spare=Mob(3);
                    var gate=new Gate();
                    using(b.BindDamageGate(gate))
                    {
                        start=Now;var wait=Until(start+3.05);while(wait.MoveNext())yield return wait.Current;
                        Check(a.IsDead && gate.Hits.Count==1 && gate.Hits[0].damage==1,"credited lethal first bind still hits second target exactly once");
                        Near(30,spare.Stats.CurrentHealth,"third enemy unharmed");Check(!spare.StatusEffects.IsSlowed,"third enemy unaffected");
                        Check(inv.CaptureSavedItems().Single(x=>x.itemId==Contract).bloodContractKillProgress==1,"bind kill progresses contract once");
                        Check(!UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None).Any(),"bind cannot produce 074 and does not accelerate 075");
                        Near(8-(Now-start),inv.CaptureSavedItems().Single(x=>x.itemId==Spore).sporeSpawnSecondsRemaining,"independent 075 clock");
                    }
                    r.combatOrders++;
                }
                var together=ThreeColonies();while(together.MoveNext())yield return together.Current;
                foreach(var order in Orders(new[]{Bind,Host,Contract}))
                {
                    Start(order);var e=Mob(1);start=Now;
                    var wait=Until(start+3.5);while(wait.MoveNext())yield return wait.Current;
                    Check(Art(e) && e.StatusEffects.IsSlowed,"live bind at save");
                    double left=Remaining;Save();Load();
                    Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order),"disk restores acquisition order");
                    Near(left,Remaining,"saved partial cycle");Check(!Art(e) && !e.StatusEffects.IsSlowed,"warm restore clears old visual and only its bind");
                    var gate=new Gate();using(e.BindDamageGate(gate))
                    {
                        start=Now;wait=Until(start+left+.05);while(wait.MoveNext())yield return wait.Current;
                        Check(gate.Hits.Count==1,"one fresh pulse after load"); Near(left,gate.Hits[0].time-start,"restored deadline");
                    }
                    r.slotOrders++;
                }
                Start(Bind);inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Bind,hasTentacleBindTimer=true,tentacleBindSecondsRemaining=0}});
                var ready=Mob(1);yield return null;yield return null;
                Near(29,ready.Stats.CurrentHealth,"stored due pulse fires once");Check(Remaining>2.8,"no duplicate due pulse");

                Start(ColdOrder);var coldTarget=Mob(1);double t=Now;
                var until=Until(t+3.75);while(until.MoveNext())yield return until.Current;
                Check(coldTarget.StatusEffects.IsSlowed && Art(coldTarget),"cold save taken with a real binding");
                r.savedRemaining=Remaining;Near(2.25,Remaining,"known cold-slot remainder");Save();
            }
            finally{Set(effects,"infectedHostChance",oldChance);}
        }

        private static IEnumerator ThreeColonies()
        {
            Start(Bind,Host,Spore,Contract);double start=Now;
            var wait=Until(start+6.5);while(wait.MoveNext())yield return wait.Current;
            var donor=Enemy(Origin);donor.TakeDamage(donor.Stats.CurrentHealth,player.GetHealthEffectSource("basic/melee"));
            wait=Until(start+8.95);while(wait.MoveNext())yield return wait.Current;
            var units=UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None);
            Check(units.Length==2 && units.Select(x=>x.Kind).Distinct().Count()==2,"074 and 075 both live before 076 pulse");
            var a=Mob(4.5f);var b=Mob(5.1f);var ga=new Gate();var gb=new Gate();
            using(a.BindDamageGate(ga))using(b.BindDamageGate(gb))
            {
                wait=Until(start+9.05);while(wait.MoveNext())yield return wait.Current;
                Check(Art(a) && Art(b) && units.All(x=>x.gameObject.activeSelf),"076 binds both enemies without consuming either companion");
                wait=Until(start+10.5);while(wait.MoveNext())yield return wait.Current;
                var all=ga.Hits.Concat(gb.Hits).ToArray();
                Check(all.Count(h=>h.source.EffectId.Contains("tentacle_colony") && h.damage==1)==2
                    && all.Count(h=>h.source.EffectId.Contains("spore_colony") && h.damage==10)==1,"independent companion attacks on the bound group");
            }
        }

        private static IEnumerator OtherSlowsAndCallbacks()
        {
            Start(Bind);var e=Mob(1);var nearby=Mob(2);
            var immune=new Gate{Block=DamageBlockReason.Immune};
            bool slowFirst=false;
            immune.Callback=_=>slowFirst=e.StatusEffects.IsSlowed;
            using(e.BindDamageGate(immune))Call(effects,"ApplyTentacleBind");
            Check(slowFirst && immune.Hits.Count==1 && Art(e),"immune target is already bound at damage gate");
            Near(30,e.Stats.CurrentHealth,"immune damage blocked");Near(.5,e.StatusEffects.ActiveSlowRatio,"slow independent of blocked damage");
            e.StatusEffects.ApplyMoveSpeedSlow(.7f,.6f,player.GetHealthEffectSource("test/strong"));
            Near(3,e.Stats.MoveSpeed,"stronger slow wins");yield return new WaitForSeconds(.7f);
            Near(5,e.Stats.MoveSpeed,"remaining bind resumes after stronger slow expires");
            e.StatusEffects.ApplyMoveSpeedSlow(.3f,2,player.GetHealthEffectSource("test/weak"));
            Check(inv.RemoveItem(Bind),"remove during binding");Near(7,e.Stats.MoveSpeed,"removal preserves unrelated slow");
            Check(!Art(e) && !Art(nearby),"no stale bindings after removal");
            Acquire(Bind);Near(3,Remaining,"reacquire starts full interval");

            Start(Bind);Stats.SetBaseStat(CharacterStatType.AttackPower,0);
            e=Mob(1);var zero=new Gate();
            using(e.BindDamageGate(zero))Call(effects,"ApplyTentacleBind");
            Check(e.StatusEffects.IsSlowed && zero.Hits.Count==0,"zero attack power still slows, no positive damage submitted");
            Stats.SetBaseStat(CharacterStatType.AttackPower,5);
            Call(effects,"ApplyTentacleBind");Near(30,e.Stats.CurrentHealth,"half-point pending");
            Call(effects,"ApplyTentacleBind");Near(29,e.Stats.CurrentHealth,"two half-point binds commit one HP");

            Start(Bind);var one=Mob(1);var two=Mob(2);
            var mutation=new Gate();mutation.Callback=_=>{
                Stats.SetBaseStat(CharacterStatType.AttackPower,40);
                Get<List<EnemyController>>(effects,"tempEnemyTargets").Clear();
            };
            using(one.BindDamageGate(mutation))Call(effects,"ApplyTentacleBind");
            Near(29,two.Stats.CurrentHealth,"target set and damage snapshotted before first target callbacks");
            Start(Bind); one=Mob(1); two=Mob(2);
            mutation=new Gate();mutation.Callback=_=>{
                var pos=two.transform.position;
                two.ConfigureWithContext(null, new EnemySpawnRuleConfig { name="reused", maxHealth=30,
                    moveSpeed=10, enableContactDamage=false }, pos,pos,new EnemySpawnContext(null,null));
                two.SetAiSuppressed(true);
            };
            using(one.BindDamageGate(mutation))Call(effects,"ApplyTentacleBind");
            Check(!two.StatusEffects.IsSlowed && !Art(two) && two.Stats.CurrentHealth==30,"recycled second target generation is never bound");

            Start(Bind,"freezing_nerve");one=Mob(1);
            Inflict(one,1);
            Check(one.StatusEffects.IsFrozenVisualActive && one.Stats.MoveSpeed==7,"real freezing nerve hit");
            Call(effects,"ApplyTentacleBind");
            Check(Art(one) && one.StatusEffects.IsFrozenVisualActive && one.Stats.MoveSpeed==5,"native ice and tentacle coexist with strongest slow only");
            Check(inv.RemoveItem(Bind) && one.StatusEffects.IsFrozenVisualActive && one.Stats.MoveSpeed==7,"ice survives tentacle removal");

            Start(Bind);one=Mob(1);two=Mob(2);
            mutation=new Gate();mutation.Callback=_=>inv.RemoveItem(Bind);
            using(one.BindDamageGate(mutation))Call(effects,"ApplyTentacleBind");
            Check(!Art(one) && !two.StatusEffects.IsSlowed && two.Stats.CurrentHealth==30,"removal in first callback cancels pending target");
        }

        private static IEnumerator Continued(PlayerController owner)
        {
            Begin(owner);Time.captureDeltaTime=.03125f;
            Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(ColdOrder),"new process restores exact inventory order");
            bool legacy=Environment.GetCommandLineArgs().Contains("-legacyBind");
            r.resumedRemaining=Remaining;
            Check(legacy ? Remaining>2 && Remaining<=3 : Remaining>0 && Remaining<=2.25,"resumed wait consistent with saved format");
            var e=Mob(1);Check(!Art(e) && !e.StatusEffects.IsSlowed,"cold load starts with no binding");
            var gate=new Gate();using(e.BindDamageGate(gate))
            {
                double start=Now,left=Remaining;var wait=Until(start+left+.04);while(wait.MoveNext())yield return wait.Current;
                Check(gate.Hits.Count==1 && Art(e) && e.StatusEffects.IsSlowed,"first resumed pulse binds once");
                Check(Math.Abs(gate.Hits[0].time-start-left)<.033,"resumed pulse at its original deadline");
                Near(Stats.AttackPower*.1f,gate.Hits[0].damage,"new pulse uses restored actual attack power");
            }
        }
    }
}
