using System.Collections.Generic;
using CGD.Core;

namespace CGD.Items
{
    // How often each material turns up on one faction's ground (FactionDefinition › Resources),
    // by the 60-30-10 rule (ConceptShare): its High material is 60% of the resources found, its
    // Medium 30% and its Low 10%. Within a material, resources of the faction's own reality are
    // likelier than the rest by its own weight.
    //
    // Applied to a set of candidates and their authored weights (a loot pool, a node's options).
    // The resources among them keep their total weight, so something holds resources as often
    // as before and only which ones changes; within a material they keep their authored ratio
    // (own reality aside). A material with no candidate gives its share to the others, and
    // anything that isn't a resource of a material keeps its weight.
    public sealed class ResourceLean
    {
        private readonly float   _metal;
        private readonly float   _chemical;
        private readonly float   _organic;
        private readonly Reality _reality;
        private readonly float   _ownWeight;

        public ResourceLean(TraitPriority metal, TraitPriority chemical, TraitPriority organic,
                            Reality reality = Reality.Neutral, float ownWeight = 1f)
        {
            _metal     = ConceptShare.Of(metal);
            _chemical  = ConceptShare.Of(chemical);
            _organic   = ConceptShare.Of(organic);
            _reality   = reality;
            _ownWeight = ownWeight > 1f ? ownWeight : 1f;
        }

        public float ShareOf(ResourceMaterial material) => material switch
        {
            ResourceMaterial.Metal    => _metal,
            ResourceMaterial.Chemical => _chemical,
            ResourceMaterial.Organic  => _organic,
            _                         => 0f,
        };

        // Rescales weights[i] (one per item, same order) in place. Null items are skipped.
        public void Apply(IReadOnlyList<ItemDefinition> items, float[] weights)
        {
            float metal = 0f, chemical = 0f, organic = 0f, before = 0f;
            for (int i = 0; i < weights.Length; i++)
            {
                ResourceMaterial material = MaterialOf(items[i]);
                if (material == ResourceMaterial.Other || weights[i] <= 0f) continue;

                before += weights[i];
                if (_reality != Reality.Neutral && items[i].Reality == _reality) weights[i] *= _ownWeight;
                switch (material)
                {
                    case ResourceMaterial.Metal:    metal    += weights[i]; break;
                    case ResourceMaterial.Chemical: chemical += weights[i]; break;
                    default:                        organic  += weights[i]; break;
                }
            }
            if (before <= 0f) return;

            float shares = (metal > 0f ? _metal : 0f) + (chemical > 0f ? _chemical : 0f) + (organic > 0f ? _organic : 0f);
            for (int i = 0; i < weights.Length; i++)
            {
                ResourceMaterial material = MaterialOf(items[i]);
                if (material == ResourceMaterial.Other || weights[i] <= 0f) continue;

                float total = material switch
                {
                    ResourceMaterial.Metal    => metal,
                    ResourceMaterial.Chemical => chemical,
                    _                         => organic,
                };
                weights[i] *= ShareOf(material) / shares * before / total;
            }
        }

        private static ResourceMaterial MaterialOf(ItemDefinition item) =>
            item is ResourceDefinition resource ? resource.Material : ResourceMaterial.Other;
    }
}
