using UnityEngine;

namespace AetherBlade.Movement
{
    /// <summary>
    /// Frame input snapshot passed to <see cref="LocomotionSolver"/>.
    /// </summary>
    public struct LocomotionStepInput
    {
        public Vector2 MoveInput;
        public Vector3 CameraForwardXZ;
        public Vector3 CameraRightXZ;
        public Vector3 CurrentFacingXZ;
        public bool SprintHeld;
        public bool UseHoverGlideMode;
    }

    /// <summary>
    /// Deterministic output produced by <see cref="LocomotionSolver"/> for driving grounded walk, hover sprint, and Animator parameters.
    /// </summary>
    public struct LocomotionStepOutput
    {
        public Vector3 HorizontalVelocity;
        public Vector3 DesiredFacingXZ;
        public float CurrentSpeed;
        public float SpeedTier;
        public Vector2 AnimMoveLocal;
        public bool IsMoving;
        public bool HasMoveInput;
        public bool IsSprinting;
        public bool IsGroundedWalk;
        public bool PreferHoverIdle;
        public bool TriggerBrake;
    }

    /// <summary>
    /// Pure C# horizontal locomotion solver (Grounded Walk WASD -> Hover/Flight Sprint on Shift,
    /// plus optional AlwaysHoverGlide mode, zero vertical flight) decoupled from MonoBehaviour for EditMode tests.
    /// </summary>
    public sealed class LocomotionSolver
    {
        public float WalkSpeed = 1.75f;
        public float HoverCruiseSpeed = 3.80f;
        public float SprintMaxSpeed = 7.40f;
        public float HoverMaxTier = 3.0f;
        public float Acceleration = 10.5f;
        public float SprintAcceleration = 6.8f;
        public float Deceleration = 10.5f;
        public float BrakeDeceleration = 15.0f;
        public float BankFullAngleDeg = 42.0f;
        public float AnimParamSmoothing = 7.5f;
        public float InputDeadzone = 0.08f;
        public float BrakeTriggerSpeedTier = 2.65f;
        public float BrakeTriggerMinSpeedRatio = 0.55f;
        public float BrakeCooldown = 0.65f;

        private Vector3 _velocityXZ;
        private Vector2 _smoothedAnimLocal = new Vector2(0.0f, 1.0f);
        private float _smoothedSpeedTier;
        private float _peakTierBeforeStop;
        private float _brakeCooldownTimer;
        private bool _wasMoving;
        private bool _wasFlightSprinting;

        public void ApplyConfig(LocomotionConfigSO cfg)
        {
            if (cfg == null) return;
            WalkSpeed = cfg.WalkSpeed;
            HoverCruiseSpeed = cfg.HoverCruiseSpeed;
            SprintMaxSpeed = cfg.SprintMaxSpeed;
            HoverMaxTier = cfg.HoverMaxTier;
            Acceleration = cfg.Acceleration;
            SprintAcceleration = cfg.SprintAcceleration;
            Deceleration = cfg.Deceleration;
            BrakeDeceleration = cfg.BrakeDeceleration;
            BankFullAngleDeg = cfg.BankFullAngleDeg;
            AnimParamSmoothing = cfg.AnimParamSmoothing;
            InputDeadzone = cfg.InputDeadzone;
            BrakeTriggerSpeedTier = cfg.BrakeTriggerSpeedTier;
            BrakeTriggerMinSpeedRatio = cfg.BrakeTriggerMinSpeedRatio;
            BrakeCooldown = cfg.BrakeCooldown;
        }

        public void Reset()
        {
            _velocityXZ = Vector3.zero;
            _smoothedAnimLocal = new Vector2(0.0f, 1.0f);
            _smoothedSpeedTier = 0.0f;
            _peakTierBeforeStop = 0.0f;
            _brakeCooldownTimer = 0.0f;
            _wasMoving = false;
            _wasFlightSprinting = false;
        }

        public LocomotionStepOutput Step(in LocomotionStepInput input, float dt)
        {
            float safeDt = Mathf.Max(0.0f, dt);
            if (_brakeCooldownTimer > 0.0f)
            {
                _brakeCooldownTimer = Mathf.Max(0.0f, _brakeCooldownTimer - safeDt);
            }

            Vector2 clampedInput = Vector2.ClampMagnitude(input.MoveInput, 1.0f);
            float inputMag = clampedInput.magnitude;
            bool hasInput = inputMag > InputDeadzone;

            Vector3 camFwd = new Vector3(input.CameraForwardXZ.x, 0.0f, input.CameraForwardXZ.z);
            camFwd = camFwd.sqrMagnitude > 1e-6f ? camFwd.normalized : Vector3.forward;

            Vector3 camRight = new Vector3(input.CameraRightXZ.x, 0.0f, input.CameraRightXZ.z);
            camRight = camRight.sqrMagnitude > 1e-6f ? camRight.normalized : Vector3.right;

            Vector3 facing = new Vector3(input.CurrentFacingXZ.x, 0.0f, input.CurrentFacingXZ.z);
            facing = facing.sqrMagnitude > 1e-6f ? facing.normalized : camFwd;

            Vector3 moveDirXZ = Vector3.zero;
            if (hasInput)
            {
                Vector3 rawDir = camFwd * clampedInput.y + camRight * clampedInput.x;
                moveDirXZ = rawDir.sqrMagnitude > 1e-6f ? rawDir.normalized : facing;
            }

            bool isSprinting = hasInput && input.SprintHeld;
            bool groundedWalkInput = hasInput && !input.UseHoverGlideMode && !isSprinting;

            float targetSpeed = 0.0f;
            if (hasInput)
            {
                if (isSprinting)
                {
                    targetSpeed = SprintMaxSpeed * inputMag;
                }
                else if (input.UseHoverGlideMode)
                {
                    targetSpeed = HoverCruiseSpeed * inputMag;
                }
                else
                {
                    targetSpeed = WalkSpeed * inputMag;
                }
            }

            Vector3 targetVelocity = hasInput ? moveDirXZ * targetSpeed : Vector3.zero;

            bool triggerBrake = false;
            if (!hasInput && _wasMoving && _brakeCooldownTimer <= 0.0f)
            {
                float currentSpeedBeforeStop = _velocityXZ.magnitude;
                if (_peakTierBeforeStop >= BrakeTriggerSpeedTier &&
                    currentSpeedBeforeStop >= SprintMaxSpeed * BrakeTriggerMinSpeedRatio)
                {
                    triggerBrake = true;
                    _brakeCooldownTimer = BrakeCooldown;
                }
            }

            float accelRate;
            if (!hasInput)
            {
                accelRate = triggerBrake || _brakeCooldownTimer > 0.0f ? BrakeDeceleration : Deceleration;
            }
            else if (isSprinting)
            {
                accelRate = SprintAcceleration;
            }
            else
            {
                accelRate = Acceleration;
            }

            _velocityXZ = Vector3.MoveTowards(_velocityXZ, targetVelocity, accelRate * safeDt);
            _velocityXZ.y = 0.0f;

            float speed = _velocityXZ.magnitude;
            float rawTier = ComputeSpeedTier(speed, input.UseHoverGlideMode);
            float smoothT = 1.0f - Mathf.Exp(-AnimParamSmoothing * safeDt);
            _smoothedSpeedTier = Mathf.Lerp(_smoothedSpeedTier, rawTier, smoothT);

            if (hasInput)
            {
                _peakTierBeforeStop = Mathf.Max(_peakTierBeforeStop, _smoothedSpeedTier);
                if (!groundedWalkInput)
                {
                    _wasFlightSprinting = true;
                }
                else if (_wasFlightSprinting && speed <= WalkSpeed * 1.15f)
                {
                    _wasFlightSprinting = false;
                }
            }
            else if (speed < 0.15f)
            {
                _peakTierBeforeStop = 0.0f;
                _wasFlightSprinting = false;
            }

            bool isGroundedWalkOut = !input.UseHoverGlideMode &&
                ((groundedWalkInput && !_wasFlightSprinting) || (!hasInput && !_wasFlightSprinting && speed > 0.25f));

            Vector2 targetAnimLocal = ComputeDirectionalAnimVector(facing, moveDirXZ, hasInput, isGroundedWalkOut, out float signedAngle);
            _smoothedAnimLocal = SmoothDirectionalAnimVector(_smoothedAnimLocal, targetAnimLocal, hasInput, isGroundedWalkOut, signedAngle, smoothT);

            bool isMovingOut = hasInput || speed > 0.25f;
            _wasMoving = hasInput;

            return new LocomotionStepOutput
            {
                HorizontalVelocity = _velocityXZ,
                DesiredFacingXZ = hasInput ? moveDirXZ : facing,
                CurrentSpeed = speed,
                SpeedTier = _smoothedSpeedTier,
                AnimMoveLocal = _smoothedAnimLocal,
                IsMoving = isMovingOut,
                HasMoveInput = hasInput,
                IsSprinting = isSprinting,
                IsGroundedWalk = isGroundedWalkOut,
                PreferHoverIdle = input.UseHoverGlideMode,
                TriggerBrake = triggerBrake,
            };
        }

        private float ComputeSpeedTier(float speed, bool useHoverGlide)
        {
            if (speed <= 0.05f) return 0.0f;

            if (useHoverGlide)
            {
                float cruise = Mathf.Max(0.5f, HoverCruiseSpeed);
                float sprintHover = Mathf.Max(cruise + 0.1f, SprintMaxSpeed);
                if (speed <= cruise)
                {
                    return (speed / cruise) * HoverMaxTier; // S0 -> S3
                }
                float sprintNormHover = Mathf.Clamp01((speed - cruise) / (sprintHover - cruise));
                return Mathf.Lerp(HoverMaxTier, 4.0f, sprintNormHover); // S3 -> S4
            }

            float walk = Mathf.Max(0.5f, WalkSpeed);
            float sprint = Mathf.Max(walk + 0.1f, SprintMaxSpeed);
            if (speed <= walk)
            {
                return (speed / walk) * 1.0f; // 0..1 (Walk -> S1 Slow)
            }

            float flightNorm = Mathf.Clamp01((speed - walk) / (sprint - walk));
            return 1.0f + flightNorm * 3.0f; // 1..4 (S1 Slow -> S2 Cruise -> S3 Fast -> S4 Sprint)
        }

        private Vector2 ComputeDirectionalAnimVector(Vector3 facing, Vector3 moveDirXZ, bool hasInput, bool isGroundedWalk, out float signedAngle)
        {
            if (!hasInput || isGroundedWalk)
            {
                signedAngle = 0.0f;
                return new Vector2(0.0f, 1.0f);
            }

            signedAngle = Vector3.SignedAngle(facing, moveDirXZ, Vector3.up);
            float forwardDot = Vector3.Dot(facing, moveDirXZ);

            float turnRatio = Mathf.Clamp(signedAngle / Mathf.Max(5.0f, BankFullAngleDeg), -1.0f, 1.0f);
            float forwardZ = forwardDot < -0.20f ? Mathf.Clamp(forwardDot, -1.0f, 1.0f) : 1.0f;

            Vector2 dir = new Vector2(turnRatio, forwardZ);
            if (dir.sqrMagnitude > 1.0f)
            {
                dir.Normalize();
            }
            return dir;
        }

        private static Vector2 SmoothDirectionalAnimVector(Vector2 current, Vector2 target, bool hasInput, bool isGroundedWalk, float signedAngle, float t)
        {
            Vector2 next = Vector2.Lerp(current, target, t);
            if (!hasInput || isGroundedWalk)
            {
                return next;
            }

            // Keep aerial directional blend away from (0,0) so 180-deg turns bank cleanly through 1R/2L.
            if (next.sqrMagnitude < 0.42f)
            {
                float bankSide = Mathf.Abs(current.x) > 0.10f
                    ? Mathf.Sign(current.x)
                    : (Mathf.Abs(target.x) > 0.05f ? Mathf.Sign(target.x) : (signedAngle >= 0.0f ? 1.0f : -1.0f));
                next += new Vector2(bankSide * 0.65f, 0.0f);
            }

            return next.sqrMagnitude > 1e-4f ? next.normalized : target;
        }
    }
}
