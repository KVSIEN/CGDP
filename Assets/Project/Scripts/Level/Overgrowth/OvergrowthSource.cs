using System.Collections.Generic;
using CGD.Core;

namespace CGD.Level
{
    // Decides which rooms are overgrown, with what and where. In a level, a room grows what its
    // holder's faction design names (FactionDesign › Overgrowth), as strongly as that design
    // shows there (thinner toward the frontier of its territory). A Breach room whose holder
    // grows nothing, or grows less than the faction breaching it (a lower Ground Cover leaning:
    // VOID's frost gives way to BIO's moss), is overgrown by the breaching faction: on its own
    // side where the room is split (BreachSplit), all over where it isn't; a holder that grows
    // keeps to its side the same way. A room out in its world's outside with a ground of its own
    // (WorldForm › Outdoor Ground: TECH's raked gravel) is covered by that instead, outside its
    // buildings and at full strength. The Room Generator can instead fix one profile, or none,
    // for its room.
    public sealed class OvergrowthSource
    {
        private readonly LevelBuildSettings _settings;
        private readonly bool _fixed;
        private readonly OvergrowthProfile _fixedProfile;

        private OvergrowthSource(LevelBuildSettings settings, bool isFixed, OvergrowthProfile fixedProfile)
        {
            _settings     = settings;
            _fixed        = isFixed;
            _fixedProfile = fixedProfile;
        }

        // Every room as its factions grow it.
        public static OvergrowthSource FromFactions(LevelBuildSettings settings) => new(settings, false, null);

        // Every room overgrown all over by `profile`, at full strength; null = no room is.
        public static OvergrowthSource Fixed(OvergrowthProfile profile) => new(null, true, profile);

        public bool TryGet(LevelRoom room, out OvergrowthRequest request)
        {
            request = default;
            // Rolling ground (BIO's highlands) is a surface of its own: growth on the stepped floor
            // under it would stand in steps.
            if (room?.Structure == null || room.Structure.HasGround) return false;

            if (_fixed)
            {
                request = new OvergrowthRequest(_fixedProfile);
                return _fixedProfile != null;
            }

            if (room.Outdoors && room.Form.OutdoorGround != null)
            {
                RoomStructure outdoors = room.Structure;
                request = new OvergrowthRequest(room.Form.OutdoorGround, 1f, tile => !outdoors.IsRoofed(tile));
                return true;
            }

            FactionDesign holderDesign = _settings.DesignFor(room.Faction);
            FactionDesign breachDesign = room.BreachFaction != null ? _settings.DesignFor(room.BreachFaction) : null;
            OvergrowthProfile holder = holderDesign?.Overgrowth;
            OvergrowthProfile breach = breachDesign?.Overgrowth;
            if (holder == null && breach == null) return false;

            bool breachSide = holder == null || (breach != null && Covers(breachDesign) > Covers(holderDesign));
            BreachSplit split = room.BreachFaction != null ? BreachSplit.Of(room.Structure, room.BreachEntrances) : null;
            HashSet<int> zones = split?.Zones(breachSide);
            RoomStructure structure = room.Structure;
            request = new OvergrowthRequest(breachSide ? breach : holder, breachSide ? 1f : room.DesignStrength,
                                            zones == null ? null : tile => zones.Contains(structure.ZoneOf(tile)));
            return true;
        }

        private static TraitPriority Covers(FactionDesign design) => design.Leanings.GroundCover;
    }
}
