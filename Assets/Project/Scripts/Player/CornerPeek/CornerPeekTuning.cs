using System;
using UnityEngine;

namespace CGD.Player
{
    // How the automatic corner peek finds corners and leans around them. Lives on
    // PlayerCameraSettings.
    [Serializable]
    public sealed class CornerPeekTuning
    {
        [Tooltip("Lean out past a nearby wall edge automatically while aiming")]
        public bool Enabled = true;
        [Tooltip("How far into aiming down sights (0..1) before the lean can start")]
        [Range(0f, 1f)] public float MinAds = 0.5f;

        [Header("Lean")]
        [Tooltip("How far the eye slides sideways at full lean (m)")]
        [Min(0.01f)] public float LeanDistance = 0.4f;
        [Tooltip("How far the view tilts at full lean (degrees)")]
        public float Roll = 12f;
        [Tooltip("Smoothing time of leaning in and out (s)")]
        [Min(0.01f)] public float SmoothTime = 0.12f;
        [Tooltip("Seconds a lean holds after its corner stops qualifying, so it doesn't flicker along an edge or flip straight to the other side")]
        [Min(0f)] public float HoldTime = 0.3f;

        [Header("Room Beside The Eye")]
        [Tooltip("Space the lean keeps between the eye and anything beside it (m); something moving in eases the lean back")]
        [Min(0f)] public float WallPadding = 0.25f;
        [Tooltip("The closest the eye is ever allowed to anything beside it (m), even when something moves in faster than the lean can ease back. Keep it above the camera's near clip")]
        [Min(0f)] public float EyeRadius = 0.1f;
        [Tooltip("Share of the full lean distance that must be free beside the player for a lean to start")]
        [Range(0f, 1f)] public float MinRoom = 0.5f;

        [Header("What Counts As A Corner")]
        [Tooltip("How close the wall at the corner must be (m)")]
        [Min(0f)] public float Range = 2.5f;
        [Tooltip("How far beside the crosshair (degrees) a wall edge still counts as aimed at")]
        [Range(0f, 45f)] public float EdgeAngle = 6f;
        [Tooltip("How much farther than the wall the leaned eye must see for the corner to be worth peeking (m)")]
        [Min(0f)] public float OpenMargin = 1.5f;
        [Tooltip("How squarely the wall must face the player (dot of its normal and the view); walls run alongside don't count")]
        [Range(0f, 1f)] public float FacingMin = 0.5f;
    }
}
