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
    // keeps to its side the same way. Open floor built as a world with a ground of its own
    // (WorldForm › Outdoor Ground: TECH's raked gravel) is covered by that instead, outside its
    // buildings and at full strength: a room out in such a world, and a pocket of one standing in
    // any outdoor room (the depths' glowing growth in a cave mouth in the highlands). The Room
    // Generator can instead fix one profile, or none, for its room.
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

        // What grows in `room`, into `requests`: its own growth first (its world's ground when it is
        // out in a world that has one, else its factions' growth), then the ground of each pocket of
        // another world that has one. Rolling ground (BIO's highlands) is a surface of its own and
        // grows nothing: growth on the stepped floor under it would stand in steps.
        public void AddRequests(LevelRoom room, List<OvergrowthRequest> requests)
        {
            RoomStructure structure = room?.Structure;
            if (structure == null) return;

            if (_fixed)
            {
                if (_fixedProfile != null) requests.Add(new OvergrowthRequest(_fixedProfile, 1f, tile => !structure.IsGround(tile)));
                return;
            }

            if (room.Outdoors && room.Form.OutdoorGround != null) requests.Add(WorldGround(room, room.Form));
            else if (TryFactionGrowth(room, out OvergrowthRequest growth)) requests.Add(growth);
            foreach (StructurePocket pocket in structure.Pockets)
                if (pocket.Form.OutdoorGround != null) requests.Add(WorldGround(room, pocket.Form));
        }

        // A world's own ground (WorldForm › Outdoor Ground: TECH's raked gravel, the depths' glowing
        // growth) over the open floor built as that world (LevelRoom.FormAt): not inside a building,
        // whether or not the world lies under a roof of its own, and at full strength.
        private static OvergrowthRequest WorldGround(LevelRoom room, WorldForm world)
        {
            RoomStructure structure = room.Structure;
            return new OvergrowthRequest(world.OutdoorGround, 1f,
                                         tile => room.FormAt(tile) == world && !structure.IsGround(tile) && !structure.IsInRoofedSpace(tile));
        }

        // The holder's growth, or the breaching faction's on its side; a pocket with a ground of its
        // own keeps to that ground.
        private bool TryFactionGrowth(LevelRoom room, out OvergrowthRequest request)
        {
            RoomStructure structure = room.Structure;
            request = default;
            FactionDesign holderDesign = _settings.DesignFor(room.Faction);
            FactionDesign breachDesign = room.BreachFaction != null ? _settings.DesignFor(room.BreachFaction) : null;
            OvergrowthProfile holder = holderDesign?.Overgrowth;
            OvergrowthProfile breach = breachDesign?.Overgrowth;
            if (holder == null && breach == null) return false;

            // The holder leans as the world the room is built in (FactionStyle.Leanings).
            bool breachSide = holder == null
                || (breach != null && Covers(new FactionStyle(breachDesign)) > Covers(_settings.StyleFor(room)));
            BreachSplit split = room.BreachFaction != null ? BreachSplit.Of(structure, room.BreachEntrances) : null;
            HashSet<int> zones = split?.Zones(breachSide);
            request = new OvergrowthRequest(breachSide ? breach : holder, breachSide ? 1f : room.DesignStrength,
                                            tile => !structure.IsGround(tile) && (zones == null || zones.Contains(structure.ZoneOf(tile)))
                                                    && !(structure.PocketAt(tile) is { } pocket && pocket.Form.OutdoorGround != null));
            return true;
        }

        private static TraitPriority Covers(FactionStyle style) => style.Leanings.GroundCover;
    }
}
