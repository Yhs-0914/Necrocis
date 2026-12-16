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
        private PlayerItemManager inventory;
        private PlayerItemCombatEffects effects;
        private PlayerStats stats;
        private readonly double[] ready = new double[20];
        private readonly double[] windows = new double[20];
        private readonly int[] counts = new int[20];
        private readonly uint[] generations = new uint[20];
        private readonly List<DeferredHit> deferred = new List<DeferredHit>();
        private readonly List<OrbitShot> orbits = new List<OrbitShot>();
        private readonly Dictionary<long, Mark> pairedTargets = new Dictionary<long, Mark>();
        private Collider[] targets = new Collider[16];
        private readonly List<long> expiredMarks = new List<long>();
        private double nextMarkCleanup;
        private uint lifetime;
        private double Now => Time.timeAsDouble;
        private bool Alive => isActiveAndEnabled && player != null && !player.IsDead;
        private bool Has(int index) => inventory != null && inventory.ContainsItem(CombatLinkItemCatalog.Items[index].ItemId);
        private bool Ready(int index) => Has(index) && Now >= ready[index];
        private void Cooldown(int index, double seconds) => ready[index] = Now + seconds;
        private HealthEffectSource Source(int index) => effects.GetItemHealthEffectSource(CombatLinkItemCatalog.Items[index].ItemId, "hit");

        internal static void Ensure(GameObject owner)
        {
            if (!owner.TryGetComponent<CombatLinkItems>(out _)) owner.AddComponent<CombatLinkItems>();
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
            SceneManager.activeSceneChanged += SceneChanged;
        }

        private void OnDisable()
        {
            inventory.ItemAcquired -= Acquired;
            inventory.ItemRemoved -= Removed;
            SceneManager.activeSceneChanged -= SceneChanged;
            ClearTransient();
        }

        private void Acquired(PlayerItemManager sender, PlayerItemManager.AcquiredPlayerItem item)
        {
            int index = CombatLinkItemCatalog.IndexOf(item.ItemId);
            if (index < 0) return;
            generations[index]++;
            counts[index] = 0;
            ready[index] = windows[index] = 0;
            if (index == 1) windows[index] = Now + 2.5;
        }

        private void Removed(PlayerItemManager sender, PlayerItemManager.AcquiredPlayerItem item)
        {
            int index = CombatLinkItemCatalog.IndexOf(item.ItemId);
            if (index < 0) return;
            generations[index]++;
            counts[index] = 0;
            windows[index] = ready[index] = 0;
            deferred.RemoveAll(hit => hit.Item == index);
            CancelItemMotion(index);
            if (index == 3) ClearOrbits();
            if (index == 17) pairedTargets.Clear();
        }

        internal void OnCombatDamageTaken()
        {
            if (Alive && Ready(18)) windows[18] = Now + 4;
        }

        private void SceneChanged(Scene from, Scene to)
        {

            ClearTransient();
        }

        private void ClearTransient()
        {
            lifetime++;
            deferred.Clear();
            CancelItemMotion();
            pairedTargets.Clear();
            ClearOrbits();
        }

        internal void Capture(SavedItemStateData state)
        {
            int index = CombatLinkItemCatalog.IndexOf(state.itemId);
            if (index < 0) return;
            state.linkItemCount = counts[index];
            state.linkItemCooldownRemaining = Math.Max(0, ready[index] - Now);
            state.linkItemWindowRemaining = Math.Max(0, windows[index] - Now);
        }

        internal void Restore(IReadOnlyList<SavedItemStateData> saved)
        {
            ClearTransient();
            Array.Clear(counts, 0, counts.Length);
            Array.Clear(ready, 0, ready.Length);
            Array.Clear(windows, 0, windows.Length);
            if (saved == null) return;
            foreach (var entry in saved)
            {
                int index = entry != null ? CombatLinkItemCatalog.IndexOf(entry.itemId) : -1;
                if (index < 0 || !Has(index)) continue;
                counts[index] = Mathf.Clamp(entry.linkItemCount, 0, index == 12 ? 6 : 3);
                ready[index] = Now + Math.Max(0, Math.Min(30, entry.linkItemCooldownRemaining));
                windows[index] = Now + Math.Max(0, Math.Min(5, entry.linkItemWindowRemaining));
            }
        }

        internal sealed class BasicAttack
        {
            internal readonly CombatLinkItems Owner;
            internal readonly bool Ranged;
            internal readonly Vector3 Origin, Direction;
            internal readonly LayerMask Mask;
            internal readonly uint Lifetime;
            private readonly uint[] owned;
            private bool charged, sutureClaimed, countClaimed, reflexClaimed, residualClaimed;
            private List<(EnemyHitLife Life, float Distance, long Identity)> pushCandidates;
            internal float RangeMultiplier { get; }

            internal BasicAttack(CombatLinkItems owner, bool ranged, Vector3 direction, LayerMask mask)
            {
                Owner = owner; Ranged = ranged; Direction = direction;
                Origin = owner.player.transform.position; Mask = mask; Lifetime = owner.lifetime;
                owned = (uint[])owner.generations.Clone();
                RangeMultiplier = 1f;
                if (!ranged && Has(9) && owner.Now < owner.windows[9] && owner.Ready(9))
                {
                    RangeMultiplier = 1.2f;
                    owner.windows[9] = 0;
                    owner.Cooldown(9, 2);
                }
            }

            internal bool Live => Owner != null && Owner.Alive && Owner.lifetime == Lifetime;
            internal bool Has(int index) => Live && Owner.Has(index) && Owner.generations[index] == owned[index];

            internal float ScaleHit(float damage, EnemyController enemy, float traveled = 0f, bool firstProjectileHit = false)
            {
                if (!Live) return damage;
                if (Ranged && Has(5) && firstProjectileHit && traveled >= 4f) damage *= 1.18f;
                if (Has(10) && !reflexClaimed && Owner.Now < Owner.windows[10] && Owner.Ready(10))
                    damage *= 1.3f;
                return damage;
            }

            internal void OnHit(EnemyHitLife life, Vector3 position, DamageResult result, float resolved = 0f)
            {
                if (!Live || !result.IsUnblockedHit) return;
                if (!countClaimed)
                {
                    countClaimed = true;
                    if (Has(12)) Owner.counts[12] = Math.Min(6, Owner.counts[12] + 1);
                }
                if (!reflexClaimed && Has(10) && Owner.Now < Owner.windows[10] && Owner.Ready(10))
                {
                    reflexClaimed = true;
                    Owner.windows[10] = 0;
                    Owner.Cooldown(10, 3);
                    Owner.Pulse(position, .5f, new Color(.6f, .85f, 1f, .65f));
                }
                if (Ranged && Has(2) && !sutureClaimed && Owner.Ready(2))
                {
                    sutureClaimed = true;
                    Owner.Cooldown(2, .8);
                    Owner.deferred.Add(new DeferredHit(2, life, Owner.Now + .4, resolved * .25f));
                    Owner.Pulse(position, .35f, new Color(1f, .65f, .3f, .7f), .4f);
                }
                if (!Ranged && life.IsActiveCandidate && !life.Enemy.IsDead && !life.Enemy.IsBossEncounter && !life.Enemy.IsElite)
                {
                    float distance = FlatDistance(Origin, position);
                    if (Has(6) && Owner.Ready(6) && distance <= .9f)
                    {
                        pushCandidates ??= new List<(EnemyHitLife, float, long)>(2);
                        pushCandidates.Add((life, distance, EnemyHitLife.Identity(life.Enemy)));
                    }
                    if (Has(7) && Owner.Ready(7) && distance >= 1.2f)
                    {
                        Owner.Cooldown(7, 2);
                        Owner.Displace(life.Enemy, Origin - position, .4f, true);
                    }
                }
                if (!Ranged && !residualClaimed && Has(15) && Owner.Now < Owner.windows[15])
                {
                    residualClaimed = true;
                    Owner.windows[15] = 0;
                    Owner.Blast(15, position, 1f, Owner.stats.AttackPower * .35f, Mask);
                }
            }

            internal void FinishMelee()
            {
                if (pushCandidates == null || !Has(6) || !Owner.Ready(6)) return;
                EnemyController nearest = null;
                float nearestDistance = float.PositiveInfinity;
                long nearestIdentity = long.MaxValue;
                // A later hit or secondary effect can retire a target before this volley ends.
                foreach (var candidate in pushCandidates)
                {
                    var life = candidate.Life;
                    if (!life.IsActiveCandidate || life.Enemy.IsDead || life.Enemy.IsPatternPositionLocked) continue;
                    if (candidate.Distance > nearestDistance
                        || (candidate.Distance == nearestDistance && candidate.Identity >= nearestIdentity)) continue;
                    nearest = life.Enemy;
                    nearestDistance = candidate.Distance;
                    nearestIdentity = candidate.Identity;
                }
                pushCandidates.Clear();
                if (nearest == null) return;
                Owner.Cooldown(6, 1.8);
                Owner.Displace(nearest, Direction, .6f, false);
            }

            internal void ReleaseWave(float baseDamage)
            {
                if (charged || !Live) return;
                charged = true;
                if (Has(1) && Owner.Now >= Owner.windows[1])
                    Owner.Arc(1, Origin, Direction, 1.8f, 100f, baseDamage * .3f, Mask);
                if (Has(1)) Owner.windows[1] = Owner.Now + 2.5;
                if (Ranged)
                {
                    if (Has(8) && Owner.Now < Owner.windows[8] && Owner.Ready(8))
                    {
                        Owner.windows[8] = 0;
                        Owner.Cooldown(8, 2);
                        Owner.Jet(8, Origin, Direction, 2f, baseDamage * .35f, Mask);
                    }
                    if (Has(9)) Owner.windows[9] = Owner.Now + .9;
                    if (Has(3) && ++Owner.counts[3] == 4)
                    {
                        Owner.counts[3] = 0;
                        Owner.AddOrbit(this, baseDamage * .4f);
                    }
                }
                else if (Has(8)) Owner.windows[8] = Owner.Now + .9;
            }
        }

        internal BasicAttack BeginBasic(bool ranged, Vector3 direction, LayerMask mask)
            => Alive ? new BasicAttack(this, ranged, direction, mask) : null;

        private readonly struct DeferredHit
        {
            internal readonly int Item;
            internal readonly EnemyHitLife Target;
            internal readonly double Due;
            internal readonly float Damage;
            internal DeferredHit(int item, EnemyHitLife target, double due, float damage)
            { Item = item; Target = target; Due = due; Damage = damage; }
        }

        private readonly struct Mark
        {
            internal readonly EnemyHitLife Target;
            internal readonly double Until;
            internal Mark(EnemyHitLife target, double until) { Target = target; Until = until; }
        }

        private void Update()
        {
            if (!Alive) { ClearTransient(); return; }
            if (Now >= nextMarkCleanup && pairedTargets.Count > 0)
            {
                nextMarkCleanup = Now + .5;
                expiredMarks.Clear();
                foreach (var mark in pairedTargets)
                    if (!mark.Value.Target.IsActiveCandidate || mark.Value.Target.Enemy.IsDead || Now >= mark.Value.Until) expiredMarks.Add(mark.Key);
                foreach (long id in expiredMarks) pairedTargets.Remove(id);
            }
            for (int i = deferred.Count - 1; i >= 0; i--)
            {
                var hit = deferred[i];
                if (!Has(hit.Item) || !hit.Target.IsActiveCandidate || hit.Target.Enemy.IsDead) { deferred.RemoveAt(i); continue; }
                if (Now < hit.Due) continue;
                deferred.RemoveAt(i);
                var enemy = hit.Target.Enemy;
                Vector3 impact = enemy.transform.position + Vector3.up * .8f;
                if (enemy.TakeResolvedItemDamage(hit.Damage, Source(hit.Item)).IsUnblockedHit)
                    CombatLinkVisuals.Impact(impact);
            }
            TickOrbits();
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
