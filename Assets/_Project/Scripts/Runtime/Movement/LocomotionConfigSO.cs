using UnityEngine;

namespace AetherBlade.Movement
{
    /// <summary>
    /// Controls how default WASD input maps to grounded vs. Always-Hover aerial locomotion.
    /// </summary>
    public enum LocomotionStyle
    {
        /// <summary>
        /// Legacy grounded-to-sprint mode preserved for deterministic solver configurability:
        /// WASD walks at low speed; holding Left Shift boosts into aerial glide (S1..S4) with SprintToBrake.
        /// </summary>
        GroundedWalkToFlightSprint = 0,

        /// <summary>
        /// Production mode for Aeron: WASD hovers above ground (S0..S3) with Idle_Hover;
        /// holding Left Shift boosts to S4 Sprint with SprintToBrake deceleration.
        /// </summary>
        AlwaysHoverGlide = 1
    }

    /// <summary>
    /// Designer-tunable movement parameters for Aeron's horizontal WASD and Sprint locomotion.
    /// </summary>
    [CreateAssetMenu(fileName = "LocomotionConfig", menuName = "AetherBlade/Movement/Locomotion Config")]
    public sealed class LocomotionConfigSO : ScriptableObject
    {
        [Header("Mode")]
        public LocomotionStyle DefaultStyle = LocomotionStyle.GroundedWalkToFlightSprint;

        [Header("Horizontal Speeds (m/s)")]
        [Min(0.5f)] public float WalkSpeed = 1.75f;
        [Min(1.0f)] public float HoverCruiseSpeed = 3.80f;
        [Min(2.0f)] public float SprintMaxSpeed = 7.40f;
        [Range(1.5f, 3.5f)] public float HoverMaxTier = 3.0f;

        [Header("Acceleration & Turning")]
        [Min(1.0f)] public float Acceleration = 10.5f;
        [Min(1.0f)] public float SprintAcceleration = 6.8f;
        [Min(1.0f)] public float Deceleration = 10.5f;
        [Min(1.0f)] public float BrakeDeceleration = 15.0f;
        [Min(60.0f)] public float TurnSpeedDegPerSec = 380.0f;

        [Header("Banking & Directional Blend")]
        [Range(15.0f, 90.0f)] public float BankFullAngleDeg = 42.0f;
        [Min(1.0f)] public float AnimParamSmoothing = 7.5f;
        [Min(0.0f)] public float AnimDampTime = 0.06f;
        [Range(0.01f, 0.30f)] public float InputDeadzone = 0.08f;

        [Header("Sprint Brake")]
        [Range(1.5f, 3.8f)] public float BrakeTriggerSpeedTier = 2.65f;
        [Min(0.1f)] public float BrakeTriggerMinSpeedRatio = 0.55f;
        [Min(0.1f)] public float BrakeCooldown = 0.65f;

        [Header("Visual Grounding & Smoothing")]
        public float GroundedVisualOffsetY = -0.14f;
        public float HoverVisualOffsetY = 0.0f;
        [Min(0.02f)] public float VisualHeightSmoothTime = 0.16f;

        [Header("Grounding (No Vertical Flight)")]
        [Min(1.0f)] public float Gravity = 22.0f;
        [Min(0.1f)] public float GroundStickVelocity = 2.0f;
    }
}
