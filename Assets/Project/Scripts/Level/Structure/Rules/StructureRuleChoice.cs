using System;
using UnityEngine;

namespace CGD.Level
{
    // One rule a ChoiceStructureRule may pick, and how likely it is.
    [Serializable]
    public struct StructureRuleChoice
    {
        public RoomStructureRule Rule;
        [Min(0f)] public float Weight;
    }
}
