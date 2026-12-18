using UnityEngine;
using CGD.Abilities;
using CGD.Items;

namespace CGD.Perks
{
    // Gives the wearer an ability while its gear is in effect (worn, in hand, held in the offhand):
    // it is slotted into a free ability slot when the gear comes on, and taken out when it goes.
    // Rolls and is guaranteed like any other perk, so a definition decides which abilities its gear
    // can carry. The ability's own cooldown, cost and Surge apply as ever.
    [CreateAssetMenu(fileName = "AbilityPerk", menuName = "CGD/Perks/Ability")]
    public class AbilityPerk : GearPerk
    {
        [Tooltip("What the gear lets its wearer cast. Only abilities the player can use")]
        [SerializeField] private Ability _ability;

        public Ability Ability => _ability;

        // A perk without an ability, or with one the player can't cast (an enemy's relocation), never lands on gear.
        public override bool Fits(ItemInstance gear) =>
            _ability != null && _ability.UsableBy(AbilityUsers.Player) && base.Fits(gear);
    }
}
