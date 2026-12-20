using AetherBlade.Movement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace AetherBlade.Camera
{
    /// <summary>
    /// Smooth 3rd-person follow/orbit camera for Aeron WASD + Sprint movement.
    /// Restores the responsive first-implementation camera tuning while ignoring self colliders.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class AeronFollowCamera : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform m_Target;
        [SerializeField] private AeronMovementController m_MovementController;
        [SerializeField] private MovementInputReader m_InputReader;
        [SerializeField] private Vector3 m_TargetOffset = new Vector3(0.0f, 1.18f, 0.0f);

        [Header("Orbit & Zoom")]
        [SerializeField] private float m_DefaultYaw = 0.0f;
        [SerializeField] private float m_DefaultPitch = 16.0f;
        [SerializeField] private float m_DefaultDistance = 4.2f;
        [SerializeField] private float m_MinPitch = -18.0f;
        [SerializeField] private float m_MaxPitch = 62.0f;
        [SerializeField] private float m_MinDistance = 2.0f;
        [SerializeField] private float m_MaxDistance = 7.5f;
        [SerializeField] private float m_OrbitSensitivity = 0.18f;
        [SerializeField] private float m_ZoomSensitivity = 0.40f;

        [Header("Smoothing & Sprint FOV")]
        [SerializeField] private float m_FollowSmoothTime = 0.07f;
        [SerializeField] private float m_BaseFov = 60.0f;
        [SerializeField] private float m_SprintMaxFov = 66.5f;
        [SerializeField] private float m_FovSmoothing = 5.5f;

        [Header("Collision")]
        [SerializeField] private float m_CollisionRadius = 0.22f;
        [SerializeField] private LayerMask m_CollisionMask = ~0;

        private UnityEngine.Camera _camera;
        private Transform _selfTransform;
        private EventSystem _eventSystem;
        private readonly RaycastHit[] _sphereHits = new RaycastHit[8];

        private float _yaw;
        private float _pitch;
        private float _distance;
        private float _currentDistance;
        private Vector3 _smoothedFocus;
        private Vector3 _focusVelocity;
        private bool _cursorLocked;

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

        private void OnDisable()
        {
            SetCursorLock(false);
        }

        private void LateUpdate()
        {
            if (m_Target == null) return;
            if (_eventSystem == null) _eventSystem = EventSystem.current;

            HandleCursorLockToggle();
            HandleOrbitAndZoom();

            float dt = Time.deltaTime;
            Vector3 desiredFocus = m_Target.position + m_TargetOffset;
            _smoothedFocus = Vector3.SmoothDamp(_smoothedFocus, desiredFocus, ref _focusVelocity, m_FollowSmoothTime, Mathf.Infinity, dt);

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0.0f);
            Vector3 backDir = -(rot * Vector3.forward);

            float safeDist = ResolveSafeCameraDistance(_smoothedFocus, backDir, _distance);
            _currentDistance = Mathf.Lerp(_currentDistance, safeDist, 1.0f - Mathf.Exp(-16.0f * dt));
            _selfTransform.SetPositionAndRotation(_smoothedFocus + backDir * _currentDistance, rot);

            if (_camera != null)
            {
                float sprintT = m_MovementController != null ? m_MovementController.SprintNormalized : 0.0f;
                float targetFov = Mathf.Lerp(m_BaseFov, m_SprintMaxFov, sprintT);
                _camera.fieldOfView = Mathf.Lerp(_camera.fieldOfView, targetFov, 1.0f - Mathf.Exp(-m_FovSmoothing * dt));
            }
        }

        public void Configure(Transform target, AeronMovementController controller, MovementInputReader inputReader)
        {
            m_Target = target;
            m_MovementController = controller;
            m_InputReader = inputReader;
            ResetCamera();
        }

        public void ResetCamera()
        {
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

        private void HandleCursorLockToggle()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.rKey.wasPressedThisFrame)
                {
                    ResetCamera();
                }
                if (kb.tabKey.wasPressedThisFrame)
                {
                    SetCursorLock(!_cursorLocked);
                }
                if (_cursorLocked && kb.escapeKey.wasPressedThisFrame)
                {
                    SetCursorLock(false);
                }
            }
        }

        private void HandleOrbitAndZoom()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool overUi = _eventSystem != null && _eventSystem.IsPointerOverGameObject();
            if (overUi && !_cursorLocked) return;

            bool allowOrbit = _cursorLocked || mouse.rightButton.isPressed;
            if (allowOrbit)
            {
                Vector2 delta = m_InputReader != null ? m_InputReader.LookInput : mouse.delta.ReadValue();
                _yaw += delta.x * m_OrbitSensitivity;
                _pitch = Mathf.Clamp(_pitch - delta.y * m_OrbitSensitivity, m_MinPitch, m_MaxPitch);
            }

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                _distance = Mathf.Clamp(_distance - Mathf.Sign(scrollY) * m_ZoomSensitivity, m_MinDistance, m_MaxDistance);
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
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _sphereHits[i].collider;
                if (col == null) continue;
                if (m_Target != null && (col.transform == m_Target || col.transform.IsChildOf(m_Target)))
                {
                    continue;
                }
                if (_sphereHits[i].distance > 0.001f && _sphereHits[i].distance < closestDist)
                {
                    closestDist = _sphereHits[i].distance;
                }
            }

            return closestDist < float.MaxValue
                ? Mathf.Clamp(closestDist - 0.12f, 0.65f, maxDist)
                : maxDist;
        }
    }
}
