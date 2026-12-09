using System;
using UnityEngine;

namespace CGD.Level
{
    // A kind of site a highland may have, and how often (HighlandStructureRule › Site Kinds).
    [Serializable]
    public class HighlandSiteChoice
    {
        public HighlandSiteKind Kind;
        [Min(0f)] public float Weight = 1f;
    }
}
