using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // The generated level's scene hierarchy, laid out like the map so it can be browsed room by room:
    //
    //   Level
    //     Deck 0                    one per deck, at its height
    //       Geometry                floors, walls, wall kit, structure, stairs, ceilings, lights
    //       Connections             doors, door signs, stairwell signs
    //       Hallways                the corridors' furniture
    //       Rooms
    //         Room 12 · Commons     its furniture, keys, terminals, patrol route, encounter, objectives
    //
    // Only a deck has a transform of its own (its height): what is laid out in a deck's frame goes
    // under that deck's containers as it did under the deck, and what is placed at a world position
    // keeps it. The level object stays the frame every placement is worked out in.
    public class LevelHierarchy
    {
        private readonly Dictionary<int, DeckContainers> _decks = new();
        private readonly Dictionary<int, Transform> _rooms = new();

        public LevelHierarchy(Transform level, LevelLayout layout)
        {
            Level = level;
            foreach (int deck in layout.Decks) _decks[deck] = new DeckContainers(level, deck, layout.DeckBase(deck));

            var rooms = new List<LevelRoom>(layout.Rooms.Values);
            rooms.Sort((a, b) => a.Node.Id.CompareTo(b.Node.Id));
            foreach (LevelRoom room in rooms)
                _rooms[room.Node.Id] = Container($"Room {room.Node.Id} · {room.DisplayName}", DeckOf(room.Deck).Rooms);
        }

        // The level object: the frame the layout's local positions are in.
        public Transform Level { get; }

        public Transform Geometry(int deck)    => DeckOf(deck).Geometry;
        public Transform Connections(int deck) => DeckOf(deck).Connections;
        public Transform Hallways(int deck)    => DeckOf(deck).Hallways;

        // Where what stands in a room goes.
        public Transform Room(LevelRoom room) => _rooms[room.Node.Id];

        private DeckContainers DeckOf(int deck) => _decks[deck];

        private static Transform Container(string name, Transform parent)
        {
            var container = new GameObject(name).transform;
            container.SetParent(parent, false);
            return container;
        }

        private sealed class DeckContainers
        {
            public readonly Transform Root, Geometry, Connections, Hallways, Rooms;

            public DeckContainers(Transform level, int deck, float height)
            {
                Root = Container($"Deck {deck}", level);
                Root.localPosition = Vector3.up * height;
                Geometry    = Container("Geometry", Root);
                Connections = Container("Connections", Root);
                Hallways    = Container("Hallways", Root);
                Rooms       = Container("Rooms", Root);
            }
        }
    }
}
