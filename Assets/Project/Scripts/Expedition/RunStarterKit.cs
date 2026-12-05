using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Items;
using CGD.Weapons;

namespace CGD.Expedition
{
    // What the starting room holds for the player each run (GDD › Starting Room): always the
    // same kind of starting weapon and a random one-handed melee weapon for its offhand,
    // freshly rolled, plus random gear and supplies (ammunition, healing, materials, cash).
    // Random, not tailored to the map: every run starts blind.
    [CreateAssetMenu(fileName = "RunStarterKit", menuName = "CGD/Expedition/Run Starter Kit")]
    public class RunStarterKit : ScriptableObject
    {
        [Tooltip("Handed over every run, rolled anew each time")]
        [SerializeField] private WeaponCategory _startingWeapon;
        [Tooltip("One-handed melee categories; one is rolled into the starting weapon's offhand. Leave empty for none")]
        [SerializeField] private WeaponCategory[] _startingOffhands = Array.Empty<WeaponCategory>();
        [Tooltip("Gear (armor, or more weapons) the run may also start with; no piece twice in one run")]
        [SerializeField] private GearDefinition[] _gear = Array.Empty<GearDefinition>();
        [SerializeField] private IntRange _gearCount = new(0, 1);
        [Tooltip("Consumables, ammunition and crafting materials, each rolled within its count")]
        [SerializeField] private List<StarterSupply> _supplies = new();

        // This run's kit, sorted by where it waits in the starting room. The same seed rolls
        // the same kit; the offhand has a seed layer of its own, so adding it didn't shift the
        // gear and supply rolls of a kept seed.
        public StarterKitRoll Roll(Seed seed)
        {
            var kit = new StarterKitRoll();
            RandomStream random = seed.Stream();

            if (_startingWeapon != null)
                kit.Part(StarterKitPart.Weapon).Add(_startingWeapon.Generate(_startingWeapon.Tier, random.NextSeed()));
            kit.Offhand = RollOffhand(seed.Derive("starter offhand").Stream());

            foreach (GearDefinition gear in PickGear(random))
                kit.Part(StarterKitPart.Gear).Add(gear.CreateInstance(gear.Roll(gear.Tier, random.NextSeed())));

            foreach (StarterSupply supply in _supplies)
            {
                int count = supply.Count.Evaluate(random);
                if (supply.Item != null && count > 0) kit.Part(supply.Part).Add(supply.Item, count);
            }
            return kit;
        }

        private WeaponItem RollOffhand(RandomStream random)
        {
            WeaponCategory category = PickStartingOffhand(random);
            return category != null ? category.Generate(category.Tier, random.NextSeed()) : null;
        }

        // One of the starting offhand categories, or null when none is listed.
        private WeaponCategory PickStartingOffhand(RandomStream random)
        {
            var pool = new List<WeaponCategory>();
            foreach (WeaponCategory category in _startingOffhands)
                if (category != null && category.OneHanded) pool.Add(category);

            return pool.Count > 0 ? random.Pick(pool) : null;
        }

        // GearCount distinct pieces of gear, in random order.
        private List<GearDefinition> PickGear(RandomStream random)
        {
            var pool = new List<GearDefinition>();
            foreach (GearDefinition gear in _gear)
                if (gear != null && !pool.Contains(gear)) pool.Add(gear);

            random.Shuffle(pool);
            int count = Mathf.Clamp(_gearCount.Evaluate(random), 0, pool.Count);
            return pool.GetRange(0, count);
        }
    }
}
