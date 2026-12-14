using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Each room's shell, as LevelGeometryBuilder builds it apart per room: its floors, walls,
    // structure, ceiling, ground, overgrowth, sky dome and the prefabs standing in it (landmark,
    // columns, fixtures, inner doors). Corridors, stairwells and what two rooms share are left out:
    // they are always drawn. RoomCuller hides the shells of rooms the camera can't see into.
    //
    // A shell can only be hidden where nothing shows over the walls: a room open overhead (no
    // ceiling, no sky dome) lets the camera see the walls of taller rooms beside it, which would
    // vanish. So this also records where the level is closed overhead, and CanHide says whether the
    // camera's whole view is.
    public sealed class RoomShells
    {
        private readonly Dictionary<int, List<Renderer>> _renderers = new();
        private readonly HashSet<int> _closedRooms = new();
        private readonly HashSet<(int Deck, Vector2Int Tile)> _closedCorridorTiles = new();

        // The renderers of each room's shell, by room id.
        public IReadOnlyDictionary<int, List<Renderer>> Renderers => _renderers;

        // `room`: ChunkKey.NoRoom (a shared piece) is left out.
        public void Add(int room, Renderer renderer)
        {
            if (room == ChunkKey.NoRoom || renderer == null) return;
            if (!_renderers.TryGetValue(room, out List<Renderer> renderers)) _renderers[room] = renderers = new List<Renderer>();
            renderers.Add(renderer);
        }

        // Every renderer of a prefab placed in `room` (null: shared, left out).
        public void Add(LevelRoom room, GameObject placed)
        {
            if (room == null || placed == null) return;
            foreach (Renderer renderer in placed.GetComponentsInChildren<Renderer>(true)) Add(room.Node.Id, renderer);
        }

        // Nothing is seen over the room's walls: a ceiling over every tile, or a sky dome.
        public void CloseOver(LevelRoom room) => _closedRooms.Add(room.Node.Id);

        public void CloseOverCorridor(int deck, Vector2Int tile) => _closedCorridorTiles.Add((deck, tile));

        // Whether the camera at `local` (the level's own space), seeing into `visible` (RoomPortals),
        // sees nothing over any wall: it stands under a ceiling or a dome, as does every room it sees into.
        public bool CanHide(LevelLayout layout, Vector3 local, HashSet<int> visible)
        {
            LevelRoom room = layout.RoomAtLocal(local);
            bool closedOverCamera = room != null
                ? _closedRooms.Contains(room.Node.Id)
                : _closedCorridorTiles.Contains((layout.DeckAtLocal(local), layout.TileAtLocal(local)));
            if (!closedOverCamera) return false;

            foreach (int seen in visible)
                if (!_closedRooms.Contains(seen)) return false;
            return true;
        }
    }
}
