using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // A room standing on solid stone over an outdoor room of the deck below (CastleKeeps): the
    // tiles of the lower room under it are cut out of that room's floor and built as one block from
    // the ground up to the upper room's floor, a castle keep rather than a building in the air. A
    // link between the two climbs the keep's wall on an outside stair (DeckLinkBuilder), whose
    // landing at the top is a keep tile too.
    public sealed class LevelKeep
    {
        private readonly List<Vector2Int> _tiles = new();

        public LevelKeep(LevelRoom lower, LevelRoom upper)
        {
            Lower = lower;
            Upper = upper;
        }

        // The outdoor room the keep stands in, and the room standing on it a deck up.
        public LevelRoom Lower { get; }
        public LevelRoom Upper { get; }
        public IReadOnlyList<Vector2Int> Tiles => _tiles;

        internal void Add(IEnumerable<Vector2Int> tiles) => _tiles.AddRange(tiles);
    }
}
