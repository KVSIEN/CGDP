using UnityEngine;

namespace CGD.Level
{
    // The heights of the openings an inner wall can have (WallGap), in metres above its floor,
    // set against the player's body (PlayerMovementSettings: 2 m standing, 1 m crouched, a jump of
    // 1.2 m, a mantle of at most 1.5 m) and the enemies' (the NavMesh agent, 1.6 m tall):
    //   - A window's sill is above anything the player can jump or mantle onto, and the slot is
    //     shorter than a crouched body, so nothing fits through it even from a crate in front of it.
    //     A standing eye (SightBlocking, 1.6 m) sees through it; a crouching one (0.85 m) is under it.
    //   - A crawlspace is taller than a crouched body and shorter than a standing one or an enemy
    //     agent: the player crawls through crouched (and can't stand up inside it), enemies walk round.
    //     A crouching eye sees through it, a standing one doesn't.
    public static class WallGaps
    {
        public const float WindowSill = 1.55f;
        public const float WindowHead = 2.35f;
        public const float CrawlHeight = 1.3f;

        // Wall kept above an opening, so it reads as a hole in a wall rather than the wall's top.
        public const float MinLintel = 0.4f;

        public static float BottomOf(WallGap gap) => gap == WallGap.Window ? WindowSill : 0f;

        public static float TopOf(WallGap gap) => gap switch
        {
            WallGap.Window     => WindowHead,
            WallGap.Crawlspace => CrawlHeight,
            _                  => 0f,
        };

        // Whether something `height` metres above the wall's floor passes through the opening.
        public static bool Passes(WallGap gap, float height) =>
            gap != WallGap.None && height > BottomOf(gap) && height < TopOf(gap);

        // Whether a wall of this height (0 = the room's full height) under a ceiling this high has
        // room for the opening and a lintel over it.
        public static bool Fits(WallGap gap, float wallHeight, float roomHeight)
        {
            float top = wallHeight > 0f ? Mathf.Min(wallHeight, roomHeight) : roomHeight;
            return gap != WallGap.None && top >= TopOf(gap) + MinLintel;
        }
    }
}
