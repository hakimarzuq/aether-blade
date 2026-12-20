using UnityEngine;

namespace AetherBlade.Combat
{
    /// <summary>
    /// Interactive training monolith dummy for verifying Aeron's 3-hit combo hitboxes,
    /// micro-hitstop, lock-on targeting, and future custom hit-impact VFX.
    /// Uses MaterialPropertyBlock for zero material-instance leaks.
    /// </summary>
    public sealed class CombatTrainingDummy : MonoBehaviour, IDamageable
    {
        [Header("Identity & Lock-On")]
        [SerializeField] private string m_DisplayName = "Void Dummy";
        [SerializeField] private Transform m_LockOnPoint;
        [SerializeField] private Transform m_VisualPivot;
        [SerializeField] private Renderer[] m_FlashRenderers;

        [Header("Hit Feedback")]
        [SerializeField] private Color m_BaseColor = new Color(0.48f, 0.51f, 0.57f, 1.0f);
        [SerializeField] private Color m_HitFlashColor = new Color(1.0f, 1.0f, 1.0f, 1.0f);
        [SerializeField] private Color m_FinisherFlashColor = new Color(1.0f, 0.45f, 0.22f, 1.0f);
        [SerializeField] private float m_FlashDuration = 0.16f;
        [SerializeField] private float m_WobbleAngleDeg = 11.0f;
        [SerializeField] private float m_WobbleSpring = 95.0f;
        [SerializeField] private float m_WobbleDamping = 10.0f;

        private static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int s_ColorId = Shader.PropertyToID("_Color");
        private static readonly int s_EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock _mpb;
        private Quaternion _restLocalRot;
        private Vector3 _wobbleAxis = Vector3.right;
        private float _wobbleAngle;
        private float _wobbleVel;
        private float _flashTimer;
        private Color _activeFlashColor;

        public bool CanTakeDamage => isActiveAndEnabled;
        public Transform LockOnPoint => m_LockOnPoint != null ? m_LockOnPoint : transform;
        public string DisplayName => m_DisplayName;
        public int TotalHitsTaken { get; private set; }
        public float TotalDamageTaken { get; private set; }
        public string LastMoveHitBy { get; private set; } = "-";

        public void Configure(string displayName, Transform lockOnPoint, Transform visualPivot, Renderer[] renderers)
        {
            m_DisplayName = displayName;
            m_LockOnPoint = lockOnPoint;
            m_VisualPivot = visualPivot;
            m_FlashRenderers = renderers;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (m_VisualPivot == null) m_VisualPivot = transform;
            _restLocalRot = m_VisualPivot.localRotation;
            if (m_FlashRenderers == null || m_FlashRenderers.Length == 0)
            {
                m_FlashRenderers = GetComponentsInChildren<Renderer>(true);
            }
            ApplyColor(m_BaseColor, Color.black);
        }

        private void OnEnable()
        {
            CombatTargetRegistry.Register(this);
        }

        private void OnDisable()
        {
            CombatTargetRegistry.Unregister(this);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0f) return;

            // Spring-damped knockback wobble
            if (Mathf.Abs(_wobbleAngle) > 0.01f || Mathf.Abs(_wobbleVel) > 0.01f)
            {
                float accel = -m_WobbleSpring * _wobbleAngle - m_WobbleDamping * _wobbleVel;
                _wobbleVel += accel * dt;
                _wobbleAngle += _wobbleVel * dt;
                m_VisualPivot.localRotation = _restLocalRot * Quaternion.AngleAxis(_wobbleAngle, _wobbleAxis);
            }
            else if (m_VisualPivot != null)
            {
                m_VisualPivot.localRotation = _restLocalRot;
            }

            if (_flashTimer > 0.0f)
            {
                _flashTimer = Mathf.Max(0.0f, _flashTimer - dt);
                float t = _flashTimer / Mathf.Max(0.01f, m_FlashDuration);
                Color col = Color.Lerp(m_BaseColor, _activeFlashColor, t);
                Color em = _activeFlashColor * (t * 2.2f);
                ApplyColor(col, em);
            }
        }

        public void ApplyDamage(in DamageInfo info)
        {
            TotalHitsTaken++;
            TotalDamageTaken += info.Amount;
            LastMoveHitBy = info.MoveId ?? "-";

            _activeFlashColor = info.IsFinisher ? m_FinisherFlashColor : m_HitFlashColor;
            _flashTimer = m_FlashDuration;

            Vector3 dir = info.ImpulseDirection;
            dir.y = 0.0f;
            if (dir.sqrMagnitude < 1e-4f) dir = transform.forward;
            dir.Normalize();

            Vector3 localDir = transform.InverseTransformDirection(dir);
            _wobbleAxis = Vector3.Cross(Vector3.up, localDir).normalized;
            if (_wobbleAxis.sqrMagnitude < 1e-4f) _wobbleAxis = Vector3.right;

            float mult = info.IsFinisher ? 1.65f : 1.0f;
            _wobbleVel += m_WobbleAngleDeg * 14.0f * mult;
        }

        private void ApplyColor(Color baseCol, Color emissionCol)
        {
            if (m_FlashRenderers == null) return;
            for (int i = 0; i < m_FlashRenderers.Length; i++)
            {
                Renderer r = m_FlashRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetColor(s_BaseColorId, baseCol);
                _mpb.SetColor(s_ColorId, baseCol);
                _mpb.SetColor(s_EmissionColorId, emissionCol);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
