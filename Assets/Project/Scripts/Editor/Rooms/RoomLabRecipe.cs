using System;
using CGD.Level;
using CGD.Map;
using UnityEngine;

namespace CGD.Editor
{
    // What the Room Lab builds. Either a room made up here (Recipe: set up exactly as the
    // room generator scene's room is, a RoomChoice with its Any rolls, so one seed builds the
    // same room in both) or a room of a saved map graph (MapRoom: exactly the room that node
    // becomes in the level, corridors and neighbours included).
    [Serializable]
    public class RoomLabRecipe
    {
        public enum SourceKind { Recipe, MapRoom }

        public SourceKind Source = SourceKind.Recipe;
        public LevelBuildSettings BuildSettings;
        [Tooltip("Build faction rooms as their worlds, and an open world's neighbouring rooms as areas, as the MapGenerator and RoomGenerator scenes do (LevelBuilder › Build Worlds). Off = as the build settings say")]
        public bool BuildWorlds = true;
        // The seed the made-up room is built from; the choice's own seed field is the scene's.
        public string Seed = "1";

        // --- Recipe ---------------------------------------------------------------------
        // The made-up room (type, place, layout, faction, tier, levels, doorways and their links),
        // each part pinned or left to the seed, as the room generator scene's Inspector sets it.
        public RoomChoice Room = new();
        [Tooltip("Factions and ship sections come from this content's lists")]
        public MapContentSettings Content;

        // --- Map room -------------------------------------------------------------------
        public MapGraphAsset Graph;
        public int NodeId;

        // What rooms are built with: the build settings, building the worlds when BuildWorlds is on
        // (PreviewBuildSettings).
        public LevelBuildSettings Settings => PreviewBuildSettings.For(BuildSettings, BuildWorlds);

        public RoomLabRecipe Clone()
        {
            var copy = (RoomLabRecipe)MemberwiseClone();
            copy.Room = Room.Clone();
            return copy;
        }

        // What the made-up room comes out as from `seedText`, every Any rolled as the room
        // generator scene rolls it.
        public RoomRecipe Resolve(string seedText) => Room.ToRecipe(CGD.Core.Seed.Parse(seedText), Settings, Content);

        // A recipe for the room a map graph node becomes, so it can be tried on its own with
        // other doorways, places or seeds. Doorways keep the sides the node's neighbours lie on,
        // each joined as the map joins it (a direct door, a corridor, or stairs a deck up or down).
        public static RoomLabRecipe FromMapNode(MapGraphAsset graph, MapNode node, LevelBuildSettings settings, bool buildWorlds)
        {
            var room = new RoomChoice
            {
                AnyType       = false,
                Type          = node.Type,
                Category      = node.Category,
                Faction       = node.Faction >= 0 ? node.Faction : RoomChoice.None,
                SecondFaction = node.BreachFaction >= 0 ? node.BreachFaction : RoomChoice.Any,
                Section       = node.Section >= 0 ? node.Section : RoomChoice.None,
                Tier          = Mathf.Clamp(node.Tier, 1, 3),
                Influence     = node.FactionInfluence,
                Intensity     = node.Intensity,
                DoorNorth = false, DoorEast = false, DoorSouth = false, DoorWest = false,
            };
            if (node.Place is RoomFunction place) room.PinPlace(place, node.Layout as RoomLayout);
            if (node.Form is WorldForm form) room.Form = form.name;
            room.Setting = node.FormSetting;

            foreach (MapConnection connection in graph.Graph.Connections)
            {
                if (!connection.Connects(node.Id) || !graph.Graph.TryGetNode(connection.Other(node.Id), out MapNode other)) continue;
                SetDoorway(room, other.Position - node.Position, LinkOf(connection, other.Deck - node.Deck));
            }

            return new RoomLabRecipe
            {
                Source        = SourceKind.Recipe,
                BuildSettings = settings,
                BuildWorlds   = buildWorlds,
                Seed          = graph.SeedText,
                Content       = graph.Content,
                Room          = room,
            };
        }

        // The editor's y grows downward, so a neighbour drawn above lies north.
        private static void SetDoorway(RoomChoice room, Vector2 to, RoomDoorwayLink link)
        {
            if (Mathf.Abs(to.x) >= Mathf.Abs(to.y))
            {
                if (to.x >= 0f) { room.DoorEast = true; room.LinkEast = link; }
                else            { room.DoorWest = true; room.LinkWest = link; }
            }
            else if (to.y <= 0f) { room.DoorNorth = true; room.LinkNorth = link; }
            else                 { room.DoorSouth = true; room.LinkSouth = link; }
        }

        // How the map joins the two rooms, in the doorway link's terms.
        private static RoomDoorwayLink LinkOf(MapConnection connection, int deckStep)
        {
            if (deckStep != 0)
            {
                bool up = deckStep > 0;
                return connection.Stairwell switch
                {
                    StairwellPlacement.InsideRooms      => up ? RoomDoorwayLink.StairCoreUp : RoomDoorwayLink.StairCoreDown,
                    StairwellPlacement.ThroughLowerRoom => up ? RoomDoorwayLink.HallUp : RoomDoorwayLink.HallDown,
                    _                                   => up ? RoomDoorwayLink.StairsUp : RoomDoorwayLink.StairsDown,
                };
            }
            return connection.Direct ? RoomDoorwayLink.Direct : RoomDoorwayLink.Corridor;
        }
    }
}
