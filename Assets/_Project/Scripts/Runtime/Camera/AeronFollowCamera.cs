using System.Collections.Generic;
using AetherBlade.Combat;
using AetherBlade.Movement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace AetherBlade.Camera
{
    /// <summary>
    /// Elden Ring / AAA Third-Person Action-RPG Camera for Aeron.
    /// Features:
    /// - Auto cursor-lock free mouse-look (Esc / Tab to toggle cursor, click viewport to re-lock)
    /// - Critically-damped orbit inertia + gentle Elden Ring auto-align behind movement
    /// - Target Lock-On (Middle Mouse Button or Q) framing both Aeron and the locked target + UI reticle
    /// - Fast pull-in / smooth recover SphereCast spring-arm collision
    /// - Dynamic sprint FOV, finisher FOV punch, and damped impact micro-shake
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class AeronFollowCamera : MonoBehaviour
    {
        [Header("Target References")]
        [SerializeField] private Transform m_Target;
        [SerializeField] private AeronMovementController m_MovementController;
        [SerializeField] private MovementInputReader m_InputReader;
        [SerializeField] private RectTransform m_LockOnReticle;

        [Header("Elden Ring Framing")]
        [SerializeField] private Vector3 m_TargetOffset = new Vector3(0.0f, 0.76f, 0.0f);
        [SerializeField] private float m_ShoulderOffsetX = 0.12f;
        [SerializeField] private float m_DefaultYaw = 0.0f;
        [SerializeField] private float m_DefaultPitch = 11.0f;
        [SerializeField] private float m_DefaultDistance = 2.35f;
        [SerializeField] private float m_MinPitch = -14.0f;
        [SerializeField] private float m_MaxPitch = 52.0f;
        [SerializeField] private float m_MinDistance = 1.65f;
        [SerializeField] private float m_MaxDistance = 3.50f;

        [Header("Mouse Look & Inertia")]
        [SerializeField] private bool m_AutoLockCursorOnStart = true;
        [SerializeField] private bool m_AllowScrollZoom = false;
        [SerializeField] private float m_OrbitSensitivity = 0.14f;
        [SerializeField] private float m_OrbitSmoothing = 22.0f;
        [SerializeField] private float m_ZoomSensitivity = 0.35f;
        [SerializeField] private float m_AutoAlignSpeed = 1.6f;
        [SerializeField] private float m_AutoAlignDelay = 1.25f;

        [Header("Target Lock-On (MMB / Q)")]
        [SerializeField] private float m_LockOnMaxDistance = 16.0f;
        [SerializeField] private float m_LockOnBreakDistance = 21.0f;
        [SerializeField] private float m_LockOnPitchBias = 3.5f;
        [SerializeField] private float m_LockOnFollowSpeed = 10.5f;
        [SerializeField] private float m_LockOnTargetFocusWeight = 0.20f;

        [Header("Follow Damping, FOV & Juice")]
        [SerializeField] private float m_FollowSmoothTime = 0.06f;
        [SerializeField] private float m_BaseFov = 54.0f;
        [SerializeField] private float m_SprintMaxFov = 61.0f;
        [SerializeField] private float m_FovSmoothing = 6.5f;

        [Header("Spring-Arm Collision")]
        [SerializeField] private float m_CollisionRadius = 0.18f;
        [SerializeField] private float m_CollisionPullInSpeed = 28.0f;
        [SerializeField] private float m_CollisionRecoverSpeed = 7.5f;
        [SerializeField] private LayerMask m_CollisionMask = ~0;

        private UnityEngine.Camera _camera;
        private Transform _selfTransform;
        private EventSystem _eventSystem;
        private readonly RaycastHit[] _sphereHits = new RaycastHit[10];

        private float _targetYaw;
        private float _targetPitch;
        private float _yaw;
        private float _pitch;
        private float _distance;
        private float _currentDistance;
        private Vector3 _smoothedFocus;
        private Vector3 _focusVelocity;
        private bool _cursorLocked;
        private bool _isPaused;
        private float _manualOrbitCooldown;
        private float _lockCursorGraceTimer;

        private IDamageable _lockedTarget;
        private float _shakeIntensity;
        private float _shakeTimer;
        private float _shakeDuration;
        private float _fovPunch;
        private Vector3 _hitKickOffset;
        private Vector3 _hitKickVel;

        public bool IsCursorLocked => _cursorLocked;
        public bool IsCombatInputAllowed => !_isPaused && _cursorLocked && _lockCursorGraceTimer <= 0.0f;
        public IDamageable LockedTarget => _lockedTarget;
        public bool IsLockedOn => _lockedTarget != null && _lockedTarget.CanTakeDamage && _lockedTarget.LockOnPoint != null;
        public Vector3 LockedTargetPosition => IsLockedOn ? _lockedTarget.LockOnPoint.position : Vector3.zero;
        public string LockedTargetName => IsLockedOn ? _lockedTarget.DisplayName : "-";

        private void Awake()
        {
            _camera = GetComponent<UnityEngine.Camera>();
            _selfTransform = transform;
            _eventSystem = EventSystem.current;

            if (m_Target != null && m_MovementController == null)
            {
                m_MovementController = m_Target.GetComponent<AeronMovementController>();
            }
            if (m_Target != null && m_InputReader == null)
            {
                m_InputReader = m_Target.GetComponent<MovementInputReader>();
            }

            ResetCamera();
        }

        private void Start()
        {
#if !UNITY_WEBGL
            if (m_AutoLockCursorOnStart && Application.isPlaying)
            {
                SetCursorLock(true);
            }
#endif
            if (m_LockOnReticle != null)
            {
                m_LockOnReticle.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            SetCursorLock(false);
            if (m_LockOnReticle != null)
            {
                m_LockOnReticle.gameObject.SetActive(false);
            }
        }

        private void LateUpdate()
        {
            if (m_Target == null || _isPaused) return;
            if (_eventSystem == null) _eventSystem = EventSystem.current;

            float dt = Time.deltaTime;
            if (_lockCursorGraceTimer > 0.0f) _lockCursorGraceTimer -= dt;
            if (_manualOrbitCooldown > 0.0f) _manualOrbitCooldown -= dt;

            HandleCursorLockToggle();
            HandleLockOnToggle();
            ValidateLockedTarget();

            if (IsLockedOn)
            {
                UpdateLockedOnAngles(dt);
            }
            else
            {
                HandleFreeOrbitAndZoom(dt);
                ApplyGentleAutoAlign(dt);
            }

            float rotBlend = 1.0f - Mathf.Exp(-m_OrbitSmoothing * dt);
            _yaw = Mathf.LerpAngle(_yaw, _targetYaw, rotBlend);
            _pitch = Mathf.Lerp(_pitch, _targetPitch, rotBlend);

            Vector3 desiredFocus = m_Target.position + m_TargetOffset;
            if (IsLockedOn)
            {
                Vector3 targetMid = Vector3.Lerp(desiredFocus, _lockedTarget.LockOnPoint.position, m_LockOnTargetFocusWeight);
                desiredFocus = new Vector3(targetMid.x, Mathf.Lerp(desiredFocus.y, targetMid.y, 0.55f), targetMid.z);
            }
            _smoothedFocus = Vector3.SmoothDamp(_smoothedFocus, desiredFocus, ref _focusVelocity, m_FollowSmoothTime, Mathf.Infinity, dt);

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0.0f);
            Vector3 shoulderWorld = rot * new Vector3(IsLockedOn ? m_ShoulderOffsetX * 1.45f : m_ShoulderOffsetX, 0.0f, 0.0f);
            Vector3 pivot = _smoothedFocus + shoulderWorld;
            Vector3 backDir = -(rot * Vector3.forward);

            float safeDist = ResolveSafeCameraDistance(pivot, backDir, _distance);
            float distSpeed = safeDist < _currentDistance ? m_CollisionPullInSpeed : m_CollisionRecoverSpeed;
            _currentDistance = Mathf.Lerp(_currentDistance, safeDist, 1.0f - Mathf.Exp(-distSpeed * dt));

            Vector3 shakeOffset = EvaluateShake(rot, dt);
            _hitKickOffset = Vector3.SmoothDamp(_hitKickOffset, Vector3.zero, ref _hitKickVel, 0.11f, Mathf.Infinity, dt);
            _selfTransform.SetPositionAndRotation(pivot + backDir * _currentDistance + shakeOffset + _hitKickOffset, rot);

            UpdateFov(dt);
            UpdateLockOnReticle();
        }

        public void Configure(
            Transform target,
            AeronMovementController controller,
            MovementInputReader inputReader,
            RectTransform lockOnReticle = null)
        {
            m_Target = target;
            m_MovementController = controller;
            m_InputReader = inputReader;
            if (lockOnReticle != null) m_LockOnReticle = lockOnReticle;
            ResetCamera();
        }

        public void ResetCamera()
        {
            _lockedTarget = null;
            _targetYaw = m_DefaultYaw;
            _targetPitch = m_DefaultPitch;
            _yaw = m_DefaultYaw;
            _pitch = m_DefaultPitch;
            _distance = m_DefaultDistance;
            _currentDistance = m_DefaultDistance;
            if (m_Target != null)
            {
                _smoothedFocus = m_Target.position + m_TargetOffset;
            }
            _focusVelocity = Vector3.zero;
        }

        public void SetLockedTarget(IDamageable target)
        {
            if (target != null && target.CanTakeDamage && target.LockOnPoint != null)
            {
                _lockedTarget = target;
            }
            else
            {
                _lockedTarget = null;
            }
        }

        public void TriggerHitShake(float intensity, float duration)
        {
            if (intensity >= _shakeIntensity || _shakeTimer <= 0.0f)
            {
                _shakeIntensity = intensity;
                _shakeDuration = Mathf.Max(0.03f, duration);
                _shakeTimer = _shakeDuration;
            }
        }

        public void TriggerFovPunch(float deltaFov)
        {
            _fovPunch = Mathf.Clamp(_fovPunch + deltaFov, -4.0f, 8.0f);
        }

        public void SetPaused(bool paused)
        {
            _isPaused = paused;
            if (paused)
            {
                SetCursorLock(false);
            }
            else if (m_AutoLockCursorOnStart && Application.isPlaying)
            {
                SetCursorLock(true);
                _lockCursorGraceTimer = 0.14f;
            }
        }

        public void TriggerHitKick(Vector3 worldImpulse)
        {
            _hitKickOffset = Vector3.ClampMagnitude(_hitKickOffset + worldImpulse, 0.35f);
        }

        private void HandleCursorLockToggle()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame)
                {
                    if (m_Target != null)
                    {
                        _lockedTarget = null;
                        _targetYaw = m_Target.eulerAngles.y;
                        _targetPitch = m_DefaultPitch;
                    }
                    else
                    {
                        ResetCamera();
                    }
                }
                if (kb.tabKey.wasPressedThisFrame)
                {
                    SetCursorLock(!_cursorLocked);
                }
            }

            // Re-lock cursor when clicking in the game viewport while unlocked
            Mouse mouse = Mouse.current;
            if (!_cursorLocked && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                bool overUi = _eventSystem != null && _eventSystem.IsPointerOverGameObject();
                if (!overUi)
                {
                    SetCursorLock(true);
                    _lockCursorGraceTimer = 0.08f;
                }
            }
        }

        private void HandleLockOnToggle()
        {
            if (m_InputReader == null || !m_InputReader.LockOnPressedThisFrame) return;

            if (IsLockedOn)
            {
                _lockedTarget = null;
                return;
            }

            _lockedTarget = FindBestLockOnTarget();
            if (_lockedTarget == null && m_Target != null)
            {
                // Elden Ring fallback: pressing lock-on with no target centers camera behind Aeron!
                _targetYaw = m_Target.eulerAngles.y;
                _targetPitch = m_DefaultPitch;
            }
        }

        private void ValidateLockedTarget()
        {
            if (_lockedTarget == null) return;
            if (!_lockedTarget.CanTakeDamage || _lockedTarget.LockOnPoint == null)
            {
                _lockedTarget = null;
                return;
            }

            float dist = Vector3.Distance(m_Target.position, _lockedTarget.LockOnPoint.position);
            if (dist > m_LockOnBreakDistance)
            {
                _lockedTarget = null;
            }
        }

        private IDamageable FindBestLockOnTarget()
        {
            IReadOnlyList<IDamageable> candidates = CombatTargetRegistry.ActiveTargets;
            if (candidates == null || candidates.Count == 0 || m_Target == null) return null;

            Vector3 camPos = _selfTransform.position;
            Vector3 camFwd = _selfTransform.forward;
            IDamageable best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                IDamageable c = candidates[i];
                if (c == null || !c.CanTakeDamage || c.LockOnPoint == null) continue;

                Vector3 tp = c.LockOnPoint.position;
                float dist = Vector3.Distance(m_Target.position, tp);
                if (dist > m_LockOnMaxDistance || dist < 0.35f) continue;

                Vector3 toTarget = (tp - camPos).normalized;
                float dot = Vector3.Dot(camFwd, toTarget);
                if (dot < 0.20f) continue; // must be broadly in front of camera

                float anglePenalty = (1.0f - dot) * 14.0f;
                float score = dist + anglePenalty;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }

            return best;
        }

        private void UpdateLockedOnAngles(float dt)
        {
            Vector3 playerFocus = m_Target.position + m_TargetOffset;
            Vector3 toTarget = _lockedTarget.LockOnPoint.position - playerFocus;
            if (toTarget.sqrMagnitude < 1e-4f) return;

            float desiredYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
            float horizDist = Mathf.Max(0.5f, new Vector2(toTarget.x, toTarget.z).magnitude);
            float desiredPitch = Mathf.Clamp(
                -Mathf.Atan2(toTarget.y, horizDist) * Mathf.Rad2Deg + m_LockOnPitchBias,
                m_MinPitch,
                m_MaxPitch);

            float t = 1.0f - Mathf.Exp(-m_LockOnFollowSpeed * dt);
            _targetYaw = Mathf.LerpAngle(_targetYaw, desiredYaw, t);
            _targetPitch = Mathf.Lerp(_targetPitch, desiredPitch, t);
        }

        private void HandleFreeOrbitAndZoom(float dt)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool overUi = _eventSystem != null && _eventSystem.IsPointerOverGameObject();
            if (overUi && !_cursorLocked) return;

            bool allowOrbit = _cursorLocked || mouse.rightButton.isPressed;
            if (allowOrbit)
            {
                Vector2 delta = m_InputReader != null ? m_InputReader.LookInput : mouse.delta.ReadValue();
                delta = Vector2.ClampMagnitude(delta, 45.0f);
                if (delta.sqrMagnitude > 1e-4f)
                {
                    _targetYaw += delta.x * m_OrbitSensitivity;
                    _targetPitch = Mathf.Clamp(_targetPitch - delta.y * m_OrbitSensitivity, m_MinPitch, m_MaxPitch);
                    _manualOrbitCooldown = m_AutoAlignDelay;
                }
            }

            if (m_AllowScrollZoom)
            {
                float scrollY = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scrollY) > 0.01f)
                {
                    _distance = Mathf.Clamp(_distance - Mathf.Sign(scrollY) * m_ZoomSensitivity, m_MinDistance, m_MaxDistance);
                }
            }
        }

        private void ApplyGentleAutoAlign(float dt)
        {
            if (_manualOrbitCooldown > 0.0f || m_InputReader == null || m_AutoAlignSpeed <= 0.0f) return;
            Vector2 move = m_InputReader.MoveInput;
            if (Mathf.Abs(move.x) < 0.25f) return;

            // Gentle drift in strafe direction (Elden Ring style), never fights player mouse
            _targetYaw += move.x * m_AutoAlignSpeed * 28.0f * dt;
        }

        private Vector3 EvaluateShake(Quaternion camRot, float dt)
        {
            if (_shakeTimer <= 0.0f) return Vector3.zero;

            _shakeTimer = Mathf.Max(0.0f, _shakeTimer - dt);
            float decay = _shakeTimer / Mathf.Max(0.01f, _shakeDuration);
            float amp = _shakeIntensity * decay * decay;
            float t = Time.unscaledTime * 52.0f;
            float ox = (Mathf.PerlinNoise(t, 1.3f) - 0.5f) * 2.0f * amp;
            float oy = (Mathf.PerlinNoise(2.7f, t) - 0.5f) * 2.0f * amp;
            return camRot * new Vector3(ox, oy, 0.0f);
        }

        private void UpdateFov(float dt)
        {
            if (_camera == null) return;
            float sprintT = m_MovementController != null ? m_MovementController.SprintNormalized : 0.0f;
            _fovPunch = Mathf.Lerp(_fovPunch, 0.0f, 1.0f - Mathf.Exp(-8.5f * dt));
            float targetFov = Mathf.Lerp(m_BaseFov, m_SprintMaxFov, sprintT) + _fovPunch;
            _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, 1.0f - Mathf.Exp(-m_FovSmoothing * dt));
        }

        private void UpdateLockOnReticle()
        {
            if (m_LockOnReticle == null || _camera == null) return;

            if (!IsLockedOn)
            {
                if (m_LockOnReticle.gameObject.activeSelf) m_LockOnReticle.gameObject.SetActive(false);
                return;
            }

            Vector3 screenPos = _camera.WorldToScreenPoint(_lockedTarget.LockOnPoint.position);
            bool visible = screenPos.z > 0.1f;
            if (m_LockOnReticle.gameObject.activeSelf != visible)
            {
                m_LockOnReticle.gameObject.SetActive(visible);
            }
            if (visible)
            {
                m_LockOnReticle.position = new Vector3(screenPos.x, screenPos.y, 0.0f);
            }
        }

        private void SetCursorLock(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private float ResolveSafeCameraDistance(Vector3 focus, Vector3 backDir, float maxDist)
        {
            int hitCount = Physics.SphereCastNonAlloc(
                focus, m_CollisionRadius, backDir, _sphereHits, maxDist, m_CollisionMask, QueryTriggerInteraction.Ignore);

            float closestDist = float.MaxValue;
            Transform lockedRoot = IsLockedOn ? _lockedTarget.LockOnPoint.root : null;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _sphereHits[i].collider;
                if (col == null) continue;
                if (m_Target != null && (col.transform == m_Target || col.transform.IsChildOf(m_Target))) continue;
                if (lockedRoot != null && (col.transform == lockedRoot || col.transform.IsChildOf(lockedRoot))) continue;

                if (_sphereHits[i].distance > 0.001f && _sphereHits[i].distance < closestDist)
                {
                    closestDist = _sphereHits[i].distance;
                }
            }

            return closestDist < float.MaxValue
                ? Mathf.Clamp(closestDist - 0.12f, 0.70f, maxDist)
                : maxDist;
        }
    }
}
