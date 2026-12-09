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
    public static partial class PoisonItemChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, savedOrders, sessionRestores, beamPairs, projectileCombinations, skillCases;
            public List<string> timing = new List<string>();
        }
        private static Report report;
        private static string saveRoot => report.saveRoot;

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("poison", report, Cases);
        }

        private static readonly string[] Ids = { "dilute_mucosa", "toxic_mucosa", "concentrated_mucosa" };
        private static readonly int[] Percent = { 15, 15, 22 };
        private static readonly int[] Seconds = { 2, 4, 4 };
        private static readonly Vector3 Origin = new Vector3(120, 25, 120);
        private static PlayerItemManager inv;
        private static PlayerItemCombatEffects effects;
        private static PlayerAttack attack;
        private static PlayerController player;
        private static readonly List<GameObject> fixtures = new List<GameObject>();

        private static void Check(bool result, string label)
        {
            if (!result) throw new InvalidOperationException(label);
            report.checks.Add(label);
        }

        private static void Equal(float expected, float actual, string label)
            => Check(Mathf.Abs(expected - actual) < .0002f, label + " expected=" + expected + " actual=" + actual);

        private static T Get<T>(object obj, string name) => (T)obj.GetType().GetField(name, Fields).GetValue(obj);
        private static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Fields).SetValue(obj, value);
        private static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Fields).Invoke(obj, args);

        private static void Acquire(string id) => Check(inv.TryAcquireItem(id, out var reason), "acquire " + id + " " + reason);
        private static void Reset(params string[] ids)
        {
            foreach (var obj in fixtures) if (obj != null) { obj.SetActive(false); UnityEngine.Object.Destroy(obj); }
            fixtures.Clear();
            foreach (var p in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)) p.gameObject.SetActive(false);
            attack.StopAllCoroutines();
            inv.ClearAllItems();
            foreach (string id in ids) Acquire(id);
        }
        private static Projectile Shot(Vector3 origin, Vector3 direction, float damage = 100, Projectile.SpawnKind kind = Projectile.SpawnKind.Normal)
        {
            var obj = PlayerProjectilePool.Instance.GetPooledObject();
            obj.transform.position = origin;
            obj.SetActive(true);
            var shot = obj.GetComponent<Projectile>();
            shot.Launch(direction, damage, (LayerMask)(~0), 60, effects, kind);
            obj.GetComponent<ProjectileDirectionalSprite>().SetDirection(direction);
            Physics.SyncTransforms();
            return shot;
        }
        private static BoxCollider Wall(Vector3 center, Vector3 size)
        {
            var obj = new GameObject("Wall reflection fixture");
            fixtures.Add(obj);
            obj.transform.position = center;
            var wall = obj.AddComponent<BoxCollider>();
            wall.size = size;
            Physics.SyncTransforms();
            return wall;
        }
        private static EnemyController Enemy(Vector3 position)
        {
            var obj = new GameObject("Poison target");
            fixtures.Add(obj);
            obj.transform.position = position;
            var enemy = obj.AddComponent<EnemyController>();
            enemy.Configure(null, new EnemySpawnRuleConfig { name = "Poison target", maxHealth = 1000,
                expReward = 0, moveSpeed = 0, attackDamage = 0, enableContactDamage = false }, position, position);
            enemy.SetAiSuppressed(true);
            Physics.SyncTransforms();
            return enemy;
        }
        private static void Travel(Projectile shot, float distance)
        {
            Physics.SyncTransforms();
            Call(shot, "AdvanceReflectingFlight", distance);
        }
        private static IEnumerable<string[]> Orders(string[] ids)
        {
            if (ids.Length == 0) { yield return Array.Empty<string>(); yield break; }
            foreach (string id in ids)
                foreach (var rest in Orders(ids.Where(x => x != id).ToArray()))
                    yield return new[] { id }.Concat(rest).ToArray();
        }

        private static HealthEffectSource Source(int tier) => effects.GetItemHealthEffectSource(Ids[tier],"poison");
        private static void Hit(Projectile shot, EnemyController enemy)
        {
            shot.transform.position=enemy.transform.position;
            Physics.SyncTransforms();
            Call(shot,"HandleHit",enemy.GetComponent<Collider>());
        }
        private static void Inflict(EnemyController enemy, float damage)
            => Hit(Shot(enemy.transform.position,Vector3.forward,damage),enemy);

        private sealed class Gate : IEnemyDamageGate
        {
            public DamageBlockReason Block;
            public Action<HealthEffectSource> Callback;
            public readonly List<(HealthEffectSource source, double time, float damage)> Hits = new List<(HealthEffectSource,double,float)>();
            public DamageBlockReason EvaluateDamage(EnemyController enemy, float value, HealthDeltaPreview preview)
            {
                Hits.Add((preview.Source,Time.timeAsDouble,value));
                Callback?.Invoke(preview.Source);
                return Block;
            }
            public int Ticks(HealthEffectSource source) => Hits.Count(hit=>hit.source==source);
        }
        private static void Ownership()
        {
            Check(inv.ItemEntries.Count==108,"actual Hub catalog has 108 entries");
            for(int t=0;t<3;t++)
            {
                Check(inv.TryGetItemEntry(Ids[t],out var entry) && entry.Icon!=null,"Hub icon for "+Ids[t]);
                Check(entry.Description.Contains(Percent[t]+"%") && entry.Description.Contains(Seconds[t]+"초간 1초마다"),"approved duration and ratio on card");
                foreach(var order in Orders(new[]{Ids[t],"binding_mucus","focusing_organ","radial_tissue","layered_vessel"}))
                {
                    Reset(order);
                    Check(inv.ItemCount==5 && effects.HasToxicMucosa,"poison recognized in five-family acquisition");
                    Equal(45,effects.CaptureBeamProfile().ScaleDamage(100),"piercing and wall beam bonuses preserved");
                    Equal(.45f,effects.CaptureSplitProfile().ChildDamageRatio,"split profile preserved");
                    report.acquisitionOrders++;
                }
                Reset(Ids[t],"binding_mucus","focusing_organ","radial_tissue","layered_vessel");
                var enemy=Enemy(Origin);
                var skill=HealthEffectSource.ForOwner(enemy,"unrelated-skill");
                enemy.StatusEffects.ApplyPoison(4,1,3,skill);
                Inflict(enemy,10);
                var old=Source(t);
                Check(enemy.StatusEffects.GetPoisonTickDamage(old)>0,"item poison active before save");
                Check(SaveService.TrySaveActiveRun(out string error),"save real slot "+error);
                SaveService.UseStorageRootForTests(saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error),"restore real slot "+error);
                Check(inv.ItemCount==5&&inv.ContainsItem(Ids[t]),"restored correct owned stage");
                Equal(0,enemy.StatusEffects.GetPoisonTickDamage(old),"restore retires old acquisition and its pending poison");
                Equal(3,enemy.StatusEffects.GetPoisonTickDamage(skill),"in-place restore preserves independent skill poison");
                Inflict(enemy,10);
                Equal(Percent[t]/10f,enemy.StatusEffects.GetPoisonTickDamage(Source(t)),"restored stage creates fresh poison");
                report.sessionRestores++;
            }
            foreach(var order in Orders(Ids))
            {
                Reset();int highest=-1;
                var enemy=Enemy(Origin);
                foreach(string id in order)
                {
                    int t=Array.IndexOf(Ids,id);
                    HealthEffectSource prior=highest>=0?Source(highest):default;
                    Check(inv.TryAcquireItem(id,out _)==(t>highest),"highest tier acquisition only");
                    if(t>highest && highest>=0) Equal(0,enemy.StatusEffects.GetPoisonTickDamage(prior),"old poison removed on upgrade");
                    highest=Math.Max(t,highest);
                    Inflict(enemy,10);
                    Equal(Percent[highest]/10f,enemy.StatusEffects.GetPoisonTickDamage(Source(highest)),"correct highest source and strength");
                }
                var saved=order.Select(id=>new SavedItemStateData{itemId=id}).ToList();
                saved.Add(new SavedItemStateData{itemId="split_tissue"});
                inv.RestoreSavedItems(saved);
                Check(inv.ItemCount==2&&inv.ContainsItem(Ids[2])&&inv.ContainsItem("split_tissue"),"mixed legacy save normalizes the poison family only");
                report.acquisitionOrders++;report.savedOrders++;
            }
            var seen=new HashSet<string>();
            for(int seed=0;seed<64;seed++)
            {
                var offer=CampaignRewardRules.ChooseStarterOffers(Ids,null,seed);
                Check(offer.Count==1,"one poison stage per reward");
                seen.Add(offer[0]);
                Check(CampaignRewardRules.ChooseOffers(Ids,new[]{Ids[1]},null,seed).SequenceEqual(new[]{Ids[2]}),"only higher stage eligible");
            }
            Check(seen.SetEquals(Ids),"all stages obtainable");
        }
        private static readonly string[] Piercing={"dilute_mucus","piercing_mucus","binding_mucus"};
        private static readonly string[] Beams={"luminous_tissue","beam_organ","focusing_organ"};
        private static readonly string[] Splits={"split_fragment","split_tissue","radial_tissue"};
        private static readonly string[] Walls={"elastic_vessel","vascular_reflection","layered_vessel"};
        private static readonly float[] SplitRatio={.2f,.35f,.45f};
        private static void CheckChild(int tier, float expected)
        {
            var children=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                .Where(x=>Get<Projectile.SpawnKind>(x,"spawnKind")==Projectile.SpawnKind.SplitChild).ToArray();
            Check(children.Length==2,"one split pair per projectile or beam line");
            var target=Enemy(Origin+Vector3.left*6);
            Hit(children[0],target);
            Equal(expected,target.StatusEffects.GetPoisonTickDamage(Source(tier)),"split child applies poison based on its own hit");
        }
        private static void Combinations()
        {
            var stats=player.GetComponent<PlayerStats>();
            stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,100);
            var muzzle=new GameObject("Poison beam fixture");
            muzzle.transform.position=Origin;Set(attack,"firePoint",muzzle.transform);
            Set(attack,"projectileRange",15f);Set(attack,"projectileSpawnOffset",0f);
            Set(attack,"projectileSpawnHeight",0f);Set(attack,"projectileSpawnExtraHeight",0f);
            Set(attack,"beamHeightOffset",.75f);Set(attack,"rangedTargetMask",(LayerMask)(~0));Set(player,"lastMoveDirection",Vector3.forward);
            for(int t=0;t<3;t++)for(int p=0;p<3;p++)for(int w=0;w<3;w++)for(int s=0;s<3;s++)
            foreach(bool reverse in new[]{false,true})
            {
                var ids=new[]{Ids[t],Piercing[p],Walls[w],Splits[s]};
                Reset(reverse?ids.Reverse().ToArray():ids);
                var front=Enemy(Origin+Vector3.forward*2);
                var back=Enemy(Origin+Vector3.back*2);
                Wall(Origin+Vector3.forward*5,new Vector3(6,5,.2f));
                Travel(Shot(Origin,Vector3.forward),13);
                Equal(Percent[t],front.StatusEffects.GetPoisonTickDamage(Source(t)),"poison on first target");
                Equal(Percent[t]*(p==2?.90f:.75f),back.StatusEffects.GetPoisonTickDamage(Source(t)),"poison follows pierce attenuation after wall");
                CheckChild(t,Percent[t]*SplitRatio[s]);report.projectileCombinations++;
            }
            decimal[] beamDamage={20,25,30},wallBonus={.05m,.15m,.20m};
            for(int t=0;t<3;t++)for(int b=0;b<3;b++)for(int w=0;w<3;w++)for(int s=0;s<3;s++)
            foreach(bool reverse in new[]{false,true})
            {
                int p=(s+w+b)%3;
                var ids=new[]{Ids[t],Beams[b],Walls[w],Splits[s],Piercing[p]};
                Reset(reverse?ids.Reverse().ToArray():ids);
                var near=Enemy(Origin+Vector3.forward*3);
                var far=Enemy(Origin+Vector3.forward*6);
                Call(attack,"RangedAttack");
                float expected=(float)(beamDamage[b]*(1m+wallBonus[w]+(p+1)/10m)*Percent[t]/100m);
                Equal(expected,near.StatusEffects.GetPoisonTickDamage(Source(t)),"first beam recipient poison");
                Equal(expected,far.StatusEffects.GetPoisonTickDamage(Source(t)),"second beam recipient poison");
                CheckChild(t,expected*SplitRatio[s]);report.beamPairs++;
            }
            Reset(Ids[0],"toxic_mucosa","heart_sniper","hemorrhage_organ");
            var high=Enemy(Origin);
            Inflict(high,100);
            Equal(18.75f, high.StatusEffects.GetBleedTickDamage(effects.GetItemHealthEffectSource("hemorrhage_organ", "bleed")), "125 sniper hit gives 18.75 bleed");
            Equal(18.75f,high.StatusEffects.GetPoisonTickDamage(Source(1)),"125 sniper hit gives18.75 poison");
            Reset(Ids[2],"void_cell","explosive_blood_cell","hemorrhage_organ");
            var victim=Enemy(Origin);
            Hit(Shot(Origin,Vector3.forward,100,Projectile.SpawnKind.VoidCellChild),victim);
            Check(!victim.StatusEffects.IsPoisoned && !victim.StatusEffects.IsBleeding && victim.Stats.CurrentHealth < 1000,"void child hits without item poison or bleed");
            var bystander=Enemy(Origin+Vector3.right);
            effects.ApplyBeamExplosion(Origin,victim,100);
            Check(!bystander.StatusEffects.IsPoisoned && !bystander.StatusEffects.IsBleeding && bystander.Stats.CurrentHealth < 1000,"secondary explosion hits without item poison or bleed");
            Reset(Ids[0]);victim=Enemy(Origin);
            var gate=new Gate();
            using(victim.BindDamageGate(gate))
            {
                foreach(var reason in new[]{DamageBlockReason.Immune,DamageBlockReason.Reflected})
                {
                    gate.Block=reason;Inflict(victim,6);Check(!victim.StatusEffects.IsPoisoned,"blocked direct hit excluded "+reason);
                }
                gate.Block=DamageBlockReason.None;Inflict(victim,.1f);
                Equal(1000,victim.Stats.CurrentHealth,"fractional direct hit commits zero whole HP");
                Equal(.015f,victim.StatusEffects.GetPoisonTickDamage(Source(0)),"unblocked fractional hit poisons without minimum floor");
            }
        }

        private static IEnumerator Timing()
        {
            for(int t=0;t<3;t++)
            {
                Reset(Ids[t]);
                var e=Enemy(Origin);
                var gate=new Gate();
                using(e.BindDamageGate(gate))
                {
                    var source=Source(t);
                    double start=Time.timeAsDouble;
                    Inflict(e,1);
                    for(int frame=1;frame<=54;frame++)
                    {
                        yield return null;
                        // A stronger impact just before t=1 changes strength, not phase.
                        Inflict(e,frame==54?20:.5f);
                    }
                    Check(gate.Ticks(source)==0,"no poison tick before one second");
                    double refreshed=Time.timeAsDouble;
                    while(Time.timeAsDouble<refreshed+Seconds[t]+.12)yield return null;
                    var hits=gate.Hits.Where(h=>h.source==source).ToArray();
                    Check(hits.Length==Seconds[t],"no ticks beyond the renewed deadline "+Ids[t]);
                    for(int k=0;k<hits.Length;k++)
                    {
                        Check(Math.Abs(hits[k].time-start-k-1)<.04,"period stays anchored to first impact");
                        Equal(Percent[t]*.2f,hits[k].damage,"strongest same-source damage");
                    }
                    report.timing.Add(Ids[t]+" first tick +"+(hits[0].time-start).ToString("F3",CultureInfo.InvariantCulture)+"s after 54 refreshes; ticks="+hits.Length);
                    Check(!e.StatusEffects.IsPoisoned,"natural expiry cleared status");
                }
            }
            Reset(Ids[1]);var target=Enemy(Origin);var item=Source(1);
            var skill=HealthEffectSource.ForOwner(target,"independent-skill");
            var observer=new Gate();
            using(target.BindDamageGate(observer))
            {
                double start=Time.timeAsDouble;
                Inflict(target,20);
                yield return new WaitForSeconds(.3f);
                double skillStart=Time.timeAsDouble;
                target.StatusEffects.ApplyPoison(4,1,.5f,skill);
                yield return new WaitForSeconds(.4f);
                Inflict(target,1);
                yield return new WaitForSeconds(.76f);
                Check(observer.Ticks(item)==1&&observer.Ticks(skill)==1,"item and skill tick independently");
                Equal(3,observer.Hits.First(x=>x.source==item).damage,"weak same-source hit preserves strength");
                Check(Math.Abs(observer.Hits.First(x=>x.source==item).time-start-1)<.04,"first item phase preserved");
                Check(Math.Abs(observer.Hits.First(x=>x.source==skill).time-skillStart-1)<.04,"offset skill has own clock");
                Equal(.5f,target.Stats.DamageRemainder(skill),"independent skill remainder before upgrade");
                Acquire(Ids[2]);
                Check(!inv.ContainsItem(Ids[1]) && target.StatusEffects.IsPoisoned,"upgrade leaves active skill poison");
                Equal(0,target.StatusEffects.GetPoisonTickDamage(item),"old poison retired immediately");
                Equal(.5f,target.Stats.DamageRemainder(skill),"removal preserves skill fraction");
                Inflict(target,10);
                yield return new WaitForSeconds(1.13f);
                Check(observer.Ticks(item)==1&&observer.Ticks(Source(2))==1&&observer.Ticks(skill)==2,"only new item and existing skill continue");
                Equal(0,target.Stats.DamageRemainder(skill),"two skill halves settle exactly");
                inv.RemoveItem(Ids[2]);
                Check(target.StatusEffects.IsPoisoned,"removing final owned stage leaves skill");
            }
            Reset(Ids[0]);target=Enemy(Origin);item=Source(0);Inflict(target,1);
            yield return new WaitForSeconds(2.1f);
            Equal(.3f,target.Stats.DamageRemainder(item),"fraction survives natural expiry within acquisition");
            Inflict(target,1);yield return new WaitForSeconds(1.08f);
            Equal(.45f,target.Stats.DamageRemainder(item),"later application continues target/source remainder");
            inv.RemoveItem(Ids[0]);Equal(0,target.Stats.DamageRemainder(item),"owned source retirement clears fractions");
            Reset(Ids[0], "ruptured_capillary");target=Enemy(Origin);item=Source(0);
            var bleedSource = effects.GetItemHealthEffectSource("ruptured_capillary", "bleed");
            target.StatusEffects.ApplyDamageTakenIncrease(.5f,4);
            Inflict(target,20);Equal(3,target.StatusEffects.GetPoisonTickDamage(item),"target vulnerability excluded from stored DOT basis");
            observer=new Gate();
            using(target.BindDamageGate(observer))
            {
                yield return new WaitForSeconds(1.08f);
                Equal(3, target.StatusEffects.GetBleedTickDamage(bleedSource), "bleed stores the attack-side value");
                Equal(4.5f, observer.Hits.Single(x => x.source == bleedSource).damage, "vulnerability applied once to bleed");
                Equal(4.5f,observer.Hits.Single(x=>x.source==item).damage,"tick applies recipient vulnerability once");
            }
        }

        private static IEnumerator HeldAndReserved()
        {
            Reset(Ids[2],"luminous_tissue","binding_mucus","layered_vessel");
            var target=Enemy(Origin+Vector3.forward*4);
            var source=Source(2);
            var gates=new Gate();
            var input=InputManager.Instance.RangedAttackAction.actionMap;
            var oldSettings=UnityEngine.InputSystem.InputSystem.settings;
            var settings=UnityEngine.Object.Instantiate(oldSettings);
            settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            UnityEngine.InputSystem.InputSystem.settings=settings;
            var keyboard=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
            var devices=input.devices;input.devices=new UnityEngine.InputSystem.InputDevice[]{keyboard};
            var stats=player.GetComponent<PlayerStats>();stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed,2);
            using(target.BindDamageGate(gates))
            try
            {
                yield return null;
                Set(attack,"sustainedNeedsRelease",false);Set(attack,"lastAttackTime",float.NegativeInfinity);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W));
                for(int i=0;i<135;i++)yield return null;
                var direct=gates.Hits.Where(h=>h.source!=source).ToArray();
                var ticks=gates.Hits.Where(h=>h.source==source).ToArray();
                Check(direct.Length>=17 && ticks.Length==2,"held W at speed2 keeps applying hits without delaying poison");
                Equal(6.6f,ticks[0].damage,"converted beam 30 produces 6.6 poison");
                Check(Math.Abs(ticks[0].time-direct[0].time-1)<.04 && Math.Abs(ticks[1].time-direct[0].time-2)<.04,"held W first and second ticks are phase-locked");
                report.timing.Add("held W: "+direct.Length+" direct hits, first poison +"+(ticks[0].time-direct[0].time).ToString("F3",CultureInfo.InvariantCulture)+"s");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(keyboard,new UnityEngine.InputSystem.LowLevel.KeyboardState());
                yield return null;yield return null;
            }
            finally
            {
                input.devices=devices;UnityEngine.InputSystem.InputSystem.RemoveDevice(keyboard);
                UnityEngine.InputSystem.InputSystem.settings=oldSettings;UnityEngine.Object.Destroy(settings);
                stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed,1);
            }
            Reset("luminous_tissue","cell_proliferation",Ids[0]);
            target=Enemy(Origin+Vector3.forward*4);
            Set(effects,"cellProliferationChance",1f);Call(attack,"RangedAttack");
            Acquire(Ids[2]);yield return new WaitForSeconds(.65f);
            Equal(3.08f,target.StatusEffects.GetPoisonTickDamage(Source(2)),"queued 14-damage beam reads current 024 on impact");
            Reset("piercing_mucus");var inFlight=Shot(Origin,Vector3.forward);
            target=Enemy(Origin+Vector3.forward*3);Acquire(Ids[0]);Hit(inFlight,target);
            Equal(15,target.StatusEffects.GetPoisonTickDamage(Source(0)),"item acquired while projectile is flying");
            inv.RemoveItem(Ids[0]);var second=Enemy(Origin+Vector3.forward*6);Hit(inFlight,second);
            Check(!second.StatusEffects.IsPoisoned,"item removed while projectile is flying");
        }

        private static void ClearSkillShots()
        {
            foreach(var shot in UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None))
                shot.gameObject.SetActive(false);
        }
        private static void Config(PlayerClassSkillController skills,string group,string field,object value)
        {
            var settings=Get<object>(skills,group);Set(settings,field,value);Set(skills,group,settings);
        }
        private static IEnumerator SkillChecks()
        {
            var skills=player.GetComponent<PlayerClassSkillController>();
            Set(skills,"enemyMask",(LayerMask)(~0));Set(attack,"meleeTargetMask",(LayerMask)(~0));
            var body=player.GetComponent<Rigidbody>();if(body!=null)body.constraints=RigidbodyConstraints.FreezeAll;
            player.transform.position=Origin;if(body!=null)body.position=Origin;
            Reset(Ids[0]);var e=Enemy(Origin+Vector3.forward*PlayerCombatCalculator.GetBasicAttackRange(Get<float>(attack,"meleeAttackOffset"),player.Stats));
            Call(attack,"MeleeAttack");Check(e.StatusEffects.GetPoisonTickDamage(Source(0))>0,"actual Q melee applies item poison");
            foreach(string method in new[]{"ExecuteWarriorSkill1Cleave","ExecuteMageSkill1"})
            {
                Reset(Ids[2]);e=Enemy(Origin+Vector3.forward*2);
                Config(skills,"warriorSkill1","range",10f);Config(skills,"mageSkill1","radius",10f);
                var gate=new Gate();using(e.BindDamageGate(gate))
                {
                    Call(skills,method);
                    Equal(gate.Hits.Single().damage*.22f,e.StatusEffects.GetPoisonTickDamage(Source(2)),"direct E "+method);
                }
                report.skillCases++;
            }
            Reset(Ids[1]);e=Enemy(Origin+Vector3.forward*2);Config(skills,"warriorSkill2","searchRange",.01f);
            skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteWarriorSkill2Dash"));
            yield return new WaitForSeconds(.2f);
            Check(e.StatusEffects.GetPoisonTickDamage(Source(1))>0,"direct Warrior R");report.skillCases++;
            Reset(Ids[1]);e=Enemy(Origin+Vector3.forward*2);Config(skills,"mageSkill2","detonationDelay",.1f);
            skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteMageSkill2",e));
            yield return new WaitForSeconds(.2f);
            Check(e.StatusEffects.GetPoisonTickDamage(Source(1))>0,"delayed Mage R direct damage");report.skillCases++;
            Reset(Ids[1]);e=Enemy(Origin+Vector3.forward*2);Call(skills,"ExecuteArcherSkill1FanShot");
            var arrow=UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).First();
            arrow.transform.position=e.transform.position;Physics.SyncTransforms();Call(arrow,"TryApplyHit",e.GetComponent<Collider>());
            Check(e.StatusEffects.GetPoisonTickDamage(Source(1))>0,"Archer E applies item poison");
            inv.RemoveItem(Ids[1]);Check(e.StatusEffects.IsPoisoned,"Archer E skill poison survives family removal");
            ClearSkillShots();report.skillCases++;
            foreach(bool previouslyPoisoned in new[]{false,true})
            {
                Reset(Ids[1]);e=Enemy(Origin+Vector3.forward*2);
                var side=Enemy(e.transform.position+Vector3.right*3);
                var sideProbe=new Gate(); using var binding=side.BindDamageGate(sideProbe);
                Config(skills,"archerSkill2","aimDuration",0f);
                if(previouslyPoisoned)e.StatusEffects.ApplyPoison(4,1,.5f,HealthEffectSource.ForOwner(e,"previous-skill"));
                Config(skills,"archerSkill2","virusExplosionRadius",5f);
                skills.StartCoroutine((IEnumerator)Call(skills,"ExecuteArcherSkill2"));
                double timeout=Time.timeAsDouble+3;
                while(UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).Length==0 && Time.timeAsDouble<timeout)yield return null;
                arrow=UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).First();
                arrow.transform.position=e.transform.position;Physics.SyncTransforms();Call(arrow,"TryApplyHit",e.GetComponent<Collider>());
                Check(e.StatusEffects.GetPoisonTickDamage(Source(1))>0,"R arrow applies item poison");
                Check(sideProbe.Hits.Any(h=>h.source.EffectId.EndsWith("virus-explosion",StringComparison.Ordinal))==previouslyPoisoned,"R explosion uses pre-impact status "+previouslyPoisoned+" sources="+string.Join(",",sideProbe.Hits.Select(h=>h.source.EffectId)));
                Check(!side.StatusEffects.IsPoisoned,"R virus explosion cannot spread item poison");
                skills.StopAllCoroutines();ClearSkillShots();
            }
            report.skillCases++;
        }

        private static IEnumerator LifetimeChecks()
        {
            foreach(bool retireWhileAway in new[]{false,true})
            {
                Reset(Ids[0]);var e=Enemy(Origin);var source=Source(0);
                var skill=HealthEffectSource.ForOwner(e,"suspended-skill");
                Inflict(e,1);e.StatusEffects.ApplyPoison(4,1,.5f,skill);
                yield return new WaitForSeconds(1.37f);
                Equal(.15f,e.Stats.DamageRemainder(source),"item fraction before suspension");
                Equal(.5f,e.Stats.DamageRemainder(skill),"skill fraction before suspension");
                var snapshot=e.CaptureSuspension();
                var context=e.SpawnContext;e.ReleaseForSuspension(snapshot);
                if(retireWhileAway)Acquire(Ids[2]);
                yield return new WaitForSeconds(.7f);
                var go=new GameObject("Resumed poison recipient");go.SetActive(false);fixtures.Add(go);
                var resumed=go.AddComponent<EnemyController>();resumed.PrepareSuspendedRestore(null,snapshot,context);
                Check(resumed.PublishSuspendedRestore(),"actual enemy chunk resume");
                Equal(retireWhileAway?0:.15f,resumed.Stats.DamageRemainder(source),"suspended item remainder follows ownership");
                Equal(.5f,resumed.Stats.DamageRemainder(skill),"suspended skill remainder retained");
                var gate=new Gate();using(resumed.BindDamageGate(gate))
                {
                    double resumedAt=Time.timeAsDouble;yield return new WaitForSeconds(.8f);
                    Check(gate.Ticks(source)==(retireWhileAway?0:1),"suspended item clock restored only when current");
                    Check(gate.Ticks(skill)==1,"independent suspended skill clock restored");
                    double delay=gate.Hits.First(h=>h.source==skill).time-resumedAt;
                    Check(delay>.54&&delay<.72,"resumed skill retains remaining first-tick phase "+delay);
                }
            }
            Reset(Ids[0]);var enemy=Enemy(Origin);var old=Source(0);Inflict(enemy,1);
            var observer=new Gate();using(enemy.BindDamageGate(observer))
            {
                observer.Callback=src=>{if(src==old)inv.RemoveItem(Ids[0]);};
                yield return new WaitForSeconds(1.12f);
                Equal(0,enemy.Stats.DamageRemainder(old),"removal inside tick cannot commit a retired half damage");
                Check(!enemy.StatusEffects.IsPoisoned&&observer.Ticks(old)==1,"retirement inside tick clears overlay and clock");
                yield return new WaitForSeconds(1.1f);
                Check(observer.Ticks(old)==1,"no late ticks after reentrant removal");
            }
            Reset(Ids[0]);enemy=Enemy(Origin);Inflict(enemy,10);
            double before=Time.timeAsDouble;
            using(var pause=InputManager.Instance.Contexts.Register(new object(),9999,true))
            {
                for(int i=0;i<6;i++)yield return null;
                Check(Math.Abs(Time.timeAsDouble-before)<.04,"paused simulation clock stays frozen");
                Equal(990,enemy.Stats.CurrentHealth,"pause does not advance poison");
            }
            enemy.StatusEffects.ResetEffects();
            Check(!enemy.StatusEffects.IsPoisoned,"pool status reset clears prior target's poison");

            Reset(Ids[0]);enemy=Enemy(Origin);var boundarySource=Source(0);
            var boundaryGate=new Gate();
            using(enemy.BindDamageGate(boundaryGate))
            {
                Inflict(enemy,20);
                var course=Get<System.Collections.IList>(Get<object>(enemy.StatusEffects,"poison"),"Courses")[0];
                double due=Time.timeAsDouble;
                Set(course,"Next",due);
                Inflict(enemy,40);
                var tick=boundaryGate.Hits.Single(h=>h.source==boundarySource);
                report.timing.Add("exact deadline: previous strength 3, new strength 6, observed this tick "+tick.damage);
                Equal(3,tick.damage,"deadline pays already-scheduled damage before the stronger same-time impact");
                Check(tick.time==due,"same-time refresh pays the due tick immediately");
                Equal(6,enemy.StatusEffects.GetPoisonTickDamage(boundarySource),"next period uses refreshed strength");
                yield return new WaitForSeconds(1.08f);
                var paid=boundaryGate.Hits.Where(h=>h.source==boundarySource).ToArray();
                Check(paid.Length==2,"exact-deadline refresh neither duplicates nor postpones a tick");
                Equal(6,paid[1].damage,"next scheduled tick actually deals the new strength");
            }

            Reset(Ids[1]);
            enemy=Enemy(Origin);
            var skillSource=HealthEffectSource.ForOwner(enemy,"simultaneous-skill");
            var itemSource=Source(1);
            enemy.StatusEffects.ApplyPoison(4,1,1,skillSource);
            Inflict(enemy,20);
            double sameInstant=Time.timeAsDouble;
            foreach(var course in Get<IList>(Get<object>(enemy.StatusEffects,"poison"),"Courses")) Set(course,"Next",sameInstant);
            var simultaneous=new Gate();
            using(enemy.BindDamageGate(simultaneous))
            {
                Action<EnemyController> strengthen=null;
                strengthen=recipient=>{
                    recipient.DamageAccepted-=strengthen;
                    Inflict(recipient,40);
                };
                enemy.DamageAccepted+=strengthen;
                Call(enemy.StatusEffects,"AdvanceDot",Get<object>(enemy.StatusEffects,"poison"),sameInstant);
                Equal(3,simultaneous.Hits.Single(hit=>hit.source==itemSource).damage,"refresh inside simultaneous skill tick preserves the already-due item amount");
                yield return new WaitForSeconds(1.08f);
                Equal(6,simultaneous.Hits.Last(hit=>hit.source==itemSource).damage,"following tick uses the reentrant refresh");
            }

            Reset(Ids[0]);enemy=Enemy(Origin);boundarySource=Source(0);
            boundaryGate=new Gate();
            using(enemy.BindDamageGate(boundaryGate))
            {
                float prior=Time.captureDeltaTime;
                try
                {
                    Time.captureDeltaTime=.65f;
                    Inflict(enemy,1);
                    double start=Time.timeAsDouble;
                    while(Time.timeAsDouble<start+2.8)yield return null;
                    Check(boundaryGate.Ticks(boundarySource)==2 && !enemy.StatusEffects.IsPoisoned,"long frames settle exactly two due ticks through expiry");
                }
                finally { Time.captureDeltaTime=prior; }
            }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            player=owner;inv=owner.GetComponent<PlayerItemManager>();effects=owner.GetComponent<PlayerItemCombatEffects>();attack=owner.GetComponent<PlayerAttack>();
            var ui=owner.GetComponent<PlayerItemInventoryUI>();
            if(!SaveService.FindWorldReward(CampaignRewardRules.StarterRewardId).collected)
            {
                if(!ui.IsOpen)Call(ui,"TryOpenStartingReward");
                Call(ui,"SelectReward",Get<List<string>>(ui,"rewardOptions").First(inv.CanAcquireItem));
            }
            Time.captureDeltaTime=1f/60f;
            Ownership();
            Combinations();
            var timing=Timing();while(timing.MoveNext())yield return timing.Current;
            var held=HeldAndReserved();while(held.MoveNext())yield return held.Current;
            var skills=SkillChecks();while(skills.MoveNext())yield return skills.Current;
            var life=LifetimeChecks();while(life.MoveNext())yield return life.Current;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var visuals=VisualChecks();while(visuals.MoveNext())yield return visuals.Current;
            }
            Reset();
            yield return null;
        }
    }
}
