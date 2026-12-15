using System;
using UnityEngine;

namespace CGD.Level
{
    // One beat of a highland's flow (HighlandStructureRule › Flow): the kind of site a plateau is
    // at its place along the way from the doorways to the mountains, and whether a cache stands on it.
    [Serializable]
    public class HighlandBeat
    {
        [Tooltip("What the plateau is: its features are the world's set's for this kind of site (Field, Plot, Ruin, Grove…)")]
        public SiteSlot Slot = SiteSlot.Plot;
        [Tooltip("The stronghold: the room's own place stands here, and the great plateau when the room has one. One beat of the flow")]
        public bool Stronghold;
        [Tooltip("A cache stands on the site once its feature has, tucked against what it built, on the far side from the way in")]
        public bool Cache = true;
        [Tooltip("Tiles of flat ground each way from the site's centre, as a square (3 is 7 × 7: room for a fenced field). 0 = the rule's round plateau")]
        [Min(0)] public int SquarePlateau;
    }
}
