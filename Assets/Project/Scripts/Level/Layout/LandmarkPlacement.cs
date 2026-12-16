using System.Collections.Generic;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Fitting a hand-built landmark room (LandmarkRoomDefinition) into the area a node's cells
    // offer: which quarter turn leaves a doorway for every connection and faces them best.
    internal static class LandmarkPlacement
    {
        // The landmark's footprint, turned by whichever quarter turns fit the area and leave a
        // doorway for every connection; of those, the one whose doorways face the most connected
        // rooms (`toward`: the side each connection leaves by). Ties are rolled from `random`,
        // which a landmark with one best turn never touches.
        public static bool TryPlace(LandmarkRoomDefinition landmark, RectInt area, int connections, IReadOnlyList<Vector2Int> toward,
                                             RandomStream random, out RoomFootprint footprint, out int turns)
        {
            footprint = null;
            turns = 0;
            Vector2Int size = landmark.SizeTiles;
            if (size.x < 1 || size.y < 1) return false;

            var best = new List<(int turns, RoomFootprint footprint)>();
            int bestScore = -1;
            for (int turn = 0; turn < (landmark.CanTurn ? 4 : 1); turn++)
            {
                Vector2Int turned = LandmarkTurn.Size(size, turn);
                if (turned.x > area.width || turned.y > area.height) continue;

                RoomFootprint candidate = TurnedFootprint(landmark, area, turn);
                if (candidate.Sockets.Count < connections) continue;

                int score = DoorsFacing(candidate, toward);
                if (score > bestScore)
                {
                    bestScore = score;
                    best.Clear();
                }
                if (score == bestScore) best.Add((turn, candidate));
            }
            if (best.Count == 0) return false;

            (turns, footprint) = best.Count == 1 ? best[0] : random.Pick(best);
            return true;
        }

        private static RoomFootprint TurnedFootprint(LandmarkRoomDefinition landmark, RectInt area, int turns)
        {
            Vector2Int size = LandmarkTurn.Size(landmark.SizeTiles, turns);
            var origin = new Vector2Int(area.xMin + (area.width - size.x) / 2, area.yMin + (area.height - size.y) / 2);
            var sockets = new List<DoorSocket>();
            foreach (LandmarkDoorway doorway in landmark.Doorways)
            {
                Vector2Int tile = LandmarkTurn.Tile(doorway.Tile, landmark.SizeTiles, turns);
                sockets.Add(new DoorSocket(origin + tile, LandmarkDoorway.OutwardOf(LandmarkTurn.Side(doorway.Side, turns))));
            }
            return RoomFootprint.Rectangle(new RectInt(origin, size), sockets);
        }

        // How many of the connections have a doorway on the side they leave by.
        private static int DoorsFacing(RoomFootprint footprint, IReadOnlyList<Vector2Int> toward)
        {
            int score = 0;
            var used = new List<DoorSocket>();
            foreach (Vector2Int direction in toward)
                foreach (DoorSocket socket in footprint.Sockets)
                {
                    if (socket.Outward != direction || used.Contains(socket)) continue;
                    used.Add(socket);
                    score++;
                    break;
                }
            return score;
        }
    }
}
