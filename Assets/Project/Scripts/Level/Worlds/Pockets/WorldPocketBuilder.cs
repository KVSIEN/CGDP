using System;
using System.Collections.Generic;
using CGD.Algorithms;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Builds an outdoor room with a pocket of its world's sibling standing in it (rework step 8):
    // a cave mouth or a castle in the highlands, a hidden valley in a cave, a shrine terrace in the
    // city, a town street in the city. One path for every pair:
    //   1. A rectangle of free floor against one of the room's walls is set aside (RoomStructure
    //      .SetAside), with the tile in front of its doorway made one of the room's entrances for
    //      the while, so the room's own world (its outside) builds round it as round a doorway:
    //      a path or a street leads to it, level ground and nothing built in front of it.
    //   2. The rectangle is walled round, its doorway on the side facing into the room.
    //   3. Its inside is built on its own (RoomStructure.PartOf) by the pocket world's outside,
    //      entered by that doorway, and taken into the room (Absorb). Its tiles are set apart from
    //      whatever the room builds after (RoomTileTags.Enclosed), as a cave's chamber is.
    // Its ground, props and light are its world's (LevelRoom.FormAt); the air stays the room's.
    // When no rectangle fits, or the room's world leaves no level ground at its doorway, the room
    // is built as it would be without a pocket. Plain C#, deterministic for a seed.
    public static class WorldPocketBuilder
    {
        // The pocket takes at most this share of the room's floor.
        private const int MostShareDivisor = 4;

        // Builds the room's outside (`buildOutside`, from the stream it is handed) with `pocket` in
        // it. Returns the structure built: `structure` itself, or a copy of it as it came, built
        // without a pocket, when the pocket could not be built.
        public static RoomStructure Build(RoomStructure structure, WorldPocket pocket, RandomStream random,
                                          Action<RoomStructure, RandomStream> buildOutside)
        {
            RandomStream draws = random.Fork("pocket");
            if (!TryPlace(structure, pocket, draws, out RectInt area, out Vector2Int door, out Vector2Int mouth))
            {
                buildOutside(structure, random);
                return structure;
            }

            RoomStructure bare = structure.Copy();
            List<Vector2Int> tiles = TilesOf(area);
            structure.SetAside(tiles);
            structure.AddEntrance(mouth);
            buildOutside(structure, random);
            structure.TakeBackSetAside();
            structure.RemoveEntrance(mouth);

            if (!OpensOnto(structure, mouth) || !TryWallIn(structure, area, door, mouth, pocket))
            {
                buildOutside(bare, random.Fork("without pocket"));
                return bare;
            }

            RoomStructure part = structure.PartOf(area);
            RoomStructurePlanner.PrepareTags(part, new[] { door });
            part.SetArrival(door);
            pocket.Form.Outside.Apply(part, draws);
            structure.Absorb(part);
            foreach (Vector2Int tile in tiles) structure.Tag(tile, RoomTileTags.Enclosed);
            structure.AddPocket(new StructurePocket(area, pocket.Form, door, mouth));
            return structure;
        }

        // A rectangle of the drawn size (else the smallest) against a wall, every tile of it free
        // and clear of routes, doorway fronts and the centre, the tile in front of its doorway too,
        // and the room whole without it. Picked at random among those that fit.
        private static bool TryPlace(RoomStructure structure, WorldPocket pocket, RandomStream random,
                                     out RectInt area, out Vector2Int door, out Vector2Int mouth)
        {
            var size = new Vector2Int(random.Range(pocket.MinSize.x, pocket.MaxSize.x + 1), random.Range(pocket.MinSize.y, pocket.MaxSize.y + 1));
            var fits = new List<(RectInt area, Vector2Int door, Vector2Int mouth)>();
            Collect(structure, size, fits);
            if (fits.Count == 0 && size != pocket.MinSize) Collect(structure, pocket.MinSize, fits);

            area = default;
            door = mouth = default;
            if (fits.Count == 0) return false;
            (area, door, mouth) = random.Pick(fits);
            return true;
        }

        // Every fitting rectangle `size` across (along the wall) and deep, against each wall in turn.
        private static void Collect(RoomStructure structure, Vector2Int size, List<(RectInt, Vector2Int, Vector2Int)> fits)
        {
            if (size.x * size.y * MostShareDivisor > structure.Footprint.Count) return;

            RectInt bounds = structure.Footprint.Bounds;
            foreach (Vector2Int wall in GridNeighbours.Four)
            {
                bool alongX = wall.y != 0;
                Vector2Int extent = alongX ? size : new Vector2Int(size.y, size.x);
                for (int x = bounds.xMin; x + extent.x <= bounds.xMax; x++)
                    for (int y = bounds.yMin; y + extent.y <= bounds.yMax; y++)
                    {
                        var area = new RectInt(x, y, extent.x, extent.y);
                        if (!AgainstWall(area, bounds, wall)) continue;
                        (Vector2Int door, Vector2Int mouth) = DoorOf(area, wall);
                        if (Fits(structure, area, mouth)) fits.Add((area, door, mouth));
                    }
            }
        }

        private static bool AgainstWall(RectInt area, RectInt bounds, Vector2Int wall) =>
            wall.x < 0 ? area.xMin == bounds.xMin
          : wall.x > 0 ? area.xMax == bounds.xMax
          : wall.y < 0 ? area.yMin == bounds.yMin
          :              area.yMax == bounds.yMax;

        // The middle of the side facing away from `wall`, and the room's tile in front of it.
        private static (Vector2Int door, Vector2Int mouth) DoorOf(RectInt area, Vector2Int wall)
        {
            Vector2Int inward = -wall;
            var middle = new Vector2Int(area.xMin + area.width / 2, area.yMin + area.height / 2);
            Vector2Int door = wall.x != 0
                ? new Vector2Int(wall.x < 0 ? area.xMax - 1 : area.xMin, middle.y)
                : new Vector2Int(middle.x, wall.y < 0 ? area.yMax - 1 : area.yMin);
            return (door, door + inward);
        }

        private static bool Fits(RoomStructure structure, RectInt area, Vector2Int mouth)
        {
            if (!structure.IsOpen(mouth)) return false;
            foreach (Vector2Int tile in area.allPositionsWithin)
                if (!structure.IsOpen(tile) || !structure.IsFree(tile)) return false;
            return structure.Footprint.StaysWholeWithout(TilesOf(area));
        }

        // The room's world left the tile in front of the doorway as a doorway's: level, bare floor.
        private static bool OpensOnto(RoomStructure structure, Vector2Int mouth) =>
            structure.Contains(mouth) && structure.LevelOf(mouth) == 0 && structure.IsFree(mouth);

        // Walls round the pocket wherever the room's floor is beside it, a doorway in the one
        // between `door` and `mouth`. False, with nothing built, when the walls would leave part
        // of the room unreachable.
        private static bool TryWallIn(RoomStructure structure, RectInt area, Vector2Int door, Vector2Int mouth, WorldPocket pocket)
        {
            var walls = new List<PartitionEdge>();
            var beside = new List<Vector2Int>();
            foreach (Vector2Int tile in area.allPositionsWithin)
                foreach (Vector2Int side in GridNeighbours.Four)
                {
                    Vector2Int outside = tile + side;
                    if (area.Contains(outside) || !structure.Contains(outside)) continue;
                    beside.Add(outside);
                    if (tile == door && outside == mouth) continue;
                    walls.Add(new PartitionEdge(tile, outside, pocket.WallHeight, dividesZones: false));
                }
            if (walls.Count > 0 && !structure.TryAddPartition(walls)) return false;

            structure.AddOpening(new PartitionEdge(door, mouth, pocket.DoorHeight, dividesZones: false), separatesZones: true);
            structure.Tag(door, RoomTileTags.Access);
            structure.Tag(mouth, RoomTileTags.Access);
            // Props outside take the new walls as walls to stand against.
            BuildingBlueprintWriter.TagWalls(structure, beside);
            return true;
        }

        private static List<Vector2Int> TilesOf(RectInt area)
        {
            var tiles = new List<Vector2Int>(area.width * area.height);
            foreach (Vector2Int tile in area.allPositionsWithin) tiles.Add(tile);
            return tiles;
        }
    }
}
