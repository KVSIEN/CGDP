using System.Collections.Generic;
using CGD.Items;

namespace CGD.Expedition
{
    // One run's starting kit (RunStarterKit.Roll), sorted by where it waits in the starting
    // room. The offhand goes with the weapon, into its offhand rather than a slot of its own.
    public sealed class StarterKitRoll
    {
        private readonly Dictionary<StarterKitPart, Inventory> _parts = new()
        {
            [StarterKitPart.Supplies] = new Inventory(),
            [StarterKitPart.Weapon]   = new Inventory(),
            [StarterKitPart.Gear]     = new Inventory(),
        };

        public ItemInstance Offhand { get; internal set; }

        public Inventory Part(StarterKitPart part) => _parts[part];

        public bool IsEmpty(StarterKitPart part) =>
            _parts[part].SlotCount == 0 && (part != StarterKitPart.Weapon || Offhand == null);
    }
}
