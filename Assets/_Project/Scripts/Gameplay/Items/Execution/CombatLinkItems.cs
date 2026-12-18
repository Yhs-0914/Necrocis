using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Links = Necrocis.CombatLinkItemCatalog;

namespace Necrocis
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerItemManager), typeof(PlayerStats))]
    public sealed partial class CombatLinkItems : MonoBehaviour
    {
        private PlayerController player;
        private int activeItems;
        private uint skillLifetime;
        private PlayerItemManager inventory;
        private PlayerItemCombatEffects effects;
        private PlayerStats stats;
        private readonly double[] ready = new double[Links.Items.Count];
        private readonly double[] windows = new double[Links.Items.Count];
        private readonly int[] counts = new int[Links.Items.Count];
        private readonly uint[] generations = new uint[Links.Items.Count];
        private readonly List<DeferredHit> deferred = new List<DeferredHit>();
        private readonly List<OrbitShot> orbits = new List<OrbitShot>();
        private readonly Dictionary<long, Mark> pairedTargets = new Dictionary<long, Mark>();
        private Collider[] targets = new Collider[16];
        private readonly List<long> expiredMarks = new List<long>();
        private double nextMarkCleanup;
        private uint lifetime;
        private double Now => Time.timeAsDouble;
        private bool Alive => isActiveAndEnabled && player != null && !player.IsDead;
        private bool Has(int index) => inventory != null && inventory.ContainsItem(Links.Items[index].ItemId);
        private bool Ready(int index) => Has(index) && Now >= ready[index];
        private void Cooldown(int index, double seconds) => ready[index] = Now + seconds;
        private HealthEffectSource Source(int index) => effects.GetItemHealthEffectSource(Links.Items[index].ItemId, "hit");

        internal void CancelSkillCasts()
        {
            skillLifetime++;
            pairedTargets.Clear();
            windows[Links.ResidualMuscle] = 0;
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
            int index = Links.IndexOf(item.ItemId);
            if (index < 0) return;
            activeItems++;
            generations[index]++;
            counts[index] = 0;
            ready[index] = windows[index] = 0;
            if (index == Links.CompressedAlveolus) windows[index] = Now + 2.5;
        }

        private void Removed(PlayerItemManager sender, PlayerItemManager.AcquiredPlayerItem item)
        {
            int index = Links.IndexOf(item.ItemId);
            if (index < 0) return;
            generations[index]++;
            counts[index] = 0;
            windows[index] = ready[index] = 0;
            activeItems--;
            deferred.RemoveAll(hit => hit.Item == index);
            if (index == Links.OrbitVesicle) ClearOrbits();
            if (index == Links.PairedNerve) pairedTargets.Clear();
        }

        private void SceneChanged(Scene from, Scene to) => ClearTransient();

        private void ClearTransient()
        {
            lifetime++;
            deferred.Clear();
            pairedTargets.Clear();
            ClearOrbits();
        }

        internal void Capture(SavedItemStateData state)
        {
            int index = Links.IndexOf(state.itemId);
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
                int index = entry != null ? Links.IndexOf(entry.itemId) : -1;
                if (index < 0 || !Has(index)) continue;
                counts[index] = Mathf.Clamp(entry.linkItemCount, 0, index == Links.ManaReservoir ? 6 : 3);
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
            internal float RangeMultiplier { get; }

            internal BasicAttack(CombatLinkItems owner, bool ranged, Vector3 direction, LayerMask mask)
            {
                Owner = owner; Ranged = ranged; Direction = direction;
                Origin = owner.player.transform.position; Mask = mask; Lifetime = owner.lifetime;
                owned = (uint[])owner.generations.Clone();
                RangeMultiplier = 1f;
                if (!ranged && Has(Links.OpeningCartilage) && owner.Now < owner.windows[Links.OpeningCartilage] && owner.Ready(Links.OpeningCartilage))
                {
                    RangeMultiplier = 1.2f;
                    owner.windows[Links.OpeningCartilage] = 0;
                    owner.Cooldown(Links.OpeningCartilage, 2);
                }
            }

            internal bool Live => Owner != null && Owner.Alive && Owner.lifetime == Lifetime;
            internal bool Has(int index) => Live && Owner.Has(index) && Owner.generations[index] == owned[index];

            internal BasicAttackDamage ScaleHit(BasicAttackDamage damage, float traveled = 0f, bool firstProjectileHit = false)
            {
                if (!Live) return damage;
                if (Ranged && Has(Links.DistanceLens) && firstProjectileHit && traveled >= 4f) damage = damage.ScaleAuthored(1.18f);
                if (Has(Links.ReflexGanglion) && !reflexClaimed && Owner.Now < Owner.windows[Links.ReflexGanglion] && Owner.Ready(Links.ReflexGanglion))
                    damage = damage.ScaleAuthored(1.3f);
                return damage;
            }

            internal void OnHit(EnemyHitLife life, Vector3 position, DamageResult result, float resolved = 0f)
            {
                if (!Live || !result.IsUnblockedHit) return;
                if (!countClaimed)
                {
                    countClaimed = true;
                    if (Has(Links.ManaReservoir)) Owner.counts[Links.ManaReservoir] = Math.Min(6, Owner.counts[Links.ManaReservoir] + 1);
                }
                if (!reflexClaimed && Has(Links.ReflexGanglion) && Owner.Now < Owner.windows[Links.ReflexGanglion] && Owner.Ready(Links.ReflexGanglion))
                {
                    reflexClaimed = true;
                    Owner.windows[Links.ReflexGanglion] = 0;
                    Owner.Cooldown(Links.ReflexGanglion, 3);
                }
                if (Ranged && Has(Links.SutureStinger) && !sutureClaimed && Owner.Ready(Links.SutureStinger))
                {
                    sutureClaimed = true;
                    Owner.Cooldown(Links.SutureStinger, .8);
                    Owner.deferred.Add(new DeferredHit(Links.SutureStinger, life, Owner.Now + .4, resolved * .25f));
                }
                if (!Ranged && !residualClaimed && Has(Links.ResidualMuscle) && Owner.Now < Owner.windows[Links.ResidualMuscle])
                {
                    residualClaimed = true;
                    Owner.windows[Links.ResidualMuscle] = 0;
                    Owner.Blast(Links.ResidualMuscle, position, 1f, Owner.stats.AttackPower * .35f, Mask);
                }
            }

            internal void ReleaseWave(float baseDamage)
            {
                if (charged || !Live) return;
                charged = true;
                if (Has(Links.CompressedAlveolus) && Owner.Now >= Owner.windows[Links.CompressedAlveolus])
                    Owner.Arc(Links.CompressedAlveolus, Origin, Direction, 1.8f, 100f, baseDamage * .3f, Mask);
                if (Has(Links.CompressedAlveolus)) Owner.windows[Links.CompressedAlveolus] = Owner.Now + 2.5;
                if (Ranged)
                {
                    if (Has(Links.BurstValve) && Owner.Now < Owner.windows[Links.BurstValve] && Owner.Ready(Links.BurstValve))
                    {
                        Owner.windows[Links.BurstValve] = 0;
                        Owner.Cooldown(Links.BurstValve, 2);
                        Owner.Jet(Links.BurstValve, Origin, Direction, 2f, baseDamage * .35f, Mask);
                    }
                    if (Has(Links.OpeningCartilage)) Owner.windows[Links.OpeningCartilage] = Owner.Now + .9;
                    if (Has(Links.OrbitVesicle) && ++Owner.counts[Links.OrbitVesicle] == 4)
                    {
                        Owner.counts[Links.OrbitVesicle] = 0;
                        Owner.AddOrbit(this, baseDamage * .4f);
                    }
                }
                else if (Has(Links.BurstValve)) Owner.windows[Links.BurstValve] = Owner.Now + .9;
            }
        }

        internal BasicAttack BeginBasic(bool ranged, Vector3 direction, LayerMask mask)
            => activeItems > 0 && Alive ? new BasicAttack(this, ranged, direction, mask) : null;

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
            if (activeItems == 0) return;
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
                // Damage callbacks can remove the item and cancel other pending hits.
                if (i >= deferred.Count) continue;
                var hit = deferred[i];
                if (!Has(hit.Item) || !hit.Target.IsActiveCandidate || hit.Target.Enemy.IsDead) { deferred.RemoveAt(i); continue; }
                if (Now < hit.Due) continue;
                deferred.RemoveAt(i);
                var enemy = hit.Target.Enemy;
                enemy.TakeResolvedItemDamage(hit.Damage, Source(hit.Item));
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
