using UnityEngine;
using CGD.Combat;

namespace CGD.Enemies
{
    // A trap a room starts with instead of one a character lays: the same Trap, armed for good
    // when the level is built. Single use, like any trap; shooting it breaks it (or sets it off).
    [RequireComponent(typeof(Trap))]
    public sealed class HazardTrap : RoomHazard
    {
        [Tooltip("How it is set off and what it does; its Lifetime is ignored: it waits until something sets it off")]
        [SerializeField] private TrapSettings _trap = new();

        protected override void Arm(DamageSource source)
        {
            _trap.Lifetime = float.PositiveInfinity;
            GetComponent<Trap>().Deploy(_trap, source, HitMask, Effects);
        }
    }
}
