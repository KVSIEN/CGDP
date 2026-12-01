using System;
using UnityEngine;

namespace CGD.Map
{
    // How a map spreads over the ship's decks: storeys stacked one over another, joined by
    // stairwells. The Start room is on deck 0; every link the map is grown along may change deck,
    // as every doorway of the RoomGenerator scene's room may (RoomChoice rolls four links of six
    // up or down a deck), so the route climbs and drops on its way to the Boss and its branches
    // lead up and down to optional rooms. Rooms joined by a connection are never more than a deck
    // apart, and rooms joined by a direct door (a shared wall) always share one. Both bounds 0 =
    // one deck, as maps always were.
    [Serializable]
    public class MapDeckSettings
    {
        // The RoomGenerator scene's odds: Stairs Up, Stairs Down, Stair Core Up and Stair Core
        // Down out of its six doorway links.
        public const float RoomGeneratorLinkChance = 4f / 6f;

        [Tooltip("Decks above the Start room's (deck 0) the map may climb to. With Decks Below 0 = every room on one deck")]
        [SerializeField, Min(0)] private int _decksAbove;
        [Tooltip("Decks below the Start room's the map may go down to")]
        [SerializeField, Min(0)] private int _decksBelow;
        [Tooltip("The chance each link the map is grown along changes deck, a deck up or down by a stairwell or a stair core: the main path's links (never the one out of Start or the one into its last room) and every link out to a room off it. 0.67 = as often as the RoomGenerator scene's doorways")]
        [SerializeField, Range(0f, 1f)] private float _linkChance = RoomGeneratorLinkChance;

        public MapDeckSettings() { }

        public MapDeckSettings(int decksAbove, int decksBelow, float linkChance)
        {
            _decksAbove = Mathf.Max(0, decksAbove);
            _decksBelow = Mathf.Max(0, decksBelow);
            _linkChance = Mathf.Clamp01(linkChance);
        }

        public int   HighestDeck => MapNode.StartDeck + _decksAbove;
        public int   LowestDeck  => MapNode.StartDeck - _decksBelow;
        public float LinkChance  => _linkChance;
        public bool  HasDecks    => _decksAbove > 0 || _decksBelow > 0;
    }
}
