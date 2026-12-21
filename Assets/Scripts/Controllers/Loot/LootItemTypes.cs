/// <summary>
/// Difficulty levels for PvE dungeon stages.
/// </summary>
public enum PvEDifficulty
{
    Easy = 0,   // Dễ
    Hard = 1,   // Khó
    Hell = 2    // Địa ngục
}

/// <summary>
/// Supported world pickup types dropped by enemies in PvE.
/// </summary>
public enum WorldItemType
{
    HealthOrb = 0,
    ManaOrb = 1,
    ReviveCoin = 2,
    FullHealthPotion = 3,
    FullManaPotion = 4,
    RandomBuffPotion = 5
}

/// <summary>
/// Buff types stored in the player's single random potion slot.
/// </summary>
public enum RandomPotionBuffType
{
    None = 0,
    DamageBoost = 1,
    HitboxExpand = 2,
    Invulnerable = 3
}
