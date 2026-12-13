using CGD.Level;
using UnityEditor;
using UnityEngine;

namespace CGD.Editor
{
    // The build settings an editor preview lays rooms out with. The MapGenerator and RoomGenerator
    // scenes build the faction worlds (LevelBuilder › Build Worlds) while DefaultLevelBuildSettings
    // keeps Build World Forms and Areas off, so a preview that wants to show what those scenes play
    // builds from the same copy they do (LevelBuildSettings.WithWorlds). With worlds off, or settings
    // that already build them, it is the asset itself.
    //
    // One copy is kept for every tool (the Map Graph window, the Room Lab, the style report), made
    // again when another asset is asked for or the asset is edited, so an Inspector change shows up
    // as it would on the asset. A new copy is a new reference, which is what the previews' caches
    // compare to know they must rebuild. The copy isn't saved, so it is freed before scripts reload.
    [InitializeOnLoad]
    public static class PreviewBuildSettings
    {
        private static LevelBuildSettings s_asset;
        private static LevelBuildSettings s_copy;
        private static int s_dirtyCount;

        static PreviewBuildSettings() => AssemblyReloadEvents.beforeAssemblyReload += Release;

        public static LevelBuildSettings For(LevelBuildSettings asset, bool buildWorlds)
        {
            if (asset == null || !buildWorlds || asset.BuildsWorlds) return asset;

            int dirtyCount = EditorUtility.GetDirtyCount(asset);
            if (asset == s_asset && s_copy != null && dirtyCount == s_dirtyCount) return s_copy;

            Release();
            s_asset = asset;
            s_dirtyCount = dirtyCount;
            s_copy = asset.WithWorlds();
            return s_copy;
        }

        private static void Release()
        {
            if (s_copy != null && s_copy != s_asset) Object.DestroyImmediate(s_copy);
            s_copy = null;
            s_asset = null;
        }

        // The label a tool's switch carries, the same everywhere.
        public static readonly GUIContent Label = new("Worlds",
            "Build faction rooms as their worlds and run an open world's neighbouring rooms together as areas, as the MapGenerator and RoomGenerator scenes do (LevelBuilder › Build Worlds), whatever the settings' Build World Forms and Areas say. Off = as the settings say");
    }
}
