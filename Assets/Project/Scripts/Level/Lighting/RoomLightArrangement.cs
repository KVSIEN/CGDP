namespace CGD.Level
{
    // How a faction hangs its lights over a room's floor (RoomLightPlanner).
    // Values are serialized as numbers: append new arrangements, never reorder.
    public enum RoomLightArrangement
    {
        // Spread as evenly as the floor allows, the same way every time: an ordered ceiling grid.
        Even,
        // Wherever they fall, a pool's width apart: dappled light, or a few pools in the dark.
        Scattered,
    }
}
