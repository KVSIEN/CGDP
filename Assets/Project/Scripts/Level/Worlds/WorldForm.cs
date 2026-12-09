using UnityEngine;

namespace CGD.Level
{
    // One of the worlds a reality builds (GDD › Three Worlds Aboard): BIO's highlands or its
    // depths, TECH's vertical city or its shrine grounds, VOID's city or its town. The holder's
    // design lists its forms (FactionDesign › Forms), and each room it holds is built as one of
    // them, with the room's place inside it. Rooms without a form are built as before: the ship's
    // place, restyled by the reality.
    //
    // So far a form sets its air and light (Atmosphere), whether its rooms are roofed, and props
    // of its own; what else it builds is added step by step (Documentation/Plans/faction_room_rework.md).
    [CreateAssetMenu(fileName = "WorldForm", menuName = "CGD/Level/World Form")]
    public class WorldForm : ScriptableObject
    {
        [Tooltip("Shown in the Room Lab and on room placards (City, Highlands)")]
        [SerializeField] private string _displayName = "Form";
        [Tooltip("Fog, sun, ambient light and sky of this world, blended in as the player enters one of its rooms. Empty = the scene's own")]
        [SerializeField] private AtmosphereProfile _atmosphere;
        [Tooltip("Roof its rooms even when the level builds no ceilings, so no sun reaches in (VOID's interiors). Rooms open to the sky (a town square) keep their sky")]
        [SerializeField] private bool _roofed;
        [Tooltip("Props every room of this world gets, after its faction's own (VOID's street lamps, candles and fires). Empty = none")]
        [SerializeField] private RoomDressing _dressing;

        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
        public AtmosphereProfile Atmosphere => _atmosphere;
        public bool Roofed => _roofed;
        public RoomDressing Dressing => _dressing;
    }
}
