using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public partial class PlayerItemCombatEffects
    {
        private readonly Dictionary<string, uint> itemHealthGenerations = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, HealthEffectSource>> itemHealthSources
            = new Dictionary<string, Dictionary<string, HealthEffectSource>>(StringComparer.OrdinalIgnoreCase);

        public HealthEffectSource GetItemHealthEffectSource(string itemId, string effectId)
        {
            HealthEffectSource source = BuildItemHealthEffectSource(itemId, effectId);
            if (!itemHealthSources.TryGetValue(itemId, out var effects))
                itemHealthSources.Add(itemId, effects = new Dictionary<string, HealthEffectSource>(StringComparer.Ordinal));
            if (effects.TryGetValue(effectId, out HealthEffectSource previous) && previous != source)
                playerStats?.RuntimeStats.RemoveHealthEffectSource(previous);
            effects[effectId] = source;
            return source;
        }

        private HealthEffectSource BuildItemHealthEffectSource(string itemId, string effectId)
        {
            if (playerStats == null) throw new InvalidOperationException("Item health effects require the bound local PlayerStats.");
            if (string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(effectId))
                throw new ArgumentException("Item and effect IDs are required.");
            itemHealthGenerations.TryGetValue(itemId, out uint generation);
            string id = itemId.ToLowerInvariant();
            string persistenceKey = IsPersistentItemHealthEffect(id, effectId) ? "item:" + id + ":" + effectId : null;
            return playerStats.GetHealthEffectSource("item/" + id + "/acquisition:" + generation + "/" + effectId, persistenceKey);
        }

        private static bool IsPersistentItemHealthEffect(string itemId, string effectId)
            => effectId == "heal" && (RecoveryItemCatalog.TryGet(itemId, out _) || itemId == BloodContractId || itemId == ImperfectRegenerationId)
                || effectId == "self" && itemId == OverheatedOrganId;

        // Pure identity lookup: restoring the ledger must not retire sources or advance lifetimes.
        public HealthEffectSource? ResolvePersistentItemHealthEffectSource(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            string[] parts = key.Split(':');
            if (parts.Length != 3 || parts[0] != "item" || !HasItem(parts[1])
                || !IsPersistentItemHealthEffect(parts[1], parts[2])) return null;
            return BuildItemHealthEffectSource(parts[1], parts[2]);
        }

        internal void RetireItemHealthSources(string itemId)
        {
            // A disabled facade misses ItemRemoved events. Actual removal has already dropped
            // the ID from the inventory; an atomic tier replacement still owns the outgoing ID here.
            if (timed != null && timed.shieldRuntime.Owns(itemId) && itemManager != null && !itemManager.ContainsItem(itemId))
            {
                timed.shieldRuntime.SetStage(null, Time.timeAsDouble, null);
                ClearPlateletMembraneOutline();
            }
            if (timed != null && timed.recoveryRuntime.Owns(itemId) && itemManager != null && !itemManager.ContainsItem(itemId))
                timed.recoveryRuntime.SetStage(null, Time.timeAsDouble, null);
            if (string.Equals(itemId, TentacleColonyId, StringComparison.OrdinalIgnoreCase) && itemManager != null && !itemManager.ContainsItem(itemId))
                companionRuntime?.SetTentacleOwned(false, null);
            if (string.Equals(itemId, SporeColonyId, StringComparison.OrdinalIgnoreCase) && itemManager != null && !itemManager.ContainsItem(itemId))
                companionRuntime?.SetSporeOwned(false, null);
            if (string.Equals(itemId, OrganTentacleId, StringComparison.OrdinalIgnoreCase) && itemManager != null && !itemManager.ContainsItem(itemId))
            {
                timed?.tentacleClock.SetOwned(false, Time.timeAsDouble, organTentacleAutoAttackInterval, null);
                ClearTentacleStrikes();
            }
            if (string.Equals(itemId, RampageBloodFlowId, StringComparison.OrdinalIgnoreCase) && itemManager != null && !itemManager.ContainsItem(itemId))
            {
                TrackRampageWalking(false);
                timed?.rampage.Clear();
            }
            if (string.Equals(itemId, ImperfectRegenerationId, StringComparison.OrdinalIgnoreCase) && itemManager != null && !itemManager.ContainsItem(itemId))
                timed?.imperfectRegen.Clear();
            if (string.Equals(itemId, RuptureMuscleId, StringComparison.OrdinalIgnoreCase) && itemManager != null && !itemManager.ContainsItem(itemId))
                timed?.rupture.SetOwned(false, Time.timeAsDouble, ruptureMuscleMaxStacks, ruptureMuscleDecayDelay, null);
            if (string.Equals(itemId, DecayOrganId, StringComparison.OrdinalIgnoreCase) && itemManager != null && !itemManager.ContainsItem(itemId))
                timed?.decayRuntime.Clear();
            if (string.Equals(itemId, SeveranceReflexId, StringComparison.OrdinalIgnoreCase))
                timed?.severance.End(Time.timeAsDouble, GetComponent<PlayerAttack>()?.LastActiveChannelPulse);
            if (string.Equals(itemId, UnstableCoreId, StringComparison.OrdinalIgnoreCase))
            {
                timed?.unstableCore.Remove(Time.timeAsDouble, GetComponent<PlayerAttack>()?.LastActiveChannelPulse);
                if (unstableCoreOverlay != null) unstableCoreOverlay.enabled = false;
            }
            if (string.Equals(itemId, BioResonanceId, StringComparison.OrdinalIgnoreCase)) attack?.resonance.Clear();
            if (string.Equals(itemId, PlayerItemIds.PressurePouchId, StringComparison.OrdinalIgnoreCase)
                && itemManager != null && !itemManager.ContainsItem(itemId))
                timed?.pressurePouch.Clear();
            if (string.Equals(itemId, PlayerItemIds.LandingPadId, StringComparison.OrdinalIgnoreCase)
                && itemManager != null && !itemManager.ContainsItem(itemId))
                timed?.landingPad.Clear();
            if (string.Equals(itemId, PlayerItemIds.TwinStepId, StringComparison.OrdinalIgnoreCase)
                && itemManager != null && !itemManager.ContainsItem(itemId))
                timed?.twinStep.Clear();
            if (string.Equals(itemId, PlayerItemIds.SerumLeechId, StringComparison.OrdinalIgnoreCase))
                killState.serumLeech.Clear();
            if (string.Equals(itemId, PlayerItemIds.ColdBloomId, StringComparison.OrdinalIgnoreCase))
                killState.coldBloom.Clear();
            if (string.Equals(itemId, PlayerItemIds.FrozenFissureId, StringComparison.OrdinalIgnoreCase))
                frozenFissure.Clear();
            if (string.Equals(itemId, PlayerItemIds.ClotDisruptorId, StringComparison.OrdinalIgnoreCase))
                clotDisruptor.Clear();
            if (string.Equals(itemId, PlayerItemIds.CompoundAntigenId, StringComparison.OrdinalIgnoreCase))
                compoundAntigen.Clear();
            if (string.Equals(itemId, PlayerItemIds.NerveWickId, StringComparison.OrdinalIgnoreCase))
                nerveWick?.Clear();
            if (string.Equals(itemId, PlayerItemIds.SlowCoagulumId, StringComparison.OrdinalIgnoreCase))
                slowCoagulum.Clear();
            if (string.Equals(itemId, PlayerItemIds.ElasticJointId, StringComparison.OrdinalIgnoreCase)
                && itemManager != null && !itemManager.ContainsItem(itemId) && timed != null)
            {
                timed.elasticJoint.Clear();
                timed.SyncElasticJointMovement(Time.timeAsDouble);
            }
            attack?.Acid.RetireItem(itemId);
            attack?.Poison.RetireItem(itemId);
            attack?.Infection.RetireItem(itemId);
            attack?.Bleed.RetireItem(itemId);
            attack?.Slow.RetireItem(itemId);
            string id = itemId.ToLowerInvariant();
            // Restored sources may exist in the HP ledger before their first runtime use.
            if (IsPersistentItemHealthEffect(id, "heal"))
                playerStats?.RuntimeStats.RemoveHealthEffectSource(BuildItemHealthEffectSource(id, "heal"));
            if (IsPersistentItemHealthEffect(id, "self"))
                playerStats?.RuntimeStats.RemoveHealthEffectSource(BuildItemHealthEffectSource(id, "self"));
            if (itemHealthSources.TryGetValue(itemId, out var sources))
            {
                foreach (HealthEffectSource source in sources.Values) playerStats?.RuntimeStats.RemoveHealthEffectSource(source);
                itemHealthSources.Remove(itemId);
            }
            itemHealthGenerations.TryGetValue(itemId, out uint generation);
            itemHealthGenerations[itemId] = generation + 1;
        }
    }
}
