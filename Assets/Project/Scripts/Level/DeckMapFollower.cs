using System.Collections.Generic;
using UnityEngine;
using CGD.WorldMap;

namespace CGD.Level
{
    // On a level of several decks: shows the world map and minimap the floor plan of the deck
    // the player stands on, swapping it as they climb or go down a stairwell. Added and started
    // by LevelBuilder.
    public class DeckMapFollower : MonoBehaviour
    {
        private LevelLayout _layout;
        private Transform _level;
        private Transform _player;
        private WorldMapArea _map;
        private IReadOnlyDictionary<int, Texture> _plans;
        private int _shown = int.MinValue;

        public void Begin(LevelLayout layout, Transform level, Transform player, WorldMapArea map, IReadOnlyDictionary<int, Texture> plans)
        {
            _layout = layout;
            _level  = level;
            _player = player;
            _map    = map;
            _plans  = plans;
        }

        // After WorldMapArea.Start, which builds the first background.
        private void LateUpdate()
        {
            if (_player == null || _map == null || _plans == null) return;

            int deck = _layout.DeckAtLocal(_level.InverseTransformPoint(_player.position));
            if (deck == _shown || !_plans.TryGetValue(deck, out Texture plan)) return;
            _map.SwapBackground(plan);
            _shown = deck;
        }
    }
}
