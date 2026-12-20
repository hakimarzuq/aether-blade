using UnityEngine;

namespace AetherBlade.Combat
{
    /// <summary>
    /// Interactive training monolith dummy implementing AAA Heavy-Hit reactions:
    /// - Mutual hitstop freeze (holds blinding white HDR impact frame for 2-3 frames!)
    /// - Physical knockback displacement along strike direction + smooth idle return-to-home
    /// - Violent directional stagger wobble with spring damping
    /// Zero material-instance leaks (uses MaterialPropertyBlock).
    /// </summary>
    public sealed class CombatTrainingDummy : MonoBehaviour, IDamageable
    {
        [Header("Identity & Lock-On")]
        [SerializeField] private string m_DisplayName = "Void Dummy";
        [SerializeField] private Transform m_LockOnPoint;
        [SerializeField] private Transform m_VisualPivot;
        [SerializeField] private Renderer[] m_FlashRenderers;

        [Header("Heavy Impact Feedback")]
        [SerializeField] private Color m_BaseColor = new Color(0.48f, 0.51f, 0.57f, 1.0f);
        [SerializeField] private Color m_ImpactWhiteColor = new Color(1.0f, 0.98f, 0.96f, 1.0f);
        [SerializeField] private Color m_HitEmberColor = new Color(1.0f, 0.24f, 0.08f, 1.0f);
        [SerializeField] private float m_WhiteImpactHold = 0.065f;
        [SerializeField] private float m_FlashDecayDuration = 0.16f;
        [SerializeField] private float m_WobbleAngleDeg = 16.0f;
        [SerializeField] private float m_WobbleSpring = 110.0f;
        [SerializeField] private float m_WobbleDamping = 10.5f;
        [SerializeField] private float m_MaxKnockbackFromHome = 2.8f;
        [SerializeField] private float m_ReturnHomeDelay = 3.5f;

        private static readonly int s_BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int s_ColorId = Shader.PropertyToID("_Color");
        private static readonly int s_EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private MaterialPropertyBlock _mpb;
        private Vector3 _homePos;
        private Vector3 _targetPos;
        private Quaternion _restLocalRot;
        private Vector3 _wobbleAxis = Vector3.right;
        private float _wobbleAngle;
        private float _wobbleVel;
        private float _hitstopFreezeTimer;
        private float _flashElapsed;
        private bool _flashing;
        private bool _lastHitFinisher;
        private float _timeSinceLastHit;
        private Vector3 _pendingKnockbackDelta;
        private float _pendingWobbleImpulse;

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
            _homePos = transform.position;
            _targetPos = _homePos;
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
            float udt = Time.unscaledDeltaTime;

            // Mutual hitstop freeze (tracked in real-time unscaledDeltaTime so it matches global Time.timeScale hitstop!)
            if (_hitstopFreezeTimer > 0.0f)
            {
                _hitstopFreezeTimer -= udt;
                if (m_VisualPivot != null)
                {
                    float jitter = Mathf.Sin(Time.unscaledTime * 210.0f) * 0.022f;
                    m_VisualPivot.localPosition = new Vector3(jitter, 0.0f, -jitter);
                }
                if (_hitstopFreezeTimer <= 0.0f)
                {
                    if (m_VisualPivot != null) m_VisualPivot.localPosition = Vector3.zero;
                    ReleaseHitstopImpulse();
                }
                UpdateHitFlash(udt);
                return;
            }

            if (dt <= 0.0f) return;
            _timeSinceLastHit += dt;

            // Smooth physical knockback displacement & gentle return-to-home after idle delay
            if (_timeSinceLastHit > m_ReturnHomeDelay)
            {
                _targetPos = Vector3.Lerp(_targetPos, _homePos, 1.0f - Mathf.Exp(-2.2f * dt));
            }
            transform.position = Vector3.Lerp(transform.position, _targetPos, 1.0f - Mathf.Exp(-18.0f * dt));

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

            UpdateHitFlash(dt);
        }

        public void ApplyDamage(in DamageInfo info)
        {
            TotalHitsTaken++;
            TotalDamageTaken += info.Amount;
            LastMoveHitBy = info.MoveId ?? "-";
            _timeSinceLastHit = 0.0f;
            _lastHitFinisher = info.IsFinisher;

            // Trigger blinding pure-white HDR impact frame immediately!
            _flashing = true;
            _flashElapsed = 0.0f;
            ApplyColor(m_ImpactWhiteColor, m_ImpactWhiteColor * (info.IsFinisher ? 7.5f : 5.5f));

            Vector3 dir = info.ImpulseDirection;
            dir.y = 0.0f;
            if (dir.sqrMagnitude < 1e-4f) dir = transform.forward;
            dir.Normalize();

            // Blend impulse & slash tangent for expressive directional stagger axis
            Vector3 tangentXZ = info.SlashTangent;
            tangentXZ.y = 0.0f;
            Vector3 blendedDir = tangentXZ.sqrMagnitude > 1e-4f
                ? (dir * 0.72f + tangentXZ.normalized * 0.28f).normalized
                : dir;

            Vector3 localDir = transform.InverseTransformDirection(blendedDir);
            _wobbleAxis = Vector3.Cross(Vector3.up, localDir).normalized;
            if (_wobbleAxis.sqrMagnitude < 1e-4f) _wobbleAxis = Vector3.right;

            float mult = info.IsFinisher ? 1.75f : 1.0f;
            _pendingWobbleImpulse = m_WobbleAngleDeg * 16.0f * mult;
            _pendingKnockbackDelta = dir * info.KnockbackDistance;

            if (info.HitstopDuration > 0.005f)
            {
                _hitstopFreezeTimer = info.HitstopDuration;
            }
            else
            {
                ReleaseHitstopImpulse();
            }
        }

        private void ReleaseHitstopImpulse()
        {
            _wobbleVel += _pendingWobbleImpulse;
            Vector3 nextTarget = _targetPos + _pendingKnockbackDelta;
            Vector3 offsetFromHome = nextTarget - _homePos;
            offsetFromHome.y = 0.0f;
            if (offsetFromHome.magnitude > m_MaxKnockbackFromHome)
            {
                offsetFromHome = offsetFromHome.normalized * m_MaxKnockbackFromHome;
            }
            _targetPos = _homePos + offsetFromHome;
            _pendingKnockbackDelta = Vector3.zero;
            _pendingWobbleImpulse = 0.0f;
        }

        private void UpdateHitFlash(float dt)
        {
            if (!_flashing) return;
            _flashElapsed += dt;

            float hold = _lastHitFinisher ? m_WhiteImpactHold * 1.35f : m_WhiteImpactHold;
            if (_flashElapsed <= hold)
            {
                // Crisp pure-white HDR impact frame silhouette (video 00:05!)
                ApplyColor(m_ImpactWhiteColor, m_ImpactWhiteColor * (_lastHitFinisher ? 7.5f : 5.5f));
                return;
            }

            float decayT = (_flashElapsed - hold) / Mathf.Max(0.01f, m_FlashDecayDuration);
            if (decayT >= 1.0f)
            {
                _flashing = false;
                ApplyColor(m_BaseColor, Color.black);
                return;
            }

            float inv = 1.0f - decayT;
            Color tint = Color.Lerp(m_BaseColor, m_HitEmberColor, inv);
            Color em = m_HitEmberColor * (inv * inv * 3.0f);
            ApplyColor(tint, em);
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
