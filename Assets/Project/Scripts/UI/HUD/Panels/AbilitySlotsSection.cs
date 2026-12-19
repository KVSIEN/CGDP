using System;
using System.Collections.Generic;
using CGD.Abilities;
using CGD.Input;

namespace CGD.UI
{
    // The abilities part of the character window. Left column: the ability slots and what is in each
    // (click one to empty it). Right column: everything the player can slot — its own abilities and
    // what its gear grants — to click, then click the slot to put it in. The same ability may fill
    // several slots; it shares one cooldown.
    // Plain C#: CharacterPanel owns it, builds it into its two lists and tells it when the window
    // opens and closes.
    internal sealed class AbilitySlotsSection
    {
        private readonly PlayerAbilities     _abilities;
        private readonly PlayerGearAbilities _gear;
        private readonly Func<GameAction, string> _keyOf;
        private readonly Action _refresh;
        private readonly Action _picked;

        // The ability picked to put in a slot.
        private Ability _picking;

        // `gear` may be null: only the player's own abilities can be slotted then. `refresh` redraws the
        // window; `picked` tells it the player picked something, so it drops its own picks.
        public AbilitySlotsSection(PlayerAbilities abilities, PlayerGearAbilities gear,
                                   Func<GameAction, string> keyOf, Action refresh, Action picked)
        {
            _abilities = abilities;
            _gear      = gear;
            _keyOf     = keyOf;
            _refresh   = refresh;
            _picked    = picked;
        }

        public void Open()
        {
            _picking = null;
            _abilities.Slots.Changed += OnSlotChanged;
            if (_gear != null) _gear.Changed += _refresh;
        }

        public void Close()
        {
            _picking = null;
            _abilities.Slots.Changed -= OnSlotChanged;
            if (_gear != null) _gear.Changed -= _refresh;
        }

        // Another pick (an attachment, a weapon) takes over.
        public void Drop() => _picking = null;

        public void BuildSlots(UIButtonList list)
        {
            list.Heading(_picking != null ? $"Put {_picking.DisplayName} in..." : "Ability slots");

            AbilitySlots slots = _abilities.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                int slot = i;
                Ability ability = slots[i];
                string line = $"{i + 1}  [{_keyOf(PlayerAbilities.ActionFor(i))}]  {(ability != null ? ability.DisplayName : "—")}";

                if (_picking != null)    list.Add(line, () => Put(slot));
                else if (ability != null) list.Add($"{line}  (clear)", () => _abilities.Slots.Clear(slot));
                else                      list.Label(line);
            }
        }

        // selectVerb: how a row is picked on the device in use ("click", or the pad's A).
        public void BuildAvailable(UIButtonList list, string selectVerb)
        {
            list.Heading($"Abilities  ({selectVerb}, then pick a slot)");

            IReadOnlyList<Ability> available = _gear != null ? _gear.Available : _abilities.StartingSlots;
            bool any = false;
            for (int i = 0; i < available.Count; i++)
            {
                Ability ability = available[i];
                if (ability == null) continue;

                string marker = ability == _picking ? "> " : "";
                string source = _gear != null && !_gear.IsOwn(ability) ? "  (gear)" : "";
                list.Add($"{marker}{ability.DisplayName}{SlotsText(ability)}{source}", () => Pick(ability));
                any = true;
            }
            if (!any) list.Label("none");
        }

        private void Pick(Ability ability)
        {
            _picking = _picking == ability ? null : ability;
            if (_picking != null) _picked();
            _refresh();
        }

        private void Put(int slot)
        {
            _abilities.Slots.Assign(slot, _picking);
            _picking = null;
            _refresh();
        }

        private void OnSlotChanged(int slot) => _refresh();

        // "  [slot 1, 3]": the slots an ability is in.
        private string SlotsText(Ability ability)
        {
            string text = null;
            AbilitySlots slots = _abilities.Slots;
            for (int i = 0; i < slots.Count; i++)
                if (slots[i] == ability) text = text == null ? (i + 1).ToString() : $"{text}, {i + 1}";
            return text != null ? $"  [slot {text}]" : "";
        }
    }
}
