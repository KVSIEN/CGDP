using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // Areas: neighbouring rooms of an open world joined side by side.
    public partial class LevelLayout
    {
        private readonly List<LevelArea> _areas;

        // Neighbouring rooms of one open world run together (AreaPlanner); shared with every view.
        public IReadOnlyList<LevelArea> Areas => _areas;

        public void AddArea(LevelArea area) => _areas.Add(area);

        // Takes a room out of its area (one that won't stand out in the area's world after all): the
        // area gives way to what is left of it (LevelArea.Without), maybe nothing.
        public void LeaveArea(int room)
        {
            int index = _areas.FindIndex(area => area.Holds(room));
            if (index < 0) return;
            List<LevelArea> parts = _areas[index].Without(room);
            _areas.RemoveAt(index);
            _areas.InsertRange(index, parts);
        }

        // The area a room is a site of, or null.
        public LevelArea AreaOf(int room)
        {
            foreach (LevelArea area in _areas)
                if (area.Holds(room)) return area;
            return null;
        }

        // The area whose threshold a connection is, or null for an ordinary doorway or hallway.
        public LevelArea AreaJoinedBy(MapConnection connection)
        {
            foreach (LevelArea area in _areas)
                if (area.Joins(connection)) return area;
            return null;
        }

        // Whether a connection's two rooms are put together (DirectRoomAligner): a direct link on
        // the map, or a threshold inside an area.
        public bool JoinsDirectly(MapConnection connection) => connection.Direct || AreaJoinedBy(connection) != null;
    }
}
