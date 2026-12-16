using UnityEngine;

namespace CGD.Level
{
    // A camera's view for RoomPortals: a doorway is seen when its box lands on the screen, and
    // only the part of the screen it covers stays open for the doorways behind it. So a room
    // down a side passage stops counting once the view through the first doorway no longer
    // reaches that passage. Conservative: a box is projected as the rectangle round its
    // corners, and one that reaches behind the camera (the camera at the doorway) narrows nothing.
    public sealed class PortalView : IPortalSight
    {
        // Corners closer to the eye plane than this are treated as behind the camera.
        private const float MinDepth = 1e-3f;

        private Matrix4x4 _viewProjection;
        private float _farClip;

        // `viewProjection`: the camera's projection × world-to-camera matrix, in the space the
        // doorway boxes are in (world space).
        public void Set(Matrix4x4 viewProjection, float farClip)
        {
            _viewProjection = viewProjection;
            _farClip = farClip;
        }

        public void Set(Camera camera) => Set(camera.projectionMatrix * camera.worldToCameraMatrix, camera.farClipPlane);

        public bool TryNarrow(Bounds box, ScreenRect within, out ScreenRect seen)
        {
            seen = within;
            Vector3 c = box.center, e = box.extents;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            float nearest = float.MaxValue;
            int inFront = 0;

            for (int i = 0; i < 8; i++)
            {
                float px = c.x + ((i & 1) == 0 ? -e.x : e.x);
                float py = c.y + ((i & 2) == 0 ? -e.y : e.y);
                float pz = c.z + ((i & 4) == 0 ? -e.z : e.z);
                float w = Row(3, px, py, pz);
                if (w <= MinDepth) continue;

                inFront++;
                nearest = Mathf.Min(nearest, w);
                float x = Row(0, px, py, pz) / w, y = Row(1, px, py, pz) / w;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y);
                maxY = Mathf.Max(maxY, y);
            }

            if (inFront == 0) return false;
            if (inFront < 8) return true;
            if (nearest > _farClip) return false;

            seen = within.Intersect(new ScreenRect(minX, minY, maxX, maxY));
            return !seen.IsEmpty;
        }

        private float Row(int row, float x, float y, float z) =>
            _viewProjection[row, 0] * x + _viewProjection[row, 1] * y + _viewProjection[row, 2] * z + _viewProjection[row, 3];
    }
}
