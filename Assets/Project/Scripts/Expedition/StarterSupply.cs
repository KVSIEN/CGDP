using System;
using UnityEngine;
using CGD.Core;
using CGD.Items;

namespace CGD.Expedition
{
    // One line of the starting room's loadout: an item and how many, rolled per run, and
    // where it waits (ammunition with the weapon, the rest on the supply table).
    [Serializable]
    public struct StarterSupply
    {
        public ItemDefinition Item;
        public IntRange Count;
        [Tooltip("Where in the starting room it waits: loose on the supply table, or with the weapon or the gear")]
        public StarterKitPart Part;
    }
}
