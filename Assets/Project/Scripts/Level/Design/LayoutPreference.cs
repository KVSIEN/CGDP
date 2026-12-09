using System;
using UnityEngine;

namespace CGD.Level
{
    // How much a faction favours one arrangement of a place: the layout's weight is multiplied by
    // this wherever a room the faction holds picks among the place's layouts, so a VOID restaurant
    // is more often a diner and a TECH cabin row a capsule hotel.
    [Serializable]
    public class LayoutPreference
    {
        public RoomLayout Layout;
        [Tooltip("1 = unchanged, above 1 = more often, 0 = never")]
        [Min(0f)] public float Weight = 1f;
    }
}
