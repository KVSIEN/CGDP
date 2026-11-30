using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Where a level's hallway pieces stand (HallwayDensity): on a corridor's straight runs, backed
    // against a stretch of plain wall, never on its end tiles (its doorways and their throats), a
    // flight of stairs, a tile two corridors cross, or beside a stairwell's shaft, so a piece never
    // narrows a doorway or the climb. Per corridor, in this order: a cache nearest a straight
    // stairwell's shaft, a supply case on a long one, then searchable pieces by the length of its wall, all
    // kept Spacing tiles apart. Each corridor draws from its own stream, so one corridor's pieces
    // never move another's. Pure: the same layout, density and seed give the same spots.
    public static class HallwayPlanner
    {
        // Tiles at each end of a corridor kept clear.
        private const int EndTiles = 1;

        private readonly struct Candidate
        {
            public Candidate(int index, Vector2Int wall)
            {
                Index = index;
                Wall  = wall;
            }

            public int        Index { get; }
            public Vector2Int Wall  { get; }
        }

        public static List<HallwaySpot> Plan(LevelLayout layout, HallwayDensity density, Seed seed)
        {
            var spots = new List<HallwaySpot>();
            if (layout == null || density == null) return spots;

            HashSet<(int, Vector2Int)> crossed = CrossedTiles(layout);
            HashSet<(int, Vector2Int)> shafts = ShaftTiles(layout);
            var candidates = new List<Candidate>();
            var used = new List<int>();
            int corridorIndex = 0;
            foreach (LevelCorridor corridor in layout.Corridors)
            {
                RandomStream random = seed.Derive(corridorIndex++).Stream();
                // Every draw is made whatever it is for, so a corridor's spots don't shift with its options.
                bool cache = random.Chance(density.StairwellCacheChance);
                bool emergency = random.Chance(density.EmergencyChance);
                float remainder = random.Value;
                if (corridor.Tiles.Count < density.MinCorridorTiles) continue;

                FindCandidates(layout, corridor, crossed, shafts, candidates);
                if (candidates.Count == 0) continue;
                used.Clear();

                // A switchback keeps its cache in the nook under its upper flight instead (below).
                if (cache && layout.StairwellOf(corridor.Connection) is { Switchback: false } stairwell)
                    TakeNearestTo(EntryIndex(corridor, stairwell), corridor, candidates, used, density.Spacing, HallwayPieceKind.StairwellCache, spots);

                random.Shuffle(candidates);
                if (emergency && corridor.Tiles.Count >= density.EmergencyMinTiles)
                    TakeFirstFree(corridor, candidates, used, density.Spacing, HallwayPieceKind.Emergency, spots);

                float wanted = DistinctTiles(candidates) / density.TilesPerPiece;
                int count = (int)wanted + (remainder < wanted - (int)wanted ? 1 : 0);
                for (int i = 0; i < count; i++)
                    if (!TakeFirstFree(corridor, candidates, used, density.Spacing, HallwayPieceKind.Search, spots)) break;
            }

            AddNookCaches(layout, density, seed.Derive("nooks"), spots);
            AddLookouts(layout, density, seed.Derive("lookouts"), spots);
            return spots;
        }

        // A cache, by chance, in each turning stairwell, on the lower deck's floor (StairwellGeometryBuilder):
        // a switchback's in the nook under its upper flight, backed against the wall under the far end
        // of its landing; an open well's at the bottom of the well against the landing's block, where
        // it is seen from the flights above, a lure down the well.
        private static void AddNookCaches(LevelLayout layout, HallwayDensity density, Seed seed, List<HallwaySpot> spots)
        {
            int index = 0;
            foreach (LevelStairwell stairwell in layout.Stairwells)
            {
                bool cache = seed.Derive(index++).Stream().Chance(density.StairwellCacheChance);
                if (!cache || !stairwell.Switchback) continue;
                if (stairwell.OpenWell)
                {
                    foreach (Vector2Int tile in stairwell.Shaft.allPositionsWithin)
                        if (stairwell.InWell(tile) && stairwell.DepthOf(tile) == stairwell.LaneLength - 1)
                            spots.Add(new HallwaySpot(stairwell.Connection, stairwell.LowerDeck, tile, stairwell.Inward, HallwayPieceKind.StairwellCache));
                    continue;
                }
                foreach (Vector2Int tile in stairwell.Landing.allPositionsWithin)
                {
                    if (stairwell.InFirstLane(tile)) continue;
                    spots.Add(new HallwaySpot(stairwell.Connection, stairwell.LowerDeck, tile, stairwell.Inward, HallwayPieceKind.StairwellCache));
                    break;
                }
            }
        }

        // A cache, by chance, at the far end of each gallery's deck (the middle of one with a stair at
        // both ends, or with a lift), up on the deck against the wall: something to climb up for.
        private static void AddLookouts(LevelLayout layout, HallwayDensity density, Seed seed, List<HallwaySpot> spots)
        {
            foreach (LevelRoom room in layout.Rooms.Values)
            {
                if (room.Structure == null) continue;
                for (int i = 0; i < room.Structure.Galleries.Count; i++)
                {
                    Gallery gallery = room.Structure.Galleries[i];
                    if (!seed.Derive(room.Node.Id).Derive(i).Stream().Chance(density.LookoutChance) || gallery.Deck.Count == 0) continue;
                    // A hall's doorway onto the deck above opens onto its gallery: its deck is the way through.
                    if (CarriesADoorway(layout, room, gallery)) continue;
                    // Not at the deck's end by a lift: its call panel and the way onto the cab are there.
                    Vector2Int tile = gallery.StairsBothEnds || gallery.HasLift ? gallery.Deck[gallery.Deck.Count / 2] : gallery.Deck[gallery.Deck.Count - 1];
                    spots.Add(new HallwaySpot(null, room.Deck, tile, gallery.Wall, HallwayPieceKind.Lookout, room, RoomElevation.HeightOf(gallery.Level)));
                }
            }
        }

        private static bool CarriesADoorway(LevelLayout layout, LevelRoom room, Gallery gallery)
        {
            foreach (LevelDoorway doorway in layout.Doorways)
                if (doorway.Room == room && doorway.OpensOnDeckAbove && gallery == room.Structure.GalleryAbove(doorway.RoomTile)) return true;
            return false;
        }

        // Each straight run tile of the corridor with plain wall on a side, once per such side.
        private static void FindCandidates(LevelLayout layout, LevelCorridor corridor, HashSet<(int, Vector2Int)> crossed,
                                           HashSet<(int, Vector2Int)> shafts, List<Candidate> candidates)
        {
            candidates.Clear();
            IReadOnlyList<Vector2Int> tiles = corridor.Tiles;
            int deck = corridor.Deck;
            for (int i = EndTiles; i < tiles.Count - EndTiles; i++)
            {
                Vector2Int tile = tiles[i], along = tiles[i + 1] - tile;
                if (along != tile - tiles[i - 1] || Mathf.Abs(along.x) + Mathf.Abs(along.y) != 1) continue;
                if (crossed.Contains((deck, tile)) || layout.TryGetCorridorFlight(deck, tile, out _)) continue;
                if (layout.CorridorLevelOf(deck, tiles[i - 1]) != layout.CorridorLevelOf(deck, tile)
                    || layout.CorridorLevelOf(deck, tiles[i + 1]) != layout.CorridorLevelOf(deck, tile)) continue;

                foreach (Vector2Int wall in new[] { new Vector2Int(-along.y, along.x), new Vector2Int(along.y, -along.x) })
                    if (IsPlainWall(layout, deck, tile + wall, along, shafts)) candidates.Add(new Candidate(i, wall));
            }
        }

        // Wall on this tile and on both tiles beside it along the run: no doorway, opening or shaft at the piece's back or ends.
        private static bool IsPlainWall(LevelLayout layout, int deck, Vector2Int behind, Vector2Int along, HashSet<(int, Vector2Int)> shafts)
        {
            for (int step = -1; step <= 1; step++)
            {
                Vector2Int tile = behind + along * step;
                if (layout.IsWalkable(deck, tile) || shafts.Contains((deck, tile))) return false;
            }
            return true;
        }

        private static void TakeNearestTo(int target, LevelCorridor corridor, List<Candidate> candidates, List<int> used, int spacing,
                                          HallwayPieceKind kind, List<HallwaySpot> spots)
        {
            int best = -1;
            for (int i = 0; i < candidates.Count; i++)
                if (best < 0 || Mathf.Abs(candidates[i].Index - target) < Mathf.Abs(candidates[best].Index - target)) best = i;
            if (best >= 0 && IsFree(candidates[best].Index, used, spacing)) Take(candidates[best], corridor, used, kind, spots);
        }

        private static bool TakeFirstFree(LevelCorridor corridor, List<Candidate> candidates, List<int> used, int spacing,
                                          HallwayPieceKind kind, List<HallwaySpot> spots)
        {
            foreach (Candidate candidate in candidates)
            {
                if (!IsFree(candidate.Index, used, spacing)) continue;
                Take(candidate, corridor, used, kind, spots);
                return true;
            }
            return false;
        }

        private static void Take(Candidate candidate, LevelCorridor corridor, List<int> used, HallwayPieceKind kind, List<HallwaySpot> spots)
        {
            used.Add(candidate.Index);
            spots.Add(new HallwaySpot(corridor.Connection, corridor.Deck, corridor.Tiles[candidate.Index], candidate.Wall, kind));
        }

        private static bool IsFree(int index, List<int> used, int spacing)
        {
            foreach (int other in used)
                if (Mathf.Abs(other - index) < spacing) return false;
            return true;
        }

        private static int DistinctTiles(List<Candidate> candidates)
        {
            var tiles = new HashSet<int>();
            foreach (Candidate candidate in candidates) tiles.Add(candidate.Index);
            return tiles.Count;
        }

        // The index along the corridor of the end that meets the stairwell's shaft.
        private static int EntryIndex(LevelCorridor corridor, LevelStairwell stairwell)
        {
            Vector2Int entry = corridor.Deck == stairwell.LowerDeck ? stairwell.LowerEntry : stairwell.UpperEntry;
            IReadOnlyList<Vector2Int> tiles = corridor.Tiles;
            int first = (tiles[0] - entry).sqrMagnitude, last = (tiles[tiles.Count - 1] - entry).sqrMagnitude;
            return first <= last ? 0 : tiles.Count - 1;
        }

        // Per deck, the tiles more than one corridor runs over.
        private static HashSet<(int, Vector2Int)> CrossedTiles(LevelLayout layout)
        {
            var seen = new HashSet<(int, Vector2Int)>();
            var crossed = new HashSet<(int, Vector2Int)>();
            foreach (LevelCorridor corridor in layout.Corridors)
                foreach (Vector2Int tile in corridor.Tiles)
                    if (!seen.Add((corridor.Deck, tile))) crossed.Add((corridor.Deck, tile));
            return crossed;
        }

        // Every stairwell's shaft, on both its decks.
        private static HashSet<(int, Vector2Int)> ShaftTiles(LevelLayout layout)
        {
            var shafts = new HashSet<(int, Vector2Int)>();
            foreach (LevelStairwell stairwell in layout.Stairwells)
                foreach (Vector2Int tile in stairwell.Shaft.allPositionsWithin)
                {
                    shafts.Add((stairwell.LowerDeck, tile));
                    shafts.Add((stairwell.UpperDeck, tile));
                }
            return shafts;
        }
    }
}
