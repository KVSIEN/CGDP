using System;
using UnityEngine;

namespace CGD.Combat
{
    // How something with a gameplay tag takes one kind of status: not at all, or likelier or less
    // likely, stronger or weaker, longer or shorter than the source makes it.
    [Serializable]
    public class StatusAffinity
    {
        public StatusElement Element = StatusElement.Fire;
        [Tooltip("Shrugs this kind off entirely")]
        public bool Immune;
        [Tooltip("Multiplier on the chance a hit applies it (1.5 = half as likely again)")]
        [Min(0f)] public float Chance = 1f;
        [Tooltip("Multiplier on how strong it is (its damage, its slow...)")]
        [Min(0f)] public float Potency = 1f;
        [Tooltip("Multiplier on how long it lasts")]
        [Min(0f)] public float Duration = 1f;
    }
}
