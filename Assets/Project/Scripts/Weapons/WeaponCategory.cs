using CGD.Core;
using UnityEngine;
using CGD.Items;

namespace CGD.Weapons
{
    // A weapon type that rolls into individual weapons: a firearm category
    // (WeaponCategoryData) or a melee one (MeleeCategoryData). Shops, starter kits, random
    // pickups and the dev console take either, so melee weapons turn up wherever guns do.
    public abstract class WeaponCategory : GearDefinition
    {
        [Tooltip("Held in one hand: leaves the offhand free for a shield or an offhand weapon, and (melee) can itself be held in the offhand")]
        [SerializeField] private bool _oneHanded;
        [Tooltip("Model shown in first person while a weapon of this category is in hand. Empty = the player's placeholder for its kind (see HeldWeaponModel)")]
        [SerializeField] private GameObject _heldModel;

        public bool OneHanded => _oneHanded;
        public GameObject HeldModel => _heldModel;

        public abstract WeaponItem Generate(ItemRoll roll);

        public WeaponItem Generate(ItemTier tier, Seed seed) => Generate(Roll(tier, seed));

        public sealed override ItemInstance CreateInstance(ItemRoll roll) => Generate(roll);
    }
}
