namespace CGD.Level
{
    // What a fight room offers the side that holds it. Each faction leans on one: BIO hides
    // (concealment), TECH fights from hard cover, VOID makes the floor itself dangerous (hazards).
    // RoomTraitMeasure scores a room on each.
    public enum RoomTrait
    {
        Concealment,   // floor you can hide in without breaking line of sight: foliage, patches
        Cover,         // floor with hard cover right beside it: walls and half walls, pillars, solid furniture
        Hazards,       // floor that hurts or hinders whoever crosses it: ice, traps, curses
    }
}
