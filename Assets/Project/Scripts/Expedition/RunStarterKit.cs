using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Items;
using CGD.Weapons;

namespace CGD.Expedition
{
    // What the starting room holds for the player each run (GDD › Starting Room): one random
    // weapon with ammunition for it, one random piece of gear, and supplies (consumables,
    // materials, cash). Random, not tailored to the map: every run starts blind.
    [CreateAssetMenu(fileName = "RunStarterKit", menuName = "CGD/Expedition/Run Starter Kit")]
    public class RunStarterKit : ScriptableObject
    {
        [Tooltip("One of these is rolled each run, at its own tier")]
        [SerializeField] private WeaponCategory[] _weapons = Array.Empty<WeaponCategory>();
        [Tooltip("One per ammo type; the starting weapon gets the one it loads")]
        [SerializeField] private MunitionDefinition[] _munitions = Array.Empty<MunitionDefinition>();
        [Tooltip("Reserve ammo for the starting weapon, in its own magazines")]
        [SerializeField] private IntRange _ammoMagazines = new(3, 5);
        [Tooltip("Gear the run may start with; no piece twice in one run")]
        [SerializeField] private GearDefinition[] _gear = Array.Empty<GearDefinition>();
        [SerializeField] private IntRange _gearCount = new(1, 1);
        [Tooltip("Consumables, crafting materials and cash, each rolled within its count")]
        [SerializeField] private List<StarterSupply> _supplies = new();

        // This run's kit, sorted by where it waits in the starting room. The same seed rolls
        // the same kit; the weapon has a seed layer of its own, so the gear and supply rolls
        // don't shift with the weapon list.
        public StarterKitRoll Roll(Seed seed)
        {
            var kit = new StarterKitRoll();
            RandomStream random = seed.Stream();

            RollWeapon(seed.Derive("starter weapon").Stream(), kit.Part(StarterKitPart.Weapon));

            foreach (GearDefinition gear in PickGear(random))
                kit.Part(StarterKitPart.Gear).Add(gear.CreateInstance(gear.Roll(gear.Tier, random.NextSeed())));

            foreach (StarterSupply supply in _supplies)
            {
                int count = supply.Count.Evaluate(random);
                if (supply.Item != null && count > 0) kit.Part(supply.Part).Add(supply.Item, count);
            }
            return kit;
        }

        // One weapon from the list, and a few magazines of its ammo (none for a melee weapon).
        private void RollWeapon(RandomStream random, Inventory into)
        {
            var pool = new List<WeaponCategory>();
            foreach (WeaponCategory category in _weapons)
                if (category != null) pool.Add(category);
            if (pool.Count == 0) return;

            WeaponCategory picked = random.Pick(pool);
            WeaponItem weapon = picked.Generate(picked.Tier, random.NextSeed());
            into.Add(weapon);

            if (weapon is not WeaponInstance firearm) return;
            MunitionDefinition munition = MunitionDefinition.For(firearm.Data.AmmoType, _munitions);
            int rounds = firearm.MagazineSize * _ammoMagazines.Evaluate(random);
            if (munition != null && rounds > 0) into.Add(munition, rounds);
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
