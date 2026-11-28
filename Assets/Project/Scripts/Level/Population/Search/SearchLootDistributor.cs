using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Loot;
using CGD.Map;

namespace CGD.Level
{
    // Once a level's props are placed: leans each piece of searchable furniture toward what its
    // room's place keeps (RoomFunction.SearchLean), then hands the level's search finds out
    // across all of them (SearchFinds), weighted by the piece, by its room's place on the map and,
    // in a fight room, by whether it stands along the way round (SearchLootSettings), and tells
    // every piece whether it holds one (LootContainer.PlanSearch); behind a gate, what a piece
    // holds runs rarer (SearchLootSettings.BehindGateLuck). `level`: the transform the rooms'
    // tiles are laid out under.
    public static class SearchLootDistributor
    {
        public static void Distribute(LevelLayout layout, MapGraph graph, IReadOnlyDictionary<int, List<GameObject>> roomObjects,
                                      SearchLootSettings settings, Seed seed, Transform level)
        {
            var analysis = new MapGraphAnalysis(graph);
            var containers = new List<LootContainer>();
            var behindGate = new List<bool>();
            var spots = new List<SearchSpot>();
            var found = new List<LootContainer>();

            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (!roomObjects.TryGetValue(room.Node.Id, out List<GameObject> objects)) continue;
                float roomWeight = settings.RoomWeight(analysis.IsOnMainPath(room.Node.Id), analysis.IsBehindGate(room.Node.Id));
                WeightedLootFilter[] lean = room.Function != null ? room.Function.SearchLean : null;

                foreach (GameObject placed in objects)
                {
                    if (placed == null) continue;
                    placed.GetComponentsInChildren(true, found);
                    foreach (LootContainer container in found)
                    {
                        if (container.FindWeight <= 0f) continue;
                        if (lean != null && lean.Length > 0) container.Dropper.LeanTo(lean);
                        containers.Add(container);
                        behindGate.Add(analysis.IsBehindGate(room.Node.Id));
                        float flank = room.Structure != null && RoomFlank.BesideWayRound(room.Structure, TileOf(container.transform.position, level, layout.TileSize))
                            ? settings.WayRoundWeight : 1f;
                        spots.Add(new SearchSpot(container.FindWeight * roomWeight * flank, container.FindsAdded));
                    }
                }
            }

            bool[] holds = SearchFinds.Choose(spots, seed.Stream());
            for (int i = 0; i < containers.Count; i++)
            {
                containers[i].PlanSearch(holds[i]);
                // After the choice: the luck would raise the odds each piece adds.
                if (behindGate[i] && settings.BehindGateLuck > 0f) containers[i].Dropper.AddLuck(settings.BehindGateLuck);
            }
        }

        // The floor tile under a world position (props stand at tile units times the tile size).
        private static Vector2Int TileOf(Vector3 world, Transform level, float tileSize)
        {
            Vector3 local = level.InverseTransformPoint(world);
            return new Vector2Int(Mathf.FloorToInt(local.x / tileSize), Mathf.FloorToInt(local.z / tileSize));
        }
    }
}
