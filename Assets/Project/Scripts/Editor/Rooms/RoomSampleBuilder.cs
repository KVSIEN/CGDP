using System.Collections.Generic;
using CGD.Core;
using CGD.Level;
using CGD.Map;
using UnityEngine;

namespace CGD.Editor
{
    // Builds a RoomLabRecipe into a RoomSample through the level's own pipeline, so what the
    // Room Lab shows is what a level gets:
    //   - Recipe: the choice resolved and built exactly as the room generator scene builds its
    //     room — RoomChoice.ToRecipe, the room and its rolled neighbours (RoomRecipeGraph) laid
    //     out by the recipe's LevelLayoutBuilder — from the same seed. Only the room is furnished.
    //   - MapRoom: the whole saved graph laid out with its own seed, as LevelBuilder does when
    //     its seed is left empty, then the chosen node's room.
    // Furnishing uses LevelBuilder's seed layers (LevelSeeds.Contents → RoomFurnisher). Both build
    // the worlds when the recipe's Build Worlds is on, as the two scenes do (RoomLabRecipe.Settings).
    public static class RoomSampleBuilder
    {
        private const int RoomId = RoomRecipeGraph.RoomId;

        public static RoomSample Build(RoomLabRecipe recipe) => Build(recipe, recipe.Seed);

        // `seedText` overrides the recipe's seed (the variations strip).
        public static RoomSample Build(RoomLabRecipe recipe, string seedText)
        {
            if (recipe.BuildSettings == null) return new RoomSample(MissingSettings);
            if (recipe.Source == RoomLabRecipe.SourceKind.MapRoom) return BuildMapRoom(recipe);
            return Build(recipe.Resolve(seedText), recipe.Settings, recipe.Content, seedText);
        }

        // A room already resolved (the sweep and the layout check pin its place on top of the
        // choice's rolls), built the same way.
        public static RoomSample Build(RoomRecipe room, LevelBuildSettings settings, MapContentSettings content, string seedText)
        {
            if (settings == null) return new RoomSample(MissingSettings);

            Seed seed = Seed.Parse(seedText);
            LevelLayout layout = room.LayoutBuilder(settings).Build(RoomRecipeGraph.Build(room, seed), Vector2.one, seed, content);
            return Finish(layout, RoomId, settings, seed, seedText, room.DoorCount);
        }

        private const string MissingSettings = "Pick the Level Build Settings to build rooms with.";

        private static RoomSample BuildMapRoom(RoomLabRecipe recipe)
        {
            MapGraphAsset asset = recipe.Graph;
            if (asset == null || asset.Graph == null || asset.Graph.Nodes.Count == 0)
                return new RoomSample("Pick a Map Graph asset that has been generated.");
            if (!asset.Graph.TryGetNode(recipe.NodeId, out _))
                return new RoomSample($"The graph has no room #{recipe.NodeId}.");

            LevelBuildSettings settings = recipe.Settings;
            LevelLayout layout = new LevelLayoutBuilder(settings).Build(asset.Graph, asset.NodeSpacing, asset.Seed, asset.Content);
            return Finish(layout, recipe.NodeId, settings, asset.Seed, asset.SeedText, doorsWanted: -1);
        }

        private static RoomSample Finish(LevelLayout layout, int roomId, LevelBuildSettings settings, Seed seed, string seedText, int doorsWanted)
        {
            if (!layout.Rooms.TryGetValue(roomId, out LevelRoom room) || room.Structure == null)
                return new RoomSample(layout.Warnings.Count > 0 ? layout.Warnings[0] : "The room could not be laid out.");

            Seed contents = LevelSeeds.Contents(seed);
            RoomFurnishing furnishing = new RoomFurnisher(settings, contents).Furnish(room);
            // As RoomPopulator does, but without the keys and terminals that may take a tile first.
            int count = RoomEnemyPlanner.CountFor(settings, room);
            RoomEnemyPlan enemies = new RoomEnemyPlanner(settings).Plan(room, furnishing.Props, count,
                                                                        RoomEnemyPlanner.SeedFor(contents, room).Stream());
            return new RoomSample(layout, room, furnishing, enemies, settings, seedText, doorsWanted, WarningsAbout(layout, room));
        }

        // Layout warnings name rooms as "<Type> #<id>".
        private static List<string> WarningsAbout(LevelLayout layout, LevelRoom room)
        {
            string tag = $"#{room.Node.Id}";
            var warnings = new List<string>();
            foreach (string warning in layout.Warnings)
                if (ContainsId(warning, tag)) warnings.Add(warning);
            return warnings;
        }

        // "#1" must not match "#12".
        private static bool ContainsId(string text, string tag)
        {
            for (int at = text.IndexOf(tag, System.StringComparison.Ordinal); at >= 0;
                 at = text.IndexOf(tag, at + 1, System.StringComparison.Ordinal))
            {
                int after = at + tag.Length;
                if (after >= text.Length || !char.IsDigit(text[after])) return true;
            }
            return false;
        }
    }
}
