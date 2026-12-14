using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // A field's mix of elements (a meadow of grass with some clover through it), each as often as
    // its weight. Picked by a value the caller gives, so a field can choose by a hash of where a
    // cluster stands without drawing from any stream.
    [Serializable]
    public struct ScatterMix
    {
        public ScatterElement Element;
        [Min(0f)] public float Weight;

        public ScatterMix(ScatterElement element, float weight)
        {
            Element = element;
            Weight  = weight;
        }

        // The element at `value` (0–1) along the mix's weights; null if nothing in it weighs anything.
        public static ScatterElement Pick(IReadOnlyList<ScatterMix> mix, float value)
        {
            float total = 0f;
            foreach (ScatterMix entry in mix)
                if (entry.Element != null) total += Mathf.Max(0f, entry.Weight);
            if (total <= 0f) return null;

            float at = Mathf.Clamp01(value) * total;
            ScatterElement last = null;
            foreach (ScatterMix entry in mix)
            {
                if (entry.Element == null || entry.Weight <= 0f) continue;
                last = entry.Element;
                at -= entry.Weight;
                if (at < 0f) return entry.Element;
            }
            return last;
        }
    }
}
