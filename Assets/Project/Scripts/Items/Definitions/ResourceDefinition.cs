using UnityEngine;

namespace CGD.Items
{
    // Crafting material. Carries no per-instance state: quality is expressed by
    // having a separate, higher-Tier definition (oak is Common, ironwood is its own
    // asset at a higher tier), so recipes can match on identity alone and never have
    // to average quality across a mixed input pile.
    [CreateAssetMenu(fileName = "NewResource", menuName = "CGD/Items/Resource")]
    public class ResourceDefinition : ItemDefinition
    {
        [Header("Resource")]
        [SerializeField] private ResourceCategory _category = ResourceCategory.Raw;
        [Tooltip("What it is made of. A faction's ground finds its High material most often (FactionDefinition › Resources); Other is never leaned")]
        [SerializeField] private ResourceMaterial _material = ResourceMaterial.Other;
        [SerializeField] private int _maxStack = 999;

        public ResourceCategory Category => _category;
        public ResourceMaterial Material => _material;

        public override int MaxStack => Mathf.Max(1, _maxStack);
    }
}
