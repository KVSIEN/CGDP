using System;
using CGD.Core;
using UnityEngine;

namespace CGD.Map
{
    // How a map spreads over the ship's decks: storeys stacked one over another, joined by
    // stairwells. The Start room is on deck 0; the main path changes deck now and then on its way
    // to the Boss, and some branches off it lead up or down to optional rooms on another deck.
    // Rooms joined by a connection are never more than a deck apart, and rooms joined by a direct
    // door (a shared wall) always share one. Both bounds 0 = one deck, as maps always were.
    [Serializable]
    public class MapDeckSettings
    {
        [Tooltip("Decks above the Start room's (deck 0) the map may climb to. With Decks Below 0 = every room on one deck")]
        [SerializeField, Min(0)] private int _decksAbove;
        [Tooltip("Decks below the Start room's the map may go down to")]
        [SerializeField, Min(0)] private int _decksBelow;
        [Tooltip("Times the main path changes deck between Start and Boss, each a deck up or down by a stairwell. Never on the way out of Start or into the main path's last room")]
        [SerializeField] private IntRange _routeChanges = new(1, 2);
        [Tooltip("The chance a branch off the main path leads to another deck from its first room on: optional rooms up or down a stairwell")]
        [SerializeField, Range(0f, 1f)] private float _branchChance = 0.4f;

        public MapDeckSettings() { }

        public MapDeckSettings(int decksAbove, int decksBelow, IntRange routeChanges, float branchChance)
        {
            _decksAbove   = Mathf.Max(0, decksAbove);
            _decksBelow   = Mathf.Max(0, decksBelow);
            _routeChanges = routeChanges;
            _branchChance = Mathf.Clamp01(branchChance);
        }

        public int      HighestDeck  => MapNode.StartDeck + _decksAbove;
        public int      LowestDeck   => MapNode.StartDeck - _decksBelow;
        public IntRange RouteChanges => _routeChanges;
        public float    BranchChance => _branchChance;
        public bool     HasDecks     => _decksAbove > 0 || _decksBelow > 0;
    }
}
