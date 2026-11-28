using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class MonsterBleedVisualChecks
    {
        [Serializable] private sealed class Report : HubItemReport
        {
            public List<string> monsters=new List<string>();
            public List<string> specialTargets=new List<string>();
            public List<string> portraits=new List<string>();
            public int checkedDefinitions, tierTargets;
        }
        private static Report report;
        private static readonly List<EnemyController> recipients=new List<EnemyController>();
        private static readonly HashSet<string> definitionIds=new HashSet<string>();
        private static Camera camera;
        private static RenderTexture buffer;

        public static void Run()
        {
            report=new Report();
            HubItemPlayMode.Run("roster",report,Scenarios);
        }

        private static EnemyController Spawn(EnemySpawnRuleConfig rule, bool boss)
        {
            var go=new GameObject("Bleed test "+rule.name);
            fixtures.Add(go);
            var e=go.AddComponent<EnemyController>(); var position=Origin+Vector3.right*(6*recipients.Count);
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var balance=new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0);
            e.ConfigureWithContext(null,rule,position,position,new EnemySpawnContext(balance,null,boss?EnemyEncounterRole.Boss:EnemyEncounterRole.Field,true));
            e.SetAiSuppressed(true);
            if(rule.monsterDefinition!=null)definitionIds.Add(rule.monsterDefinition.monsterId);
            recipients.Add(e);
            return e;
        }

        private static void HitArtwork(EnemyController enemy, float damage=1f)
        {
            var shape=enemy.GetComponent<EnemyReceivingShape>();
            if(shape==null || !shape.HasCustom){Inflict(enemy,damage);return;}
            shape.PrepareFrame();Physics.SyncTransforms();
            int part=Enumerable.Range(0,shape.ShapeCount).First(i=>shape.IsEnabled(i,~0));
            Vector3 point=shape.GetBounds(part).center;
            var hitbox=enemy.GetComponentsInChildren<Collider>(true).Where(c=>c.enabled && c.gameObject.activeInHierarchy && shape.Accepts(c))
                .OrderBy(c=>(c.ClosestPoint(point)-point).sqrMagnitude).First();
            var shot=Shot(point,Vector3.forward,damage);
            shot.transform.position=point-Vector3.up*Get<float>(shot,"hitCheckHeightOffset");
            Call(shot,"HandleHit",hitbox);
        }

        private static void CheckArt(EnemyController e, SpriteRenderer source, string name)
        {
            var overlay=e.GetComponent<EnemyStatusVisualOverlay>();
            Check(overlay!=null && source!=null && source.sprite!=null,name+" has artwork");
            Call(overlay,"LateUpdate");
            var blood=Get<LineRenderer>(overlay,"bleedMark");
            var tint=Get<SpriteRenderer>(overlay,"bleedOverlay");
            Check(blood.enabled && blood.gameObject.activeInHierarchy && blood.sortingOrder>source.sortingOrder,name+" visible blood drop");
            float extent=Vector3.Distance(blood.GetPosition(0),(blood.GetPosition(2)+blood.GetPosition(3))*.5f);
            Check(extent<.725f && extent>=.099f && Mathf.Abs(blood.widthMultiplier/extent-.14f)<.005f,
                name+" scale-independent hollow blood drop");
            Check(Get<SpriteRenderer>(overlay,"sourceRenderer")==source && tint.sprite==source.sprite,name+" follows current body frame");
            Check(Vector3.Distance(tint.transform.position,source.transform.position)<.002f,name+" aligned body tint");
        }

        private static IEnumerator CheckBatch(List<(EnemyController enemy,SpriteRenderer body,string label)> batch, int tier)
        {
            var id=Bleeds[tier]; if(!inv.ContainsItem(id))Acquire(id);
            var source=effects.GetItemHealthEffectSource(id,"bleed");
            foreach(var row in batch)
            {
                row.enemy.Stats.SetCurrentHealth(row.enemy.Stats.MaxHealth);
                HitArtwork(row.enemy);
                Equal(.15f,row.enemy.StatusEffects.GetBleedTickDamage(source),row.label+" receives "+id);
                CheckArt(row.enemy,row.body,row.label);
            }
            yield return new WaitForSeconds(.88f);
            foreach(var row in batch)
            {
                Equal(.15f,row.enemy.Stats.DamageRemainder(source),row.label+" paid first item tick");
                if(tier==1) CapturePortrait(row.enemy,row.body,row.label);
                report.tierTargets++;
            }
            inv.RemoveItem(id);
            foreach(var row in batch)
            {
                var fx=row.enemy.GetComponent<EnemyStatusVisualOverlay>();
                Check(!row.enemy.StatusEffects.IsBleeding && !Get<LineRenderer>(fx,"bleedMark").enabled,row.label+" clears on removal");
            }
        }

        private static void CapturePortrait(EnemyController enemy,SpriteRenderer body,string label)
        {
            var overlay=enemy.GetComponent<EnemyStatusVisualOverlay>();
            Call(overlay,"LateUpdate");
            var tint=Get<SpriteRenderer>(overlay,"bleedOverlay");
            var mark=Get<LineRenderer>(overlay,"bleedMark");
            int bodyLayer=body.gameObject.layer,tintLayer=tint.gameObject.layer,markLayer=mark.gameObject.layer;
            try
            {
                body.gameObject.layer=tint.gameObject.layer=mark.gameObject.layer=CaptureLayer;
                camera.transform.rotation=body.transform.rotation;
                var bounds=body.sprite.bounds;
                var size=Vector3.Scale(bounds.size,body.transform.lossyScale);
                camera.orthographicSize=Mathf.Max(.25f,Mathf.Max(Mathf.Abs(size.y)*.64f,Mathf.Abs(size.x)*.56f));
                camera.transform.position=body.bounds.center-camera.transform.forward*(15+camera.orthographicSize);
                string id="monster-"+report.portraits.Count.ToString("D2");
                HubItemPlayMode.Capture(camera,buffer,id);
                report.portraits.Add(label);
            }
            finally {body.gameObject.layer=bodyLayer;tint.gameObject.layer=tintLayer;mark.gameObject.layer=markLayer;}
        }

        private static IEnumerator Scenarios(PlayerController owner)
        {
            Begin(owner);Reset();Time.captureDeltaTime=.05f;
            recipients.Clear();definitionIds.Clear();
            camera=new GameObject("Combat visual check camera").AddComponent<Camera>();camera.enabled=false;
            camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.045f,.055f,.07f);camera.cullingMask=1<<CaptureLayer;
            buffer=new RenderTexture(640,480,24);buffer.Create();

            // Use actual field, elite and arena assets, including the two old elite types.
            var fixture=new GameObject("Weak boss rule fixture");fixture.SetActive(false);
            var phaseFixture=fixture.AddComponent<FinalBossPhaseOneController>();
            phaseFixture.enabled=false;fixtures.Add(phaseFixture.gameObject);
            var phaseSettings=Resources.Load<FinalBossBalanceConfig>(FinalBossBalanceConfig.ResourcePath).phaseOne;
            Set(phaseFixture,"weakenedMidBossScaleRatio",phaseSettings.weakenedMidBossScaleRatio);
            Set(phaseFixture,"weakenedMidBossStatRatio",phaseSettings.weakenedMidBossStatRatio);
            foreach(var region in new[]{"Intestine","Liver","Stomach","Lung"})
            {
                var root="Assets/_Project/Data/BiomeConfigs/"+region;
                var spawn=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>(root+"EnemySpawnConfig.asset");
                foreach(var rule in spawn.GetEnemySpawnRules()) Spawn(rule,false);
                var elite=AssetDatabase.LoadAssetAtPath<BiomeEliteSpawnConfig>("Assets/_Project/Data/BiomeElites/"+region+"BiomeEliteSpawnConfig.asset");
                foreach(var rule in elite.monsters)Spawn(rule,false);
                var def=AssetDatabase.LoadAssetAtPath<BossArenaConfig>(root+"BossArenaConfig.asset").midBossArena.boss;
                var boss=Spawn(def.bossRule,true);
                var weak=(EnemySpawnRuleConfig)Call(phaseFixture,"CloneForWeakenedBoss",def.bossRule,(BiomeType)Enum.Parse(typeof(BiomeType),region),def);
                Spawn(weak,true);
                if(region=="Lung")Spawn(def.bossRule,true).gameObject.name+=" (second brother)";
                if(region=="Intestine")
                {
                    var pattern=boss.gameObject.AddComponent<IntestineBossPattern>();pattern.enabled=false;
                    Set(pattern,"parasiteDefinition",def.intestinePattern.parasiteDefinition);
                    var summoned=Spawn((EnemySpawnRuleConfig)Call(pattern,"GetParasiteRule"),true);
                    Call(pattern,"ApplyParasiteVisual",summoned);
                }
            }
            var definitions=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{"Assets/_Project/Data/MonsterBalance/Definitions"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g)).monsterId).ToArray();
            Check(definitionIds.SetEquals(definitions),"spawn coverage covers all authored MonsterDefinition IDs; missing "+string.Join(",",definitions.Except(definitionIds)));
            report.checkedDefinitions=definitions.Length;
            var list=recipients.Select(e=>(e,Get<SpriteRenderer>(e,"spriteRenderer"),e.name)).ToList();
            report.monsters.AddRange(list.Select(e=>e.name));
            for(int t=0;t<3;t++){var run=CheckBatch(list,t);while(run.MoveNext())yield return run.Current;}

            Reset();
            // Capture real beam geometry and material crossing a visible target.
            camera.transform.position=Origin+new Vector3(0,3,-5);camera.transform.LookAt(Origin+Vector3.up*.25f);camera.orthographicSize=1.5f;
            var sprite=AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Art/Images/enemy/B세포 IDLE (1).png").OfType<Sprite>().OrderBy(x=>x.name).First();
            var sample=VisualTarget(camera,sprite);var body=Get<SpriteRenderer>(sample,"spriteRenderer");Vector3 center=body.bounds.center;
            HubItemPlayMode.Capture(camera,buffer,"beam-off");
            var factory=typeof(PlayerAttack).GetMethod("CreateBeamVisualObject",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
            var beam=(GameObject)factory.Invoke(null,null);beam.gameObject.layer=CaptureLayer;beam.SetActive(true);
            var visual=beam.GetComponent("PlayerBeamVisual");var mat=(Material)Call(attack,"GetBeamMaterial");
            for(int t=1;t<=3;t++){
                Call(visual,"ShowContinuous",center-Vector3.right*2,center+Vector3.right*2,.8f,mat,t,true);
                var line=beam.GetComponent<LineRenderer>();
                Check(Mathf.Abs(line.startColor.a-.50f)<.004f && Mathf.Abs(line.endColor.a-.50f)<.004f,"sustained beam peak opacity "+t);
                HubItemPlayMode.Capture(camera,buffer,"beam-over-enemy-"+t);
                if(t==2){
                    var current=line.startColor;var former=current;former.a=.95f;
                    line.startColor=line.endColor=former;
                    HubItemPlayMode.Capture(camera,buffer,"beam-former-alpha");
                    line.startColor=line.endColor=current;
                }
                yield return new WaitForSeconds(.13f);
                Call(visual,"ShowContinuous",center-Vector3.right*2,center+Vector3.right*2,.8f,mat,t,false);
                Check(Mathf.Abs(line.startColor.a-.36f)<.004f && Mathf.Abs(line.endColor.a-.36f)<.004f,"sustained beam resting opacity "+t);
            }
            beam.SetActive(false); UnityEngine.Object.Destroy(beam);
            Reset("reflective_skin");sample=VisualTarget(camera,sprite);
            sample.TryTakeDamage(3,player.GetHealthEffectSource("attack"));
            var ordinary=sample.GetComponent("CombatHitFlash");
            HubItemPlayMode.Capture(camera,buffer,"ordinary-hit");
            Check(ordinary!=null && Get<bool>(ordinary,"flashing"),"ordinary attack uses standard enemy hit flash");
            yield return new WaitForSeconds(.4f);
            Call(player.HealthComponent,"StopInvincibilityRoutine");
            var before=sample.Stats.CurrentHealth;player.TryTakeDamage(new EnemyDamageRequest(4,sample));
            Check(before-sample.Stats.CurrentHealth==3 && sample.GetComponent("CombatHitFlash")==ordinary && Get<bool>(ordinary,"flashing"),"reflection uses same enemy hit flash at same damage");
            HubItemPlayMode.Capture(camera,buffer,"reflected-hit");
            Reset();
            var final=FinalEncounter();while(final.MoveNext())yield return final.Current;
            buffer.Release();UnityEngine.Object.Destroy(buffer);UnityEngine.Object.Destroy(camera.gameObject);
        }

        private static IEnumerator FinalEncounter()
        {
            yield return SceneManager.LoadSceneAsync("FinalBoss",LoadSceneMode.Additive);
            var phase=UnityEngine.Object.FindFirstObjectByType<FinalBossPhaseOneController>();
            Check(phase!=null,"real FinalBoss scene phase one loaded");
            phase.PauseSpawningForTest();
            var arena=phase.GetComponent<FinalBossArena>();
            var map=arena.GetComponent<ProceduralMap.MapGenerator>();
            var pillars=phase.Pillars.ToArray();Check(pillars.Length==4,"four scene pillars");
            for(int i=0;i<120 && !map.IsReady;i++)yield return null;
            var rows=new List<(EnemyController enemy,SpriteRenderer body,string label)>();
            foreach(var p in pillars){
                if(p.DamageTarget==null)p.Initialize(phase,map);
                rows.Add((p.DamageTarget,p.GetComponent<SpriteRenderer>(),p.name));
                report.specialTargets.Add(p.name);
            }
            for(int t=0;t<3;t++){var run=CheckBatch(rows,t);while(run.MoveNext())yield return run.Current;}
            var visual=Get<Transform>(phase,"bossVisual");visual.gameObject.SetActive(true);
            var phase2=phase.gameObject.GetComponent<FinalBossPhaseTwoController>() ?? phase.gameObject.AddComponent<FinalBossPhaseTwoController>();
            phase2.Begin(visual);phase2.StopAllCoroutines();
            var target=phase2.BossDamageTarget;var body=visual.GetComponent<SpriteRenderer>();
            rows.Clear();rows.Add((target,body,"cerebrum phase 2"));report.specialTargets.Add("cerebrum phase 2");
            for(int t=0;t<3;t++){var run=CheckBatch(rows,t);while(run.MoveNext())yield return run.Current;}
            Set(phase2,"reflecting",true);Acquire(Bleeds[1]);
            Call(player.HealthComponent,"StopInvincibilityRoutine");
            float hp=player.Stats.CurrentHealth;
            HitArtwork(target,6);
            Check(player.Stats.CurrentHealth<hp && player.HealthComponent.IsInvincible,"boss reflection uses ordinary player hit protection");
            Check(!target.StatusEffects.IsBleeding,"reflecting phase 2 blocks item bleed");Set(phase2,"reflecting",false);
            Call(phase2,"BeginPhaseThree");
            HitArtwork(target);Check(!target.StatusEffects.IsBleeding,"phase 3 detachment blocks item bleed");
            yield return new WaitForSeconds(arena.Balance.phaseThree.detachDuration+.5f);
            Check(!phase2.PhaseThree.IsDetaching && phase2.PhaseThree.HasMobileAppearance,"phase three is targetable in its mobile form");
            // Control the pattern phase: a randomly selected counter-shield can legitimately
            // start in the middle of this three-stage positive-hit test.
            phase2.PhaseThree.StopAllCoroutines();
            Call(phase2,"SetMobileReflection",false);
            rows.Clear();rows.Add((target,body,"cerebrum phase 3"));report.specialTargets.Add("cerebrum phase 3");
            inv.RemoveItem(Bleeds[1]);
            for(int t=0;t<3;t++){var run=CheckBatch(rows,t);while(run.MoveNext())yield return run.Current;}
        }
    }
}
