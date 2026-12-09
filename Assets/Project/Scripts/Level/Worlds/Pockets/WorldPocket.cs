using System;
using UnityEngine;

namespace CGD.Level
{
    // A world's pocket of another world (rework step 8, GDD › Three Worlds Aboard: the two forms
    // nest inside each other): how often one of its outdoor rooms holds a part built as `Form`'s
    // outside, and how big that part is. Built by WorldPocketBuilder.
    [Serializable]
    public class WorldPocket
    {
        [Tooltip("The world built in the pocket, with its own outside, ground, props and light (the reality's other form). Empty = no pocket")]
        [SerializeField] private WorldForm _form;
        [Tooltip("Share of this world's outdoor rooms that hold a pocket. A room pinned to Outdoors with pocket always does")]
        [SerializeField, Range(0f, 1f)] private float _chance = 0.5f;
        [Tooltip("Tiles across and deep, at least and at most (drawn each way). It stands against one of the room's walls")]
        [SerializeField] private Vector2Int _minSize = new(8, 8);
        [SerializeField] private Vector2Int _maxSize = new(10, 10);
        [Tooltip("Metres high its walls rise. 0 = the room's full height")]
        [SerializeField, Min(0f)] private float _wallHeight;
        [Tooltip("Clear height under the lintel of its doorway")]
        [SerializeField, Min(1f)] private float _doorHeight = BuildingPlan.DefaultDoorHeight;

        public WorldForm  Form       => _form;
        public float      Chance     => _chance;
        public Vector2Int MinSize    => Vector2Int.Max(_minSize, new Vector2Int(MinTiles, MinTiles));
        public Vector2Int MaxSize    => Vector2Int.Max(_maxSize, MinSize);
        public float      WallHeight => _wallHeight;
        public float      DoorHeight => _doorHeight;

        // The smallest side a pocket can have and still hold its world.
        public const int MinTiles = 4;

        public bool IsUsed => _form != null && _form.Outside != null && _chance > 0f;
    }
}
