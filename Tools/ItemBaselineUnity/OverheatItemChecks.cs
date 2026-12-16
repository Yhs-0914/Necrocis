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
    public static class OverheatItemChecks
    {
        private const string Heat="overheated_organ", Blast="explosive_blood_cell", Repeat="cell_proliferation";
        [Serializable] private class Report : HubItemReport { public int acquisitionOrders, diskRestores; }
        private static Report report;
        public static void Run(){report=new Report(); HubItemPlayMode.Run("overheatItem",report,Cases);}
        private static object State => Get<object>(Get<object>(effects,"timed"),"overheatRuntime");
        private static int Stacks => (int)Call(State,"StacksAt",Time.timeAsDouble);
        private static void Start(params string[] ids)
        {
            Reset(ids);
            player.GetComponent<Health>().ResetHealth();
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,100);
            player.FaceDirection(PlayerController.Direction.Up);
        }
        private static void Prime(int count,float damage=100)
        {
            for(int i=0;i<count;i++)effects.NotifyBasicAttackPerformed(damage,~0,8,Vector3.forward);
        }
        private static Projectile[] Shots()=>UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void ClearShots(){foreach(var p in Shots())p.gameObject.SetActive(false);}
        private static void W(){Physics.SyncTransforms();Call(attack,"RangedAttack");}
        private static SavedItemStateData Saved()=>inv.CaptureSavedItems().Single(s=>s.itemId==Heat);
        private static bool HeatHit(HealthEffectSource source)=>source.EffectId.Contains("item/"+Heat+"/") && source.EffectId.EndsWith("/explosion");
        private static EnemyController Side(float x)=>Enemy(player.transform.position+Vector3.right*x);
        private static void AssertBurst(Gate g,float damage,string label)
        {
            var hits=g.Hits.Where(h=>HeatHit(h.source)).ToArray();
            Check(hits.Length==1,label+" one explosion");Equal(damage,hits[0].damage,label+" damage");
        }
        private static void Durations()
        {
            Start(Heat);
            Check(!inv.TryAcquireItem(Heat,out _),"duplicate refused");
            float speed=effects.GetAttackCooldownMultiplier();
            for(int i=1;i<=9;i++)
            {
                Prime(1);Check(Stacks==i,"stack "+i);
                Equal(speed/(1+i*.06f),effects.GetAttackCooldownMultiplier(),"actual W cooldown multiplier");
                Equal(speed/(1+i*.06f),effects.GetAttackCooldownMultiplier(true),"actual Q cooldown multiplier");
            }
            var edge=Side(2.5f);var outside=Side(2.503f);
            var g=new Gate();var o=new Gate();
            float hp=player.Stats.CurrentHealth;
            using(edge.BindDamageGate(g))using(outside.BindDamageGate(o))
            {
                Prime(1);AssertBurst(g,150,"inclusive horizontal centre radius");
                Check(o.Hits.Count==0,"outside radius not hit");
                Equal(hp-1,player.Stats.CurrentHealth,"fixed one HP");
                Check(Stacks==0,"tenth consumes all stacks");
                Equal(speed,effects.GetAttackCooldownMultiplier(),"normal cooldown after burst");
            }
            Start(Heat);
            foreach(var gap in new[]{1.3999,1.4,1.4001,2.0})
            {
                Call(State,"Clear");Call(State,"Add",100d,1.4f,10);Call(State,"Add",100d+gap,1.4f,10);
                Check((int)Call(State,"StacksAt",100d+gap)==(gap<=1.4?2:1),"exact boundary gap "+gap);
            }
            Call(State,"Clear");
            Prime(5);
            Acquire("homing_cell");Check(Stacks==5,"unrelated pickup retains heat");
            inv.RemoveItem("homing_cell");Check(Stacks==5,"unrelated removal retains heat");
            inv.RemoveItem(Heat);Acquire(Heat);Check(Stacks==0,"same-frame discard and reacquire starts fresh");
        }
        private static IEnumerator TimeAndDisk()
        {
            foreach(var ids in new[]{new[]{Heat},new[]{Heat,Blast},new[]{Blast,Heat},new[]{Heat,"platelet_membrane"},new[]{"swift_cell"}})
            {
                Start(ids);bool owns=ids.Contains(Heat);
                if(owns)Prime(9);
                yield return new WaitForSeconds(.52f);
                float left=owns?Saved().overheatSecondsRemaining:0;
                Check(!owns || left>.80f && left<.92f,"partially spent window captured");
                Check(SaveService.TrySaveActiveRun(out var error),"save Normal slot "+error);
                if(!owns)Acquire(Heat);
                inv.ClearAllItems();
                yield return new WaitForSeconds(1.5f);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"continue actual slot "+error);
                Check(inv.AcquiredItems.Select(a=>a.ItemId).SequenceEqual(ids),"exact saved inventory order");
                Check(Stacks==(owns?9:0),"only owned saved heat is restored");
                if(owns)
                {
                    Equal(left,Saved().overheatSecondsRemaining,"restore relative time including disk wait");
                    Equal(1/1.54f,effects.GetAttackCooldownMultiplier(),"restored 54% speed");
                    if(ids[0]==Blast)
                    {
                        yield return new WaitForSeconds(left+.04f);
                        Equal(1,effects.GetAttackCooldownMultiplier(),"speed expires without next attack");
                        Check(Stacks==0,"expired before first post-restore attack");Prime(1);Check(Stacks==1,"new chain after expiry");
                    }
                    else
                    {
                        var target=Side(1.8f);var g=new Gate();float hp=player.Stats.CurrentHealth;
                        using(target.BindDamageGate(g))Prime(1);
                        AssertBurst(g,150,"one burst after restore");Equal(hp-1,player.Stats.CurrentHealth,"one cost after continue");
                    }
                }
                report.diskRestores++;
            }
            Start(Heat);Prime(4);yield return new WaitForSeconds(.35f);
            float before=Saved().overheatSecondsRemaining;float old=Time.timeScale;
            try
            {
                Time.timeScale=0;yield return new WaitForSecondsRealtime(.18f);
                Equal(before,Saved().overheatSecondsRemaining,"pause freezes heat clock");
            }
            finally{Time.timeScale=old;}
            yield return new WaitForSeconds(before+.05f);
            Check(Stacks==0 && Saved().overheatStacks==0,"expired stacks cannot enter save");
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Heat}});
            Check(Stacks==0,"legacy save defaults to zero");
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Heat,overheatStacks=50,overheatSecondsRemaining=99}});
            Check(Stacks==9,"saved stacks bounded below burst threshold");Equal(1.4f,Saved().overheatSecondsRemaining,"saved time bounded");
            inv.RestoreSavedItems(new[]{new SavedItemStateData{itemId=Heat,overheatStacks=5,overheatSecondsRemaining=float.NaN}});
            Check(Stacks==0,"invalid saved timer cleared");
        }
        private static void DefensesAndOrder()
        {
            foreach(var partner in new[]{"exoskeleton","reflective_skin","platelet_membrane","swift_cell"})
            foreach(var ids in Orders(new[]{Heat,partner}))
            {
                Start(ids); var e=Side(1.7f);var g=new Gate(); float hp=player.Stats.CurrentHealth;
                var protection=player.GetComponent<Health>();
                if(partner=="exoskeleton")protection.GrantTemporaryInvincibility(2);
                Prime(9);
                if(partner=="swift_cell")Equal(.75f/(1.15f*1.54f),PlayerCombatCalculator.GetBasicAttackCooldown(.75f,player.Stats)*effects.GetAttackCooldownMultiplier(),"swift and nine stacks combine");
                using(e.BindDamageGate(g))Prime(1);
                Equal(hp-1,player.Stats.CurrentHealth,"self cost through "+partner);
                AssertBurst(g,150,"burst through "+partner);
                Check(g.Hits.Count==1,"fixed cost does not create a reflected hit");
                if(partner=="platelet_membrane")Equal(1,inv.CaptureSavedItems().Single(x=>x.itemId==partner).plateletMembraneShield,"shield untouched");
                if(partner!="exoskeleton")Check(!protection.IsInvincible,"no new hit iframe");
                Prime(2);inv.RemoveItem(partner);Check(Stacks==2,"partner discard keeps 052");
                inv.RemoveItem(Heat);Check(Stacks==0,"discard clears own heat");report.acquisitionOrders++;
            }
            // Point-blank front target can record the burst, the HP cost and the subsequent ordinary Q/W hit.
            foreach(bool melee in new[]{false,true})
            foreach(var ids in Orders(new[]{Heat,Blast}))
            {
                Start(ids);var a=Enemy(player.transform.position+Vector3.forward*1.6f);
                var g=new Gate();var eventHp=new List<float>();var eventStacks=new List<int>();float hp=player.Stats.CurrentHealth;
                g.Callback = source=>{eventHp.Add(player.Stats.CurrentHealth);eventStacks.Add(Stacks);};
                Prime(9);
                using(a.BindDamageGate(g))
                {
                    if(melee)Call(attack,"MeleeAttack");else { W();Hit(Shots().Single(),a); }
                }
                Check(g.Hits.Count==2 && HeatHit(g.Hits[0].source) && !HeatHit(g.Hits[1].source),"burst before triggering direct "+(melee?"Q":"W"));
                Equal(melee?150:105,g.Hits[0].damage,"150% of triggering base");Equal(melee?100:70,g.Hits[1].damage,"direct damage afterward");
                Check(eventHp.SequenceEqual(new[]{hp,hp-1}) && eventStacks.All(s=>s==0),"consume stacks, area, fixed cost, then ordinary hit");
                report.acquisitionOrders++;
            }
        }

        private static IEnumerator AttackPartners()
        {
            var partners=new[]{"double_core","triple_core","laryngeal_nerve","hypertrophy_cell","homing_cell","cell_proliferation"}
                .Concat(Piercing).Concat(Splits).Concat(Walls).Concat(Beams);
            float chance=Get<float>(effects,"cellProliferationChance");Set(effects,"cellProliferationChance",1f);
            try
            {
                foreach(string id in partners)
                foreach(var ids in Orders(new[]{Heat,id}))
                {
                    Start(ids);Prime(8);
                    var g=new Gate();var near=Side(1.85f);float hp=player.Stats.CurrentHealth;
                    using(near.BindDamageGate(g))
                    {
                        W();
                        Check(Stacks==9,"one original W or beam pulse adds one stack "+id);
                        if(!Beams.Contains(id))
                        {
                            var original=Shots().First(p=>Get<Vector3>(p,"moveDirection").z>.8f);
                            var target=Enemy(Origin+Vector3.forward*5);
                            if(Walls.Contains(id))
                            {
                                original.transform.position=Origin-Vector3.forward*5;
                                Wall(original.transform.position+Vector3.forward*1.8f,new Vector3(3,4,.2f));Travel(original,2.3f);
                                Check(Get<Vector3>(original,"moveDirection").z<0,"real reflected original");
                            }
                            if(id=="homing_cell")
                            {
                                original.transform.position=target.transform.position+Vector3.left*2;Call(original,"ApplyHoming",1f);
                                Check(Get<Vector3>(original,"moveDirection").x>.99f,"real guided original");
                            }
                            if(id=="hypertrophy_cell")Equal((.841f*1.3f),(float)Call(original,"GetScaledHitCheckRadius"),"enlarged projectile");
                            Hit(original,target);
                            if(Piercing.Contains(id))Hit(original,Enemy(Origin+Vector3.forward*7));
                            if(Splits.Contains(id))
                            {
                                var child=Shots().First(p=>Get<Projectile.SpawnKind>(p,"spawnKind")==Projectile.SpawnKind.SplitChild);
                                Hit(child,Enemy(Origin+Vector3.right*5));
                            }
                        }
                        ClearShots();
                        if(id=="cell_proliferation")
                        {
                            yield return new WaitForSeconds(.56f);
                            var repeated=Shots().Single();Hit(repeated,Enemy(Origin));
                            Check(Stacks==9 && g.Hits.Count==0,"delayed attack and its impact do not advance heat");
                        }
                        Check(Stacks==9 && !g.Hits.Any(h=>HeatHit(h.source)),"hits and children grant no extra stacks");
                        W();AssertBurst(g,150,"tenth original "+id);
                        Check(Stacks==0 && player.Stats.CurrentHealth==hp-1,"one burst and one cost "+id);
                        report.acquisitionOrders++;
                    }
                }
            }
            finally{Set(effects,"cellProliferationChance",chance);}
        }

        private static void OtherEffects()
        {
            Start(Heat,"heart_sniper",Poisons[0],Bleeds[0],"cooling_nerve","acid_leak");
            var a=Side(1.6f);var b=Side(-1.6f);b.Stats.SetCurrentHealth(250);
            var ga=new Gate();var gb=new Gate();
            using(a.BindDamageGate(ga))using(b.BindDamageGate(gb))Prime(10);
            AssertBurst(ga,187.5f,"per-target high HP condition");AssertBurst(gb,150,"low HP target uses own condition");
            Check(!a.StatusEffects.IsPoisoned && !a.StatusEffects.IsBleeding && !a.StatusEffects.IsSlowed &&
                UnityEngine.Object.FindObjectsByType<AcidPuddle>(FindObjectsSortMode.None).Length==0,"indirect heat wave does not apply direct statuses");

            Start(Heat);var tiny=Side(1.6f);var probe=new Gate();
            using(tiny.BindDamageGate(probe))Prime(10,.04f);
            AssertBurst(probe,.06f,"exact 150% for sub-unit damage");
            Equal(.06f,tiny.Stats.DamageRemainder(probe.Hits[0].source),"sub-unit HP ledger");
            var hud=UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
            Check(hud!=null && Get<int>(hud,"healthPerHeart")==2,"native HUD uses two HP per heart");
            var hearts=Get<List<Image>>(hud,"heartImages");
            int units=(int)player.Stats.CurrentHealth;
            Check(units%2==1 && hearts[units/2].sprite==Get<Sprite>(hud,"halfHeartSprite"),"one HP cost shows a half-heart");

            Start(Heat);var nested=Side(1.6f);var g=new Gate();
            Prime(9);bool first=true;g.Callback=source=>{
                if(first && HeatHit(source)){first=false;Check(Stacks==0,"stack consumed before callback");Prime(1);}
            };
            using(nested.BindDamageGate(g))Prime(1);
            Check(!first && Stacks==1 && g.Hits.Count==1,"reentrant first stack survives completed explosion");
        }

        private static IEnumerator SkillExclusion()
        {
            Start(Heat);Prime(8);
            var skills=player.GetComponent<PlayerClassSkillController>();
            var e=Enemy(player.transform.position+Vector3.forward*1.2f);var g=new Gate();
            using(e.BindDamageGate(g))
            {
                Call(skills,"ExecuteWarriorSkill1Cleave");
                Check(g.Hits.Count>0 && Stacks==8,"real E hits without charging heat");
                var cfg=Get<object>(skills,"mageSkill2");
                float old=Get<float>(cfg,"detonationDelay");
                try
                {
                    Set(cfg,"detonationDelay",.1f);int hits=g.Hits.Count;
                    skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteMageSkill2",e));
                    yield return new WaitForSeconds(.22f);
                    Check(g.Hits.Count>hits && Stacks==8,"real R hits without charging heat");
                }
                finally{Set(cfg,"detonationDelay",old);}
                Call(attack,"MeleeAttack");Check(Stacks==9,"Q advances shared chain");
                W();Check(Stacks==0 && g.Hits.Any(h=>HeatHit(h.source)),"W completes Q/W chain");
            }
        }

        private static void MidBurstRestore()
        {
            Start(Heat);Prime(3);
            Check(SaveService.TrySaveActiveRun(out var error),"write checkpoint before overheat "+error);
            Prime(6); float hp=player.Stats.CurrentHealth;
            var a=Side(1);var b=Side(-1);var ga=new Gate();var gb=new Gate();bool restored=false;
            Action<HealthEffectSource> reload=source=>{
                if(restored || !HeatHit(source))return;
                restored=true;SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out var why) && SaveService.TryRestorePendingSession(out _,out why),"restore inside damage callback "+why);
            };
            ga.Callback=gb.Callback=reload;
            using(a.BindDamageGate(ga))using(b.BindDamageGate(gb))W();
            Check(restored && ga.Hits.Count+gb.Hits.Count==1,"no later old splash after session restore");
            Check(Stacks==3 && Shots().Length==0 && player.Stats.CurrentHealth==hp && GameObject.Find("OverheatExplosionFx")==null,"restored player receives no old self-cost or tenth projectile");
            report.diskRestores++;
        }

        private static void CostAndIncomingHit()
        {
            Start(Heat,"imperfect_regeneration","severance_reflex","frenzy_hormone","hyperplasia_heart");
            double FrenzyRemaining() => inv.CaptureSavedItems().Single(s=>s.itemId=="frenzy_hormone").frenzyHormoneEffectRemaining;
            float hp=player.Stats.CurrentHealth,flat=effects.GetOutgoingBasicDamageFlatBonus();
            var tags=new List<bool>();
            void Observe(CharacterStats actor,CharacterHealthChangedEventArgs e)
            {
                if(e.CurrentValue<e.PreviousValue)tags.Add(e.IsHealthCost);
            }
            player.Stats.HealthChanged+=Observe;
            try
            {
                // The player must pay even when the area has no enemy to receive damage.
                Prime(10);
                Equal(hp-1,player.Stats.CurrentHealth,"burst with no nearby fixture still costs exactly 1");
                Check(tags.SequenceEqual(new[]{true}),"HUD health event carries a cost tag");
                Check(!inv.CaptureSavedItems().Single(s=>s.itemId=="imperfect_regeneration").imperfectRegenHealPending,"cost cannot queue on-hit regeneration");
                Check(inv.CaptureSavedItems().Single(s=>s.itemId=="severance_reflex").severanceReflexSecondsRemaining==0 && FrenzyRemaining()==0,"cost cannot start either on-hit buff");
                Check(effects.GetOutgoingBasicDamageFlatBonus()>flat,"missing-health passive sees lower HP");
                var e=Side(1.5f);
                var hit=player.TryTakeDamage(new EnemyDamageRequest(1,e));
                Check(hit.HpApplied==1 && tags.SequenceEqual(new[]{true,false}),"real enemy hit remains independently tagged");
                Check(inv.CaptureSavedItems().Single(s=>s.itemId=="imperfect_regeneration").imperfectRegenHealPending && inv.CaptureSavedItems().Single(s=>s.itemId=="severance_reflex").severanceReflexSecondsRemaining>0 &&
                    FrenzyRemaining()>0,"real attack activates the three on-hit items");
            }
            finally{player.Stats.HealthChanged-=Observe;}
        }

        private static void LethalAndRevival()
        {
            var coord=player.GetComponent<PlayerDamageCoordinator>();var health=player.GetComponent<Health>();
            try
            {
                foreach(bool melee in new[]{false,true})
                foreach(bool revive in new[]{false,true})
                {
                    Start(revive?new[]{Heat,"split_regeneration"}:new[]{Heat});
                    inv.SplitRegenerationUsedForRun=false;
                    // Exercise the normal HP/death arbiter, with only the game-over menu detached from this test session.
                    coord.Bind(null,player.Stats,null,effects);
                    var a=Enemy(player.transform.position+Vector3.forward*1.5f);var g=new Gate();
                    player.Stats.RuntimeStats.SetCurrentHealth(1);Prime(9);
                    using(a.BindDamageGate(g))
                    {
                        if(melee)Call(attack,"MeleeAttack");else W();
                        AssertBurst(g,150,"lethal-cost area always fires first");
                        Check(player.Stats.IsDead==!revive && inv.SplitRegenerationUsedForRun==revive,"lethal cost uses actual death/revival rules");
                        Equal(revive?4:0,player.Stats.CurrentHealth,"HP after lethal cost");
                        if(melee)Check(g.Hits.Count==(revive?2:1),"only surviving Q directly hits");
                        else Check(Shots().Length==(revive?1:0),"only surviving W launches");
                    }
                    coord.Bind(player,player.Stats,health,effects);
                    health.ResetHealth();player.ReviveRuntimeStateAfterLoad();
                }
            }
            finally{coord.Bind(player,player.Stats,health,effects);}
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            try
            {
                Durations();DefensesAndOrder();
                foreach(var run in new[]{TimeAndDisk(),AttackPartners(),SkillExclusion()})
                    while(run.MoveNext())yield return run.Current;
                OtherEffects();MidBurstRestore();CostAndIncomingHit();LethalAndRevival();
            }
            finally{Reset();}
        }
    }
}
