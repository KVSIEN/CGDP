using System.Collections.Generic;
using CGD.Factions;

namespace CGD.Level
{
    // The box-built pieces of one deck while LevelGeometryBuilder lays them: a BoxMeshBuilder per
    // part, each drawn in one material and made into its own part of the level.
    internal sealed class DeckSolids
    {
        private readonly float _chunkSize;
        private readonly Dictionary<FactionDefinition, BoxMeshBuilder> _factionFloors = new();

        public DeckSolids(float chunkSize)
        {
            _chunkSize     = chunkSize;
            RoomFloors     = new BoxMeshBuilder(chunkSize);
            CorridorFloors = new BoxMeshBuilder(chunkSize);
            Walls          = new BoxMeshBuilder(chunkSize);
            WallInfill     = new BoxMeshBuilder(chunkSize);
            Structure     = new BoxMeshBuilder(chunkSize);
            LowCover       = new BoxMeshBuilder(chunkSize);
            Stairs         = new BoxMeshBuilder(chunkSize);
            Slopes         = new BoxMeshBuilder(chunkSize);
            Railings       = new BoxMeshBuilder(chunkSize);
            Decks          = new BoxMeshBuilder(chunkSize);
        }

        public BoxMeshBuilder RoomFloors     { get; }
        public BoxMeshBuilder CorridorFloors { get; }
        public BoxMeshBuilder Walls          { get; }
        // Wall pieces off the wall plan (lintels, sills, ceiling steps, windows between rooms): a
        // wall kit has no pieces for them, so they are drawn even when the kit draws the walls.
        public BoxMeshBuilder WallInfill     { get; }
        // Full-height pillars and inner walls.
        public BoxMeshBuilder Structure      { get; }
        // Structure short enough to shoot over (CoverHeights).
        public BoxMeshBuilder LowCover       { get; }
        public BoxMeshBuilder Stairs         { get; }
        public BoxMeshBuilder Slopes         { get; }
        public BoxMeshBuilder Railings       { get; }
        public BoxMeshBuilder Decks          { get; }

        // The floors of the rooms each faction holds, drawn in its tint.
        public IReadOnlyDictionary<FactionDefinition, BoxMeshBuilder> FactionFloors => _factionFloors;

        // The floors of a room held by `faction` (null or untinted: the plain room floors).
        public BoxMeshBuilder FloorsOf(FactionDefinition faction)
        {
            if (faction == null || faction.FloorTint <= 0f) return RoomFloors;
            if (!_factionFloors.TryGetValue(faction, out BoxMeshBuilder floors))
                _factionFloors[faction] = floors = new BoxMeshBuilder(_chunkSize);
            return floors;
        }

        // Every part that is drawn, for HiddenFaceCuller; the walls only when `wallsDrawn` (a wall
        // kit draws them instead, and a face hidden against an undrawn wall would leave a hole).
        public List<BoxMeshBuilder> Drawn(bool wallsDrawn)
        {
            var drawn = new List<BoxMeshBuilder> { RoomFloors, CorridorFloors, WallInfill, Structure, LowCover, Stairs, Slopes, Railings, Decks };
            drawn.AddRange(_factionFloors.Values);
            if (wallsDrawn) drawn.Add(Walls);
            return drawn;
        }
    }
}
