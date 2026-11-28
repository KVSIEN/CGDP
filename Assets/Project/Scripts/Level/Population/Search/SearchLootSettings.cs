using System;
using UnityEngine;

namespace CGD.Level
{
    // Where a level's search finds lean (SearchLootDistributor): rooms off the way to the boss,
    // and more so behind a gate, are likelier to hold them, so exploring pays more than running
    // the main path; and in a fight room, furniture along its way round (RoomFlank), so the loot
    // draws a player round the flank instead of down the main lane. The total stays what the
    // level's searchable furniture adds.
    [Serializable]
    public class SearchLootSettings
    {
        [Tooltip("How much likelier a find is in furniture off the main path than on it")]
        [SerializeField, Min(0f)] private float _offPathWeight = 2f;
        [Tooltip("How much likelier a find is in furniture behind a gate (a locked door, a keycard) than on the main path")]
        [SerializeField, Min(0f)] private float _behindGateWeight = 3f;
        [Tooltip("Loot luck added to searchable furniture behind a gate, on top of its room tier's: what it holds runs to rarer tiers. Added once the finds are handed out, so it never changes how many there are")]
        [SerializeField, Min(0f)] private float _behindGateLuck = 0.5f;
        [Tooltip("How much likelier a find is in fight-room furniture standing along the room's way round its main lane than elsewhere in the room")]
        [SerializeField, Min(0f)] private float _wayRoundWeight = 2f;

        public SearchLootSettings() { }

        public SearchLootSettings(float offPathWeight, float behindGateWeight, float wayRoundWeight = 2f)
        {
            _offPathWeight    = offPathWeight;
            _behindGateWeight = behindGateWeight;
            _wayRoundWeight   = wayRoundWeight;
        }

        public float WayRoundWeight => _wayRoundWeight;
        public float BehindGateLuck => _behindGateLuck;

        // A room's weight: 1 on the main path, else the off-path or behind-gate weight, the larger.
        public float RoomWeight(bool onMainPath, bool behindGate)
        {
            float weight = onMainPath ? 1f : _offPathWeight;
            return behindGate ? Mathf.Max(weight, _behindGateWeight) : weight;
        }
    }
}
