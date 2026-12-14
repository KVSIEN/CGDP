namespace CGD.Level
{
    // How the particles of one layer of a reality's air move (AmbientEffectLayer).
    // Values are serialized as numbers: append new motions, never reorder.
    public enum AmbientMotion
    {
        // Hangs and wanders slowly every way: pollen, dust motes.
        Drift,
        // Sinks, swaying as it goes: falling leaves, ash, snow drifting indoors.
        Fall,
        // Floats up: steam, spores.
        Rise,
        // Creeps along the floor, large and faint: VOID's icy mist.
        Creep,
        // Bursts now and then from a few spots under the ceiling and falls fast: sparks from a fitting.
        Burst,
    }
}
