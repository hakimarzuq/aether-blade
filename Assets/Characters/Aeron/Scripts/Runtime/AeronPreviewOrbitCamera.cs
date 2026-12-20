using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace AetherBlade.Aeron
{
    /// <summary>
    /// Lightweight New-Input-System orbit and zoom camera for inspecting Aeron animations.
    /// Hold Right Mouse Button to orbit, Scroll Wheel to zoom, or press R to reset framing.
    /// </summary>
    public sealed class AeronPreviewOrbitCamera : MonoBehaviour
    {
        [SerializeField] private Transform m_Target;
        [SerializeField] private Vector3 m_TargetOffset = new Vector3(0.0f, 0.56f, 0.0f);
        [SerializeField] private float m_DefaultYaw = 166.0f;
        [SerializeField] private float m_DefaultPitch = 4.0f;
        [SerializeField] private float m_DefaultDistance = 2.08f;
        [SerializeField] private float m_OrbitSensitivity = 0.28f;
        [SerializeField] private float m_ZoomSensitivity = 0.25f;
        [SerializeField] private float m_MinDistance = 1.0f;
        [SerializeField] private float m_MaxDistance = 6.5f;

        private Transform m_SelfTransform;
        private EventSystem m_EventSystem;
        private float m_Yaw;
        private float m_Pitch;
        private float m_Distance;

        private void Awake()
        {
            m_SelfTransform = transform;
            m_EventSystem = EventSystem.current;
            ResetCamera();
        }

        private void LateUpdate()
        {
            if (m_Target == null) return;
            if (m_EventSystem == null) m_EventSystem = EventSystem.current;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame)
            {
                ResetCamera();
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                bool overUi = m_EventSystem != null && m_EventSystem.IsPointerOverGameObject();
                if (!overUi)
                {
                    if (mouse.rightButton.isPressed)
                    {
                        Vector2 delta = mouse.delta.ReadValue();
                        m_Yaw += delta.x * m_OrbitSensitivity;
                        m_Pitch = Mathf.Clamp(m_Pitch - delta.y * m_OrbitSensitivity, -35.0f, 68.0f);
                    }

                    float scrollY = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scrollY) > 0.01f)
                    {
                        m_Distance = Mathf.Clamp(m_Distance - Mathf.Sign(scrollY) * m_ZoomSensitivity, m_MinDistance, m_MaxDistance);
                    }
                }
            }

            ApplyTransform();
        }

        public void ConfigureTarget(Transform target, Vector3 offset, float distance)
        {
            m_Target = target;
            m_TargetOffset = offset;
            m_DefaultDistance = distance;
            ResetCamera();
        }

        public void ResetCamera()
        {
            m_Yaw = m_DefaultYaw;
            m_Pitch = m_DefaultPitch;
            m_Distance = m_DefaultDistance;
            ApplyTransform();
        }

        private void ApplyTransform()
        {
            if (m_Target == null || m_SelfTransform == null) return;
            Vector3 focus = m_Target.position + m_TargetOffset;
            Quaternion rot = Quaternion.Euler(m_Pitch, m_Yaw, 0.0f);
            m_SelfTransform.SetPositionAndRotation(focus - rot * Vector3.forward * m_Distance, rot);
        }
    }
}
