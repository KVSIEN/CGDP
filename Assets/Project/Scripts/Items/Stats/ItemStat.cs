namespace CGD.Items
{
    // Every stat an item can carry, covering both the GDD's weapon and armor tables.
    // Shared entries (crit, status) are deliberately one value so a stat means the
    // same thing wherever it appears.
    //
    // Values are explicit, so reordering can't corrupt serialized assets, and arrays indexed
    // by (int)stat are sized by the highest value (ItemStatTraits.Count), so a gap is harmless.
    // Append new stats at the end and bump nothing else.
    public enum ItemStat
    {
        None = 0,

        Damage           = 1,
        FireRate         = 2,
        CritChance       = 3,
        CritDamage       = 4,
        StatusChance     = 5,
        StatusDamage     = 6,
        Lifesteal        = 7,
        ArmorPenetration = 8,
        Range            = 9,
        MagazineSize     = 10,
        AmmoReserve      = 11,
        ReloadTime       = 12,
        Recoil           = 13,
        Spread           = 14,
        DrawTime         = 15,
        Sway             = 16,

        Health            = 17,
        Armor             = 18,
        Shield            = 19,
        CooldownReduction = 20,
        StatusResistance  = 21,
        MovementSpeed     = 22,
        HealthRegen       = 23,
        ShieldRegenRate   = 24,

        // Projectile flight speed, as a multiplier on the weapon's own (base 1).
        ProjectileSpeed   = 25,
        // Extra shots per trigger pull: 1 = always one more, 0.5 = one more half the time.
        Multishot         = 26,
        // Armour plating capacity (flat), the layer between shield and health that only repair restores.
        Plating           = 28,

        // Searching furniture (LootContainer), as multipliers on its own (base 1): how long the
        // hold takes, and how far its noise carries.
        SearchTime        = 29,
        SearchNoise       = 30,

        // Movement, as multipliers on the player's own (base 1: +0.1 = 10% more). Perks, buffs and
        // abilities add them; gear doesn't roll them. Read by MovementModifiers.
        JumpHeight        = 31,
        // How far a dodge carries (its speed), and how long its cooldown takes (lower is better).
        DodgeDistance     = 32,
        DodgeCooldown     = 33,
        // How fast mantles and ladders are climbed.
        ClimbSpeed        = 34,

        // Acting, as multipliers on the item's own (base 1). Read by PlayerStatRules.
        // How long casting an ability (or a held tome) takes; lower is quicker.
        CastTime          = 35,
        // How long using a consumable takes; lower is quicker.
        ItemUseTime       = 36,
        // How much a consumable heals.
        HealingPower      = 37,
        // How fast a grenade leaves the hand, so how far it goes.
        ThrowSpeed        = 38,

        // Stealth, as multipliers (base 1). How far footsteps carry, and how plainly the eye
        // picks the character out; lower is stealthier.
        Noise             = 39,
        Visibility        = 40,

        // What a meter (MeterDefinition › Capacity Stat / Regen Stat) is built from, on top of
        // its own capacity and regen rate: flat bonuses or percentages, like any other stat.
        StaminaCapacity   = 41,
        StaminaRegen      = 42,
        ManaCapacity      = 43,
        ManaRegen         = 44,

        // How hard abilities hit, as a multiplier on the cast's own power (base 1).
        AbilityPower      = 45,
        // How long a hold-to-interact takes (opening, forcing, searching with SearchTime on top);
        // lower is quicker. Reach isn't a stat.
        InteractTime      = 46,
        // How fast the view settles into and out of aiming down sights.
        AimSpeed          = 47,
        // Weakens slows (Ice and the like): 0.3 = 30% less slowing, 1 = immune. Additive, capped at 1.
        SlowResistance    = 48,

        // How long swapping to a weapon takes: a multiplier on the weapon's own draw time (base 1,
        // so armor rolling -0.2 draws 20% faster). The wearer's DrawTime, in seconds, still adds
        // to the weapon's own before this applies. Lower is quicker.
        SwapTime          = 49,
    }
}
