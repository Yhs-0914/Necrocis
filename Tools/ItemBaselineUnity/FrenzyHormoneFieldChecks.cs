using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class FrenzyHormoneFieldChecks
    {
        private const string Id = "frenzy_hormone";
        [Serializable] private class Frame
        {
            public double time, active, cooldown;
            public float power, move, attackSpeed, interval;
            public int hp, shots;
            public string stat;
        }
        [Serializable] private class Report : HubItemReport
        {
            public List<Frame> frames = new List<Frame>();
            public List<double> hits = new List<double>(), outgoing = new List<double>();
            public List<float> damages = new List<float>();
            public float measuredWalk;
        }
        private static Report r;
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("frenzyField", r, Trial, allowGameView: true);
        }

        private static IEnumerator Trial(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for (int i = 0; i < 60; i++) yield return null;
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var ground = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry));
            foreach (var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) h.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray()) if (e != null) e.gameObject.SetActive(false);
            owner.SpawnAt(ground);
            owner.FaceDirection(PlayerController.Direction.Right);
            var stats = owner.Stats.RuntimeStats;
            stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            stats.SetCurrentHealth(10);
            stats.SetBaseStat(CharacterStatType.AttackPower,10);
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Id }, _ => {}), "present 090 reward on terrain");
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Id) && !ui.IsOpen && stats.CurrentHealth == 10 && stats.MaxHealth == 10, "actual reward selected at 10/10");
            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(x => x.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var pos = ground - Vector3.right * 3.5f;
            pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
            var go = new GameObject("090 BCell");
            fixtures.Add(go);
            var enemy = go.AddComponent<EnemyController>();
            enemy.Configure(null, rule, pos, pos, new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0));
            enemy.SetAiSuppressed(true);
            enemy.Stats.SetBaseStat(CharacterStatType.AttackPower, 1);
            var targetPos=FieldMuzzle(owner);
            targetPos.x=ground.x+1.6f;targetPos.y=biome.GetGroundHeight(targetPos)+rule.heightOffset;
            var targetObject=new GameObject("090 target BCell");
            fixtures.Add(targetObject);
            var target=targetObject.AddComponent<EnemyController>();
            target.Configure(null,rule,targetPos,targetPos,new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
            target.SetAiSuppressed(true);target.Stats.SetBaseStat(CharacterStatType.MaxHealth,1000,true);
            var camera = DontStarveCamera.GetActiveCamera();
            DontStarveCamera.Instance.SnapToTarget();
            yield return new WaitForSeconds(.6f);
            string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");
            Directory.CreateDirectory(dir);
            Time.captureDeltaTime = 1f / 32;
            double start = Time.timeAsDouble;
            float oldFixed = Time.fixedDeltaTime;
            Time.fixedDeltaTime = 1f/32;
            var rng = UnityEngine.Random.state;
            void Record(CharacterStats _, CharacterHealthChangedEventArgs e)
            {
                if (e.CurrentValue < e.PreviousValue) r.hits.Add(Time.timeAsDouble - start);

            }
            stats.HealthChanged += Record;
            var prior=InputSystem.settings;
            var config=UnityEngine.Object.Instantiate(prior);
            config.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            config.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=config;
            var keyboard=InputSystem.AddDevice<Keyboard>("090 terrain input");
            var gate=new Gate();
            int[] schedule = { 32, 93, 310, 595 };
            int[] picks = { 0, 2, 1, 2 }; // The second native projectile lands during the first cooldown.
            int[] seeds = picks.Select(Seed).ToArray();
            int launched=0;
            float walkedFrom=0;
            double walkedAt=0;
            try
            {
                using(target.BindDamageGate(gate))
                {
                    gate.Callback = source =>
                    {
                        var hit=gate.Hits.Last();
                        r.outgoing.Add(hit.time-start);
                        r.damages.Add(hit.damage);
                    };
                    for(int i=0;i<785;i++)
                    {
                        if(launched<schedule.Length && i==schedule[launched])
                        {
                            Check(enemy.TryPerformAttack(10f),"BCell fires projectile " + launched);
                            launched++;
                        }
                        if(launched>r.hits.Count) UnityEngine.Random.InitState(seeds[launched-1]);
                        double moveAge=r.hits.Count==3?Time.timeAsDouble-start-r.hits[2]:-1;
                        KeyboardState keys;
                        if(moveAge>=.5 && moveAge<.9375) keys=new KeyboardState(Key.UpArrow);
                        else if(moveAge>=1.0625 && moveAge<1.5) keys=new KeyboardState(Key.DownArrow);
                        else
                        {
                            if(moveAge>=1.5 || r.hits.Count==4)owner.FaceDirection(PlayerController.Direction.Right);
                            keys=i%2==0?new KeyboardState(Key.W):new KeyboardState();
                        }
                        InputSystem.QueueStateEvent(keyboard,keys);
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        moveAge=r.hits.Count==3?Time.timeAsDouble-start-r.hits[2]:-1;
                        var rb=owner.GetComponent<Rigidbody>();
                        float z=rb!=null?rb.position.z:owner.transform.position.z;
                        if(moveAge>=.625 && moveAge<.70 && walkedAt==0){walkedFrom=z;walkedAt=Time.fixedTimeAsDouble;}
                        if(moveAge>=.84375 && moveAge<.90 && walkedAt>0 && r.measuredWalk==0)
                            r.measuredWalk=Mathf.Abs(z-walkedFrom)/(float)(Time.fixedTimeAsDouble-walkedAt);
                        if(i%2!=0)continue;
                        var row=inv.CaptureSavedItems().Single(x=>x.itemId==Id);
                        r.frames.Add(new Frame {time=Time.timeAsDouble-start,hp=(int)stats.CurrentHealth,
                            active=row.frenzyHormoneEffectRemaining,cooldown=row.frenzyHormoneCooldownRemaining,
                            stat=row.frenzyHormoneEffectRemaining>0?row.frenzyHormoneStat.ToString():"",
                            power=owner.Stats.AttackPower,move=owner.MoveSpeed,attackSpeed=owner.Stats.AttackSpeed,
                            interval=attack.ReadBasicAttackDisplay().RangedInterval,shots=gate.Hits.Count});
                        var texture=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(dir,(r.frames.Count-1).ToString("D3")+".jpg"),texture.EncodeToJPG(90));
                        UnityEngine.Object.Destroy(texture);
                    }
                }
            }
            finally
            {
                stats.HealthChanged-=Record; InputSystem.RemoveDevice(keyboard);
                InputSystem.settings=prior; UnityEngine.Object.Destroy(config);
                UnityEngine.Random.state=rng; Time.fixedDeltaTime=oldFixed;
            }
            Check(r.hits.Count==4,"four BCell projectiles caused real HP loss: " + string.Join(",",r.hits));
            for(int i=0;i<r.frames.Count;i++)
            {
                var frame=r.frames[i];
                int[] valid={0,2,3};
                int last=valid.Where(k=>r.hits[k]<=frame.time+1e-6).DefaultIfEmpty(-1).Last();
                double age=last<0?100:frame.time-r.hits[last];
                string stat=age>=3-1e-6?"":last==0?"AttackPower":last==2?"MoveSpeed":"AttackSpeed";
                Check(frame.stat==stat,"selected field stat at "+frame.time+" expected "+stat+" actual "+frame.stat);
                Near(Math.Max(0,3-age),frame.active,"field effect time",.002);
                Near(Math.Max(0,8-age),frame.cooldown,"field cooldown from accepted hit",.002);
                Near(stat=="AttackPower"?10.5:10,frame.power,"field attack",.001);
                Near(stat=="MoveSpeed"?11:10,frame.move,"field speed",.001);
                Near(stat=="AttackSpeed"?.625:.75,frame.interval,"field W interval",.001);
            }
            Check(r.damages.Any(x=>x==10.5f)&&r.damages.Any(x=>x==10),"native W projectiles admitted with both power levels");
            Near(11,r.measuredWalk,"distance walked per second during speed buff",.04);
            var quick=r.outgoing.Where(t=>t>=r.hits[3]+.5 && t<r.hits[3]+3).ToArray();
            Check(quick.Length>=3 && quick.Zip(quick.Skip(1),(a,b)=>b-a).All(x=>x>=.60&&x<=.70),"actual faster W hit cadence");
        }

        static int Seed(int wanted)
        {
            for(int seed=1;seed<10000;seed++)
            {
                UnityEngine.Random.InitState(seed);
                if(Enumerable.Range(0,4).All(_=>UnityEngine.Random.Range(0,3)==wanted))return seed;
            }
            throw new InvalidOperationException("no field seed");
        }
        private static void Near(double expected,double actual,string label,double tolerance) =>
            Check(Math.Abs(expected-actual)<tolerance,label);
    }
}
