using System;
using CGD.Core;
using CGD.Map;
using UnityEngine;

namespace CGD.Level
{
    // What one made-up room is set to be, as the room generator scene's Inspector and the Room
    // Lab both set it up (Editor/Rooms/RoomChoiceFields draws it for both): each part is either
    // pinned or left to the seed (Any), so one seed always makes the same room from the same
    // choices, in either. Places, layouts and forms are kept by asset name so the Inspector can
    // list what the build settings offer.
    [Serializable]
    public sealed class RoomChoice
    {
        // Faction and section choices: roll one by the seed, none at all, or (factions only) two
        // that share the room. Anything from 0 up is an index into the content's list.
        public const int Any = -1;
        public const int None = -2;
        public const int Mixed = -3;

        [Tooltip("A number or any text. Empty = a new room every play")]
        public string SeedText = string.Empty;
        public bool AnyType = true;
        public MapNodeType Type = MapNodeType.Combat;
        public RoomCategory Category = RoomCategory.None;
        public string Place = string.Empty;
        public string Layout = string.Empty;
        // One of a faction's worlds (FactionDesign › Forms), or empty for Any.
        public string Form = string.Empty;
        // Indoors or out in the world's streets; Any = as a level picks.
        public FormSetting Setting;
        public int Faction = Any;
        // Who shares the room with the holder: used when Faction is Mixed and by Breach and Rift rooms.
        public int SecondFaction = Any;
        public int Section = Any;
        // 0 = rolled by the seed.
        public int Tier;
        public float Influence = 1f;
        public float Intensity = 0.5f;
        // The floor levels the room's rules may raise or sink it to; 0 is the doorways' floor.
        // Any narrows nothing: the build's own range (LevelBuildSettings) decides.
        public int LowestLevel = RoomElevation.AnyLowest;
        public int HighestLevel = RoomElevation.AnyHighest;
        public bool DoorNorth = true, DoorEast = true, DoorSouth = true, DoorWest;
        // How each doorway's neighbour is joined: a shared doorway, a corridor, or a stairwell.
        public RoomDoorwayLink LinkNorth, LinkEast, LinkSouth, LinkWest;
        public RoomOvergrowth Overgrowth = RoomOvergrowth.Faction;
        // Grown when Overgrowth is Profile.
        public OvergrowthProfile OvergrowthProfile;

        // Types an Any roll may land on: rooms that play as themselves on their own. Start and
        // Exit are structure, Boss needs its arena and Junction has no encounter.
        public static readonly MapNodeType[] RollableTypes =
        {
            MapNodeType.Combat, MapNodeType.Puzzle, MapNodeType.Shop, MapNodeType.Event, MapNodeType.Treasure,
            MapNodeType.Resupply, MapNodeType.Breach, MapNodeType.Lockdown, MapNodeType.Holdout, MapNodeType.Ambush,
            MapNodeType.Stealth, MapNodeType.Rift, MapNodeType.Gamble, MapNodeType.EmergencyExit, MapNodeType.Hazard,
            MapNodeType.Quiet, MapNodeType.Spawner, MapNodeType.Workshop, MapNodeType.Shrine, MapNodeType.Siege,
            MapNodeType.Gauntlet, MapNodeType.Haunt,
        };

        // Links an Any doorway may land on, all equally likely so each is seen often.
        private static readonly RoomDoorwayLink[] RollableLinks =
        {
            RoomDoorwayLink.Direct, RoomDoorwayLink.Corridor, RoomDoorwayLink.StairsUp, RoomDoorwayLink.StairsDown,
            RoomDoorwayLink.StairCoreUp, RoomDoorwayLink.StairCoreDown, RoomDoorwayLink.HallUp, RoomDoorwayLink.HallDown,
        };

        // Types that can be pinned: every one, the structural Start, Boss and Exit and the legacy
        // Elite included, so any room a map can hold can be built and looked at on its own.
        public static readonly MapNodeType[] ChoosableTypes = (MapNodeType[])Enum.GetValues(typeof(MapNodeType));

        // Whether a second faction is chosen for the room: always when Mixed, and for the room
        // types that are held by two at once.
        public bool HasSecondFaction => Faction == Mixed || (!AnyType && Type.HasSecondFaction());

        public int DoorCount => (DoorNorth ? 1 : 0) + (DoorEast ? 1 : 0) + (DoorSouth ? 1 : 0) + (DoorWest ? 1 : 0);

        // A copy to change without touching this one.
        public RoomChoice Clone() => (RoomChoice)MemberwiseClone();

        // Pins the place (and one of its layouts, or none: picked by weight), with its room type.
        public void PinPlace(RoomFunction place, RoomLayout layout = null)
        {
            Place    = place != null ? place.name : string.Empty;
            Layout   = place != null && layout != null ? layout.name : string.Empty;
            Category = place != null ? place.Category : RoomCategory.None;
        }

        // The seed to build with: the one typed, or a fresh, short one when the field is empty.
        public Seed ResolveSeed() => Seed.Parse(string.IsNullOrWhiteSpace(SeedText) ? NewSeedText() : SeedText);

        // Every roll is drawn whether or not it is used, so pinning one choice never changes what
        // the others roll to.
        public RoomRecipe ToRecipe(Seed seed, LevelBuildSettings settings, MapContentSettings content)
        {
            RandomStream random = seed.Derive("room choice").Stream();
            MapNodeType rolledType = random.Pick(RollableTypes);
            int rolledFaction = random.Range(0, 1 << 16);
            int rolledSecond = random.Range(0, 1 << 16);
            int rolledSection = random.Range(0, 1 << 16);
            int rolledTier = random.Range(1, 4);

            int factions = content != null ? content.Factions.Count : 0;
            int sections = content != null ? content.Sections.Count : 0;
            RoomFunction place = FindPlace(settings);
            MapNodeType type = AnyType ? rolledType : Type;

            WorldForm form = FindForm(settings);
            var recipe = new RoomRecipe
            {
                Type         = type,
                Place        = place,
                Layout       = FindLayout(place),
                Form         = form,
                Setting      = Setting,
                Category     = place != null ? place.Category : Category,
                Section      = Pick(Section, rolledSection, sections, MapNode.NoSection),
                Tier         = Tier > 0 ? Mathf.Clamp(Tier, 1, 3) : rolledTier,
                Influence    = Influence,
                Intensity    = Intensity,
                LowestLevel  = RoomElevation.ResolveLowest(LowestLevel, settings != null ? settings.LowestLevel : RoomElevation.AnyLowest),
                HighestLevel = RoomElevation.ResolveHighest(HighestLevel, settings != null ? settings.HighestLevel : RoomElevation.AnyHighest),
                DoorNorth    = DoorNorth,
                DoorEast     = DoorEast,
                DoorSouth    = DoorSouth,
                DoorWest     = DoorWest,
            };
            // A faction's own layout, with the faction left on Any, is built in that faction's room.
            if (Faction == Any) rolledFaction = OwnFactionOf(recipe.Layout, content, rolledFaction);
            // Likewise a pinned world, with the faction on Any, is built in a room of the faction it belongs to.
            if (Faction == Any) rolledFaction = OwnFactionOf(form, settings, content, rolledFaction);
            PickFactions(recipe, type, rolledFaction, rolledSecond, factions);
            // A pinned world stays only in a room of its own faction, as the level builder would build it.
            if (form != null && !HolderHasForm(recipe, form, settings, content)) recipe.Form = null;
            PickLinks(recipe, seed);
            return recipe;
        }

        // From a stream of their own, so seeds saved before doorways had links still roll the same room.
        private void PickLinks(RoomRecipe recipe, Seed seed)
        {
            RandomStream random = seed.Derive("doorway links").Stream();
            recipe.LinkNorth = PickLink(LinkNorth, random);
            recipe.LinkEast  = PickLink(LinkEast, random);
            recipe.LinkSouth = PickLink(LinkSouth, random);
            recipe.LinkWest  = PickLink(LinkWest, random);
        }

        private static RoomDoorwayLink PickLink(RoomDoorwayLink choice, RandomStream random)
        {
            RoomDoorwayLink rolled = random.Pick(RollableLinks);
            return choice == RoomDoorwayLink.Any ? rolled : choice;
        }

        // Where the room's overgrowth comes from. Rolls nothing, so it never changes the room's other choices.
        public OvergrowthSource ToOvergrowthSource(LevelBuildSettings settings) => Overgrowth switch
        {
            RoomOvergrowth.None    => OvergrowthSource.Fixed(null),
            RoomOvergrowth.Profile => OvergrowthSource.Fixed(OvergrowthProfile),
            _                      => OvergrowthSource.FromFactions(settings),
        };

        // Everything rolled by the seed, as broad as the build allows, with a new seed every play.
        public void RandomizeAll()
        {
            SeedText = string.Empty;
            AnyType = true;
            Category = RoomCategory.None;
            Place = Layout = Form = string.Empty;
            Setting = FormSetting.Any;
            Faction = SecondFaction = Section = Any;
            Tier = 0;
            LowestLevel = RoomElevation.AnyLowest;
            HighestLevel = RoomElevation.AnyHighest;
            LinkNorth = LinkEast = LinkSouth = LinkWest = RoomDoorwayLink.Any;
            Overgrowth = RoomOvergrowth.Faction;
        }

        // Short enough to read and retype.
        public static string NewSeedText() => (Seed.Random().Value % 100000000UL).ToString();

        public RoomFunction FindPlace(LevelBuildSettings settings)
        {
            if (string.IsNullOrEmpty(Place) || settings == null) return null;
            foreach (RoomFunction function in settings.Functions)
                if (function != null && function.name == Place) return function;
            return null;
        }

        // The pinned world, looked up among every faction design's forms.
        public WorldForm FindForm(LevelBuildSettings settings)
        {
            if (string.IsNullOrEmpty(Form) || settings == null) return null;
            foreach (FactionDesign design in settings.FactionDesigns)
            {
                if (design == null) continue;
                foreach (FormPreference preference in design.Forms)
                    if (preference?.Form != null && preference.Form.name == Form) return preference.Form;
            }
            return null;
        }

        private RoomLayout FindLayout(RoomFunction place)
        {
            if (place == null || string.IsNullOrEmpty(Layout)) return null;
            foreach (RoomLayout layout in place.Layouts)
                if (layout != null && layout.name == Layout) return layout;
            return null;
        }

        // The holder, and the faction sharing the room when it has one: never the same faction twice.
        private void PickFactions(RoomRecipe recipe, MapNodeType type, int rolledFaction, int rolledSecond, int factions)
        {
            recipe.Faction = recipe.BreachFaction = MapNode.NoFaction;
            if (factions == 0) return;

            bool second = Faction == Mixed || type.HasSecondFaction();
            int pinnedSecond = second && IsIndex(SecondFaction, factions) ? SecondFaction : MapNode.NoFaction;

            if (Faction == Mixed)        recipe.Faction = PickOther(pinnedSecond, rolledFaction, factions);
            else if (Faction != None)    recipe.Faction = IsIndex(Faction, factions) ? Faction : rolledFaction % factions;
            if (!second || (recipe.Faction >= 0 && factions < 2)) return;

            recipe.BreachFaction = pinnedSecond != MapNode.NoFaction && pinnedSecond != recipe.Faction
                ? pinnedSecond
                : PickOther(recipe.Faction, rolledSecond, factions);
        }

        // The index of the faction `layout` is made for, or `rolled` for a layout any room may use.
        private static int OwnFactionOf(RoomLayout layout, MapContentSettings content, int rolled)
        {
            if (layout == null || !layout.IsFactionOwn || content == null) return rolled;
            for (int i = 0; i < content.Factions.Count; i++)
                if (layout.Suits(content.Factions[i])) return i;
            return rolled;
        }

        private static bool HolderHasForm(RoomRecipe recipe, WorldForm form, LevelBuildSettings settings, MapContentSettings content)
        {
            if (settings == null || content == null || recipe.Faction < 0 || recipe.Faction >= content.Factions.Count) return false;
            FactionDesign design = settings.DesignFor(content.Factions[recipe.Faction]);
            return design != null && design.HasForm(form);
        }

                // The index of the faction whose design lists `form`, or `rolled` when there is none.
        private static int OwnFactionOf(WorldForm form, LevelBuildSettings settings, MapContentSettings content, int rolled)
        {
            if (form == null || settings == null || content == null) return rolled;
            for (int i = 0; i < content.Factions.Count; i++)
            {
                FactionDesign design = settings.DesignFor(content.Factions[i]);
                if (design != null && design.HasForm(form)) return i;
            }
            return rolled;
        }

        private static bool IsIndex(int choice, int count) => choice >= 0 && choice < count;

        private static int Pick(int choice, int rolled, int count, int none)
        {
            if (count == 0 || choice == None) return none;
            return IsIndex(choice, count) ? choice : rolled % count;
        }

        // Any faction but `other` (any at all when `other` is none, or the only one there is).
        private static int PickOther(int other, int rolled, int count)
        {
            if (count == 1) return 0;
            int others = other >= 0 ? count - 1 : count;
            int pick = rolled % others;
            return other >= 0 && pick >= other ? pick + 1 : pick;
        }
    }
}
