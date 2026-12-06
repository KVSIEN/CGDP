using System;
using UnityEngine;

namespace CGD.Level
{
    // Where a face lies, whichever way it faces and whatever order its corners come in: its
    // corners snapped to a millimetre and sorted. Two faces with the same place cover exactly the
    // same patch of space (HiddenFaceCuller).
    public readonly struct FacePlace : IEquatable<FacePlace>
    {
        // Snap to a millimetre, so corners worked out along different routes still match.
        private const float Precision = 1000f;

        private readonly Vector3Int _a, _b, _c, _d;
        private readonly int _cornerCount;

        public FacePlace(BoxFace face)
        {
            _cornerCount = face.CornerCount;
            Span<Vector3Int> corners = stackalloc Vector3Int[4];
            for (int i = 0; i < 4; i++)
                corners[i] = i < _cornerCount ? Snap(face.Corner(i)) : Vector3Int.zero;
            Sort(corners.Slice(0, _cornerCount));
            _a = corners[0];
            _b = corners[1];
            _c = corners[2];
            _d = corners[3];
        }

        public bool Equals(FacePlace other) =>
            _cornerCount == other._cornerCount && _a == other._a && _b == other._b && _c == other._c && _d == other._d;

        public override bool Equals(object obj) => obj is FacePlace other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(_cornerCount, _a, _b, _c, _d);

        private static Vector3Int Snap(Vector3 point) =>
            new(Mathf.RoundToInt(point.x * Precision), Mathf.RoundToInt(point.y * Precision), Mathf.RoundToInt(point.z * Precision));

        // Insertion sort by x, then y, then z: at most four corners.
        private static void Sort(Span<Vector3Int> corners)
        {
            for (int i = 1; i < corners.Length; i++)
            {
                Vector3Int corner = corners[i];
                int j = i - 1;
                for (; j >= 0 && Before(corner, corners[j]); j--) corners[j + 1] = corners[j];
                corners[j + 1] = corner;
            }
        }

        private static bool Before(Vector3Int a, Vector3Int b) =>
            a.x != b.x ? a.x < b.x : a.y != b.y ? a.y < b.y : a.z < b.z;
    }
}
