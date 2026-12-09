using System.Text;
using UnityEngine;
using CGD.Factions;
using CGD.Map;

namespace CGD.Level
{
    // What the level tells the player a room is — on door signs and when they walk in: the
    // place it is (its function, else its room type), who holds it and its tier. It names
    // the room as its door sign shows it, so an Ambush passes for the Treasure room it poses as.
    public static class RoomLabel
    {
        public static string Name(LevelRoom room)
        {
            if (room.Function != null && !string.IsNullOrEmpty(room.Function.DisplayName)) return room.Function.DisplayName;
            return Spaced(room.Node.Type.SignType().ToString());
        }

        // "TECH · Tier 2", the faction in its colour (TextMeshPro rich text). "Tier 2" alone
        // for a room nobody holds.
        public static string Details(LevelRoom room)
        {
            string tier = $"Tier {Mathf.Clamp(room.Node.EffectiveTier, 1, 3)}";
            if (room.Faction == null) return tier;
            return $"{Coloured(room.Faction)} · {tier}";
        }

        // The Room Gallery's fuller placard, for judging the room against its recipe: the
        // place's layout, the world it is built as, the details above, then the ship side, how deep in its faction's
        // territory it stands, what kind of fight it is and who breaches it —
        // "Table Pits · BIO · Tier 1 · crew · frontier · Combat".
        public static string Exhibit(LevelRoom room, TerritoryDepth depth)
        {
            var text = new StringBuilder();
            if (room.RoomLayout != null) text.Append(room.RoomLayout.DisplayName).Append(" · ");
            if (room.Form != null) text.Append(room.Form.DisplayName).Append(room.Outdoors ? " streets" : string.Empty).Append(" · ");
            text.Append(Details(room));
            string side = SideName(room.Side);
            if (side != null) text.Append(" · ").Append(side);
            if (room.Faction != null && depth != null) text.Append(" · ").Append(depth.NameOf(room.DesignStrength));
            if (room.Node.Type != MapNodeType.Quiet) text.Append(" · ").Append(Spaced(room.Node.Type.ToString()));
            if (room.BreachFaction != null) text.Append(", breached by ").Append(Coloured(room.BreachFaction));
            return text.ToString();
        }

        // The overhead label a designer reads over a generated map: the room's id (for /room)
        // and place, then its real room type in its map colour (an Ambush shows as one, with
        // the room it poses as), layout and world form, then faction, tier, side, depth and breach —
        // "#12 POOL / Combat · Lap Pool / BIO · Tier 2 · first class · core".
        public static string Overview(LevelRoom room, TerritoryDepth depth)
        {
            MapNodeType type = room.Node.Type;
            var text = new StringBuilder();
            text.Append('#').Append(room.Node.Id).Append(' ').Append(Name(room).ToUpperInvariant()).Append("\n<size=60%>");
            text.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(MapNodeColors.Of(type))).Append('>')
                .Append(Spaced(type.ToString())).Append("</color>");
            if (type.SignType() != type) text.Append(" (signed as ").Append(Spaced(type.SignType().ToString())).Append(')');
            if (room.RoomLayout != null) text.Append(" · ").Append(room.RoomLayout.DisplayName);
            if (room.Form != null) text.Append(" · ").Append(room.Form.DisplayName).Append(room.Outdoors ? " streets" : string.Empty);
            text.Append('\n').Append(Details(room));
            string side = SideName(room.Side);
            if (side != null) text.Append(" · ").Append(side);
            if (room.Faction != null && depth != null) text.Append(" · ").Append(depth.NameOf(room.DesignStrength));
            if (room.BreachFaction != null) text.Append(" · breached by ").Append(Coloured(room.BreachFaction));
            foreach (string tag in room.Tags) text.Append('\n').Append("<color=#FF9A5A>").Append(tag).Append("</color>");
            string subrooms = Subrooms(room);
            if (subrooms != null) text.Append('\n').Append(subrooms);
            return text.Append("</size>").ToString();
        }

        // "Cooking Area, Prep Area, Walk-in Fridge": the named places inside the room that stand on
        // their own floor (a kitchen's stations, a pool hall's huts); null when it has none.
        public static string Subrooms(LevelRoom room)
        {
            if (room.Structure == null) return null;

            var names = new System.Collections.Generic.List<string>();
            foreach (StructureSpace space in room.Structure.Spaces)
                if (space.HasArea && !string.IsNullOrEmpty(space.Name)) names.Add(space.Name);
            return names.Count > 0 ? string.Join(", ", names) : null;
        }

        private static string Coloured(FactionDefinition faction) =>
            $"<color=#{ColorUtility.ToHtmlStringRGB(faction.Color)}>{faction.DisplayName}</color>";

        private static string SideName(ShipSide side) => side switch
        {
            ShipSide.GuestFirstClass => "first class",
            ShipSide.GuestSteerage   => "steerage",
            ShipSide.Crew            => "crew",
            _                        => null,
        };

        // EmergencyExit → Emergency Exit.
        private static string Spaced(string name)
        {
            var text = new StringBuilder(name.Length + 4);
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) text.Append(' ');
                text.Append(name[i]);
            }
            return text.ToString();
        }
    }
}
