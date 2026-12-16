using System;
using UnityEngine;

namespace CGD.Map
{
    // One room-to-be in the map graph. Holds only what the player experiences there;
    // links to other nodes live in MapGraph.Connections.
    [Serializable]
    public class MapNode
    {
        public const int NoFaction = -1;
        public const int NoSection = -1;
        // The Start room's deck; decks above it count up from here, decks below it down.
        public const int StartDeck = 0;

        [SerializeField] private int         _id;
        [SerializeField] private MapNodeType _type;
        [Tooltip("Editor/debug position only — not room geometry")]
        [SerializeField] private Vector2     _position;
        [SerializeField, Range(0f, 1f)] private float _intensity;
        [Tooltip("Room tier 1–3: tougher enemies, rarer resources and slightly better loot higher up")]
        [SerializeField, Range(1, 3)] private int _tier = 1;
        [Tooltip("Index into MapContentSettings.Factions, or -1 for none")]
        [SerializeField] private int         _faction = NoFaction;
        [SerializeField, Range(0f, 1f)] private float _factionInfluence;
        [Tooltip("Breach rooms: the second reality bleeding in (index into MapContentSettings.Factions), or -1")]
        [SerializeField] private int         _breachFaction = NoFaction;
        [Tooltip("Index into MapContentSettings.Sections, or -1 for none")]
        [SerializeField] private int         _section = NoSection;
        [Tooltip("What kind of ship space this room is; None lets the level builder pick any fitting function")]
        [SerializeField] private RoomCategory _category;
        [Tooltip("Optional: the place (a Room Function) a level builds here instead of picking one of the category's")]
        [SerializeField] private ScriptableObject _place;
        [Tooltip("Optional: which of the pinned place's layouts (a Room Layout) the level builds. Empty = picked by weight")]
        [SerializeField] private ScriptableObject _layout;
        [Tooltip("Optional: which of the holder's worlds (a World Form) the level builds the room as. Empty = picked by weight when the build settings build forms")]
        [SerializeField] private ScriptableObject _form;
        [Tooltip("Whether the room is one of its world's interiors or out in its streets. Any = as the level builder picks")]
        [SerializeField] private FormSetting _formSetting;
        [Tooltip("The ship deck the room stands on: 0 is the Start room's, 1 the one above, -1 the one below. Rooms joined by a connection are a deck apart at most; a connection between decks is a stairwell")]
        [SerializeField] private int _deck;

        // For serialization: keeps the field defaults (no faction, no section) for data
        // saved before a field existed.
        private MapNode() { }

        public MapNode(int id, MapNodeType type, Vector2 position)
        {
            _id       = id;
            _type     = type;
            _position = position;
        }

        public int Id => _id;

        public MapNodeType Type
        {
            get => _type;
            set => _type = value;
        }

        public Vector2 Position
        {
            get => _position;
            set => _position = value;
        }

        // The grid cell the node's editor position falls in, on a grid `spacing` apart (the map's
        // NodeSpacing, never under 1).
        public Vector2Int CellOn(Vector2 spacing) => new(Mathf.RoundToInt(_position.x / Mathf.Max(1f, spacing.x)),
                                                         Mathf.RoundToInt(_position.y / Mathf.Max(1f, spacing.y)));

        // 0 = calm, 1 = peak difficulty.
        public float Intensity
        {
            get => _intensity;
            set => _intensity = Mathf.Clamp01(value);
        }

        // 1 = ordinary, 3 = the map's toughest rooms (see MapTierPainter).
        public int Tier
        {
            get => Mathf.Clamp(_tier, 1, 3);
            set => _tier = Mathf.Clamp(value, 1, 3);
        }

        // Graphs authored before room tiers used an Elite room for a tough fight; it counts as tier 3.
        public int EffectiveTier => _type == MapNodeType.Elite ? 3 : Tier;

        public int   Faction          => _faction;
        public float FactionInfluence => _factionInfluence;
        public bool  HasFaction       => _faction != NoFaction;

        // The other faction in a Breach room; NoFaction elsewhere.
        public int  BreachFaction    { get => _breachFaction; set => _breachFaction = value < 0 ? NoFaction : value; }
        public bool HasBreachFaction => _breachFaction != NoFaction;

        public int Deck { get => _deck; set => _deck = value; }

        public int  Section    { get => _section; set => _section = value < 0 ? NoSection : value; }
        public bool HasSection => _section != NoSection;

        public RoomCategory Category
        {
            get => _category;
            set => _category = value;
        }

        // The place pinned here, or null to let the level builder pick one. Stored as the
        // asset it is (only a ScriptableObject place can be pinned) so the graph needn't
        // know the level builder's types; a deleted place reads as none.
        public IRoomPlace Place
        {
            get => _place != null ? _place as IRoomPlace : null;
            set => _place = value as ScriptableObject;
        }

        // One of the pinned place's arrangements, or null to let the level builder pick one.
        // Stored untyped for the same reason as Place; ignored unless it belongs to the place.
        public ScriptableObject Layout
        {
            get => _layout != null ? _layout : null;
            set => _layout = value;
        }

        // The world the room is built as, or null to let the level builder pick one. Stored
        // untyped for the same reason as Place; ignored unless the holder's design lists it.
        public ScriptableObject Form
        {
            get => _form != null ? _form : null;
            set => _form = value;
        }

        public FormSetting FormSetting
        {
            get => _formSetting;
            set => _formSetting = value;
        }

        public void SetFaction(int faction, float influence)
        {
            if (faction < 0)
            {
                ClearFaction();
                return;
            }

            _faction          = faction;
            _factionInfluence = Mathf.Clamp01(influence);
        }

        public void ClearFaction()
        {
            _faction          = NoFaction;
            _factionInfluence = 0f;
        }

        public MapNode Clone() => (MapNode)MemberwiseClone();

        // Every authored field matches — how the Map Graph window tells a hand-edited room from
        // the generated one. Kept beside the fields so a new field can't be left out.
        public bool SameAs(MapNode other) =>
            other != null
            && _id == other._id && _type == other._type && _position == other._position
            && _intensity == other._intensity && _tier == other._tier
            && _faction == other._faction && _factionInfluence == other._factionInfluence
            && _breachFaction == other._breachFaction && _section == other._section
            && _category == other._category && _place == other._place && _layout == other._layout
            && _form == other._form && _formSetting == other._formSetting
            && _deck == other._deck;
    }
}
