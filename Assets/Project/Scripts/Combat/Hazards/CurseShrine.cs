using UnityEngine;

namespace CGD.Combat
{
    // A shrine on a stone base that curses the ground round it: a curse totem (the one a curse
    // grenade raises) stands on the base inside a lingering zone, cursing everyone hostile in it
    // so part of every hit they take lands as true damage. Shoot the totem down to lift the curse;
    // the base stays.
    public sealed class CurseShrine : RoomHazard
    {
        [Tooltip("Health of the totem: anyone but its own side can shoot it down")]
        [SerializeField, Min(1f)] private float _totemHealth = 60f;
        [SerializeField] private Color _color = new(0.45f, 0.2f, 0.75f, 1f);
        [Tooltip("The lingering zone prefab round it (Prefabs/VFX/DamageZone)")]
        [SerializeField] private GameObject _zonePrefab;
        [Tooltip("What the zone does each tick; its Duration is ignored: the curse lasts until the totem falls")]
        [SerializeField] private ZoneSettings _zone = new();

        protected override void Arm(DamageSource source)
        {
            _zone.Duration = float.PositiveInfinity;
            CurseTotem.Raise(transform.position, _totemHealth, _color, _zonePrefab, _zone, _zone.Radius, source, HitMask, Effects);
        }
    }
}
