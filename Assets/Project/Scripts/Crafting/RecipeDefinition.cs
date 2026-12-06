using UnityEngine;
using CGD.Items;

namespace CGD.Crafting
{
    // Turns ingredients into an item. Gear outputs (armor, weapon categories) are rolled
    // fresh each time, at the recipe's tier when it is above the gear's own; stackable
    // outputs are added as a stack.
    [CreateAssetMenu(fileName = "NewRecipe", menuName = "CGD/Crafting/Recipe")]
    public class RecipeDefinition : ScriptableObject
    {
        [Tooltip("The tier this recipe works at. Only a workbench that works with this tier crafts it (GDD › Resources by Room Tier)")]
        [SerializeField] private ItemTier     _tier = ItemTier.Common;
        [SerializeField] private ItemAmount[] _ingredients = System.Array.Empty<ItemAmount>();
        [SerializeField] private ItemAmount   _output;

        public ItemTier     Tier        => _tier;
        public ItemAmount[] Ingredients => _ingredients;
        public ItemAmount   Output      => _output;

        public string DisplayName => _output.Item != null ? _output.Item.DisplayName : name;
    }
}
