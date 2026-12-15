using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Factions;

namespace CGD.Level
{
    // The design principles of one faction's architecture, applied to every room it holds:
    //   - forms: the worlds it builds (BIO's highlands and depths…), one per room it holds
    //   - floor plans: which shapes it favours, how big its rooms are, and which arrangements
    //     of the ship's places read as its own (its layouts: VOID's diner, TECH's capsule hotel)
    //   - structure: the columns and walls it builds where a room's function brings none, and
    //     what it adds to every room it holds (a ruin's wall stubs, a fold of corridors)
    //   - ground: what grows over the floor of the rooms it holds (overgrowth: moss, frost)
    //   - light: how its rooms are lit from above (RoomLightingProfile), as much as its Light leaning says
    //   - air: what hangs and drifts in its rooms (AmbientEffectsProfile: steam, pollen, icy mist)
    //   - dressing: its own props, its own version of the room types' cover and clutter, its
    //     hazards (fight rooms only), and how crowded it keeps a room
    //   - colours: the palette its props are drawn in (FactionPropPalette)
    //   - priorities: what its fight rooms should offer (concealment, cover, hazards);
    //     generation steers toward them (RoomTraitFit) and the Room Lab checks each room
    //   - leanings: Low / Medium / High for the rest of its character (high ground, fortified
    //     entrances, loops, dead ends, light, ground cover), balanced so every faction leads in as many as it trails (FactionLeanings)
    //   - doors: the kind of door it fits to its doorways
    //   - agents: where its enemies start in those rooms and who holds a post (PostPreference)
    // LevelBuildSettings lists one per faction; a faction without one is built plainly. In a
    // Breach room the holder's design sets the building, the breach faction's divider splits
    // a room that is one open space, and each zone is dressed by one of the two (BreachSplit).
    [CreateAssetMenu(fileName = "FactionDesign", menuName = "CGD/Level/Faction Design")]
    public class FactionDesign : ScriptableObject
    {
        [SerializeField] private FactionDefinition _faction;

        [Header("Floor plans")]
        [Tooltip("How much more or less often this faction's rooms use a floor plan. Shapes not listed keep their weight")]
        [SerializeField] private List<ShapePreference> _shapes = new();
        [Tooltip("Single-cell rooms of a function are this share of their usual width and depth (landmarks and multi-cell halls keep theirs)")]
        [SerializeField, Range(0.5f, 1.25f)] private float _roomSizeScale = 1f;
        [Tooltip("How much more or less often its rooms are arranged by a layout: the arrangements of the ship's places that read as its own (VOID's diner, TECH's capsule hotel). Layouts made for this faction alone (RoomLayout › Factions) need no entry. Layouts not listed keep their weight")]
        [SerializeField] private List<LayoutPreference> _layouts = new();
        [Tooltip("The worlds its rooms are built as (GDD › Three Worlds Aboard), its first form first, and how often each. Used when Level Build Settings › Build World Forms is on; fewer toward the frontier of its territory. Empty = rooms built as the ship's places, restyled")]
        [SerializeField] private List<FormPreference> _forms = new();

        [Header("Structure")]
        [Tooltip("Columns and walls, applied in order to rooms whose function has none of its own (a function with its own structure keeps it)")]
        [SerializeField] private RoomStructureRule[] _structure = Array.Empty<RoomStructureRule>();
        [Tooltip("Applied in order to every room it holds, after the room's own structure (or the list above): what still marks a casino or a library as this faction's")]
        [SerializeField] private RoomStructureRule[] _additions = Array.Empty<RoomStructureRule>();
        [Tooltip("Where this faction breaches a room that is still one open space, this wall goes across it first, so the room splits into its side and the holder's (a Partition rule that divides zones)")]
        [SerializeField] private RoomStructureRule _breachDivider;
        [Tooltip("The barrier it puts just inside a doorway: a low checkpoint line, a full-height baffle. How many doorways get one is its Fortification (Leanings). Empty = none")]
        [SerializeField] private EntranceBarrierStructureRule _entranceBarrier;
        [Tooltip("The wall it stands by the main lane for a fight to circle. How many rooms get one is its Loops (Leanings). Empty = none")]
        [SerializeField] private LoopStructureRule _loop;
        [Tooltip("The pocket it walls off against a room's wall to wait in. How many it carves is its Dead Ends (Leanings). Empty = none")]
        [SerializeField] private DeadEndStructureRule _deadEnd;

        [Header("Ground")]
        [Tooltip("Overgrowth lying over the floor of every room it holds, thinner toward its frontier: a low drift of dirt and moss that never changes how the room plays. Empty = bare floor")]
        [SerializeField] private OvergrowthProfile _overgrowth;

        [Header("Light")]
        [Tooltip("How its rooms are lit from above: downlights in an even grid, dappled patches or a few hard pools. How much of the floor they light is its Light leaning. Empty = no lights of its own")]
        [SerializeField] private RoomLightingProfile _lighting;

        [Header("Air")]
        [Tooltip("What hangs in the air of its rooms, thinner toward its frontier: TECH's steam and sparks, BIO's pollen and spores, VOID's icy mist and dust. Purely a look. Empty = clear air")]
        [SerializeField] private AmbientEffectsProfile _ambientEffects;

        [Header("Dressing")]
        [Tooltip("The faction's own props, placed after the room type's dressing and the function's furniture")]
        [SerializeField] private RoomDressing _dressing;
        [Tooltip("Its hazards (props with a RoomHazard: ice patches, traps, ritual circles), placed in its fight rooms only, after the room type's cover. Their counts scale with its Hazards priority, and with the room's strength. Empty = none")]
        [SerializeField] private RoomDressing _hazards;
        [Tooltip("Where a room type lists the Original dressing, this faction's rooms use the Replacement: the same cover or clutter, in the faction's own pieces")]
        [SerializeField] private List<DressingSwap> _swaps = new();
        [Tooltip("The share of a room's floor props may take: low for clean halls, high for crowded offices")]
        [SerializeField, Range(0.1f, 0.8f)] private float _fillShare = RoomPropPlanner.DefaultFillShare;
        [Tooltip("Multiplies how many of every prop a room gets (required ones excepted)")]
        [SerializeField, Min(0.1f)] private float _propScale = 1f;

        [Tooltip("The colours its props are drawn in, as swaps for the shared swatches (GDD › Palette): the same crate is white and lacquer in TECH, timber in BIO, plum in VOID. Empty = props keep the swatches they are built from")]
        [SerializeField] private FactionPropPalette _propPalette;

        [Header("Priorities")]
        [Tooltip("How much this faction's fight rooms should offer each trait. Generation scales concealment props by it and keeps the closest of a few tries (Level Build Settings › Priority Tries); the Room Lab checks the result")]
        [SerializeField] private RoomTraitPriorities _priorities = new();

        [Header("Leanings")]
        [Tooltip("Low / Medium / High for each part of its territory's character beyond the fight-room priorities: high ground, fortified entrances, loops, dead ends. A level is how often it shows: 60%, 30%, 10%")]
        [SerializeField] private FactionLeanings _leanings = new();

        [Header("Doors")]
        [Tooltip("The door on this faction's ordinary connections, at the end of the corridor its room holds (a Door prefab: origin at the doorway's centre on the floor, +Z out of the room). Empty = the build settings' door. Locks, secrets and one-way shortcuts keep theirs")]
        [SerializeField] private GameObject _doorPrefab;
        [Tooltip("The door on a connection into a Stealth room: a door without a DoorSensor, so enemies can't open it and the room's guards stay in; you press its button or force it. Empty = the build settings' stealth door")]
        [SerializeField] private GameObject _stealthDoorPrefab;

        [Header("Agents")]
        [Tooltip("Where its enemies start in its rooms, and which posts they hold instead of patrolling (RoomEnemyPlanner)")]
        [SerializeField] private PostPreference _posts = new();

        public FactionDefinition Faction => _faction;
        public float RoomSizeScale => _roomSizeScale;
        public IReadOnlyList<FormPreference> Forms => _forms;
        public IReadOnlyList<RoomStructureRule> Structure => _structure;
        public IReadOnlyList<RoomStructureRule> Additions => _additions;
        public RoomStructureRule BreachDivider => _breachDivider;
        public EntranceBarrierStructureRule EntranceBarrier => _entranceBarrier;
        public LoopStructureRule Loop => _loop;
        public DeadEndStructureRule DeadEnd => _deadEnd;
        public FactionLeanings Leanings => _leanings;
        public OvergrowthProfile Overgrowth => _overgrowth;
        public RoomLightingProfile Lighting => _lighting;
        public AmbientEffectsProfile AmbientEffects => _ambientEffects;
        public RoomDressing Dressing => _dressing;
        public RoomDressing Hazards => _hazards;
        public FactionPropPalette PropPalette => _propPalette;
        public float FillShare => _fillShare;
        public float PropScale => _propScale;
        public RoomTraitPriorities Priorities => _priorities;
        public PostPreference Posts => _posts;
        public GameObject DoorPrefab => _doorPrefab;
        public GameObject StealthDoorPrefab => _stealthDoorPrefab;

        public float ShapeWeight(RoomShape shape)
        {
            foreach (ShapePreference preference in _shapes)
                if (preference != null && preference.Shape == shape) return preference.Weight;
            return 1f;
        }

        public float LayoutWeight(RoomLayout layout)
        {
            foreach (LayoutPreference preference in _layouts)
                if (preference != null && preference.Layout == layout) return preference.Weight;
            return 1f;
        }

        public bool HasForm(WorldForm form)
        {
            if (form == null) return false;
            foreach (FormPreference preference in _forms)
                if (preference != null && preference.Form == form) return true;
            return false;
        }

        // This faction's version of a room type's dressing, or the dressing itself.
        public RoomDressing Dress(RoomDressing original)
        {
            foreach (DressingSwap swap in _swaps)
                if (swap != null && swap.Original == original && swap.Replacement != null) return swap.Replacement;
            return original;
        }
    }
}
