using UnityEngine;
using CGD.Meters;

namespace CGD.Player
{
    [CreateAssetMenu(fileName = "PlayerMovementSettings", menuName = "CGD/Player/Player Movement Settings")]
    public class PlayerMovementSettings : ScriptableObject
    {
        [Header("Speed")]
        public float WalkSpeed = 4.5f;
        public float SprintSpeed = 7.5f;
        [Tooltip("A toggled sprint (click-to-sprint) ends once there has been no move input for this long. The grace lets the stick pass through the centre when flicked to the other side without dropping the sprint.")]
        [Min(0f)] public float ToggledSprintStopDelay = 0.15f;
        public float CrouchSpeed = 2.5f;
        [Tooltip("Speed cap while aiming down sights. Replaces walk/sprint speed (not added to it); never speeds up crouching.")]
        public float AdsWalkSpeed = 3f;
        public float Acceleration = 32f;
        public float Deceleration = 40f;
        [Tooltip("Share of Acceleration available in the air, for steering and for easing toward the take-off speed")]
        public float AirControl = 0.5f;
        [Tooltip("Per second, how much of a jump's horizontal speed is lost while no direction is held in the air. 0 = glides on untouched")]
        public float AirDrag = 0.6f;

        [Header("Jump")]
        public float JumpHeight = 1.2f;
        public float GravityScale = 2.5f;
        public float FallGravityScale = 4f;
        public float LowJumpGravityScale = 3f;
        public float MaxFallSpeed = 25f;
        public float CoyoteTime = 0.12f;
        public float JumpBufferTime = 0.15f;

        [Header("Crouch")]
        public float StandHeight = 2f;
        public float CrouchHeight = 1f;
        public float CrouchTransitionSpeed = 12f;

        [Header("Ground")]
        public float GroundCheckDistance = 0.06f;
        public LayerMask GroundMask = ~0;
        public float MaxSlopeAngle = 46f;

        [Header("Step Climbing")]
        public float MaxStepHeight = 0.3f;
        public float StepCheckDistance = 0.45f;
        public float StepClimbSpeed = 8f;

        [Header("Stamina")]
        [Tooltip("Drained per second while sprinting; sprint stops when it runs out. Leave Meter empty for free sprinting.")]
        public MeterCost SprintCost;

        [Header("Slide")]
        [Tooltip("Extra speed added on top of sprint speed when a slide starts")]
        public float SlideBoost = 3f;
        [Tooltip("Friction in m/s². Constant, so the slide glides at pace and then runs out, instead of braking hard at the start")]
        public float SlideDeceleration = 9f;
        public float SlideMinSpeed = 2f;
        public float SlideDuration = 1.2f;
        [Tooltip("Degrees per second a held direction bends the slide")]
        public float SlideSteer = 60f;

        [Header("Mantle")]
        [Tooltip("Horizontal distance in front of the player to check for a ledge")]
        public float MantleReach = 1.1f;
        [Tooltip("How long after pressing Jump (while holding forward) to keep retrying the mantle each physics step, so a jump can carry the player up to a ledge")]
        public float MantleBufferTime = 0.3f;
        [Tooltip("Lowest ledge top, relative to the feet, that can be mantled. Lower obstacles are just jumped over.")]
        public float MantleMinHeight = 0.5f;
        [Tooltip("Highest ledge top that can be mantled, above the ground the player last stood on (a jump doesn't add to it). 1.5 m: a floor level (1 m) can be climbed, a door-high wall or a railed ledge (2 m) can't")]
        public float MantleMaxHeight = 1.5f;
        [Tooltip("Base speed at which the player is moved onto the ledge (m/s)")]
        public float MantleSpeed = 5.5f;
        [Tooltip("Multiplier on Mantle Speed by ledge height: 0 = Mantle Min Height, 1 = Mantle Max Height")]
        public AnimationCurve MantleSpeedByHeight = AnimationCurve.Linear(0f, 1.5f, 1f, 0.75f);
        [Tooltip("How far past the ledge edge the player is placed after mantling")]
        public float MantleStepOver = 0.4f;
        [Tooltip("Forward speed the player leaves a mantle with, so a climb flows into the next step instead of stopping dead")]
        public float MantleExitSpeed = 2.5f;

        [Header("Ladders")]
        [Tooltip("How fast the player climbs a ladder up or down (m/s); getting on and off runs twice as fast")]
        public float ClimbSpeed = 3f;
    }
}
