using UnityEngine;
using CGD.Core;
using CGD.Interaction;
using CGD.Loot;

namespace CGD.Level
{
    // What every thing a level puts down takes from where it stands: its own seed for its rolls,
    // and its spot's tier, which raises its containers' loot luck and sets what its resource
    // nodes yield. Rooms (RoomPopulator) and hallways (HallwayPopulator) both place this way.
    internal static class PlacedObjects
    {
        public static void Prepare(GameObject placed, Seed seed, float luck, int tier)
        {
            ISeedable.SeedAll(placed, seed);
            if (luck > 0f)
                foreach (LootDropper dropper in placed.GetComponentsInChildren<LootDropper>(true))
                    dropper.AddLuck(luck);
            foreach (ResourceNode node in placed.GetComponentsInChildren<ResourceNode>(true))
                node.SetTier(tier);
        }
    }
}
