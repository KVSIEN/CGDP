using System;
using System.Collections.Generic;
using CGD.Items;
using CGD.Perks;

namespace CGD.Abilities
{
    // The abilities the player's gear grants, and what they do to the ability slots: an ability the
    // gear newly grants goes into the first free slot (it never pushes another out), and one it stops
    // granting leaves every slot holding it unless it is part of the player's own loadout. What the
    // player slotted or cleared by hand is left alone until the gear itself changes.
    // Plain C#: PlayerGearAbilities feeds it the gear in effect.
    public sealed class GearAbilities
    {
        private readonly AbilitySlots _slots;
        private readonly HashSet<Ability> _own = new();
        private readonly List<Ability> _granted = new();
        private readonly List<Ability> _next = new();
        // The player's own abilities, then what the gear grants on top.
        private readonly List<Ability> _available = new();
        private readonly int _ownCount;

        // `own`: the abilities the player has whatever it wears; gear taking them away never clears them.
        public GearAbilities(AbilitySlots slots, IReadOnlyList<Ability> own)
        {
            _slots = slots;
            for (int i = 0; i < own.Count; i++)
                if (own[i] != null && _own.Add(own[i])) _available.Add(own[i]);
            _ownCount = _available.Count;
        }

        // What the gear in effect grants now, each ability once, in the order the gear lists them.
        public IReadOnlyList<Ability> Granted => _granted;

        // Everything the player can slot: its own abilities, then the gear's that aren't among them.
        public IReadOnlyList<Ability> Available => _available;

        // Whether the player has it whatever it wears.
        public bool IsOwn(Ability ability) => _own.Contains(ability);

        // The granted abilities changed.
        public event Action Changed;

        // `gear` is everything in effect now; the grants and the slots follow it.
        public void Refresh(IReadOnlyList<ItemInstance> gear)
        {
            _next.Clear();
            for (int i = 0; i < gear.Count; i++)
                Collect(gear[i], _next);

            bool changed = false;
            // Withdrawing first, so the slots it frees can take what is newly granted.
            foreach (Ability ability in _granted)
                if (!_next.Contains(ability))
                {
                    Withdraw(ability);
                    changed = true;
                }

            foreach (Ability ability in _next)
                if (!_granted.Contains(ability))
                {
                    Offer(ability);
                    changed = true;
                }

            _granted.Clear();
            _granted.AddRange(_next);
            if (!changed) return;

            _available.RemoveRange(_ownCount, _available.Count - _ownCount);
            foreach (Ability ability in _granted)
                if (!_own.Contains(ability)) _available.Add(ability);
            Changed?.Invoke();
        }

        private static void Collect(ItemInstance item, List<Ability> into)
        {
            if (item == null) return;

            IReadOnlyList<GearPerk> perks = item.Perks;
            for (int i = 0; i < perks.Count; i++)
            {
                if (perks[i] is not AbilityPerk { Ability: not null } perk) continue;
                if (perk.Ability.UsableBy(AbilityUsers.Player) && !into.Contains(perk.Ability)) into.Add(perk.Ability);
            }
        }

        private void Withdraw(Ability ability)
        {
            if (_own.Contains(ability)) return;

            for (int i = 0; i < _slots.Count; i++)
                if (_slots[i] == ability) _slots.Clear(i);
        }

        private void Offer(Ability ability)
        {
            int free = -1;
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i] == ability) return;
                if (free < 0 && _slots[i] == null) free = i;
            }
            if (free >= 0) _slots.Assign(free, ability);
        }
    }
}
