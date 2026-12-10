using System;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Necrocis;
using static NecrocisEditor.HubCombatFixture;
namespace NecrocisEditor
{
public static class UnstableCellInteractionChecks
{
    const string Id = "unstable_cell", Echo = "cell_proliferation", Split = "split_fragment", Beam = "beam_organ",
                 Void = "void_cell", Rear = "laryngeal_nerve";
    [Serializable]
    sealed class Report : HubItemReport
    {
        public float[] splitDamage, beam, echo, voidShot;
        public int beamPulses, boosted, regular, heldPulses, heldBoosted, classArrows;
        public float parentDamage, front, rear;
        public float firstBeamFront, firstBeamRear;
    }
    public static void Run()
    {
        var r = new Report();
        HubItemPlayMode.Run("unstableCellInteractions", r, p => Cases(p, r));
    }
    static void Fire() => Call(attack, "RangedAttack");
    static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
    static float Speed(Projectile p) => Get<float>(p, "currentSpeed") / Get<float>(p, "speed");
    static float Damage(Projectile p) => Get<float>(p, "damage");
    static float Impact(Projectile p, EnemyController e)
    {
        var g = new Gate();
        using (e.BindDamageGate(g)) Hit(p, e);
        return g.Hits.Single().damage;
    }
    static void Lock(float lo, float hi)
    {
        Set(effects, "unstableCellMinProjectileSpeedMultiplier", lo);
        Set(effects, "unstableCellMaxProjectileSpeedMultiplier", hi);
    }
    static IEnumerator Sustained(PlayerController owner, Report r)
    {
        Reset(Id, Beam, "double_core", Rear);
        owner.FaceDirection(PlayerController.Direction.Up);
        var front = Enemy(owner.transform.position + Vector3.forward * 2);
        var back = Enemy(owner.transform.position + Vector3.back * 2);
        front.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
        back.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
        var gf = new Gate();
        var gb = new Gate();
        var original = InputSystem.settings;
        var settings = UnityEngine.Object.Instantiate(original);
        settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode =
            InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings = settings;
        var board = InputSystem.AddDevice<Keyboard>("086 held W");
        try
        {
            Call(attack, "StopSustainedBeam", false);
            Set(attack, "lastAttackTime", double.NegativeInfinity);
            Set(attack, "lastBasicAttackEventTime", double.NegativeInfinity);
            Set(attack, "sustainedNeedsRelease", false);
            UnityEngine.Random.InitState(86055);
            using (front.BindDamageGate(gf)) using (back.BindDamageGate(gb))
            {
                InputSystem.QueueStateEvent(board, new KeyboardState(Key.W));
                yield return new WaitForSeconds(5f);
                InputSystem.QueueStateEvent(board, new KeyboardState());
                yield return null;
            }
            var pulses = gf.Hits.GroupBy(h => h.time).ToArray();
            r.heldPulses = pulses.Length;
            Check(pulses.Length > 10, "held W native channel produces repeated pulses");
            foreach (var pulse in pulses)
            {
                var lines = pulse.ToArray();
                Check(lines.Length == 2, "two front lines per native pulse");
                Equal(lines[0].damage, lines[1].damage, "same 086 outcome for concurrent lines");
                var rear = gb.Hits.Single(h => h.time == pulse.Key);
                Equal(r.firstBeamRear / r.firstBeamFront, rear.damage / lines[0].damage,
                      "front and rear share pulse roll");
                if (lines[0].damage > 1.8f)
                    r.heldBoosted++;
            }
            Check(r.heldBoosted > 0 && r.heldBoosted < r.heldPulses, "both results during one hold");
        }
        finally
        {
            Call(attack, "StopSustainedBeam", false);
            InputSystem.RemoveDevice(board);
            InputSystem.settings = original;
            UnityEngine.Object.Destroy(settings);
        }
    }
    static IEnumerator SkillArrows(PlayerController owner, Report r)
    {
        var skills = owner.GetComponent<PlayerClassSkillController>();
        HeartSniperItemChecks.ConfigureSkill(skills, "archerSkill2", "aimDuration", 0f);
        foreach (var key in new[] { "E", "R" })
        {
            float baseSpeed = 0, baseHit = 0;
            foreach (bool has in new[] { false, true })
            {
                Reset(has ? new[] { Id } : Array.Empty<string>());
                owner.FaceDirection(PlayerController.Direction.Up);
                var target = Enemy(owner.transform.position + Vector3.forward * 2);
                foreach (var alive in UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None))
                    alive.gameObject.SetActive(false);
                Lock(.65f, .65f);
                if (key == "E")
                    Call(skills, "ExecuteArcherSkill1FanShot");
                else
                    skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteArcherSkill2"));
                SkillProjectile arrow = null;
                double until = Time.timeAsDouble + 3;
                while (arrow == null && Time.timeAsDouble < until)
                {
                    arrow = UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None)
                                .FirstOrDefault();
                    if (arrow == null)
                        yield return null;
                }
                Check(arrow != null, "actual archer " + key + " projectile present");
                var g = new Gate();
                float speed = Get<float>(arrow, "speed");
                using (target.BindDamageGate(g))
                {
                    arrow.transform.position = target.transform.position;
                    Physics.SyncTransforms();
                    Call(arrow, "TryApplyHit", target.GetComponent<Collider>());
                }
                Check(g.Hits.Count == 1, "archer " + key + " impact");
                float hit = g.Hits[0].damage;
                if (!has)
                {
                    baseSpeed = speed;
                    baseHit = hit;
                }
                else
                {
                    Equal(baseSpeed, speed, "086 leaves archer " + key + " speed");
                    Equal(baseHit, hit, "086 leaves archer " + key + " damage");
                    r.classArrows++;
                }
                foreach (var alive in UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None))
                    alive.gameObject.SetActive(false);
            }
        }
    }
    static IEnumerator ReservedSlot(Report r)
    {
        Reset(Id, Echo);
        Lock(.65f, .65f);
        Set(effects, "cellProliferationChance", 1f);
        Fire();
        foreach (var p in Shots())
            p.gameObject.SetActive(false);
        yield return new WaitForSeconds(.1f);
        Check(!Shots().Any(), "delayed round pending at save");
        Check(SaveService.TrySaveActiveRun(out var why), "save pending 050 " + why);
        SaveService.UseStorageRootForTests(r.saveRoot);
        Check(SaveService.TryContinue(GameDifficulty.Normal, out why) &&
                  SaveService.TryRestorePendingSession(out _, out why),
              "load before delayed 050 " + why);
        yield return new WaitForSeconds(.55f);
        Check(!Shots().Any(), "loading the slot cancels the prior pending volley");
        var victim = Enemy(player.transform.position + Vector3.right * 3);
        Lock(.65f, .65f);
        Fire();
        var original = Shots().Single();
        var dmg = Damage(original);
        Impact(original, victim);
        Check(inv.RemoveItem(Id), "remove 086 after reservation");
        yield return new WaitForSeconds(.55f);
        var copy = Shots().Single();
        Equal(1, Speed(copy), "delayed normal checks ownership at its own launch");
        Equal(dmg / 1.3f * .7f, Damage(copy), "delayed normal uses unboosted 70 percent after 086 removal");
    }
    static IEnumerator Cases(PlayerController owner, Report r)
    {
        Begin(owner);
        Reset();
        var here = owner.transform.position;
        owner.FaceDirection(PlayerController.Direction.Up);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
        Time.captureDeltaTime = .025f;
        var rand = UnityEngine.Random.state;
        float repeat = Get<float>(effects, "cellProliferationChance"), vChance = Get<float>(effects, "voidCellChance");
        try
        {
            Reset(Id, Split);
            Lock(.65f, .65f);
            var target = Enemy(here + Vector3.forward * 2);
            Fire();
            r.parentDamage = Impact(Shots().Single(), target);
            Equal(13, r.parentDamage, "slow original W");
            var children = Shots();
            Check(children.Length == 2, "two split children from slow W");
            r.splitDamage = children.Select(Damage).ToArray();
            foreach (var x in children)
            {
                Equal(1, Speed(x), "split child baseline speed");
                Equal(2.6f, Impact(x, target), "split child inherits slow parent times 20 percent once");
            }
            Reset(Id, Void);
            Set(effects, "voidCellChance", 1f);
            target = Enemy(here + Vector3.right * 3);
            Physics.SyncTransforms();
            Fire();
            var shots = Shots();
            var child =
                shots.Single(p => Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.VoidCellChild);
            r.voidShot = new[] { Speed(child), Damage(child) };
            Equal(1, Speed(child), "void uses base speed");
            Equal(7, Damage(child), "void uses original attack at 70 percent");
            Reset(Id, Rear);
            Lock(.65f, .65f);
            Fire();
            var pair = Shots();
            Check(pair.Length == 2, "front and rear W");
            r.front = Damage(pair.Single(x => !Get<HealthEffectSource>(x, "damageSource").EffectId.Contains(Rear)));
            r.rear = Damage(pair.Single(x => Get<HealthEffectSource>(x, "damageSource").EffectId.Contains(Rear)));
            Check(pair.All(p => Math.Abs(Speed(p) - .65f) < .0001), "rear also rolls at launch");
            Reset(Id, Echo);
            Set(effects, "cellProliferationChance", 1f);
            Lock(.65f, .65f);
            Fire();
            var original = Shots().Single();
            Equal(13, Damage(original), "slow outgoing W");
            original.gameObject.SetActive(false);
            Lock(1.4f, 1.4f);
            yield return new WaitForSeconds(.56f);
            var delayed = Shots().Single();
            r.echo = new[] { Speed(delayed), Damage(delayed) };
            Equal(1.4f, Speed(delayed), "delayed normal uses new launch speed");
            Equal(7, Damage(delayed), "its fast 70 percent shot has no slow bonus");
            Reset(Id, Beam, Echo);
            Lock(.65f, .65f);
            target = Enemy(here + Vector3.forward * 2);
            var g = new Gate();
            using (target.BindDamageGate(g))
            {
                Fire();
                Lock(1.4f, 1.4f);
                yield return new WaitForSeconds(.56f);
            }
            r.beam = g.Hits.Select(h => h.damage).ToArray();
            Check(r.beam.Length == 2, "one direct and one 050 beam");
            Equal(3.25f, r.beam[0], "slow beam roll");
            Equal(2.275f, r.beam[1], "echo beam keeps parent roll");
            Reset(Id, Beam, "double_core", Rear);
            Lock(.5f, 1.5f);
            var front = Enemy(here + Vector3.forward * 2);
            var back = Enemy(here + Vector3.back * 2);
            front.Stats.SetBaseStat(CharacterStatType.MaxHealth, 10000, true);
            back.Stats.SetBaseStat(CharacterStatType.MaxHealth, 10000, true);
            UnityEngine.Random.InitState(86050);
            for (int i = 0; i < 40; i++)
            {
                var gf = new Gate();
                var gb = new Gate();
                using (front.BindDamageGate(gf)) using (back.BindDamageGate(gb)) Fire();
                Check(gf.Hits.Count == 2 && gb.Hits.Count == 1, "two fronts one rear");
                var a = gf.Hits[0].damage;
                Equal(a, gf.Hits[1].damage, "single roll shared by two front lines");
                if (i == 0)
                {
                    r.firstBeamFront = a;
                    r.firstBeamRear = gb.Hits[0].damage;
                }
                Equal(r.firstBeamRear / r.firstBeamFront, gb.Hits[0].damage / a, "rear shares whole volley roll");
                r.beamPulses++;
                if (a > 1.8f)
                    r.boosted++;
                else
                    r.regular++;
            }
            Check(r.boosted > 0 && r.regular > 0, "observed both ordinary and boosted beam volleys");
            var hold = Sustained(owner, r);
            while (hold.MoveNext())
                yield return hold.Current;
            var arrows = SkillArrows(owner, r);
            while (arrows.MoveNext())
                yield return arrows.Current;
            var pending = ReservedSlot(r);
            while (pending.MoveNext())
                yield return pending.Current;
        }
        finally
        {
            UnityEngine.Random.state = rand;
            Lock(.5f, 1.5f);
            Set(effects, "cellProliferationChance", repeat);
            Set(effects, "voidCellChance", vChance);
        }
    }
}
}
