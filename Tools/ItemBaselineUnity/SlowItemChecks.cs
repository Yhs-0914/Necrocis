using static NecrocisEditor.HubCombatFixture;
// Diagnostic only: copy into a marked disposable project's Editor/W0 folder.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NecrocisEditor
{
    public static partial class SlowItemChecks
    {
        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, savedOrders, sessionRestores, beamPairs, projectileCombinations, skillCases;
            public int overlapCases, movementSteps;
            public List<string> timing = new List<string>();
        }
        private static Report report;
        private static string saveRoot => report.saveRoot;

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("slow", report, Cases);
        }

        private static readonly string[] Ids = { "cooling_nerve", "freezing_nerve", "frost_ganglion" };
        private static readonly int[] Percent = { 15, 30, 30 };
        private static readonly int[] Seconds = { 2, 2, 3 };
        private const float Hasted = 15;
        private static bool Published => Environment.GetCommandLineArgs().Contains("-slowPublished");

        private static void CheckSpeed(EnemyController enemy,float expected,string label)
        {
            Equal(expected,enemy.Stats.MoveSpeed,label);
            Check(enemy.StatusEffects.IsSlowed==(enemy.StatusEffects.ActiveSlowRatio>0),label+" status");
            Check(!enemy.StatusEffects.IsStunned,label+" movement remains available");
        }

        private static void Step(EnemyController enemy,float expectedSpeed,string label)
        {
            CheckSpeed(enemy,expectedSpeed,label);
            var rb=enemy.GetComponent<Rigidbody>();
            Vector3 before=rb.position;
            Call(enemy,"SetDestination",before+Vector3.right*20);
            Check(enemy.MoveTowardDestination(.2f),label+" moves through the normal movement controller");
            Equal(expectedSpeed*.2f,Vector3.Distance(before,rb.position),label+" measured travel over .2 seconds");
            report.movementSteps++;
        }

        private static void Ownership()
        {
            Check(inv.ItemEntries.Count==108,"Hub contains 108 items");
            var seen=new HashSet<string>();
            for(int seed=0;seed<64;seed++)
            {
                var offer=CampaignRewardRules.ChooseStarterOffers(Ids,null,seed);
                Check(offer.Count==1,"slow family occupies one slot");
                seen.Add(offer[0]);
                var regular=CampaignRewardRules.ChooseOffers(Ids,new[]{Ids[1]},null,seed);
                Check(Published?regular.SequenceEqual(new[]{Ids[2]}):regular.Count==0,"only published higher stage eligible");
            }
            Check(seen.SetEquals(Published?Ids:new[]{Ids[1]}),"publication flags match reward results");
            foreach(var sequence in Orders(Ids))
            {
                Reset();
                int highest=-1;
                var target=Enemy(Origin);
                foreach(var id in sequence)
                {
                    int tier=Array.IndexOf(Ids,id);
                    Check(inv.TryAcquireItem(id,out _)==(tier>highest),"stage order replaces only when higher");
                    if(tier>highest)CheckSpeed(target,10,"upgrade discards previous slow");
                    highest=Math.Max(tier,highest);
                    Inflict(target,1);
                    CheckSpeed(target,highest==0?8.5f:7,"only highest stage contributes");
                }
                var mixed=sequence.Select(id=>new SavedItemStateData{itemId=id}).ToList();
                mixed.Add(new SavedItemStateData{itemId="concentrated_mucosa"});
                inv.RestoreSavedItems(mixed);
                Check(inv.ItemCount==2&&inv.ContainsItem(Ids[2])&&inv.ContainsItem("concentrated_mucosa"),"legacy mixed save highest stage");
                CheckSpeed(target,10,"prior acquisition is retired on inventory restore");
                report.acquisitionOrders++;report.savedOrders++;
            }
            foreach(var order in Orders(new[]{Ids[1],Piercing[2],Beams[2],Splits[2],Walls[2],Poisons[2]}))
            {
                Reset(order);
                Check(inv.ItemCount==6&&effects.HasFreezingNerve,"six families coexist in any order");
                Equal(45,effects.CaptureBeamProfile().ScaleDamage(100),"other families' beam conversion preserved");
                report.acquisitionOrders++;
            }
            for(int tier=0;tier<3;tier++)
            {
                string id=Ids[tier];
                Check(inv.TryGetItemEntry(id,out var entry)&&entry.Icon!=null,"Hub card and sprite "+id);
                Check(entry.Description.Contains(Seconds[tier]+"초간")&&entry.Description.Contains(Percent[tier]+"%"),"independent description expectations "+id);
                Check(CampaignRewardRules.Role(id)==CampaignRewardRole.Utility,"all stages retain utility role");
                Reset(id,Piercing[1],Beams[1],Splits[1],Walls[1],Poisons[1]);
                var target=Enemy(Origin);
                var status=target.StatusEffects;
                status.ApplyMoveSpeedSlow(.1f,5);var foreignPoison=HealthEffectSource.ForOwner(target,"saved-skill-poison");
                status.ApplyPoison(4,1,.5f,foreignPoison);Inflict(target,1);
                CheckSpeed(target,tier==0?8.5f:7,"before file save");
                Check(SaveService.TrySaveActiveRun(out string error),"save real session "+error);
                SaveService.UseStorageRootForTests(saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error)&&SaveService.TryRestorePendingSession(out _,out error),"restore actual file "+error);
                Check(inv.ItemCount==6&&inv.ContainsItem(id),"restore exact stage and independent families");
                CheckSpeed(target,9,"in-place restore retains only independent slow");
                Equal(.5f,status.GetPoisonTickDamage(foreignPoison),"foreign poison preserved");
                Inflict(target,1);CheckSpeed(target,tier==0?8.5f:7,"fresh slow after file restore");
                report.sessionRestores++;
            }
        }

        private static void Combinations()
        {
            var stats=player.Stats;
            stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,100);
            var muzzle=new GameObject("Slow beam muzzle");muzzle.transform.position=Origin;Set(attack,"firePoint",muzzle.transform);
            Set(attack,"projectileRange",15f);Set(attack,"projectileSpawnOffset",0f);Set(attack,"projectileSpawnHeight",0f);
            Set(attack,"projectileSpawnExtraHeight",0f);Set(attack,"beamHeightOffset",.75f);
            Set(attack,"rangedTargetMask",(LayerMask)(~0));Set(player,"lastMoveDirection",Vector3.forward);
            decimal[] poisonPercent={.15m,.15m,.22m},wallBonus={.05m,.15m,.20m},beamDamage={20,25,30},splitRatio={.20m,.35m,.45m};
            for(int tier=0;tier<3;tier++)for(int p=0;p<3;p++)for(int w=0;w<3;w++)for(int s=0;s<3;s++)
            foreach(bool reverse in new[]{false,true})foreach(bool useBeam in new[]{false,true})
            {
                int z=(tier+s+w)%3,b=(p+w+s)%3;
                string bleedId = Bleeds[(tier + p + s) % 3];
                var ids=new List<string>{Ids[tier],Piercing[p],Walls[w],Splits[s],Poisons[z],bleedId};
                if(useBeam)ids.Add(Beams[b]);
                if(reverse)ids.Reverse();
                Reset(ids.ToArray());
                var front=Enemy(Origin+Vector3.forward*2);
                var other=Enemy(Origin+(useBeam?Vector3.forward*6:Vector3.back*2));
                decimal first,second;
                if(useBeam)
                {
                    Call(attack,"RangedAttack");
                    first=second=beamDamage[b]*(1m+wallBonus[w]+(p+1)/10m);
                    report.beamPairs++;
                }
                else
                {
                    Wall(Origin+Vector3.forward*5,new Vector3(6,5,.2f));
                    Travel(Shot(Origin,Vector3.forward),13);
                    first=100;second=p==2?90:75;report.projectileCombinations++;
                }
                var poison=effects.GetItemHealthEffectSource(Poisons[z],"poison");
                var bleed = effects.GetItemHealthEffectSource(bleedId, "bleed");
                Equal((float)(first * .15m), front.StatusEffects.GetBleedTickDamage(bleed), "first target item bleed");
                Equal((float)(second * .15m), other.StatusEffects.GetBleedTickDamage(bleed), "second target item bleed");
                CheckSpeed(front,tier==0?8.5f:7,"first direct target");
                CheckSpeed(other,tier==0?8.5f:7,"second eligible target");
                Equal((float)(first*poisonPercent[z]),front.StatusEffects.GetPoisonTickDamage(poison),"first poison intensity");
                Equal((float)(second*poisonPercent[z]),other.StatusEffects.GetPoisonTickDamage(poison),"wall attenuation/beam poison");
                var children=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                    .Where(x=>Get<Projectile.SpawnKind>(x,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
                Check(children.Length==2,"one split pair");
                var childTarget=Enemy(Origin+Vector3.right*7);
                Hit(children[0],childTarget);CheckSpeed(childTarget,tier==0?8.5f:7,"split child slow");
                Equal((float)(first * splitRatio[s] * .15m), childTarget.StatusEffects.GetBleedTickDamage(bleed), "split child item bleed");
                Equal((float)(first*splitRatio[s]*poisonPercent[z]),childTarget.StatusEffects.GetPoisonTickDamage(poison),"split child poison");
            }
            Reset(Ids[1],"toxic_mucosa","hemorrhage_organ","explosive_blood_cell");var e=Enemy(Origin);
            Hit(Shot(Origin,Vector3.forward,5,Projectile.SpawnKind.VoidCellChild),e);
            CheckSpeed(e,10,"void child excluded");Check(!e.StatusEffects.IsBleeding&&!e.StatusEffects.IsPoisoned&&e.Stats.CurrentHealth<1000,"void hit excludes item bleed and poison");
            var side=Enemy(Origin+Vector3.right);effects.ApplyBeamExplosion(Origin,e,10);
            CheckSpeed(side,10,"secondary explosion excluded");Check(!side.StatusEffects.IsBleeding && side.Stats.CurrentHealth<1000,"explosion hits without item bleed");
            Reset(Ids[2]);e=Enemy(Origin);var gate=new Gate();using(e.BindDamageGate(gate))
            {
                foreach(var reason in new[]{DamageBlockReason.Immune,DamageBlockReason.Reflected})
                {gate.Block=reason;Inflict(e,10);CheckSpeed(e,10,"blocked hit "+reason);}
                gate.Block=DamageBlockReason.None;Inflict(e,.1f);
                Equal(1000,e.Stats.CurrentHealth,"unblocked fractional damage not yet whole HP");
                CheckSpeed(e,7,"fractional hit is eligible");
            }
        }

        private static IEnumerator Overlap()
        {
            var haste=new object();
            for(int tier=0;tier<3;tier++)
            {
                Reset(Ids[tier]);var e=Enemy(Origin);var status=e.StatusEffects;
                e.Stats.AddModifier(CharacterStatType.MoveSpeed,.5f,CharacterStatModifierMode.PercentAdd,haste);
                var observed=new List<float>();e.Stats.StatChanged+=(stats,change)=>{if(change.StatType==CharacterStatType.MoveSpeed)observed.Add(change.CurrentValue);};
                float itemSpeed=tier==0?12.75f:10.5f;
                Step(e,Hasted,"hasted initial");Inflict(e,.1f);Step(e,itemSpeed,"item only");
                var external=HealthEffectSource.ForOwner(e,"external-50");
                status.ApplyMoveSpeedSlow(.5f,1,external);
                Step(e,7.5f,"external stronger");
                double strongStart=Time.timeAsDouble;
                for(int frame=0;frame<54;frame++){Inflict(e,.1f);yield return null;}
                Check(Get<IList>(status,"slows").Count==2,"54 reapplications use one item record and one external record");
                Check(observed.Count==2,"identical/covered reapplications publish no intermediate speed");
                CheckSpeed(e,7.5f,"weak hits do not weaken strong slow");
                while(Time.timeAsDouble<strongStart+1.06)yield return null;
                Step(e,itemSpeed,"strong expiry reveals remaining item");
                Check(observed.Count==3,"strong-to-weak transition publishes once");
                double refreshed=strongStart+53d/60d;
                while(Time.timeAsDouble<refreshed+Seconds[tier]+.08)yield return null;
                Step(e,Hasted,"weak expires on its own renewed deadline");
                Check(observed.SequenceEqual(new[]{itemSpeed,7.5f,itemSpeed,Hasted}),"exact notification sequence");
                report.timing.Add(Ids[tier]+" speeds "+string.Join(" -> ",observed.Select(v=>v.ToString("0.##",CultureInfo.InvariantCulture))));
                report.overlapCases++;
            }
            foreach(bool externalFirst in new[]{false,true})
            {
                Reset(Ids[1]);var e=Enemy(Origin);
                if(externalFirst)e.StatusEffects.ApplyMoveSpeedSlow(.15f,3);
                Inflict(e,1);if(!externalFirst)e.StatusEffects.ApplyMoveSpeedSlow(.15f,3);
                Step(e,7,"strong item + weak external, order="+externalFirst);
                yield return new WaitForSeconds(2.08f);Step(e,8.5f,"weak survives without borrowing strong lifetime");
                yield return new WaitForSeconds(1.02f);Step(e,10,"original speed restored");
                report.overlapCases++;
            }
            Reset(Ids[1]);var target=Enemy(Origin);
            target.StatusEffects.ApplyMoveSpeedSlow(.3f,.45f);Inflict(target,1);
            yield return new WaitForSeconds(.55f);Step(target,7,"equal strengths keep separate expiry");
            inv.RemoveItem(Ids[1]);Step(target,10,"equal external already expired");report.overlapCases++;
            Reset(Ids[0]);target=Enemy(Origin);Inflict(target,1);
            target.Stats.AddModifier(CharacterStatType.MoveSpeed,.5f,CharacterStatModifierMode.PercentAdd,haste);
            Step(target,12.75f,"new haste while slowed");
            target.Stats.RemoveModifiersFromSource(haste);Step(target,8.5f,"removing haste preserves slow");
            inv.RemoveItem(Ids[0]);Step(target,10,"all modifiers removed");
        }

        private static IEnumerator HeldBeam()
        {
            Reset(Ids[2],"luminous_tissue","binding_mucus","layered_vessel","dilute_mucosa", Bleeds[2]);
            var bleedSource = effects.GetItemHealthEffectSource(Bleeds[2], "bleed");
            var enemy=Enemy(Origin+Vector3.forward*4);var gates=new Gate();
            var source=effects.GetItemHealthEffectSource("dilute_mucosa","poison");
            var input=InputManager.Instance.RangedAttackAction.actionMap;
            var oldSettings=UnityEngine.InputSystem.InputSystem.settings;
            var settings=UnityEngine.Object.Instantiate(oldSettings);
            settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            UnityEngine.InputSystem.InputSystem.settings=settings;
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            var devices=input.devices;input.devices=new UnityEngine.InputSystem.InputDevice[]{keyboard};
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed,2);
            using(enemy.BindDamageGate(gates))
            try
            {
                yield return null;
                enemy.StatusEffects.ApplyMoveSpeedSlow(.5f,.75f);
                Set(attack,"sustainedNeedsRelease",false);Set(attack,"lastAttackTime",float.NegativeInfinity);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                for(int i=0;i<25;i++)yield return null;
                CheckSpeed(enemy,5,"external strong slow wins during held beam");
                for(int i=0;i<110;i++)yield return null;
                CheckSpeed(enemy,7,"strong slow expires despite continuous W");
                var direct=gates.Hits.Where(h=>h.source!=source && h.source!=bleedSource).ToArray();
                var poison=gates.Hits.Where(h=>h.source==source).ToArray();
                var bleeds = gates.Hits.Where(h => h.source == bleedSource).ToArray();
                Check(bleeds.Length == 2, "continuous W settles two item bleed ticks before 2.25s");
                for (int k = 0; k < bleeds.Length; k++)
                {
                    Check(Math.Abs(bleeds[k].time - direct[0].time - (k + 1) * .8d) < .035, "held W preserves bleed phase");
                    Equal(4.5f, bleeds[k].damage, "held W bleed amount");
                }
                Check(direct.Length>=17&&poison.Length==2,"held beam refresh and independent poison ticks");
                Equal(4.5f,poison[0].damage,"beam wall/penetration conversion still feeds poison");
                Check(Math.Abs(poison[0].time-direct[0].time-1)<.04,"slow refresh cannot postpone first poison tick");
                Check(Get<IList>(enemy.StatusEffects,"slows").Count==1,"one surviving owned record after rapid held hits");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;yield return null;
                double last=gates.Hits.Last(h=>h.source!=source && h.source!=bleedSource).time;
                while(Time.timeAsDouble<last+2.85)yield return null;
                CheckSpeed(enemy,7,"027 still valid near end of renewed duration");
                while(Time.timeAsDouble<last+3.06)yield return null;
                CheckSpeed(enemy,10,"027 expires three seconds after final qualifying hit");
                report.timing.Add("held W "+direct.Length+" direct hits, 2 bleed ticks, 2 poison ticks; slow returned from 50% to 30% during input");
            }
            finally
            {
                input.devices=devices;UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                UnityEngine.InputSystem.InputSystem.settings=oldSettings;UnityEngine.Object.Destroy(settings);
                player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed,1);
            }
            Reset(Ids[0],"luminous_tissue","cell_proliferation");enemy=Enemy(Origin+Vector3.forward*4);
            Set(effects,"cellProliferationChance",1f);Call(attack,"RangedAttack");CheckSpeed(enemy,8.5f,"initial reserved pulse tier");
            Acquire(Ids[2]);CheckSpeed(enemy,10,"replacement before reservation retires old slow");
            yield return new WaitForSeconds(.65f);CheckSpeed(enemy,7,"queued beam reads live slow stage on impact");
            Reset("piercing_mucus");var inFlight=Shot(Origin,Vector3.forward);enemy=Enemy(Origin+Vector3.forward*2);
            Acquire(Ids[0]);Hit(inFlight,enemy);CheckSpeed(enemy,8.5f,"acquisition on a flying projectile");
            inv.RemoveItem(Ids[0]);var next=Enemy(Origin+Vector3.forward*5);Hit(inFlight,next);CheckSpeed(next,10,"removal on a flying projectile");
        }

        private static IEnumerator Lifetimes()
        {
            Reset(Ids[0]);var e=Enemy(Origin);var status=e.StatusEffects;
            var haste=new object();e.Stats.AddModifier(CharacterStatType.MoveSpeed,.5f,CharacterStatModifierMode.PercentAdd,haste);
            status.ApplyMoveSpeedSlow(.3f,1);double start=Time.timeAsDouble;Step(e,10.5f,"reference 30% from speed15");
            yield return new WaitForSeconds(.3f);Inflict(e,1);
            Step(e,10.5f,"adding 15% cannot extend or intensify 30%");
            while(Time.timeAsDouble<start+1.08)yield return null;Step(e,12.75f,"remaining 15% of15");
            while(Time.timeAsDouble<start+2.4)yield return null;Step(e,15,"both timers elapsed");
            report.overlapCases++;
            foreach(int retireMode in new[]{0,1,2})
            {
                Reset(Ids[1],"toxic_mucosa");e=Enemy(Origin);
                e.StatusEffects.ApplyMoveSpeedSlow(.15f,3.5f);Inflict(e,15);
                yield return new WaitForSeconds(.65f);
                var snapshot=e.CaptureSuspension();var context=e.SpawnContext;e.ReleaseForSuspension(snapshot);
                if(retireMode==1)Acquire(Ids[2]);
                yield return new WaitForSeconds(.55f);
                var go=new GameObject("Resumed slow target");go.SetActive(false);fixtures.Add(go);
                var resumed=go.AddComponent<EnemyController>();resumed.PrepareSuspendedRestore(null,snapshot,context);
                if(retireMode==2)inv.RemoveItem(Ids[1]);
                Check(resumed.PublishSuspendedRestore(),"real enemy chunk resume "+retireMode);
                CheckSpeed(resumed,retireMode==0?7:8.5f,"only valid slow sources restored "+retireMode);
                Check(resumed.StatusEffects.IsPoisoned,"removal while away preserves owned poison of other family");
                yield return new WaitForSeconds(1.15f);
                CheckSpeed(resumed,retireMode==0?7:8.5f,"frozen remaining time survives chunk absence");
                yield return new WaitForSeconds(.32f);
                Step(resumed,8.5f,"only external weak slow survives original item deadline");
            }
            Reset(Ids[1]);e=Enemy(Origin);Inflict(e,1);
            using(InputManager.Instance.Contexts.Register(new object(),10000,true))
            {
                float paused=Time.time;
                for(int i=0;i<6;i++)yield return null;
                Equal(paused,Time.time,"paused game time unchanged");CheckSpeed(e,7,"pause preserves slow");
            }
            bool callback=false;
            Action<CharacterStats,CharacterStatChangedEventArgs> remove=null;
            remove=(stats,evt)=>{
                if(callback||evt.StatType!=CharacterStatType.MoveSpeed)return;
                callback=true;stats.StatChanged-=remove;inv.RemoveItem(Ids[1]);
            };
            e.Stats.StatChanged+=remove;
            e.StatusEffects.ApplyMoveSpeedSlow(.5f,.3f);
            Check(callback&&!inv.ContainsItem(Ids[1]),"speed callback removed the item");
            Step(e,5,"reentrant removal leaves only external strong slow");
            yield return new WaitForSeconds(.38f);Step(e,10,"retired item cannot reappear");
            Reset(Ids[0]);e=Enemy(Origin);Inflict(e,1);
            var active=Get<IList>(e.StatusEffects,"slows").Count;
            Check(!inv.TryAcquireItem(Ids[0],out _) && Get<IList>(e.StatusEffects,"slows").Count==active,"same-stage acquisition rejected without touching current slow");
            e.StatusEffects.ResetEffects();Step(e,10,"pooled recipient status reset");
        }

        private static void ClearSkillShots()
        {
            foreach(var arrow in UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None))arrow.gameObject.SetActive(false);
        }
        private static void SkillSetting(PlayerClassSkillController skills,string group,string property,object value)
        {
            var settings=Get<object>(skills,group);
            Set(settings,property,value);Set(skills,group,settings);
        }
        private static void RequireItemBleed(EnemyController enemy, int tier, string label)
        {
            var source = effects.GetItemHealthEffectSource(Bleeds[tier], "bleed");
            Check(enemy.StatusEffects.GetBleedTickDamage(source) > 0f, label + " applies item bleed");
        }

        private static IEnumerator SkillCases()
        {
            var skills=player.GetComponent<PlayerClassSkillController>();
            Set(skills,"enemyMask",(LayerMask)(~0));Set(attack,"meleeTargetMask",(LayerMask)(~0));
            var body=player.GetComponent<Rigidbody>();if(body!=null)body.constraints=RigidbodyConstraints.FreezeAll;
            player.transform.position=Origin;if(body!=null)body.position=Origin;Set(player,"lastMoveDirection",Vector3.forward);
            Reset(Ids[1], Bleeds[1]);var enemy=Enemy(Origin+Vector3.forward*PlayerCombatCalculator.GetBasicAttackRange(Get<float>(attack,"meleeAttackOffset"),player.Stats));
            Call(attack,"MeleeAttack");CheckSpeed(enemy,7,"direct Q");
            RequireItemBleed(enemy, 1, "Q");
            foreach(string method in new[]{"ExecuteWarriorSkill1Cleave","ExecuteMageSkill1"})
            {
                Reset(Ids[0], Bleeds[0]);enemy=Enemy(Origin+Vector3.forward*2);
                SkillSetting(skills,"warriorSkill1","range",10f);SkillSetting(skills,"mageSkill1","radius",10f);
                Call(skills,method);
                Equal(8.5f,enemy.Stats.MoveSpeed,"direct E "+method); RequireItemBleed(enemy, 0, "skill direct hit");report.skillCases++;
            }
            Reset(Ids[2], Bleeds[2]);enemy=Enemy(Origin+Vector3.forward*2);SkillSetting(skills,"warriorSkill2","searchRange",.01f);
            skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteWarriorSkill2Dash"));yield return new WaitForSeconds(.2f);
            Equal(7,enemy.Stats.MoveSpeed,"Warrior R slow independent of its own root"); RequireItemBleed(enemy, 2, "skill direct hit");report.skillCases++;
            Reset(Ids[2], Bleeds[2]);enemy=Enemy(Origin+Vector3.forward*2);SkillSetting(skills,"mageSkill2","detonationDelay",.1f);
            skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteMageSkill2",enemy));yield return new WaitForSeconds(.2f);
            CheckSpeed(enemy,7,"Mage R"); RequireItemBleed(enemy, 2, "skill direct hit");report.skillCases++;
            Reset(Ids[0], Bleeds[0]);enemy=Enemy(Origin+Vector3.forward*2);Call(skills,"ExecuteArcherSkill1FanShot");
            var arrow=UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).First();
            arrow.transform.position=enemy.transform.position;Physics.SyncTransforms();Call(arrow,"TryApplyHit",enemy.GetComponent<Collider>());
            ClearSkillShots();CheckSpeed(enemy,8.5f,"Archer E"); RequireItemBleed(enemy, 0, "skill direct hit");Check(enemy.StatusEffects.IsPoisoned,"intrinsic skill poison and item slow coexist");
            yield return new WaitForSeconds(2.12f);
            CheckSpeed(enemy,10,"skill DOT did not renew slow");Check(enemy.StatusEffects.IsPoisoned,"longer skill poison remains");report.skillCases++;
            Reset(Ids[1], Bleeds[1]);enemy=Enemy(Origin+Vector3.forward*2);
            var side=Enemy(enemy.transform.position+Vector3.right*3);
            var sideProbe=new Gate();using(var binding=side.BindDamageGate(sideProbe))
            {
                enemy.StatusEffects.ApplyPoison(4,1,.5f,HealthEffectSource.ForOwner(enemy,"archer-R-prior"));
                SkillSetting(skills,"archerSkill2","aimDuration",0f);SkillSetting(skills,"archerSkill2","virusExplosionRadius",5f);
                skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteArcherSkill2"));
                arrow=UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).First();
                arrow.transform.position=enemy.transform.position;Physics.SyncTransforms();Call(arrow,"TryApplyHit",enemy.GetComponent<Collider>());
                CheckSpeed(enemy,7,"Archer R primary"); RequireItemBleed(enemy, 1, "skill direct hit");CheckSpeed(side,10,"Archer virus explosion excluded");
                Check(!side.StatusEffects.IsBleeding, "virus explosion does not apply bleed");
                Check(sideProbe.Hits.Any(h=>h.source.EffectId.EndsWith("virus-explosion",StringComparison.Ordinal)),"actual secondary explosion reaches side target");
                ClearSkillShots();skills.StopAllCoroutines();report.skillCases++;
            }
            foreach(var role in new[]{EnemyEncounterRole.Field,EnemyEncounterRole.Boss})
            {
                Reset(Ids[2]);var obj=new GameObject("Elite or boss slow fixture");fixtures.Add(obj);
                var actor=obj.AddComponent<EnemyController>();
                var config=new EnemySpawnRuleConfig{name="test",moveSpeed=10,maxHealth=1000,expReward=0,
                    isElite=role==EnemyEncounterRole.Field,enableContactDamage=false,separationDistance=0};
                actor.ConfigureWithContext(null,config,Origin,Origin,new EnemySpawnContext(null,null,role,true));
                actor.SetAiSuppressed(true);actor.Stats.SetBaseStat(CharacterStatType.MoveSpeed,10);Physics.SyncTransforms();
                Check(actor.IsElite||actor.IsBossEncounter,"fixture really has elite/boss role");
                Inflict(actor,1);Step(actor,7,"eligible elite/boss ordinary movement "+role);
                yield return new WaitForSeconds(2.1f);CheckSpeed(actor,7,"027 duration persists past 2s for "+role);
                yield return new WaitForSeconds(1.02f);Step(actor,10,"027 expires at 3s for "+role);
                Vector3 before=actor.GetComponent<Rigidbody>().position;
                Inflict(actor,1);Check(actor.MoveByExternalPattern(Vector3.right*.5f),"explicit external pattern step succeeds");
                Equal(.5f,Vector3.Distance(before,actor.GetComponent<Rigidbody>().position),"specified pattern step uses supplied distance");
            }
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Ownership();Combinations();
            var overlap=Overlap();while(overlap.MoveNext())yield return overlap.Current;
            var held=HeldBeam();while(held.MoveNext())yield return held.Current;
            var life=Lifetimes();while(life.MoveNext())yield return life.Current;
            var skill=SkillCases();while(skill.MoveNext())yield return skill.Current;
            if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var visual=VisualCases();while(visual.MoveNext())yield return visual.Current;
            }
            Reset();
            yield return null;
        }
    }
}
