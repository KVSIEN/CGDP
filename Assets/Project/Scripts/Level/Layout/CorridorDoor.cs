using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // A doorway a corridor may leave a room by: one of its footprint's door sockets (CorridorDoors
    // picks them), and the corridor's first tiles beyond it.
    internal readonly struct CorridorDoor
    {
        // A slanted doorway's corridor leaves on the diagonal this many steps before it is routed.
        public const int ThroatSteps = 2;

        public CorridorDoor(LevelRoom room, DoorSocket socket)
        {
            Room    = room;
            Inside  = socket.Inside;
            Outside = socket.Outside;
            Slant   = socket.Slant;
            Throat  = socket.Throat(ThroatSteps);
        }

        public LevelRoom  Room    { get; }
        public Vector2Int Inside  { get; }
        public Vector2Int Outside { get; }
        public Vector2Int Slant   { get; }
        // The corridor's first tiles from Outside: just Outside on a straight wall; on a slanted
        // one a staircase out along the diagonal (DoorSocket.Throat), the route going on from its end.
        public List<Vector2Int> Throat { get; }
        public Vector2Int ThroatEnd => Throat[Throat.Count - 1];
        // A doorway in a straight wall: what a corridor to a stairwell or a hall leaves by.
        public bool Straight => Throat.Count == 1;
    }
}
