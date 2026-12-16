using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Pillars, blocks, fixtures and the world features tried in the room.
    public partial class RoomStructure
    {
        // A free-standing pillar takes the tile it stands on, which must be open and not cut
        // the room in two. One set into the walls (freeStanding = false) takes no floor. A height
        // under the room's wall height makes a broken stump.
        public bool TryAddPillar(Vector2 position, float width, GameObject prefab, bool freeStanding = true, float height = 0f)
        {
            var tile = new Vector2Int(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
            if (freeStanding)
            {
                if (!IsOpen(tile) || !TryClaim(new[] { tile }, RoomTileTags.Structure)) return false;
            }
            _pillars.Add(new StructurePillar(position, width, prefab, height, freeStanding));
            return true;
        }

        // A block of solid filling `tile` (StructurePillar.Block: a cave's rock), on open floor and
        // only where the room stays whole. Unlike a column it stays put when walls go up beside it.
        public bool TryAddBlock(Vector2Int tile, float width, GameObject prefab) => TryAddBlocks(new[] { tile }, width, prefab);

        // Blocks filling every one of `tiles` (TryAddBlock), all together or none: a tower's core.
        public bool TryAddBlocks(IReadOnlyList<Vector2Int> tiles, float width, GameObject prefab)
        {
            foreach (Vector2Int tile in tiles)
                if (!IsOpen(tile)) return false;
            if (!TryClaim(tiles, RoomTileTags.Structure)) return false;
            foreach (Vector2Int tile in tiles)
            {
                _pillars.Add(new StructurePillar(tile + Vector2.one * 0.5f, width, prefab, block: true));
                _blocks[IndexOf(tile)] = true;
            }
            return true;
        }

        // Takes blocks put up by TryAddBlocks down again, freeing their floor: for a piece that
        // turned out not to fit after its blocks stood.
        public void RemoveBlocks(IReadOnlyList<Vector2Int> tiles)
        {
            Release(tiles, RoomTileTags.Structure);
            foreach (Vector2Int tile in tiles)
            {
                _blocks[IndexOf(tile)] = false;
                _pillars.RemoveAll(pillar => pillar.Block && pillar.Position == tile + Vector2.one * 0.5f);
            }
        }

        // The world features its sites tried to build, in order (WorldSite.TryBuild).
        public IReadOnlyList<FeatureTry> Features => _features;

        // Notes a feature a site tried, and whether it stood.
        public void NoteFeature(WorldFeature feature, SiteSlot slot, bool stood) => _features.Add(new FeatureTry(feature, slot, stood));

        // A prop stood at a set spot (StructureFixture). It takes no floor: the caller keeps what it needs clear.
        public void AddFixture(StructureFixture fixture) => _fixtures.Add(fixture);

        // Whether a fixture already stands in `tile`: on its floor, over it or on one of its
        // walls. Fixtures that take no floor (a gate over a path, pipes on an alley's wall) are
        // only found this way, so two features laying along the same tiles don't stand one in the other.
        public bool HasFixtureIn(Vector2Int tile)
        {
            foreach (StructureFixture fixture in _fixtures)
                if (Vector2Int.FloorToInt(fixture.Position) == tile) return true;
            return false;
        }

        // A prop of `height` metres stood on the middle of `tile`, a tile it has claimed (TryClaim
        // with Prop), its +Z toward `facing`: seen over or cover, as its height says.
        public void StandFixture(Vector2Int tile, Vector2Int facing, GameObject prefab, float height)
        {
            SetPropHeight(tile, height);
            AddFixture(new StructureFixture(tile + Vector2.one * 0.5f, facing, prefab));
        }

        // Moves the free-standing columns a full-height inner or 45° wall passes closer to than a
        // tile from their middle: a column squeezed against a wall reads as a mistake, never as
        // built. Each steps to the nearest open floor clear of walls and other columns, on its own
        // floor level, as long as the room stays whole; one with nowhere to go is taken away, its
        // tile free floor again. Low walls and counters may run past a column, as a row of slot
        // banks does. Returns how many were taken away.
        public int MovePillarsOffWalls()
        {
            int removed = 0;
            for (int i = _pillars.Count - 1; i >= 0; i--)
            {
                StructurePillar pillar = _pillars[i];
                if (!pillar.FreeStanding || pillar.Block || !HasWallWithin(pillar.Position, PillarWallReach)) continue;
                Vector2Int from = Vector2Int.FloorToInt(pillar.Position);
                Release(new[] { from }, RoomTileTags.Structure);
                if (TryFindPillarStep(pillar, i, LevelOf(from), out Vector2 to))
                {
                    _pillars[i] = new StructurePillar(to, pillar.Width, pillar.Prefab, pillar.Height);
                    continue;
                }
                _pillars.RemoveAt(i);
                removed++;
            }
            return removed;
        }

        // How close a full-height wall may pass to a column's middle, in tiles.
        private const float PillarWallReach = 1f;
        // How close two columns may stand once one has moved, middle to middle.
        private const float PillarSpacing = 1.5f;

        // Nearest first, and among equally near the step leaving the column farthest from a wall.
        private static readonly Vector2Int[][] PillarSteps =
        {
            new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right },
            new[] { new Vector2Int(1, 1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(-1, -1) },
            new[] { new Vector2Int(0, 2), new Vector2Int(0, -2), new Vector2Int(-2, 0), new Vector2Int(2, 0) },
        };

        // Claims the tile it steps to.
        private bool TryFindPillarStep(StructurePillar pillar, int index, int level, out Vector2 to)
        {
            foreach (Vector2Int[] ring in PillarSteps)
            {
                to = default;
                float clearest = 0f;
                foreach (Vector2Int step in ring)
                {
                    Vector2 at = pillar.Position + step;
                    Vector2Int tile = Vector2Int.FloorToInt(at);
                    if (!IsOpen(tile) || Has(tile, RoomTileTags.Edge) || LevelOf(tile) != level || HasPillarNear(at, index)) continue;
                    float clear = WallDistance(at);
                    if (clear >= PillarWallReach && clear > clearest) { clearest = clear; to = at; }
                }
                if (clearest > 0f && TryClaim(new[] { Vector2Int.FloorToInt(to) }, RoomTileTags.Structure)) return true;
            }
            to = default;
            return false;
        }

        private bool HasPillarNear(Vector2 point, int except)
        {
            for (int i = 0; i < _pillars.Count; i++)
                if (i != except && _pillars[i].FreeStanding && Vector2.Distance(_pillars[i].Position, point) < PillarSpacing) return true;
            return false;
        }

        // Whether a full-height inner or 45° wall passes within `reach` tiles of a point.
        private bool HasWallWithin(Vector2 point, float reach) => WallDistance(point) < reach;

        // How far the nearest full-height inner or 45° wall passes from a point, in tiles; infinite with none.
        private float WallDistance(Vector2 point)
        {
            float nearest = float.PositiveInfinity;
            foreach (PartitionEdge edge in _partitions)
            {
                if (CoverHeights.IsLow(edge.Height)) continue;
                // The edge between the two tiles: one tile long, on their shared side.
                Vector2 middle = (Vector2)(edge.Tile + edge.Other) * 0.5f + Vector2.one * 0.5f;
                var along = new Vector2(edge.Side.y, edge.Side.x) * 0.5f;
                nearest = Mathf.Min(nearest, DistanceToSegment(point, middle - along, middle + along));
            }
            foreach (DiagonalWall wall in _diagonals)
                if (!CoverHeights.IsLow(wall.Height)) nearest = Mathf.Min(nearest, DistanceToSegment(point, wall.From, wall.To));
            return nearest;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 from, Vector2 to)
        {
            Vector2 along = to - from;
            float t = Mathf.Clamp01(Vector2.Dot(point - from, along) / along.sqrMagnitude);
            return Vector2.Distance(point, from + along * t);
        }
    }
}
