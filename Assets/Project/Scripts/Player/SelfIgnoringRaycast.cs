using UnityEngine;

namespace CGD.Player
{
    // Raycasts from the player's view that pass through the player's own colliders: the body
    // can sit across a camera ray while the shoulder swaps sides, and held gear can sit across
    // a ray from the eye.
    public sealed class SelfIgnoringRaycast
    {
        // The player's own colliders a single ray may pass through before giving up.
        private const int MaxSelfSkips = 4;

        private readonly Transform _self;
        private readonly LayerMask _mask;

        public SelfIgnoringRaycast(Transform self, LayerMask mask)
        {
            _self = self;
            _mask = mask;
        }

        // The nearest hit that isn't part of the player.
        public bool Cast(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
        {
            for (int i = 0; i < MaxSelfSkips; i++)
            {
                if (distance <= 0f || !Physics.Raycast(origin, direction, out hit, distance,
                        _mask, QueryTriggerInteraction.Ignore))
                    break;
                if (!hit.transform.IsChildOf(_self)) return true;

                float step = hit.distance + 0.01f;
                origin   += direction * step;
                distance -= step;
            }
            hit = default;
            return false;
        }
    }
}
