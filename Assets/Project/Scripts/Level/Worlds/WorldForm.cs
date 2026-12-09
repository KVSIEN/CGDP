using UnityEngine;

namespace CGD.Level
{
    // One of the worlds a reality builds (GDD › Three Worlds Aboard): BIO's highlands or its
    // depths, TECH's vertical city or its shrine grounds, VOID's city or its town. The holder's
    // design lists its forms (FactionDesign › Forms), and each room it holds is built as one of
    // them, with the room's place inside it. Rooms without a form are built as before: the ship's
    // place, restyled by the reality.
    //
    // A form says only what kind of world it is so far; what it builds is added form by form
    // (Documentation/Plans/faction_room_rework.md).
    [CreateAssetMenu(fileName = "WorldForm", menuName = "CGD/Level/World Form")]
    public class WorldForm : ScriptableObject
    {
        [Tooltip("Shown in the Room Lab and on room placards (City, Highlands)")]
        [SerializeField] private string _displayName = "Form";

        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
    }
}
