using System.Collections.Generic;
using UnityEngine;
using CGD.Items;
using CGD.Loot;

namespace CGD.Expedition
{
    // Where the starting room's loose supplies (healing, materials, cash) are laid out for the
    // player to pick up: the ExpeditionRunner hands them over at the start of the run and its
    // LootDropper scatters them as pickups on and round the table.
    [RequireComponent(typeof(LootDropper))]
    public class StarterSupplyTable : MonoBehaviour
    {
        private LootDropper _dropper;

        private void Awake() => _dropper = GetComponent<LootDropper>();

        public void Lay(Inventory supplies)
        {
            var drops = new List<LootDrop>();
            foreach (ItemStack stack in supplies.Stacks) drops.Add(LootDrop.Stack(stack.Definition, stack.Count));
            foreach (ItemInstance item in supplies.Items) drops.Add(LootDrop.Gear(item));
            _dropper.Spill(drops);
        }
    }
}
