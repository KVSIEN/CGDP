using UnityEngine;

namespace CGD.Player
{
    [CreateAssetMenu(fileName = "PlayerCameraSettings", menuName = "CGD/Player/Player Camera Settings")]
    public class PlayerCameraSettings : ScriptableObject
    {
        [Header("Pitch Limits")]
        public float MinPitch = -80f;
        public float MaxPitch = 80f;

        [Header("Rotation Smoothing")]
        public float RotationSmoothing = 0.05f;

        [Header("Third Person")]
        public float TpDistance = 4f;
        public float TpMinDistance = 0.5f;
        public float ShoulderOffset = 0.5f;
        public float CollisionRadius = 0.2f;
        public LayerMask CollisionMask = ~0;

        [Header("Transition")]
        public float TransitionSmoothTime = 0.12f;

        [Header("Body Rotation")]
        public float FpBodySmoothTime = 0.02f;
        public float TpBodySmoothTime = 0.12f;

        [Header("Crouch")]
        public float CrouchHeadLower = 0.65f;
        public float CrouchHeadSmoothTime = 0.08f;

        [Header("ADS")]
        [Tooltip("Fallback ADS FOV used before a weapon is equipped. WeaponData.AdsFovDeg overrides at runtime via SetAdsProfile().")]
        public float AdsFov = 45f;
        public float AdsTpDistance = 1.5f;
        [Tooltip("Shoulder offset while ADS in third-person. Keep non-zero so the camera stays beside the player, not behind their head.")]
        public float AdsTpShoulderOffset = 0.25f;
        public float AdsSensitivityMult = 0.5f;
        [Tooltip("Fallback ADS transition speed used before a weapon is equipped. WeaponData.AdsSpeed overrides at runtime via SetAdsProfile().")]
        public float AdsSpeed = 10f;

        [Header("FOV")]
        public float BaseFov = 70f;
        public float SprintFov = 80f;
        public float FovSpeed = 8f;

        [Header("Lock-On")]
        [Tooltip("Degrees per second the view turns toward a locked target")]
        public float LockOnTurnSpeed = 360f;

        [Header("Corner Peek")]
        [Tooltip("Lean out past a nearby wall edge automatically while aiming")]
        public bool PeekEnabled = true;
        [Tooltip("How far into aiming down sights (0..1) before the lean can start")]
        [Range(0f, 1f)] public float PeekMinAds = 0.5f;
        [Tooltip("How far the eye slides sideways at full lean (m)")]
        public float PeekLeanDistance = 0.4f;
        [Tooltip("How far the view tilts at full lean (degrees)")]
        public float PeekRoll = 12f;
        [Tooltip("How close the wall at the corner must be (m)")]
        public float PeekRange = 2.5f;
        [Tooltip("How far beside the crosshair (degrees) a wall edge still counts as aimed at")]
        public float PeekEdgeAngle = 6f;
        [Tooltip("How much farther than the wall the leaned eye must see for the corner to be worth peeking (m)")]
        public float PeekOpenMargin = 1.5f;
        [Tooltip("How squarely the wall must face the player (dot of its normal and the view); walls run alongside don't count")]
        [Range(0f, 1f)] public float PeekFacingMin = 0.5f;
        [Tooltip("Space kept between the leaned eye and any wall beside it (m)")]
        public float PeekWallPadding = 0.25f;
        [Tooltip("Share of the full lean distance that must be free beside the player for a lean to start")]
        [Range(0f, 1f)] public float PeekMinRoom = 0.5f;
        [Tooltip("Seconds a lean holds after the corner stops qualifying, so it doesn't flicker along an edge")]
        public float PeekHoldTime = 0.3f;
        [Tooltip("Smoothing time of leaning in and out (s)")]
        public float PeekSmoothTime = 0.12f;

        [Header("Recoil")]
        [Tooltip("Degrees of deliberate downward pull that move the recoil recovery origin")]
        public float CounterplayThreshold = 2f;
    }
}
