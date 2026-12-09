using CGD.Level;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The lowest and highest floor level a room may take, as number fields that take any depth or
    // height. Any (RoomElevation.AnyLowest/AnyHighest) shows the build's own range (LevelBuildSettings),
    // or 0 without settings, and is only written over when the number is changed, so a room left on
    // Any keeps following the build's range when that is changed later.
    public static class FloorLevelFields
    {
        public static int Lowest(GUIContent label, int value, LevelBuildSettings settings)
        {
            int shown = RoomElevation.ResolveLowest(value, settings != null ? settings.LowestLevel : 0);
            int typed = EditorGUILayout.IntField(label, shown);
            return typed != shown ? Mathf.Min(typed, 0) : value;
        }

        public static int Highest(GUIContent label, int value, LevelBuildSettings settings)
        {
            int shown = RoomElevation.ResolveHighest(value, settings != null ? settings.HighestLevel : 0);
            int typed = EditorGUILayout.IntField(label, shown);
            return typed != shown ? Mathf.Max(typed, 0) : value;
        }

        // Whether the range, as the build will hold it, leaves the room flat (Any without settings may not).
        public static bool IsFlat(int lowest, int highest, LevelBuildSettings settings) =>
            RoomElevation.ResolveLowest(lowest, settings != null ? settings.LowestLevel : RoomElevation.AnyLowest) == 0
            && RoomElevation.ResolveHighest(highest, settings != null ? settings.HighestLevel : RoomElevation.AnyHighest) == 0;
    }
}
