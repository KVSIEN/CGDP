using UnityEngine;

namespace CGD.Combat
{
    // The gameplay tags something holds: its own, set here, and those its data gives it (an
    // enemy's EnemyData › Tags). StatusEffectController reads them to decide how each kind of
    // status lands on this character.
    [DisallowMultipleComponent]
    public class GameplayTags : MonoBehaviour
    {
        [SerializeField] private GameplayTag[] _tags = System.Array.Empty<GameplayTag>();

        private GameplayTag[] _fromData = System.Array.Empty<GameplayTag>();

        // Tags its data gives it, on top of the ones set on this component; replaces the last set.
        public void SetFromData(GameplayTag[] tags) => _fromData = tags ?? System.Array.Empty<GameplayTag>();

        public bool Has(GameplayTag tag) =>
            tag != null && (System.Array.IndexOf(_tags, tag) >= 0 || System.Array.IndexOf(_fromData, tag) >= 0);

        // How this holder takes a status of kind `element`, every tag together.
        public StatusResponse ResponseTo(StatusElement element)
        {
            StatusResponse response = StatusResponse.Neutral;
            if (element == StatusElement.None) return response;

            response = Shape(_tags, response, element);
            return Shape(_fromData, response, element);
        }

        private static StatusResponse Shape(GameplayTag[] tags, StatusResponse response, StatusElement element)
        {
            if (tags == null) return response;
            foreach (GameplayTag tag in tags)
                if (tag != null) response = tag.Shape(response, element);
            return response;
        }
    }
}
