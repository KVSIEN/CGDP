using System;
using UnityEngine;

namespace CGD.Weapons
{
    // An attack a weapon may or may not have (a finisher, a sprint attack). Unity can't leave an
    // inline attack empty, so Enabled says whether this one is used; off, the usual attack plays.
    [Serializable]
    public class OptionalMeleeAttack
    {
        [Tooltip("Off = this slot isn't used and the usual attack plays instead")]
        public bool Enabled;
        public MeleeAttackStep Step = new();

        public MeleeAttackStep StepOrNull => Enabled ? Step : null;
    }
}
