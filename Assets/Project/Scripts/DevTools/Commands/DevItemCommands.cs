using System;
using System.Collections.Generic;
using System.Linq;
using CGD.Core;
using CGD.Items;
using CGD.Player;
using CGD.Weapons;

namespace CGD.DevTools
{
    // /give, /weapon and /reroll: what goes into the player's inventory and hands.
    internal sealed class DevItemCommands
    {
        private readonly DevCatalog         _catalog;
        private readonly PlayerInventory    _inventory;
        private readonly PlayerWeaponLoadout _loadout;

        public DevItemCommands(DevCatalog catalog, PlayerInventory inventory, PlayerWeaponLoadout loadout)
        {
            _catalog   = catalog;
            _inventory = inventory;
            _loadout   = loadout;
        }

        public void Register(DevConsole console)
        {
            console.Register("give",   "<item> [count]", "Add items to the inventory (gear is rolled)", Give,
                example: "/give scrap 20",
                complete: (_, i) => i == 0 ? DevCatalog.Tokens(_catalog != null ? _catalog.Items : null, d => d.DisplayName) : null);
            console.Register("weapon", "<category> [seed] [tier] [layer:variant…]", "Add a generated weapon — same seed, tier and layers give the same gun", Weapon,
                example: "/weapon sniper 42 legendary",
                complete: WeaponOptions);
            console.Register("reroll", "<layer>", "Reroll one seed layer of the weapon in hand; the rest stays the same", Reroll,
                example: "/reroll stats",
                complete: (_, i) => i == 0 ? HeldWeaponLayers() : null);
        }

        private IEnumerable<string> WeaponOptions(string[] previous, int index)
        {
            if (index == 0) return DevCatalog.Tokens(_catalog != null ? _catalog.Weapons : null, c => c.DisplayName);
            if (index == 2) return Enum.GetNames(typeof(ItemTier));
            return null;
        }

        private IEnumerable<string> HeldWeaponLayers() =>
            _loadout != null && _loadout.Active != null && _loadout.Active.Definition is WeaponCategory category ? category.SeedLayers : null;

        private string Give(string[] args)
        {
            if (args.Length < 1) throw new UsageException();
            if (!DevArgs.Need(_inventory, "PlayerInventory", out string missing)) return missing;

            ItemDefinition item = DevArgs.Find(_catalog != null ? _catalog.Items : null, args[0], i => i.DisplayName, "items", out string error);
            if (item == null) return error;

            int count = args.Length > 1 ? DevArgs.Int(args[1]) : 1;
            if (item is GearDefinition gear)
                for (int i = 0; i < count; i++) _inventory.Inventory.Add(gear.CreateInstance());
            else
                _inventory.Inventory.Add(item, count);

            return $"Added {count} × {item.DisplayName}.";
        }

        private string Weapon(string[] args)
        {
            if (args.Length < 1) throw new UsageException();
            if (!DevArgs.Need(_loadout, "PlayerWeaponLoadout", out string missing)) return missing;

            WeaponCategory category = DevArgs.Find(_catalog != null ? _catalog.Weapons : null, args[0], c => c.DisplayName, "weapons", out string error);
            if (category == null) return error;

            Seed seed = args.Length > 1 ? Seed.Parse(args[1]) : Seed.Random();
            ItemTier tier = args.Length > 2 ? DevArgs.Tier(args[2]) : category.Tier;
            SeedVariants variants = args.Length > 3 ? DevArgs.Variants(string.Join(" ", args, 3, args.Length - 3).ToLowerInvariant()) : null;
            WeaponItem weapon = category.Generate(category.Roll(tier, seed, variants));

            WeaponItem replaced = _loadout.AddWeapon(weapon);
            if (replaced != null && _inventory != null) _inventory.Inventory.Add(replaced);
            return Describe(weapon);
        }

        // Swaps the weapon in hand for the same weapon with one layer rerolled. Attachments
        // and the loaded magazine don't carry over; the old weapon is discarded.
        private string Reroll(string[] args)
        {
            if (args.Length < 1) throw new UsageException();
            if (!DevArgs.Need(_loadout, "PlayerWeaponLoadout", out string missing)) return missing;
            if (!DevArgs.Need(_inventory, "PlayerInventory", out missing)) return missing;

            WeaponItem held = _loadout.Active;
            if (held == null || held.Definition is not WeaponCategory category) return "No generated weapon in hand.";

            string layer = args[0].ToLowerInvariant();
            if (!category.SeedLayers.Contains(layer))
                return $"No layer '{args[0]}'. Layers: {string.Join(", ", category.SeedLayers)}.";

            WeaponItem rerolled = category.Generate(category.RerollLayer(held, layer));
            _inventory.Inventory.Add(rerolled);
            if (!_loadout.AssignMain(_loadout.ActiveSlot, rerolled))
            {
                _inventory.Inventory.Remove(rerolled);
                return "Couldn't swap the weapon in hand.";
            }
            _inventory.Inventory.Remove(held);
            return Describe(rerolled);
        }

        // Ends in the seed text, so "weapon <category> <seed text's seed> <tier> <its layers>" rebuilds the gun.
        private static string Describe(WeaponItem weapon) =>
            $"{weapon.DisplayName} ({weapon.Tier}, Q{weapon.Quality}) — seed {weapon.SeedText}";
    }
}
