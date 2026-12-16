using UnityEngine;
using CGD.Abilities;

namespace CGD.Player
{
    // The player blinking: a capsule the player's size swept along the heading stops at the first
    // wall, and a blink that would land over a drop is pulled back to ground it can stand on.
    public sealed class PlayerTeleporter : ITeleporter
    {
        private const float Skin        = 0.1f;
        private const float FloorProbe  = 3.5f;
        private const float FloorStep   = 0.5f;

        private readonly PlayerMovement _movement;
        private readonly Collider _body;
        private readonly RaycastHit[] _floor = new RaycastHit[8];

        public PlayerTeleporter(PlayerMovement movement, Collider body)
        {
            _movement = movement;
            _body     = body;
        }

        public float Reach(Vector3 direction, float distance, LayerMask obstacles)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f || distance <= 0f) return 0f;
            direction.Normalize();

            float reach = distance;
            if (_body != null)
            {
                Bounds bounds = _body.bounds;
                float radius  = Mathf.Min(bounds.extents.x, bounds.extents.z);
                // The lowest point sits a skin above the floor so the ground itself is never "a wall".
                Vector3 bottom = new(bounds.center.x, bounds.min.y + radius + Skin, bounds.center.z);
                Vector3 top    = new(bounds.center.x, Mathf.Max(bounds.max.y - radius, bottom.y), bounds.center.z);
                if (Physics.CapsuleCast(bottom, top, radius, direction, out RaycastHit wall, distance, obstacles,
                                        QueryTriggerInteraction.Ignore))
                    reach = Mathf.Max(0f, wall.distance - Skin);
            }

            Vector3 start = _movement.transform.position;
            while (reach > 0f && !HasFloor(start + direction * reach)) reach -= FloorStep;
            return Mathf.Max(0f, reach);
        }

        public bool Teleport(Vector3 destination)
        {
            _movement.Teleport(destination);
            return true;
        }

        // Ground within a step or a short drop below the point, other than the player's own body.
        private bool HasFloor(Vector3 point)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up * FloorStep, Vector3.down, _floor, FloorProbe + FloorStep,
                                                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!_floor[i].collider.transform.IsChildOf(_movement.transform)) return true;
            return false;
        }
    }
}
