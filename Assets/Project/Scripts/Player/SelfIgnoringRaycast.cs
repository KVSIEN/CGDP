using UnityEngine;
using CGD.Combat;

namespace CGD.Player
{
    // Raycasts from the player's view that pass through the player's own colliders: the body
    // can sit across a camera ray while the shoulder swaps sides, and held gear can sit across
    // a ray from the eye.
    public sealed class SelfIgnoringRaycast
    {
        // The player's own colliders a single ray may pass through before giving up.
        private const int MaxSelfSkips = 4;
        // Enough for a crowd between the eye and the scenery behind it.
        private const int MaxSceneryHits = 16;

        private readonly Transform _self;
        private readonly LayerMask _mask;
        private readonly RaycastHit[] _hits = new RaycastHit[MaxSceneryHits];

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

        // The nearest fixed scenery (see Scenery) along the ray, looking past the player,
        // characters and loose objects in the way.
        public bool CastScenery(Vector3 origin, Vector3 direction, float distance, out RaycastHit hit)
        {
            hit = default;
            if (distance <= 0f) return false;

            int count = Physics.RaycastNonAlloc(origin, direction, _hits, distance, _mask, QueryTriggerInteraction.Ignore);
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit candidate = _hits[i];
                if (found && candidate.distance >= hit.distance) continue;
                if (candidate.transform.IsChildOf(_self) || !Scenery.IsSolid(candidate.collider)) continue;

                hit   = candidate;
                found = true;
            }
            return found;
        }
    }
}
