using System;
using UnityEngine;
using CGD.Interaction;
using CGD.Items;

namespace CGD.Crafting
{
    // A workbench in the world. Interacting opens the crafting panel with this station's
    // recipes. The panel lives on the HUD, so the station announces itself through
    // Opened rather than holding a scene reference — stations can be prefabs.
    //
    // A bench works with the recipe tiers its room's tier allows (GDD › Resources by Room
    // Tier): the Starting Room's up to Uncommon, a tier 2 room's up to Epic, a tier 3 room's
    // up to Legendary. The level tells it the room's tier when it places it (SetRoomTier);
    // a bench placed by hand works as a tier 1 room's.
    [RequireComponent(typeof(Collider))]
    public class CraftingStation : MonoBehaviour, IInteractable
    {
        [Tooltip("What the bench is in a tier 1, 2 and 3 room, in that order")]
        [SerializeField] private WorkbenchGrade[] _grades =
        {
            new("Hub Workbench",    ItemTier.Uncommon),
            new("Tier 2 Workbench", ItemTier.Epic),
            new("Tier 3 Workbench", ItemTier.Legendary),
        };
        [SerializeField] private RecipeDefinition[] _recipes = Array.Empty<RecipeDefinition>();

        private int _roomTier = 1;

        // (station, the interacting player)
        public static event Action<CraftingStation, GameObject> Opened;

        // Cleared at the start of every play session, so it stays empty even when Enter Play Mode
        // skips the domain reload (subscribers from the last session are gone).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Opened = null;

        public string             Label   => Grade.Label;
        public ItemTier           MaxTier => Grade.MaxTier;
        public RecipeDefinition[] Recipes => _recipes;

        // The grade for the room's tier; the highest one listed when the tier goes past the list.
        private WorkbenchGrade Grade =>
            _grades.Length > 0 ? _grades[Mathf.Clamp(_roomTier, 1, _grades.Length) - 1] : new WorkbenchGrade("Workbench", ItemTier.Legendary);

        public void SetRoomTier(int tier) => _roomTier = Mathf.Max(1, tier);

        // Whether this bench crafts the recipe: it works with the recipe's tier.
        public bool WorksWith(RecipeDefinition recipe) => recipe != null && recipe.Tier <= MaxTier;

        public string GetInteractLabel(GameObject interactor) => $"Use  {Label}";

        public void Interact(GameObject interactor) => Opened?.Invoke(this, interactor);
    }
}
