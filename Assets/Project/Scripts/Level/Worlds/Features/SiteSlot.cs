namespace CGD.Level
{
    // What kind of piece of a world a site is, so a world's FeatureSet can say what goes where.
    public enum SiteSlot
    {
        Plot,     // ground for a building or a set piece: a highland plateau, a terrace
        Gap,      // ground left open among buildings: an empty town lot, a courtyard, a clearing
        Lane,     // a way through: a street between two blocks, a shrine's gate path, a strip of open lane
        Alley,    // a narrow way between two buildings
        Chamber,  // a pocket of open floor walled in by rock or rooms: a cave's chamber
        Grounds,  // wide ground for a large set piece of several parts: a highland's great plateau, a castle's
        Vault,    // a room of a building no place furnishes, left for the world to fill: a crypt's burial vaults
        WayIn,    // a doorway's walkway to the room's centre, the way the room is crossed: a cave's passage in
        Frontage, // the strip of way along a building's front, its wall beside it: where a bar's sign or a porch light goes
        Crossing, // a way's dip through a gully, from a tile before one bank to a tile past the other: where a footbridge goes
        Hull,     // a stretch of floor along the room's own outer wall, where the world ends and the ship shows through (ShipMoment)
        Field,    // a plateau on the way in fenced as a field: tall grass or flowers inside a wooden fence (HighlandStructureRule's flow)
        Ruin,     // a plateau past the stronghold where something fell: a broken cottage, a ruined keep, a camp in the rubble
        Grove,    // the last plateau before the mountains: trees with bushes round them
    }
}
