using UnityEngine;

namespace CGD.Enemies
{
    // Reads a spot from eight rays sent out round an enemy at eye height (every 45°, starting
    // straight ahead of the world's +Z): how far each one got before it hit something. Pure
    // arithmetic, so it can be tested without physics; EnemyGround casts the rays.
    internal static class GroundReading
    {
        public const int Rays = 8;
        // A lane this long makes a vantage, with something solid this close beside it.
        public const float VantageLane  = 15f;
        public const float CoverBeside  = 1.5f;
        // Opposite rays adding up to no more than this: a corridor.
        public const float TightAcross  = 4.5f;
        // The end of a wall or a lone obstacle close by, with a ray past it that gets at least this
        // far: a corner to peek round (see IsCorner).
        public const float CornerOpen   = 6f;
        // A ray this short counts as stopped by what stands beside it, the 45° rays to a wall
        // CoverBeside away included (√2 × CoverBeside, with a little slack).
        private const float NearHit     = CoverBeside * 1.5f;

        public static Vector3 Direction(int ray)
        {
            float angle = ray * (360f / Rays) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        }

        // `reach[i]`: how far ray i got. `lane`: the ray that got furthest.
        public static PlaceTraits Classify(float[] reach, bool inConcealment, out int lane)
        {
            lane = 0;
            float shortest = float.MaxValue;
            for (int i = 0; i < Rays; i++)
            {
                if (reach[i] > reach[lane]) lane = i;
                shortest = Mathf.Min(shortest, reach[i]);
            }

            PlaceTraits traits = inConcealment ? PlaceTraits.Hidden : PlaceTraits.None;
            if (reach[lane] >= VantageLane && shortest <= CoverBeside) traits |= PlaceTraits.Vantage;
            for (int i = 0; i < Rays / 2; i++)
                if (reach[i] + reach[i + Rays / 2] <= TightAcross)
                {
                    traits |= PlaceTraits.Tight;
                    break;
                }
            if (IsCorner(reach)) traits |= PlaceTraits.Corner;
            return traits;
        }

        // Something solid within CoverBeside that only blocks one or two rays (the end of a wall,
        // a pillar), with a long ray right beside it. A straight wall stops at least three rays in a
        // row (straight at it and 45° either side), and so does a room's inside corner: neither is
        // a corner.
        private static bool IsCorner(float[] reach)
        {
            for (int start = 0; start < Rays; start++)
            {
                // Each run of near hits once, from its first ray.
                if (reach[start] > NearHit || reach[(start + Rays - 1) % Rays] <= NearHit) continue;

                int length = 0;
                bool close = false;
                while (length < Rays && reach[(start + length) % Rays] <= NearHit)
                {
                    close |= reach[(start + length) % Rays] <= CoverBeside;
                    length++;
                }
                if (length > 2 || !close) continue;
                if (reach[(start + Rays - 1) % Rays] >= CornerOpen || reach[(start + length) % Rays] >= CornerOpen) return true;
            }
            return false;
        }

        // The ray that looks out over the most open ground: the furthest reach, counting the rays
        // either side of it at half weight so one long gap (a doorway, a corridor's mouth) loses to
        // open floor. -1 when every ray stops within `minReach`.
        public static int OpenestRay(float[] reach, float minReach)
        {
            int best = -1;
            float bestScore = 0f;
            for (int i = 0; i < Rays; i++)
            {
                if (reach[i] < minReach) continue;
                float score = reach[i] + 0.5f * (reach[(i + 1) % Rays] + reach[(i + Rays - 1) % Rays]);
                if (score <= bestScore) continue;
                bestScore = score;
                best      = i;
            }
            return best;
        }
    }
}
