using CGD.Level;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The lowest and highest floor level a room may take, as two sliders over the build's own range
    // (LevelBuildSettings), or plain number fields without settings. A value is only written back
    // when it is moved, so one left on Any (RoomElevation.AnyLowest/AnyHighest) keeps following the
    // build's range when that is widened later, instead of being pinned to the range of today.
    public static class FloorLevelFields
    {
        public static int Lowest(GUIContent label, int value, LevelBuildSettings settings)
        {
            if (settings == null) return Mathf.Min(EditorGUILayout.IntField(label, Shown(value)), 0);

            int shown = Mathf.Clamp(value, settings.LowestLevel, 0);
            int moved = EditorGUILayout.IntSlider(label, shown, settings.LowestLevel, 0);
            return moved != shown ? moved : value;
        }

        public static int Highest(GUIContent label, int value, LevelBuildSettings settings)
        {
            if (settings == null) return Mathf.Max(EditorGUILayout.IntField(label, Shown(value)), 0);

            int shown = Mathf.Clamp(value, 0, settings.HighestLevel);
            int moved = EditorGUILayout.IntSlider(label, shown, 0, settings.HighestLevel);
            return moved != shown ? moved : value;
        }

        // Whether the range, as the build will hold it, leaves the room flat.
        public static bool IsFlat(int lowest, int highest, LevelBuildSettings settings) =>
            settings != null ? Mathf.Clamp(lowest, settings.LowestLevel, 0) == 0 && Mathf.Clamp(highest, 0, settings.HighestLevel) == 0
                             : lowest >= 0 && highest <= 0;

        // Any reads as 0 in a number field rather than as minus two billion; typing replaces it.
        private static int Shown(int value) => value == RoomElevation.AnyLowest || value == RoomElevation.AnyHighest ? 0 : value;
    }
}
