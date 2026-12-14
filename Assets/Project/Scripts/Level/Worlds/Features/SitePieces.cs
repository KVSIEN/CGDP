using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // The piece log: what a feature put up on a site, read off a copy of the room it was built on
    // (WorldSite.TryOnCopy), so a wrapper can build something else from it. RuinedFeature stands
    // the same walls fallen, the columns as stumps and only some of the props. Read as the
    // difference between the room before and the copy after, it holds for any feature, without
    // each part having to report what it built. Raised floor (a tower's top, RaisedFeature) is
    // carried with the level it stood on; doorways, spaces (and their roofs), ladders, lifts and blocks
    // of solid are not: a wrapper builds its own from what is here.
    public sealed class SitePieces
    {
        private readonly List<PartitionEdge> _walls = new();
        private readonly List<StructurePillar> _pillars = new();
        private readonly List<(StructureFixture fixture, float height)> _props = new();
        private readonly List<RectInt> _built = new();
        private readonly List<(ElevatedArea area, int floor)> _raised = new();

        internal SitePieces(RoomStructure before, RoomStructure after, IReadOnlyList<RectInt> builtBefore, IReadOnlyList<RectInt> builtAfter)
        {
            // Every list only grows (a wall raised over one already standing replaces it in place),
            // so what was added follows what was there.
            for (int i = before.Partitions.Count; i < after.Partitions.Count; i++)
                if (!before.IsPartitioned(after.Partitions[i].Tile, after.Partitions[i].Other)) _walls.Add(after.Partitions[i]);
            for (int i = before.Pillars.Count; i < after.Pillars.Count; i++)
                if (!after.Pillars[i].Block) _pillars.Add(after.Pillars[i]);
            for (int i = before.Fixtures.Count; i < after.Fixtures.Count; i++)
            {
                StructureFixture fixture = after.Fixtures[i];
                var tile = new Vector2Int(Mathf.FloorToInt(fixture.Position.x), Mathf.FloorToInt(fixture.Position.y));
                if (after.Has(tile, RoomTileTags.Prop) && !before.Has(tile, RoomTileTags.Prop)) _props.Add((fixture, after.PropHeightAt(tile)));
            }
            for (int i = builtBefore.Count; i < builtAfter.Count; i++) _built.Add(builtAfter[i]);
            for (int i = before.Elevations.Count; i < after.Elevations.Count; i++)
                _raised.Add((after.Elevations[i], before.LevelOf(after.Elevations[i].Tiles[0])));
        }

        // The inner walls it raised (doorways not among them).
        public IReadOnlyList<PartitionEdge> Walls => _walls;
        // The columns it stood (not blocks of solid).
        public IReadOnlyList<StructurePillar> Pillars => _pillars;
        // The props it stood on a tile of their own (StructureFixture), each with how tall it stands.
        public IReadOnlyList<(StructureFixture fixture, float height)> Props => _props;
        // The rectangles it noted as built on, which later sites keep apart from.
        public IReadOnlyList<RectInt> Built => _built;
        // The raised floor it laid, each with the level of the floor it stood on.
        public IReadOnlyList<(ElevatedArea area, int floor)> Raised => _raised;

        public bool IsEmpty => _walls.Count == 0 && _pillars.Count == 0 && _props.Count == 0 && _raised.Count == 0;

        // The walls in straight lines, each line's edges end to end (a gap where none stood
        // breaks it), as the tile on one side and the tile on the other.
        public List<IReadOnlyList<(Vector2Int inside, Vector2Int outside)>> WallLines()
        {
            var sorted = new List<PartitionEdge>(_walls);
            sorted.Sort(CompareAlongLines);

            var lines = new List<IReadOnlyList<(Vector2Int, Vector2Int)>>();
            List<(Vector2Int, Vector2Int)> line = null;
            for (int i = 0; i < sorted.Count; i++)
            {
                if (line == null || !Follows(sorted[i - 1], sorted[i])) lines.Add(line = new List<(Vector2Int, Vector2Int)>());
                line.Add((sorted[i].Tile, sorted[i].Other));
            }
            return lines;
        }

        // An edge's line is the row (for a wall between a tile and the one above it) or column
        // (between a tile and the one to its right) it lies along; edges sort by line, then along it.
        private static int CompareAlongLines(PartitionEdge a, PartitionEdge b)
        {
            int bySide = a.Side.y.CompareTo(b.Side.y);
            if (bySide != 0) return bySide;
            int byLine = Line(a).CompareTo(Line(b));
            return byLine != 0 ? byLine : Along(a).CompareTo(Along(b));
        }

        private static bool Follows(PartitionEdge previous, PartitionEdge next) =>
            previous.Side == next.Side && Line(previous) == Line(next) && Along(next) == Along(previous) + 1;

        private static int Line(PartitionEdge edge)  => edge.Side.y != 0 ? edge.Tile.y : edge.Tile.x;
        private static int Along(PartitionEdge edge) => edge.Side.y != 0 ? edge.Tile.x : edge.Tile.y;
    }
}
