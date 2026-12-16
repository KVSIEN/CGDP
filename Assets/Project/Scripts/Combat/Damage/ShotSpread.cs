using UnityEngine;

namespace CGD.Combat
{
    // Scatters a shot's aim inside a cone. Shared by player weapons, enemy shots and pellet
    // abilities, so every kind of shot spreads the same way.
    public static class ShotSpread
    {
        // A direction picked evenly across a cone of half-angle `spreadDeg` around `forward`.
        public static Vector3 Direction(Vector3 forward, float spreadDeg)
        {
            if (spreadDeg <= 0f) return forward;
            float radius = Mathf.Tan(spreadDeg * Mathf.Deg2Rad);
            Vector2 offset = Random.insideUnitCircle * radius;
            Vector3 up = Mathf.Abs(Vector3.Dot(forward, Vector3.up)) > 0.99f ? Vector3.right : Vector3.up;
            Quaternion rot = Quaternion.LookRotation(forward, up);
            return (rot * new Vector3(offset.x, offset.y, 1f)).normalized;
        }
    }
}
