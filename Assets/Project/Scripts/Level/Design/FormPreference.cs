using System;
using UnityEngine;

namespace CGD.Level
{
    // One of a faction's worlds and how often its rooms are built as it, relative to its others
    // (FactionDesign › Forms).
    [Serializable]
    public class FormPreference
    {
        public WorldForm Form;
        [Tooltip("Relative to the faction's other forms; 0 = never")]
        [Min(0f)] public float Weight = 1f;
    }
}
