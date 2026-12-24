namespace Necrocis
{
    public enum LevelUpStatChoice
    {
        HealthUp,            // 체력 증가
        SpeedUp,             // 이동속도 증가
        AttackPowerUp,       // 공격력 증가
        AttackSpeedRangeUp,  // 공격속도/사거리 증가
        MagicUp,             // 마력 증가
        RestoreHealth        // 현재 HP만 회복
    }

    // The existing stat IDs are also the values in already-saved five-card offers.
    public enum LevelUpRewardType
    {
        MaxHealth = (int)CharacterStatType.MaxHealth,
        MoveSpeed = (int)CharacterStatType.MoveSpeed,
        AttackPower = (int)CharacterStatType.AttackPower,
        AttackSpeed = (int)CharacterStatType.AttackSpeed,
        AttackRange = (int)CharacterStatType.AttackRange,
        Magic = (int)CharacterStatType.Magic,
        RestoreHealth = 100
    }
}
