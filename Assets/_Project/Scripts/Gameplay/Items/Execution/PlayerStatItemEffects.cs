using System;

namespace Necrocis
{
    // One execution route for catalog stat items. The acquisition instance owns its modifiers.
    internal static class PlayerStatItemEffects
    {
        public static PlayerItemAcquireFailureReason Validate(
            PlayerStatItemCatalog.Definition definition,
            PlayerItemBase separateImplementation,
            IItemStatRecipient recipient,
            bool restoring)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (separateImplementation != null)
                return PlayerItemAcquireFailureReason.ConflictingStatImplementation;
            if (recipient == null || !recipient.IsAvailable
                || (!restoring && definition.HealOnAcquire > 0f && ItemInventoryBindings.Heal == null))
                return PlayerItemAcquireFailureReason.StatRecipientUnavailable;
            return PlayerItemAcquireFailureReason.None;
        }

        public static void Apply(
            PlayerStatItemCatalog.Definition definition,
            IItemStatRecipient recipient,
            PlayerItemManager.AcquiredPlayerItem acquisitionSource,
            bool restoring, SavedItemStateData saved)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (recipient == null) throw new ArgumentNullException(nameof(recipient));
            if (acquisitionSource == null) throw new ArgumentNullException(nameof(acquisitionSource));

            if (definition.Stat != CharacterStatType.MaxHealth)
            {
                recipient.ApplyPlayerItemStatModifiers(definition.Modifiers, acquisitionSource);
                return;
            }

            float before = recipient.MaxHealth;
            float gain = restoring
                ? (saved != null && saved.hasRecordedCapacity ? (float.IsFinite(saved.recordedCapacity) ? Math.Clamp(saved.recordedCapacity, 0f, definition.Amount) : 0f) : definition.Amount)
                : PlayerHealthRules.CapacityGrant(before, definition.Amount);
            acquisitionSource.GrantedCapacity = gain;
            if (gain <= 0f) return;
            var modifier = new PlayerItemStatModifierData(definition.ItemStat, gain, definition.Mode);
            recipient.CommitGrowthChoice(() =>
            {
                recipient.ApplyPlayerItemStatModifiers(new[] { modifier }, acquisitionSource);
                float added = recipient.MaxHealth - before;
                if (!restoring && added > 0f)
                    ItemInventoryBindings.Heal(recipient, Math.Min(added, definition.HealOnAcquire));
            });
        }

        public static void Remove(IItemStatRecipient recipient, object acquisitionSource)
        {
            if (acquisitionSource == null) throw new ArgumentNullException(nameof(acquisitionSource));
            recipient?.RemoveModifiersFromSource(acquisitionSource);
        }
    }
}
