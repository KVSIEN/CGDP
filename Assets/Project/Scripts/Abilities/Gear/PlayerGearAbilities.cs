using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Artifacts;
using CGD.Items;
using CGD.Player;

namespace CGD.Abilities
{
    // Lets the player's gear grant abilities: whatever is in effect — worn armor, the weapon in
    // hand and a held artifact, the same gear PlayerPerks counts — brings the abilities its perks
    // carry (AbilityPerk), and takes them back when it comes off. The rules of what goes into
    // which slot are GearAbilities'; this only watches the gear and tells it.
    // Needs PlayerAbilities (the slots) and PlayerWeaponLoadout; PlayerEquipment and
    // PlayerOffhand are optional.
    [RequireComponent(typeof(PlayerAbilities))]
    [RequireComponent(typeof(PlayerWeaponLoadout))]
    public class PlayerGearAbilities : MonoBehaviour
    {
        private readonly List<ItemInstance> _gear = new();

        private PlayerAbilities     _abilities;
        private PlayerWeaponLoadout _loadout;
        private PlayerEquipment     _equipment;
        private PlayerOffhand       _offhand;
        private GearAbilities       _grants;

        // What the gear grants now, slotted or not: what a slot UI can offer besides the player's own.
        public IReadOnlyList<Ability> Granted => _grants != null ? _grants.Granted : Array.Empty<Ability>();

        // Everything the player can slot: its own abilities, then the gear's. Empty until the first frame.
        public IReadOnlyList<Ability> Available => _grants != null ? _grants.Available : Array.Empty<Ability>();

        // Whether the player has it whatever it wears (not an ability its gear lends).
        public bool IsOwn(Ability ability) => _grants != null && _grants.IsOwn(ability);

        // The granted abilities changed.
        public event Action Changed;

        private void Awake()
        {
            _abilities = GetComponent<PlayerAbilities>();
            _loadout   = GetComponent<PlayerWeaponLoadout>();
            TryGetComponent(out _equipment);
            TryGetComponent(out _offhand);
        }

        // The slots exist once PlayerAbilities has woken, which can be after this component's own Awake.
        private void Start()
        {
            _grants = new GearAbilities(_abilities.Slots, _abilities.StartingSlots);
            _grants.Changed += OnGrantsChanged;
            Refresh();
        }

        private void OnEnable()
        {
            _loadout.Changed += Refresh;
            if (_equipment != null) _equipment.Changed += Refresh;
            if (_offhand   != null) _offhand.Changed   += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            _loadout.Changed -= Refresh;
            if (_equipment != null) _equipment.Changed -= Refresh;
            if (_offhand   != null) _offhand.Changed   -= Refresh;
        }

        private void OnGrantsChanged() => Changed?.Invoke();

        private void Refresh()
        {
            if (_grants == null) return;

            _gear.Clear();
            if (_equipment != null) _gear.AddRange(_equipment.Equipment.Worn);
            if (_loadout.Active != null) _gear.Add(_loadout.Active);

            ArtifactInstance artifact = _offhand != null && _offhand.IsActive ? _offhand.Artifact : null;
            if (artifact != null) _gear.Add(artifact);

            _grants.Refresh(_gear);
        }
    }
}
