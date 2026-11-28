using System.Collections.Generic;
namespace Necrocis
{
    public static class PlayerHealthRules
    {
        public const int MaximumHP = 20;
        public static float CapacityGrant(float currentMaximum, float requested) =>
            System.Math.Clamp(requested, 0f, System.Math.Max(0f, MaximumHP - currentMaximum));
    }

    public interface IPlayerGrowthRecipient
    {
        bool IsAvailable { get; }
        float MaxHealth { get; }
        float CurrentHealth { get; }
        void CommitGrowthChoice(System.Action resolve);
        void ApplyModifier(CharacterStatModifier modifier);
        void Heal(float amount);
    }
    public interface IItemStatRecipient
    {
        void CommitGrowthChoice(System.Action resolve);
        bool IsAvailable { get; }
        float MaxHealth { get; }
        void ApplyPlayerItemStatModifiers(IEnumerable<PlayerItemStatModifierData> modifiers, object source);
        int RemoveModifiersFromSource(object source);
    }
}
