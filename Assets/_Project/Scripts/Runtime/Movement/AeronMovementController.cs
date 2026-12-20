using AetherBlade.Aeron;
using AetherBlade.Camera;
using AetherBlade.Combat;
using UnityEngine;

namespace AetherBlade.Movement
{
    /// <summary>
    /// Drives Aeron's grounded walk (WASD) + aerial hover sprint (Left Shift) locomotion (zero vertical flight),
    /// moving the player CharacterController root while smoothly grounding/levitating child Aeron_Visual.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(MovementInputReader))]
    public sealed class AeronMovementController : MonoBehaviour
    {
        private static readonly int s_SpeedTierHash = Animator.StringToHash("SpeedTier");
        private static readonly int s_MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int s_MoveZHash = Animator.StringToHash("MoveZ");
        private static readonly int s_IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int s_HasInputHash = Animator.StringToHash("HasInput");
        private static readonly int s_IsSprintingHash = Animator.StringToHash("IsSprinting");
        private static readonly int s_IsGroundedWalkHash = Animator.StringToHash("IsGroundedWalk");
        private static readonly int s_PreferHoverIdleHash = Animator.StringToHash("PreferHoverIdle");
        private static readonly int s_BrakeTriggerHash = Animator.StringToHash("BrakeTrigger");

        [Header("References")]
        [SerializeField] private LocomotionConfigSO m_Config;
        [SerializeField] private Transform m_CameraTransform;
        [SerializeField] private Transform m_VisualTransform;
        [SerializeField] private Animator m_Animator;
        [SerializeField] private AeronSwordGroundSparkController m_SparkController;
        [SerializeField] private AeronCombatController m_CombatController;
        [SerializeField] private AeronFollowCamera m_FollowCamera;

        private CharacterController _controller;
        private MovementInputReader _inputReader;
        private Transform _selfTransform;
        private readonly LocomotionSolver _solver = new LocomotionSolver();

        private float _verticalVelocity;
        private float _currentVisualOffsetY;
        private float _visualOffsetVelY;
        private bool _useHoverGlideMode;
        private LocomotionStepOutput _lastOutput;

        public float CurrentSpeed => _lastOutput.CurrentSpeed;
        public float CurrentSpeedTier => _lastOutput.SpeedTier;
        public bool IsMoving => _lastOutput.IsMoving;
        public bool IsSprinting => _lastOutput.IsSprinting;
        public bool IsGroundedWalk => _lastOutput.IsGroundedWalk;
        public bool UseHoverGlideMode => _useHoverGlideMode;
        public float SprintNormalized => m_Config != null && m_Config.SprintMaxSpeed > 0.1f
            ? Mathf.Clamp01(_lastOutput.CurrentSpeed / m_Config.SprintMaxSpeed)
            : 0.0f;

        private void Awake()
        {
            _selfTransform = transform;
            _controller = GetComponent<CharacterController>();
            _inputReader = GetComponent<MovementInputReader>();

            if (m_Animator == null)
            {
                m_Animator = GetComponentInChildren<Animator>(true);
            }
            if (m_VisualTransform == null)
            {
                m_VisualTransform = m_Animator != null ? m_Animator.transform : _selfTransform.Find("Aeron_Visual");
            }
            if (m_SparkController == null)
            {
                m_SparkController = GetComponentInChildren<AeronSwordGroundSparkController>(true);
            }
            if (m_CombatController == null)
            {
                m_CombatController = GetComponent<AeronCombatController>();
            }
            if (m_CameraTransform == null && UnityEngine.Camera.main != null)
            {
                m_CameraTransform = UnityEngine.Camera.main.transform;
            }
            if (m_FollowCamera == null && m_CameraTransform != null)
            {
                m_FollowCamera = m_CameraTransform.GetComponent<AeronFollowCamera>();
            }

            if (m_Config != null)
            {
                _solver.ApplyConfig(m_Config);
                _useHoverGlideMode = m_Config.DefaultStyle == LocomotionStyle.AlwaysHoverGlide;
            }

            IgnoreChildColliders();

            if (m_Animator != null)
            {
                m_Animator.applyRootMotion = false;
            }

            // Use actual world velocity instead of preview-only simulated glide speed
            if (m_SparkController != null)
            {
                m_SparkController.SetSimulatedGlideSpeed(0.0f);
            }

            SnapVisualGroundHeight();
        }

        private void OnEnable()
        {
            _solver.Reset();
            _verticalVelocity = 0.0f;
            if (m_Config != null)
            {
                _useHoverGlideMode = m_Config.DefaultStyle == LocomotionStyle.AlwaysHoverGlide;
            }
            SnapVisualGroundHeight();
        }

        private void Update()
        {
            if (m_Config != null && m_Config.DefaultStyle == LocomotionStyle.AlwaysHoverGlide)
            {
                _useHoverGlideMode = true;
            }
            else if (_inputReader != null && _inputReader.ToggleHoverModePressedThisFrame)
            {
                _useHoverGlideMode = !_useHoverGlideMode;
            }

            float dt = Time.deltaTime;

            // Combat override: hand off horizontal lunge & attack facing to AeronCombatController
            if (m_CombatController != null && m_CombatController.IsAttacking)
            {
                _solver.Reset();
                _lastOutput = new LocomotionStepOutput
                {
                    HorizontalVelocity = m_CombatController.CombatHorizontalVelocity,
                    DesiredFacingXZ = m_CombatController.AttackFacingXZ,
                    CurrentSpeed = m_CombatController.CombatHorizontalVelocity.magnitude,
                    PreferHoverIdle = _useHoverGlideMode,
                };

                ApplyRotation(_lastOutput.DesiredFacingXZ, dt, overrideTurnSpeed: 760.0f);
                ApplyHorizontalAndGravityMove(_lastOutput.HorizontalVelocity, dt);
                UpdateVisualGroundOffset(in _lastOutput, dt);
                return;
            }

            ResolveCameraAxes(out Vector3 camFwdXZ, out Vector3 camRightXZ);

            var stepInput = new LocomotionStepInput
            {
                MoveInput = _inputReader != null ? _inputReader.MoveInput : Vector2.zero,
                CameraForwardXZ = camFwdXZ,
                CameraRightXZ = camRightXZ,
                CurrentFacingXZ = _selfTransform.forward,
                SprintHeld = _inputReader != null && _inputReader.SprintHeld,
                UseHoverGlideMode = _useHoverGlideMode,
            };

            _lastOutput = _solver.Step(in stepInput, dt);

            // Elden Ring Lock-On strafe facing: face locked target when hovering/gliding (free facing when sprinting)
            Vector3 desiredFacing = _lastOutput.DesiredFacingXZ;
            if (m_FollowCamera != null && m_FollowCamera.IsLockedOn && !_lastOutput.IsSprinting)
            {
                Vector3 toTarget = m_FollowCamera.LockedTargetPosition - _selfTransform.position;
                toTarget.y = 0.0f;
                if (toTarget.sqrMagnitude > 1e-4f)
                {
                    desiredFacing = toTarget.normalized;
                }
            }

            ApplyRotation(desiredFacing, dt);
            ApplyHorizontalAndGravityMove(_lastOutput.HorizontalVelocity, dt);
            UpdateVisualGroundOffset(in _lastOutput, dt);
            PushAnimatorParameters(in _lastOutput, dt);
        }

        public void ConfigureRuntimeReferences(LocomotionConfigSO config, Transform cameraTransform)
        {
            m_Config = config;
            m_CameraTransform = cameraTransform;
            if (m_Config != null)
            {
                _solver.ApplyConfig(m_Config);
                _useHoverGlideMode = m_Config.DefaultStyle == LocomotionStyle.AlwaysHoverGlide;
            }
            SnapVisualGroundHeight();
        }

        private void IgnoreChildColliders()
        {
            if (_controller == null) return;
            Collider[] childColliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < childColliders.Length; i++)
            {
                Collider col = childColliders[i];
                if (col != null && col != _controller)
                {
                    Physics.IgnoreCollision(_controller, col, true);
                }
            }
        }

        private void ResolveCameraAxes(out Vector3 fwdXZ, out Vector3 rightXZ)
        {
            if (m_CameraTransform == null && UnityEngine.Camera.main != null)
            {
                m_CameraTransform = UnityEngine.Camera.main.transform;
            }

            if (m_CameraTransform != null)
            {
                Vector3 f = m_CameraTransform.forward;
                f.y = 0.0f;
                fwdXZ = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;

                Vector3 r = m_CameraTransform.right;
                r.y = 0.0f;
                rightXZ = r.sqrMagnitude > 1e-6f ? r.normalized : Vector3.right;
                return;
            }

            fwdXZ = Vector3.forward;
            rightXZ = Vector3.right;
        }

        private void ApplyRotation(Vector3 desiredFacingXZ, float dt, float overrideTurnSpeed = -1.0f)
        {
            if (desiredFacingXZ.sqrMagnitude <= 1e-6f) return;
            float turnSpeed = overrideTurnSpeed > 0.0f
                ? overrideTurnSpeed
                : (m_Config != null ? m_Config.TurnSpeedDegPerSec : 380.0f);
            Quaternion targetRot = Quaternion.LookRotation(desiredFacingXZ, Vector3.up);
            _selfTransform.rotation = Quaternion.RotateTowards(_selfTransform.rotation, targetRot, turnSpeed * dt);
        }

        private void ApplyHorizontalAndGravityMove(Vector3 horizontalVelocity, float dt)
        {
            if (_controller == null) return;

            float gravity = m_Config != null ? m_Config.Gravity : 22.0f;
            float groundStick = m_Config != null ? m_Config.GroundStickVelocity : 2.0f;

            if (_controller.isGrounded && _verticalVelocity < 0.0f)
            {
                _verticalVelocity = -groundStick;
            }
            else
            {
                _verticalVelocity -= gravity * dt;
            }

            Vector3 motion = new Vector3(horizontalVelocity.x, _verticalVelocity, horizontalVelocity.z) * dt;
            _controller.Move(motion);
        }

        private void SnapVisualGroundHeight()
        {
            float groundedY = m_Config != null ? m_Config.GroundedVisualOffsetY : -0.14f;
            float hoverY = m_Config != null ? m_Config.HoverVisualOffsetY : 0.0f;
            _currentVisualOffsetY = _useHoverGlideMode ? hoverY : groundedY;
            _visualOffsetVelY = 0.0f;

            if (m_VisualTransform != null && m_VisualTransform != _selfTransform)
            {
                Vector3 lp = m_VisualTransform.localPosition;
                lp.y = _currentVisualOffsetY;
                m_VisualTransform.localPosition = lp;
            }
        }

        private void UpdateVisualGroundOffset(in LocomotionStepOutput output, float dt)
        {
            if (m_VisualTransform == null || m_VisualTransform == _selfTransform) return;

            float groundedY = m_Config != null ? m_Config.GroundedVisualOffsetY : -0.14f;
            float hoverY = m_Config != null ? m_Config.HoverVisualOffsetY : 0.0f;
            float smoothTime = m_Config != null ? m_Config.VisualHeightSmoothTime : 0.16f;

            bool isAirbornePose = output.PreferHoverIdle || (output.IsMoving && !output.IsGroundedWalk);
            if (!isAirbornePose && m_Animator != null)
            {
                AnimatorStateInfo cur = m_Animator.GetCurrentAnimatorStateInfo(0);
                bool waitingInBrake = cur.IsName("SprintToBrake") &&
                    (!m_Animator.IsInTransition(0) || !m_Animator.GetNextAnimatorStateInfo(0).IsName("Idle_Rest"));
                if (waitingInBrake)
                {
                    isAirbornePose = true;
                }
            }

            float targetY = isAirbornePose ? hoverY : groundedY;
            _currentVisualOffsetY = Mathf.SmoothDamp(_currentVisualOffsetY, targetY, ref _visualOffsetVelY, smoothTime, Mathf.Infinity, dt);

            Vector3 lp = m_VisualTransform.localPosition;
            lp.y = _currentVisualOffsetY;
            m_VisualTransform.localPosition = lp;
        }

        private void PushAnimatorParameters(in LocomotionStepOutput output, float dt)
        {
            if (m_Animator == null) return;

            float dampTime = m_Config != null ? m_Config.AnimDampTime : 0.06f;
            m_Animator.SetFloat(s_SpeedTierHash, output.SpeedTier, dampTime, dt);
            m_Animator.SetFloat(s_MoveXHash, output.AnimMoveLocal.x, dampTime, dt);
            m_Animator.SetFloat(s_MoveZHash, output.AnimMoveLocal.y, dampTime, dt);
            m_Animator.SetBool(s_IsMovingHash, output.IsMoving);
            m_Animator.SetBool(s_HasInputHash, output.HasMoveInput);
            m_Animator.SetBool(s_IsSprintingHash, output.IsSprinting);
            m_Animator.SetBool(s_IsGroundedWalkHash, output.IsGroundedWalk);
            m_Animator.SetBool(s_PreferHoverIdleHash, output.PreferHoverIdle);

            if (output.HasMoveInput)
            {
                m_Animator.ResetTrigger(s_BrakeTriggerHash);
            }
            if (output.TriggerBrake)
            {
                m_Animator.SetTrigger(s_BrakeTriggerHash);
            }
        }
    }
}
