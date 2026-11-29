using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // A set of tiles for each deck, made the first time a deck is asked for: what the layout's
    // builders track per deck while they place rooms and corridors (claimed cells, tiles blocked
    // or reserved), since rooms on different decks may stand over the same tiles.
    internal sealed class DeckTileSets
    {
        private readonly Dictionary<int, HashSet<Vector2Int>> _sets = new();

        public HashSet<Vector2Int> On(int deck)
        {
            if (!_sets.TryGetValue(deck, out HashSet<Vector2Int> tiles)) _sets[deck] = tiles = new HashSet<Vector2Int>();
            return tiles;
        }
    }
}
