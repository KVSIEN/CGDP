using System;
using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // A faction's colours for the props it holds (GDD › Palette, 60:30:10). Props are built from a
    // shared set of swatches (the placeholder kit), so the same crate or bench would look alike in
    // every reality. The palette swaps the swatches a faction wants to see differently for its own
    // materials, as each prop is placed in one of its rooms; swatches it doesn't list stay as they
    // are (flames, screens, water, hazards). Purely a look: no prop is changed on disk.
    [CreateAssetMenu(fileName = "FactionPropPalette", menuName = "CGD/Level/Faction Prop Palette")]
    public class FactionPropPalette : ScriptableObject
    {
        [Serializable]
        public struct Swap
        {
            [Tooltip("The swatch a prop is built from")]
            public Material From;
            [Tooltip("What it is drawn with in this faction's rooms")]
            public Material To;
        }

        [SerializeField] private List<Swap> _swaps = new();

        // Rebuilt after a domain reload or an edit; the list is the source of truth.
        private Dictionary<Material, Material> _lookup;
        private static readonly List<Material> Scratch = new();

        public IReadOnlyList<Swap> Swaps => _swaps;

        // What `material` is drawn with here, or itself when the palette doesn't list it.
        public Material Of(Material material)
        {
            if (material == null) return null;
            return Lookup().TryGetValue(material, out Material swapped) && swapped != null ? swapped : material;
        }

        // Swaps the listed swatches on every renderer under `root`. Shared materials only, so
        // nothing is instantiated and props still batch.
        public void Apply(GameObject root)
        {
            if (_swaps.Count == 0) return;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                renderer.GetSharedMaterials(Scratch);
                bool changed = false;
                for (int i = 0; i < Scratch.Count; i++)
                {
                    Material swapped = Of(Scratch[i]);
                    if (swapped == Scratch[i]) continue;
                    Scratch[i] = swapped;
                    changed = true;
                }
                if (changed) renderer.SetSharedMaterials(Scratch);
            }
        }

        private Dictionary<Material, Material> Lookup()
        {
            if (_lookup != null) return _lookup;
            _lookup = new Dictionary<Material, Material>(_swaps.Count);
            foreach (Swap swap in _swaps)
                if (swap.From != null) _lookup[swap.From] = swap.To;
            return _lookup;
        }

        private void OnValidate() => _lookup = null;
    }
}
