using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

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
    // buildings and pockets and at full strength; a pocket of another world with a ground of its
    // own is covered by that. The Room Generator can instead fix one profile, or none, for its room.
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

        // What grows in `room`, into `requests`: its own growth first, then the ground of each pocket
        // of another world with a ground of its own (WorldForm › Outdoor Ground). Rolling ground (BIO's
        // highlands) is a surface of its own and grows nothing: growth on the stepped floor under it
        // would stand in steps.
        public void AddRequests(LevelRoom room, List<OvergrowthRequest> requests)
        {
            RoomStructure structure = room?.Structure;
            if (structure == null) return;

            if (_fixed)
            {
                if (_fixedProfile != null) requests.Add(new OvergrowthRequest(_fixedProfile, 1f, tile => !structure.IsGround(tile)));
                return;
            }

            if (TryOwn(room, out OvergrowthRequest own)) requests.Add(own);
            foreach (StructurePocket pocket in structure.Pockets)
            {
                OvergrowthProfile ground = pocket.Form.OutdoorGround;
                RectInt area = pocket.Area;
                if (ground != null)
                    requests.Add(new OvergrowthRequest(ground, 1f, tile => area.Contains(tile) && !structure.IsGround(tile) && !structure.IsRoofed(tile)));
            }
        }

        private bool TryOwn(LevelRoom room, out OvergrowthRequest request)
        {
            RoomStructure structure = room.Structure;
            request = default;
            if (room.Outdoors && room.Form.OutdoorGround != null)
            {
                // Its world's ground, outside its buildings and pockets.
                request = new OvergrowthRequest(room.Form.OutdoorGround, 1f,
                                                tile => !structure.IsGround(tile) && !structure.IsRoofed(tile) && !structure.PocketAt(tile).HasValue);
                return true;
            }

            FactionDesign holderDesign = _settings.DesignFor(room.Faction);
            FactionDesign breachDesign = room.BreachFaction != null ? _settings.DesignFor(room.BreachFaction) : null;
            OvergrowthProfile holder = holderDesign?.Overgrowth;
            OvergrowthProfile breach = breachDesign?.Overgrowth;
            if (holder == null && breach == null) return false;

            bool breachSide = holder == null || (breach != null && Covers(breachDesign) > Covers(holderDesign));
            BreachSplit split = room.BreachFaction != null ? BreachSplit.Of(structure, room.BreachEntrances) : null;
            HashSet<int> zones = split?.Zones(breachSide);
            // The faction's growth leaves a pocket with a ground of its own to that ground.
            request = new OvergrowthRequest(breachSide ? breach : holder, breachSide ? 1f : room.DesignStrength,
                                            tile => !structure.IsGround(tile) && (zones == null || zones.Contains(structure.ZoneOf(tile)))
                                                    && !(structure.PocketAt(tile) is { } pocket && pocket.Form.OutdoorGround != null));
            return true;
        }

        private static TraitPriority Covers(FactionDesign design) => design.Leanings.GroundCover;
    }
}
