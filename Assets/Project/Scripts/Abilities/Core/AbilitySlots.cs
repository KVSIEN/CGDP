using System;
using System.Collections;
using System.Collections.Generic;

namespace CGD.Abilities
{
    // What is slotted in each of the player's ability slots: a fixed number of places that hold an
    // ability or nothing. Only the contents live here — charges and cooldowns belong to the ability
    // (AbilityCaster), so moving an ability between slots, or taking it out and putting it back,
    // never refreshes it. The same ability may sit in several slots, but only one the player can cast
    // (Ability.Users) may sit in any.
    // Plain C#: PlayerAbilities owns it and reacts to Changed.
    public sealed class AbilitySlots : IReadOnlyList<Ability>
    {
        private readonly Ability[] _slots;

        // The slot whose contents changed.
        public event Action<int> Changed;

        // `starting` fills the first slots; extras and abilities the player can't cast are dropped, and
        // missing ones stay empty.
        public AbilitySlots(int count, IReadOnlyList<Ability> starting = null)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));

            _slots = new Ability[count];
            if (starting == null) return;

            for (int i = 0; i < Math.Min(count, starting.Count); i++)
                if (CanHold(starting[i])) _slots[i] = starting[i];
        }

        public int Count => _slots.Length;

        public Ability this[int slot] => _slots[slot];

        public bool IsValid(int slot) => slot >= 0 && slot < _slots.Length;

        // Nothing, or an ability the player can cast.
        public static bool CanHold(Ability ability) => ability == null || ability.UsableBy(AbilityUsers.Player);

        // Puts the ability in the slot, replacing what was there; null empties it. False when there
        // is no such slot, the player can't cast the ability, or the slot already holds it.
        public bool Assign(int slot, Ability ability)
        {
            if (!IsValid(slot) || !CanHold(ability) || _slots[slot] == ability) return false;

            _slots[slot] = ability;
            Changed?.Invoke(slot);
            return true;
        }

        public bool Clear(int slot) => Assign(slot, null);

        public IEnumerator<Ability> GetEnumerator() => ((IEnumerable<Ability>)_slots).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
