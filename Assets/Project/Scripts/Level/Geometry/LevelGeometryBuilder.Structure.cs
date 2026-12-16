using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // A room's landmark and its structure: inner walls and their looks, and doors hung in partition openings.
    public partial class LevelGeometryBuilder
    {
        // The interior prefab's origin goes on the room's south-west floor corner, or, for a
        // landmark placed turned, on the corner LandmarkTurn names, turned the same way.
        private void PlaceLandmark(LevelLayout layout, LevelRoom room, Transform parent)
        {
            if (room.Landmark.Prefab == null) return;
            Vector2Int min = room.Footprint.Bounds.min;
            Vector2 offset = LandmarkTurn.PrefabOffset(room.Landmark.SizeTiles, room.LandmarkTurns);
            Vector3 corner = new Vector3(min.x + offset.x, 0f, min.y + offset.y) * layout.TileSize;
            Quaternion turn = Quaternion.Euler(0f, LandmarkTurn.Yaw(room.LandmarkTurns), 0f);
            _shells?.Add(room, Object.Instantiate(room.Landmark.Prefab, parent.TransformPoint(corner), parent.rotation * turn, parent));
        }

        // Pieces short enough to shoot over go into `lowCover`, drawn in their own material, so
        // low and full-height cover read apart at a glance.
        private void AddStructure(LevelLayout layout, LevelRoom room, BoxMeshBuilder boxes, BoxMeshBuilder lowCover, Transform parent)
        {
            AddPillars(layout, room, boxes, lowCover, parent);
            AddFixtures(layout, room, parent);
            AddPartitions(layout, room, boxes, lowCover, parent);
            AddDiagonals(layout, room, boxes, lowCover);
            AddOpeningLintels(layout, room, boxes, parent);
        }

        private void AddPillars(LevelLayout layout, LevelRoom room, BoxMeshBuilder boxes, BoxMeshBuilder lowCover, Transform parent)
        {
            float tile = layout.TileSize;
            float height = room.WallHeight;

            foreach (StructurePillar pillar in room.Structure.Pillars)
            {
                // A pillar stands on the lowest floor round it, so it never floats over a ledge,
                // and reaches the ceiling (or, broken, its height above its own floor).
                float floor = LowestFloorAround(layout, pillar.Position);
                float own   = layout.FloorHeight(new Vector2Int(Mathf.FloorToInt(pillar.Position.x), Mathf.FloorToInt(pillar.Position.y)));
                Vector3 foot = new Vector3(pillar.Position.x * tile, floor, pillar.Position.y * tile);
                float h = pillar.Height > 0f ? Mathf.Min(pillar.Height + own - floor, height - floor) : height - floor;
                if (pillar.Prefab != null)
                {
                    // Pillar prefabs are 1 m wide and 1 m tall: stretched to this pillar, one
                    // column prefab fits every room height, broken columns included.
                    GameObject column = Object.Instantiate(pillar.Prefab, parent.TransformPoint(foot), parent.rotation, parent);
                    column.transform.localScale = Vector3.Scale(column.transform.localScale, new Vector3(pillar.Width, h, pillar.Width));
                    _shells?.Add(room, column);
                    continue;
                }
                (CoverHeights.IsLow(h) ? lowCover : boxes).AddBox(foot + Vector3.up * (h * 0.5f), new Vector3(pillar.Width, h, pillar.Width));
            }
        }

        // Fixtures (a gate over a path, a camp's tent) stand on the ground at their spot, as
        // props do, turned the way they face.
        private void AddFixtures(LevelLayout layout, LevelRoom room, Transform parent)
        {
            float tile = layout.TileSize;
            foreach (StructureFixture fixture in room.Structure.Fixtures)
            {
                if (fixture.Prefab == null) continue;
                Vector3 foot = new Vector3(fixture.Position.x * tile, layout.GroundHeight(room.Deck, fixture.Position), fixture.Position.y * tile);
                Quaternion turn = Quaternion.LookRotation(new Vector3(fixture.Facing.x, 0f, fixture.Facing.y));
                GameObject placed = Object.Instantiate(fixture.Prefab, parent.TransformPoint(foot), parent.rotation * turn, parent);
                _shells?.Add(room, placed);
                if (placed.GetComponentInChildren<CGD.Loot.LootContainer>(true) != null) SearchableFixtures.Add((room, placed));
            }
        }

        // Inner walls stand centred on the edge between their two tiles; on a ledge, from the
        // lower floor to their height above the higher.
        private void AddPartitions(LevelLayout layout, LevelRoom room, BoxMeshBuilder boxes, BoxMeshBuilder lowCover, Transform parent)
        {
            float tile = layout.TileSize;
            float height = room.WallHeight;
            float thickness = _settings.WallThickness;

            foreach (PartitionEdge edge in room.Structure.Partitions)
            {
                float h = edge.Height > 0f ? Mathf.Min(edge.Height, height) : height;
                (float low, float high) = FloorsEither(layout, edge);
                float top = edge.Height > 0f ? Mathf.Min(high + h, height) : height;
                BoxMeshBuilder pieces = CoverHeights.IsLow(h) ? lowCover : boxes;
                if (edge.Look != null && edge.Gap == WallGap.None)
                {
                    _shells?.Add(room, PlaceLook(layout, edge, low, tile, parent));
                    continue;
                }
                if (edge.Gap == WallGap.None)
                {
                    AddWallPiece(pieces, layout, edge, low, top, tile, thickness);
                    continue;
                }
                // A window or crawlspace: the wall below the opening and the lintel above it.
                AddWallPiece(pieces, layout, edge, low, high + WallGaps.BottomOf(edge.Gap), tile, thickness);
                AddWallPiece(pieces, layout, edge, high + WallGaps.TopOf(edge.Gap), top, tile, thickness);
            }
        }

        // A diagonal wall stands corner to corner across its tile, a little longer than the
        // diagonal so the pieces of a run, and a run and the wall it meets, close up.
        private void AddDiagonals(LevelLayout layout, LevelRoom room, BoxMeshBuilder boxes, BoxMeshBuilder lowCover)
        {
            float tile = layout.TileSize;
            float height = room.WallHeight;
            float thickness = _settings.WallThickness;

            foreach (DiagonalWall wall in room.Structure.Diagonals)
            {
                float floor = layout.FloorHeight(wall.Tile);
                float h = wall.Height > 0f ? Mathf.Min(wall.Height, height - floor) : height - floor;
                Vector2 middle = (wall.From + wall.To) * 0.5f, along = wall.To - wall.From;
                Vector3 centre = new Vector3(middle.x * tile, floor + h * 0.5f, middle.y * tile);
                var size = new Vector3(thickness, h, along.magnitude * tile + thickness);
                (CoverHeights.IsLow(h) ? lowCover : boxes).AddBox(centre, size, Quaternion.LookRotation(new Vector3(along.x, 0f, along.y)));
            }
        }

        // A doorway through an inner wall: the gap is left, with a lintel over it.
        private void AddOpeningLintels(LevelLayout layout, LevelRoom room, BoxMeshBuilder boxes, Transform parent)
        {
            float tile = layout.TileSize;
            float height = room.WallHeight;
            float thickness = _settings.WallThickness;

            foreach (PartitionEdge opening in room.Structure.Openings)
            {
                if (opening.Height <= 0f || opening.Height >= height) continue;
                if (opening.HasDoor) HangDoor(layout, room, opening, parent);

                float bottom = FloorsEither(layout, opening).high + opening.Height;
                if (bottom >= height) continue;
                float lintel = height - bottom;
                Vector3 centre = (layout.TileToLocal(opening.Tile) + layout.TileToLocal(opening.Other)) * 0.5f + Vector3.up * (bottom + lintel * 0.5f);
                Vector3 size = opening.Side.x != 0 ? new Vector3(thickness, lintel, tile + thickness) : new Vector3(tile + thickness, lintel, thickness);
                boxes.AddBox(centre, size);
            }
        }

        // A stretch of inner wall from `bottom` to `top` (metres), centred on its edge; nothing when it has no height.
        private static void AddWallPiece(BoxMeshBuilder pieces, LevelLayout layout, PartitionEdge edge, float bottom, float top, float tile, float thickness)
        {
            if (top - bottom <= 0.01f) return;
            Vector3 centre = (layout.TileToLocal(edge.Tile) + layout.TileToLocal(edge.Other)) * 0.5f + Vector3.up * ((bottom + top) * 0.5f);
            Vector3 size = edge.Side.x != 0 ? new Vector3(thickness, top - bottom, tile + thickness) : new Vector3(tile + thickness, top - bottom, thickness);
            pieces.AddBox(centre, size);
        }

        // A wall drawn as its own piece (PartitionEdge.Look: a fence), standing on the lower floor
        // in the middle of its edge, its length (x) along it, stretched from the kit's 3 m tile to this one.
        private static GameObject PlaceLook(LevelLayout layout, PartitionEdge edge, float floor, float tile, Transform parent)
        {
            const float KitTileMetres = 3f;
            Vector3 foot = (layout.TileToLocal(edge.Tile) + layout.TileToLocal(edge.Other)) * 0.5f + Vector3.up * floor;
            Quaternion across = Quaternion.LookRotation(new Vector3(edge.Side.x, 0f, edge.Side.y));
            GameObject placed = Object.Instantiate(edge.Look, parent.TransformPoint(foot), parent.rotation * across, parent);
            placed.transform.localScale = Vector3.Scale(placed.transform.localScale, new Vector3(tile / KitTileMetres, 1f, 1f));
            return placed;
        }

        // An interactable door in an inner doorway, on the floor, +Z along the wall's normal.
        private void HangDoor(LevelLayout layout, LevelRoom room, PartitionEdge opening, Transform parent)
        {
            GameObject prefab = _settings.InteriorDoorPrefabFor(room);
            if (prefab == null) return;

            Vector3 local = (layout.TileToLocal(opening.Tile) + layout.TileToLocal(opening.Other)) * 0.5f + Vector3.up * FloorsEither(layout, opening).low;
            var outward = new Vector3(opening.Side.x, 0f, opening.Side.y);
            _shells?.Add(room, Object.Instantiate(prefab, parent.TransformPoint(local), parent.rotation * Quaternion.LookRotation(outward), parent));
        }

        // The floors on the two sides of an inner wall, lower first.
        private static (float low, float high) FloorsEither(LevelLayout layout, PartitionEdge edge)
        {
            float a = layout.FloorHeight(edge.Tile), b = layout.FloorHeight(edge.Other);
            return (Mathf.Min(a, b), Mathf.Max(a, b));
        }

        // The lowest floor among the tiles touching a point (a tile's middle, or a corner where four meet).
        private static float LowestFloorAround(LevelLayout layout, Vector2 point)
        {
            float lowest = float.MaxValue;
            for (int dx = -1; dx <= 1; dx += 2)
                for (int dy = -1; dy <= 1; dy += 2)
                {
                    var tile = new Vector2Int(Mathf.FloorToInt(point.x + dx * 0.49f), Mathf.FloorToInt(point.y + dy * 0.49f));
                    if (layout.RoomAt(tile) != null) lowest = Mathf.Min(lowest, layout.FloorHeight(tile));
                }
            return lowest == float.MaxValue ? 0f : lowest;
        }
    }
}
