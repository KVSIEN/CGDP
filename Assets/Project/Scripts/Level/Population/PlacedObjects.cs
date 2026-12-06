using UnityEngine;
using CGD.Core;
using CGD.Crafting;
using CGD.Interaction;
using CGD.Items;
using CGD.Loot;

namespace CGD.Level
{
    // What every thing a level puts down takes from where it stands: its own seed for its rolls,
    // its spot's tier, which raises its containers' loot luck, sets what its resource nodes
    // yield and what tiers its workbench works with, and the holding faction's resource lean. Rooms (RoomPopulator) and hallways
    // (HallwayPopulator) both place this way.
    internal static class PlacedObjects
    {
        public static void Prepare(GameObject placed, Seed seed, float luck, int tier, ResourceLean lean)
        {
            ISeedable.SeedAll(placed, seed);
            if (luck > 0f)
                foreach (LootDropper dropper in placed.GetComponentsInChildren<LootDropper>(true))
                    dropper.AddLuck(luck);
            foreach (ResourceNode node in placed.GetComponentsInChildren<ResourceNode>(true))
                node.SetTier(tier);
            foreach (CraftingStation station in placed.GetComponentsInChildren<CraftingStation>(true))
                station.SetRoomTier(tier);
            LeanResources(placed, lean);
        }

        // Its containers and drops, and its resource nodes, lean by `lean` (null = authored).
        // Enemies are leaned by their own faction when they spawn.
        public static void LeanResources(GameObject placed, ResourceLean lean)
        {
            if (lean == null) return;
            foreach (LootDropper dropper in placed.GetComponentsInChildren<LootDropper>(true))
                dropper.LeanResources(lean);
            foreach (ResourceNode node in placed.GetComponentsInChildren<ResourceNode>(true))
                node.LeanResources(lean);
        }
    }
}
