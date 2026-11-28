using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class CoreVolleyChecks
    {
        private const string Double = "double_core", Triple = "triple_core";
        private static readonly string[][] Loadouts = { new[]{Double}, new[]{Triple}, new[]{Double, Triple}, new[]{Triple, Double} };
        private static readonly float[][] Angles =
        {
            Array.Empty<float>(), new[]{0f}, new[]{-3.5f,3.5f}, new[]{-11f,0f,11f}, new[]{-16.5f,-5.5f,5.5f,16.5f}
        };
        private static readonly float[] BeamRatio = {1, .20f, .25f, .30f};
        private static readonly float[] PierceBonus = {0, .10f, .20f, .30f};
        private static readonly int[] HitCap = {1, 2, 3, 3};
        private static readonly float[] Retention = {1, .75f, .75f, .90f};
        private static readonly float[] SplitRatio = {0, .20f, .35f, .45f};
        private static Report report;
        private static Transform muzzle;

        [Serializable] private sealed class Report : HubItemReport
        {
            public int matrixCases, diskRestores;
            public List<string> profiles = new List<string>();
            public string campaignScene, campaignEnemy;
            public int inputVolleys, campaignBulletHits, inputBeamPulses;
            public float[] campaignBeamDamage;
        }

        private sealed class Target : IDisposable
        {
            public readonly EnemyController Enemy;
            public readonly Gate Probe = new Gate();
            private readonly IDisposable lease;
            public Target(Vector3 position)
            {
                Enemy = HubCombatFixture.Enemy(position);
                lease = Enemy.BindDamageGate(Probe);
            }
            public void Dispose() => lease.Dispose();
        }

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("cores", report, Cases);
        }

        private static void Configure()
        {
            if (muzzle == null) muzzle = new GameObject("Core test muzzle").transform;
            muzzle.position = Origin;
            Set(attack, "firePoint", muzzle);
            Set(attack, "projectileRange", 40f);
            Set(attack, "projectileSpawnOffset", 0f);
            Set(attack, "projectileSpawnHeight", 0f);
            Set(attack, "projectileSpawnExtraHeight", 0f);
            Set(attack, "beamHeightOffset", .75f);
            Set(attack, "rangedTargetMask", (LayerMask)(~0));
            Set(player, "lastMoveDirection", Vector3.forward);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 100f);
            Equal(100, PlayerCombatCalculator.GetBasicAttackDamage(player.Stats), "controlled W base damage");
        }

        private static int Count(string[] ids) => ids.Length == 2 ? 4 : ids[0] == Double ? 2 : 3;
        private static float Ratio(int count) => count == 1 ? 1f : count == 2 ? .70f : .50f;
        private static float Yaw(Vector3 direction) => Vector3.SignedAngle(Vector3.forward, direction, Vector3.up);
        private static Projectile[] Shots(Projectile.SpawnKind kind) => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
            .Where(p => Get<Projectile.SpawnKind>(p,"spawnKind") == kind).OrderBy(p => Yaw(Get<Vector3>(p,"moveDirection"))).ToArray();
        private static void PurgeShots()
        {
            foreach (var p in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)) p.gameObject.SetActive(false);
        }

        private static Projectile[] CheckLaunched(int count, float baseDamage)
        {
            var shots = Shots(Projectile.SpawnKind.Normal);
            Check(shots.Length == count, "actual forward projectile count " + count);
            for (int i=0; i<count; i++)
            {
                Equal(Angles[count][i], Yaw(Get<Vector3>(shots[i],"moveDirection")), "launched yaw");
                Equal(baseDamage * Ratio(count), Get<float>(shots[i],"damage"), "per-projectile launch damage");
                Check(shots[i].GetComponentInChildren<SpriteRenderer>()?.sprite != null, "projectile has directional sprite");
            }
            return shots;
        }

        private static void CheckProfile(int count, string label, float baseDamage = 100f)
        {
            PurgeShots();
            Call(attack,"RangedAttack");
            var shots = CheckLaunched(count, baseDamage);
            using (var target = new Target(Origin + Vector3.forward * 4))
            {
                float hp = target.Enemy.Stats.CurrentHealth;
                foreach (var shot in shots) Hit(shot, target.Enemy);
                Check(target.Probe.Hits.Count == count, "one enemy accepts each core projectile");
                foreach (var hit in target.Probe.Hits) Equal(baseDamage * Ratio(count), hit.damage, "actual direct hit");
                Equal(Mathf.Floor(baseDamage * Ratio(count) * count), hp-target.Enemy.Stats.CurrentHealth, "committed HP on shared target");
            }
            report.profiles.Add(label + " | " + count + " x " + baseDamage * Ratio(count) + " | " + string.Join(", ", Angles[count]));
        }

        private static void ReloadInventory(string label)
        {
            string[] inventory = inv.AcquiredItems.Select(x => x.ItemId).ToArray();
            Check(SaveService.TrySaveActiveRun(out var error), "write Normal slot " + label + " " + error);
            inv.ClearAllItems();
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal,out error) && SaveService.TryRestorePendingSession(out _,out error), "continue from disk " + error);
            Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(inventory), "restored exact independent items/order");
            Configure();
            report.diskRestores++;
        }

        private static void SaveAndReload(int count, string label)
        {
            ReloadInventory(label);
            CheckProfile(count,label+" after continue");
        }

        private static void CheckChangeAfterFiring()
        {
            foreach (string remove in new[]{Double,Triple})
            {
                Reset(Double,Triple);
                Call(attack,"RangedAttack");
                var originals = CheckLaunched(4,100);
                Check(inv.RemoveItem(remove),"remove a core while four shots are in flight");
                using (var target=new Target(Origin+Vector3.forward*4))
                {
                    foreach (var shot in originals) Hit(shot,target.Enemy);
                    Check(target.Probe.Hits.Count==4 && target.Probe.Hits.All(h=>h.damage==50f),
                        "already-launched shots retain their damage after removing "+remove);
                }
                CheckProfile(remove==Double ? 3 : 2,"next volley after mid-flight removal "+remove);
            }

            foreach(var coreOrder in Loadouts.Where(order=>order.Length==2))
            {
                Reset(coreOrder.Concat(new[]{Piercing[1],Beams[1],Splits[1]}).ToArray());
                ReloadInventory("cores with piercing, beam and split");
                CheckBeams(4,2,2,2,"restored combined loadout");
            }
        }

        private static void CheckOwnership()
        {
            Reset(); CheckProfile(1,"no cores");
            foreach (var order in Loadouts)
            {
                Reset(order);
                int count = Count(order);
                string label = string.Join("+",order);
                Check(inv.ItemCount == order.Length && !inv.TryAcquireItem(order[0], out _), "no duplicate core or tier replacement");
                CheckProfile(count,label);
                SaveAndReload(count,label);
                if (count == 4)
                {
                    player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,1f);
                    CheckProfile(4,label+" fractional",1f);
                    Configure();
                    foreach (string remove in order)
                    {
                        Reset(order);
                        Check(inv.RemoveItem(remove), "remove one independent core");
                        int remaining = remove == Double ? 3 : 2;
                        CheckProfile(remaining,label+" minus "+remove);
                        SaveAndReload(remaining,label+" minus "+remove);
                    }
                }
                inv.ClearAllItems(); CheckProfile(1,label+" cleared");
            }
        }

        private static void VerifyChildren(int count, float damage, int split, string label)
        {
            var children = Shots(Projectile.SpawnKind.SplitChild);
            Check(children.Length == (split == 0 ? 0 : 2*count), "split child count " + label);
            if (split == 0) return;
            var angles = Angles[count].SelectMany(a => new[]{a-90f,a+90f}).OrderBy(a=>a).ToArray();
            using (var target=new Target(Origin + Vector3.left * 8))
            {
                for (int i=0; i<children.Length; i++)
                {
                    Equal(angles[i],Yaw(Get<Vector3>(children[i],"moveDirection")),"split direction relative to parent");
                    Hit(children[i],target.Enemy);
                }
                Check(target.Probe.Hits.Count == children.Length, "all children hit");
                foreach (var hit in target.Probe.Hits) Equal(damage*SplitRatio[split],hit.damage,"child actual hit");
            }
            Check(Shots(Projectile.SpawnKind.SplitChild).Length == 0,"children cannot split again");
        }

        private static void CheckBullets(int count, int pierce, int split, string label)
        {
            Call(attack, "RangedAttack");
            var shots = CheckLaunched(count,100);
            float firstDamage=100*Ratio(count);
            for (int targetIndex=0; targetIndex<HitCap[pierce]; targetIndex++)
            using (var target=new Target(Origin + Vector3.forward*(2+targetIndex)))
            {
                foreach(var p in shots) Hit(p,target.Enemy);
                Check(target.Probe.Hits.Count == count,"all originals on target "+targetIndex);
                foreach (var hit in target.Probe.Hits)
                    Equal(firstDamage * Mathf.Pow(Retention[pierce],targetIndex),hit.damage,"individual piercing falloff");
                int remaining= targetIndex+1 < HitCap[pierce] ? count : 0;
                Check(Shots(Projectile.SpawnKind.Normal).Length == remaining,"per-original penetration cap");
            }
            VerifyChildren(count,firstDamage,split,label);
        }

        private static void CheckBeams(int count, int pierce, int beam, int split, string label)
        {
            var targets=new List<Target>();
            try
            {
                foreach(float angle in Angles[count])
                foreach(int distance in new[]{18,28})
                    targets.Add(new Target(Origin + Quaternion.Euler(0,angle,0)*Vector3.forward*distance));
                Physics.SyncTransforms();
                Call(attack,"StopSustainedBeam",false);
                Set(attack,"lastAttackTime",float.NegativeInfinity);
                double start = Time.timeAsDouble;
                float nominal=100f*Ratio(count)*BeamRatio[beam]*(1+PierceBonus[pierce]);
                for(int pulse=0; pulse<2; pulse++)
                {
                    Call(attack,"TickSustainedBeam",start+.25*pulse,.75f);
                    var visuals=((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>()
                        .Select(v=>v.GetComponent<LineRenderer>()).ToArray();
                    Check(visuals.Length==count && visuals.All(v=>v.enabled && v.gameObject.activeInHierarchy), "maintained rendered line count");
                    float[] angles=visuals.Select(v=>Yaw(HubCombatFixture.BeamSegment(v))).OrderBy(a=>a).ToArray();
                    for(int i=0;i<count;i++) Equal(Angles[count][i],angles[i],"drawn direction matches damage lane");
                    foreach(var target in targets)
                    {
                        Check(target.Probe.Hits.Count==pulse+1,"each beam hits near and far lane targets once per pulse "+label);
                        Equal(nominal,target.Probe.Hits[pulse].damage,"beam multiplier and penetration conversion");
                    }
                    VerifyChildren(count,nominal,split,label);
                }
            }
            finally
            {
                Call(attack,"StopSustainedBeam",false);
                foreach(var target in targets) target.Dispose();
            }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner); Reset(); Configure();
            CheckOwnership();
            CheckChangeAfterFiring();
            foreach(var cores in Loadouts)
            for(int b=0; b<=3; b++)
            for(int p=0; p<=3; p++)
            for(int s=0; s<=3; s++)
            {
                var mods=new List<string>();
                if(p!=0) mods.Add(Piercing[p-1]);
                if(b!=0) mods.Add(Beams[b-1]);
                if(s!=0) mods.Add(Splits[s-1]);
                // Exercise modifiers acquired before and after the cores.
                Reset((cores[0]==Double ? cores.Concat(mods) : mods.Concat(cores)).ToArray());
                int count=Count(cores);
                string label=string.Join("+",cores)+" P"+p+" B"+b+" S"+s;
                if(b==0) CheckBullets(count,p,s,label); else CheckBeams(count,p,b,s,label);
                report.matrixCases++;
                if(report.matrixCases%8==0) yield return null;
            }
            Reset(Double,Triple);
            var game = CampaignTrial();
            while(game.MoveNext()) yield return game.Current;
        }

        private static void AimAtReceivingBody(EnemyController enemy)
        {
            var shape=enemy.GetComponent<EnemyReceivingShape>();
            var center=enemy.transform.position;
            if (shape!=null && shape.HasCustom)
            {
                var bounds=Enumerable.Range(0,shape.ShapeCount).Where(i=>shape.IsEnabled(i,~0))
                    .Select(shape.GetBounds).OrderByDescending(b=>b.size.sqrMagnitude).ToArray();
                Check(bounds.Length>0,"campaign monster has an enabled receiving region");
                center=bounds[0].center;
            }
            else center=enemy.GetComponentsInChildren<Collider>().First(c=>c.enabled && EnemyReceivingShape.Allows(enemy,c)).bounds.center;
            if (muzzle==null) muzzle=new GameObject("Campaign test muzzle").transform;
            muzzle.position=center-Vector3.forward*2.5f;
            Set(attack,"firePoint",muzzle);
            Set(attack,"projectileSpawnOffset",0f); Set(attack,"projectileSpawnHeight",0f);
            Set(attack,"projectileSpawnExtraHeight",0f); Set(attack,"beamHeightOffset",0f);
            Set(player,"lastMoveDirection",Vector3.forward);
            Physics.SyncTransforms();
        }

        private static IEnumerator CampaignTrial()
        {
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(player.gameObject);
            int deadline=Time.frameCount+1800;
            while ((SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) && Time.frameCount<deadline) yield return null;
            report.campaignScene=SceneManager.GetActiveScene().name;
            Check(report.campaignScene==SceneLoader.SCENE_INTESTINE && inv.ContainsItem(Double) && inv.ContainsItem(Triple),"Hub portal carries both cores into Normal Intestine");
            while(!EnemyController.ActiveEnemyControllers.Any(e=>e!=null && !e.IsDead) && Time.frameCount<deadline) yield return null;
            for(int i=0;i<60;i++) yield return null;
            var foe=EnemyController.ActiveEnemyControllers.Where(e=>e!=null && !e.IsDead).OrderBy(e=>e.IsBossEncounter).ThenBy(e=>Vector3.Distance(e.transform.position,player.transform.position)).First();
            report.campaignEnemy=foe.Config.name;
            // Fire ordinary W at a scene-spawned monster, arranging a repeatable point-blank encounter.
            foe.SetAiSuppressed(true);
            player.transform.position=foe.transform.position-Vector3.forward*4;
            foe.Stats.SetBaseStat(CharacterStatType.MaxHealth,1000,true);
            yield return null;
            AimAtReceivingBody(foe);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,2f);
            Set(attack,"lastAttackTime",float.NegativeInfinity);
            Physics.SyncTransforms();
            var original=InputSystem.settings;
            var settings=UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=settings;
            var keyboard=InputSystem.AddDevice<Keyboard>("CoreVolleyKeyboard");
            try
            {
                var gate=new Gate();
                using(foe.BindDamageGate(gate))
                {
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                    for(int i=0;i<20 && Shots(Projectile.SpawnKind.Normal).Length==0;i++) yield return null;
                    CheckLaunched(4,2);
                    report.inputVolleys++;
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                    for(int i=0;i<45 && gate.Hits.Count==0;i++) yield return null;
                    report.campaignBulletHits=gate.Hits.Count;
                    Check(gate.Hits.Count>0 && gate.Hits.All(h=>Mathf.Abs(h.damage-1f)<.0001f),"physical flight hits campaign monster for 50% per hit " + report.campaignEnemy + " muzzle="+muzzle.position+" foe="+foe.transform.position+" hp="+foe.Stats.CurrentHealth+" hits="+gate.Hits.Count);
                }
                PurgeShots();
                Acquire(Beams[1]); Acquire(Piercing[1]); Acquire(Splits[1]);
                var probe = new Gate();
                using (foe.BindDamageGate(probe))
                {
                    Check(!foe.IsDead, "campaign recipient survives first volley");
                    AimAtReceivingBody(foe);
                    Set(attack,"lastAttackTime",float.NegativeInfinity);
                    yield return null; yield return null;
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                    for(int i=0;i<90;i++)
                    {
                        yield return null;
                        if(probe.Hits.Where(h=>h.source.EffectId=="basic/beam").Select(h=>h.time).Distinct().Count()>=2) break;
                    }
                    var direct=probe.Hits.Where(h=>h.source.EffectId=="basic/beam").ToArray();
                    report.campaignBeamDamage=direct.Select(h=>h.damage).ToArray();
                    report.inputBeamPulses=direct.Select(h=>h.time).Distinct().Count();
                    Check(report.inputBeamPulses>=2 && direct.All(h=>Mathf.Abs(h.damage-.30f)<.0002f),
                        "held W hits campaign recipient across pulses: " + string.Join(",",probe.Hits.Select(h=>h.source.EffectId+"="+h.damage)));
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                    yield return null; yield return null;
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard); InputSystem.settings=original;
                UnityEngine.Object.Destroy(settings);
            }
            SceneLoader.Instance.ReturnToHub();
            int returnDeadline=Time.frameCount+1800;
            while ((SceneManager.GetActiveScene().name!=SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading) && Time.frameCount<returnDeadline) yield return null;
            Check(SceneManager.GetActiveScene().name==SceneLoader.SCENE_HUB, "campaign return to Hub");
            yield return null;
        }
    }
}
