using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerItemManager), typeof(PlayerStats))]
    public sealed partial class CombatLinkItems : MonoBehaviour
    {
        private PlayerController player;
        private uint skillLifetime;
        private PlayerItemManager inventory;
        private PlayerItemCombatEffects effects;
        private PlayerStats stats;
        // A launch captures the acquisition serial, never the catalog's display order.
        // Reacquiring the same ID cannot attach its new state to an old projectile.
        private sealed class ItemState
        {
            internal ulong Acquired;
            internal double ReadyAt, WindowUntil;
            internal int Count;
            internal LinkAttackKind LastAttack;
        }

        private readonly Dictionary<string, ItemState> states = new(StringComparer.OrdinalIgnoreCase);
        private ulong acquisitionSerial;
        private readonly List<DeferredHit> deferred = new List<DeferredHit>();
        private readonly List<OrbitShot> orbits = new List<OrbitShot>();
        private readonly Dictionary<long, Mark> pairedTargets = new Dictionary<long, Mark>();
        private Collider[] targets = new Collider[16];
        private readonly List<long> expiredMarks = new List<long>();

        private uint lifetime;
        private double Now => Time.timeAsDouble;
        private bool Alive => isActiveAndEnabled && player != null && !player.IsDead;
        private bool Has(string id, ulong acquiredBy = ulong.MaxValue) =>
            states.TryGetValue(id, out var state) && state.Acquired <= acquiredBy && inventory.ContainsItem(id);
        private bool Ready(string id) => Has(id) && Now >= states[id].ReadyAt;
        private void Cooldown(string id, double seconds) => states[id].ReadyAt = Now + seconds;
        private HealthEffectSource Source(string id) => effects.GetItemHealthEffectSource(id, "hit");

        internal void CancelSkillCasts()
        {
            skillLifetime++;
            ClearMarks();
            CancelReturn();
            ClearReflex();
        }

        private void Awake()
        {
            player = GetComponent<PlayerController>();
            stats = GetComponent<PlayerStats>();
            inventory = GetComponent<PlayerItemManager>();
            effects = GetComponent<PlayerItemCombatEffects>();
        }

        private void OnEnable()
        {
            inventory.ItemAcquired += Acquired;
            inventory.ItemRemoved += Removed;
            SetValve(Has(PlayerItemIds.MedullaValveId));
            SceneManager.activeSceneChanged += SceneChanged;
        }

        private void OnDisable()
        {
            inventory.ItemAcquired -= Acquired;
            inventory.ItemRemoved -= Removed;
            SetValve(false);
            SceneManager.activeSceneChanged -= SceneChanged;
            ClearTransient();
        }

        private void Acquired(PlayerItemManager sender, PlayerItemManager.AcquiredPlayerItem item)
        {
            if (!PlayerItemIds.IsCombatLink(item.ItemId)) return;
            if (item.ItemId == PlayerItemIds.MedullaValveId) SetValve(true);
            states[item.ItemId] = new ItemState
            {
                Acquired = ++acquisitionSerial,
                WindowUntil = item.ItemId == PlayerItemIds.CompressedAlveolusId ? Now + CompressionTime : 0
            };
        }

        private void Removed(PlayerItemManager sender, PlayerItemManager.AcquiredPlayerItem item)
        {
            if (!states.Remove(item.ItemId)) return;
            if (item.ItemId == PlayerItemIds.MedullaValveId) SetValve(false);
            if (item.ItemId == PlayerItemIds.ResidualMuscleId) CancelReturn();
            if (item.ItemId == PlayerItemIds.ReflexGanglionId) ClearReflex();
            if (item.ItemId == PlayerItemIds.SutureStingerId) ClearSutures();
            if (item.ItemId == PlayerItemIds.OrbitVesicleId) ClearOrbits();
            if (item.ItemId == PlayerItemIds.PairedNerveId) ClearMarks();
        }

        private void SceneChanged(Scene from, Scene to) => ClearTransient();

        private void ClearTransient()
        {
            lifetime++;
            CancelReturn();
            ClearReflex();
            ClearSutures();
            ClearMarks();
            ClearOrbits();
        }

        internal void Capture(SavedItemStateData entry)
        {
            if (!states.TryGetValue(entry.itemId, out var state)) return;
            if (entry.itemId == PlayerItemIds.ResidualMuscleId || entry.itemId == PlayerItemIds.MedullaValveId) return;
            entry.linkItemCount = state.Count;
            entry.linkItemCooldownRemaining = Math.Max(0, state.ReadyAt - Now);
            entry.linkItemWindowRemaining = Math.Max(0, state.WindowUntil - Now);
            if (entry.itemId == PlayerItemIds.CrossValveId && entry.linkItemWindowRemaining > 0)
                entry.linkItemLastAttack = state.LastAttack;
        }

        internal void Restore(IReadOnlyList<SavedItemStateData> saved)
        {
            ClearTransient();
            if (saved == null) return;
            foreach (var entry in saved)
            {
                if (entry?.itemId == null || !states.TryGetValue(entry.itemId, out var state)) continue;
                // Neither the old Q shockwave nor the old E-kill timer can restore a new ability.
                if (entry.itemId == PlayerItemIds.ResidualMuscleId || entry.itemId == PlayerItemIds.MedullaValveId) continue;
                if (entry.itemId == PlayerItemIds.ReflexGanglionId)
                {
                    state.ReadyAt = Now + Math.Max(0, Math.Min(3, entry.linkItemCooldownRemaining));
                    if (Ready(entry.itemId)) state.WindowUntil = Now + Math.Max(0, Math.Min(3, entry.linkItemWindowRemaining));
                    continue;
                }
                int maxCount = entry.itemId == PlayerItemIds.ManaReservoirId ? 6 : entry.itemId == PlayerItemIds.OrbitVesicleId ? 3 : 0;
                state.Count = Mathf.Clamp(entry.linkItemCount, 0, maxCount);
                double maxCooldown = entry.itemId switch
                {
                    PlayerItemIds.SutureStingerId => SutureCooldown,
                    PlayerItemIds.ResonantBoneId => ResonanceCooldown,
                    PlayerItemIds.PairedNerveId => PairCooldown,
                    _ => 0
                };
                state.ReadyAt = Now + Math.Max(0, Math.Min(maxCooldown, entry.linkItemCooldownRemaining));
                state.WindowUntil = Now + Math.Max(0, Math.Min(entry.itemId == PlayerItemIds.CompressedAlveolusId
                    ? CompressionTime : CrossValveWindow, entry.linkItemWindowRemaining));
                if (entry.itemId == PlayerItemIds.CrossValveId)
                {
                    state.LastAttack = entry.linkItemLastAttack;
                }
            }
        }

        private const double CrossValveWindow = 1.5;
        private const double CompressionTime = 2;
        private const double SutureCooldown = 1.2;
        private const double ResonanceCooldown = 4;
        private const double PairCooldown = 8;
        internal int ManaCharges => Alive && states.TryGetValue(PlayerItemIds.ManaReservoirId, out var mana)
            ? mana.Count : -1;

        private bool StartCrossValveAttack(bool ranged, double time)
        {
            if (!states.TryGetValue(PlayerItemIds.CrossValveId, out var state)) return false;
            var next = ranged ? LinkAttackKind.Ranged : LinkAttackKind.Melee;
            bool alternate = state.LastAttack != LinkAttackKind.None && state.LastAttack != next
                && time <= state.WindowUntil;
            state.LastAttack = next;
            state.WindowUntil = time + CrossValveWindow;
            return alternate;
        }

        // 096 measures the target at impact against the original caster, even after a dash.
        private static float DistanceBonus(Vector3 origin, Vector3 target)
        {
            float distance = FlatDistance(origin, target);
            return distance >= 5f ? 1.20f : distance >= 3f ? 1.10f : 1f;
        }

        internal sealed class BasicAttack
        {
            internal readonly CombatLinkItems Owner;
            internal readonly bool Ranged;
            internal readonly Vector3 Origin, Direction;
            internal readonly LayerMask Mask;
            internal readonly uint Lifetime;
            private readonly ulong acquiredBy;
            private readonly bool crossAttack;
            private bool charged, sutureClaimed, countClaimed, boostedByReflex;
            internal bool CrossBoost => crossAttack && Has(PlayerItemIds.CrossValveId);
            internal bool LensTrail(Vector3 at) => Has(PlayerItemIds.DistanceLensId) && FlatDistance(Origin, at) >= 3f;
            internal float SpeedMultiplier => Ranged && crossAttack ? 1.30f : 1f;
            internal float MeleeRange(float current) => crossAttack ? Mathf.Min(2f, current * 1.35f) : current;

            internal BasicAttack(CombatLinkItems owner, bool ranged, Vector3 direction, LayerMask mask, double time)
            {
                Owner = owner; Ranged = ranged; Direction = direction;
                Origin = owner.player.transform.position; Mask = mask; Lifetime = owner.lifetime;
                acquiredBy = owner.acquisitionSerial;
                crossAttack = owner.StartCrossValveAttack(ranged, time);
                // Bind the charge to the accepted attack, even if every target is missed.
                boostedByReflex = owner.ConsumeReflex(time);
            }

            internal bool Live => Owner != null && Owner.Alive && Owner.lifetime == Lifetime;
            internal bool Has(string id) => Live && Owner.Has(id, acquiredBy);

            internal void EndBeamPulse() => boostedByReflex = false;

            internal BasicAttackDamage ScaleHit(BasicAttackDamage damage, EnemyController enemy)
            {
                if (!Live) return damage;
                if (Ranged && Has(PlayerItemIds.DistanceLensId))
                    damage = damage.ScaleAuthored(DistanceBonus(Origin, enemy.transform.position));
                if (crossAttack && Has(PlayerItemIds.CrossValveId)) damage = damage.ScaleAuthored(Ranged ? 1.25f : 1.15f);
                if (boostedByReflex && Has(PlayerItemIds.ReflexGanglionId))
                    damage = damage.ScaleAuthored(1.4f);
                return damage;
            }

            internal void OnHit(EnemyHitLife life, Vector3 position, DamageResult result, float resolved = 0f)
            {
                if (!Live || !result.IsUnblockedHit) return;
                if (!countClaimed)
                {
                    countClaimed = true;
                    if (Has(PlayerItemIds.ManaReservoirId)) Owner.states[PlayerItemIds.ManaReservoirId].Count = Math.Min(6, Owner.states[PlayerItemIds.ManaReservoirId].Count + 1);
                }
                if (Ranged && Has(PlayerItemIds.SutureStingerId) && !sutureClaimed && Owner.Ready(PlayerItemIds.SutureStingerId))
                {
                    sutureClaimed = true;
                    Owner.Cooldown(PlayerItemIds.SutureStingerId, SutureCooldown);
                    if (life.IsActiveCandidate && !life.Enemy.IsDead)
                        Owner.AttachSuture(life, Mathf.Max(1f, resolved * .35f));
                }
            }

            internal void ReleaseWave()
            {
                if (charged || !Live) return;
                charged = true;
                float power = Owner.stats.AttackPower;
                if (Has(PlayerItemIds.CompressedAlveolusId))
                {
                    var state = Owner.states[PlayerItemIds.CompressedAlveolusId];
                    bool release = Owner.Now >= state.WindowUntil;
                    state.WindowUntil = Owner.Now + CompressionTime;
                    if (release) Owner.Arc(PlayerItemIds.CompressedAlveolusId, Origin, Direction, 2.4f, 120f, Mathf.Max(1f, power * .6f), Mask, 5);
                }
                if (Ranged && Has(PlayerItemIds.OrbitVesicleId) && ++Owner.states[PlayerItemIds.OrbitVesicleId].Count == 4)
                {
                    Owner.states[PlayerItemIds.OrbitVesicleId].Count = 0;
                    Owner.AddOrbit(this, power);
                }
            }
        }

        internal BasicAttack BeginBasic(bool ranged, Vector3 direction, LayerMask mask, double attackTime)
            => states.Count > 0 && Alive ? new BasicAttack(this, ranged, direction, mask, attackTime) : null;

        private void Update()
        {
            if (states.Count == 0) return;
            if (!Alive) { ClearTransient(); return; }
            TickSkillLinks();
            TickMarks();
            TickSutures();
            TickOrbits();
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
