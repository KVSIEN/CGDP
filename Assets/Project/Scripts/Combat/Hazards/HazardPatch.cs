using UnityEngine;

namespace CGD.Combat
{
    // A patch of hazardous ground that never fades: the shared lingering zone (DamageZone) on the
    // floor of a room, hitting everyone hostile who stands in it each tick, Void's ice, say.
    // Listed in Hazards, so characters see it as ground to keep out of (one that only slows,
    // dealing no damage, they walk through).
    [RequireComponent(typeof(DamageZone))]
    public sealed class HazardPatch : RoomHazard
    {
        [Tooltip("What it does each tick and how it looks; its Duration is ignored: the patch stays")]
        [SerializeField] private ZoneSettings _zone = new();

        // Lifted off the floor it is placed on, as a zone a grenade leaves is, so the two never flicker.
        private const float Lift = 0.02f;

        protected override void Arm(DamageSource source)
        {
            _zone.Duration = float.PositiveInfinity;
            transform.position += Vector3.up * Lift;
            GetComponent<DamageZone>().Begin(_zone, _zone.Radius, source, HitMask, Effects);
        }
    }
}
