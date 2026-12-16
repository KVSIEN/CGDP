using UnityEngine;

namespace CGD.Abilities
{
    // A caster that can move itself instantly: the player (PlayerTeleporter) and enemies
    // (EnemyTeleport). The one hand-off blinks and teleports go through, so a Blink event works
    // the same for whoever casts it. Null when the caster can't.
    public interface ITeleporter
    {
        // How far a blink along `direction` (flattened onto the ground) gets before a wall, a gap or
        // anything in `obstacles` stops it, up to `distance`. Enemies stop at the NavMesh edge instead.
        float Reach(Vector3 direction, float distance, LayerMask obstacles);

        // Puts the caster at `destination` at once, dropping what it was doing (a dodge, a path).
        // False when it can't be put there.
        bool Teleport(Vector3 destination);
    }
}
