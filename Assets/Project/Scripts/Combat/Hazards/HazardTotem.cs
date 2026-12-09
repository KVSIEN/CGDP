using UnityEngine;

namespace CGD.Combat
{
    // A totem on a stone base that taints the ground round it: the totem a curse grenade raises
    // (CurseTotem) stands on the base inside a lingering zone that hits everyone hostile in it
    // with its effects — VOID's ritual circle, BIO's spore pod, TECH's jammer pylon. Shoot the
    // totem down to clear the ground; the base stays.
    public sealed class HazardTotem : RoomHazard
    {
        [Tooltip("Health of the totem: anyone but its own side can shoot it down")]
        [SerializeField, Min(1f)] private float _totemHealth = 60f;
        [SerializeField] private Color _color = new(0.45f, 0.2f, 0.75f, 1f);
        [Tooltip("The lingering zone prefab round it (Prefabs/VFX/DamageZone)")]
        [SerializeField] private GameObject _zonePrefab;
        [Tooltip("What the zone does each tick; its Duration is ignored: it lasts until the totem falls")]
        [SerializeField] private ZoneSettings _zone = new();

        protected override void Arm(DamageSource source)
        {
            _zone.Duration = float.PositiveInfinity;
            CurseTotem.Raise(transform.position, _totemHealth, _color, _zonePrefab, _zone, _zone.Radius, source, HitMask, Effects);
        }
    }
}
