using UnityEngine;

namespace CGD.Level
{
    // One flat face of a box or prism that BoxMeshBuilder collects: a quad (four corners) or a
    // triangle (three), its corners clockwise seen from the side its normal faces (Unity's front
    // face). UVs are the corners measured along U and V, in metres.
    public readonly struct BoxFace
    {
        private BoxFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int cornerCount, Vector3 normal, Vector3 u, Vector3 v)
        {
            A = a;
            B = b;
            C = c;
            D = d;
            CornerCount = cornerCount;
            Normal = normal;
            U = u;
            V = v;
        }

        public static BoxFace Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector3 u, Vector3 v) =>
            new(a, b, c, d, 4, normal, u, v);

        public static BoxFace Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector3 u, Vector3 v) =>
            new(a, b, c, Vector3.zero, 3, normal, u, v);

        public Vector3 A { get; }
        public Vector3 B { get; }
        public Vector3 C { get; }
        // Unused by a triangle.
        public Vector3 D { get; }
        public int     CornerCount { get; }
        public Vector3 Normal { get; }
        public Vector3 U { get; }
        public Vector3 V { get; }

        public Vector3 Corner(int index) => index switch
        {
            0 => A,
            1 => B,
            2 => C,
            _ => D,
        };

        // Whether this face and `other` look away from each other, as two solids pressed together do.
        public bool FacesAway(BoxFace other) => Vector3.Dot(Normal, other.Normal) < -0.99f;
    }
}
