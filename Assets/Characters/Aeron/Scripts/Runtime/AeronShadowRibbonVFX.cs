using UnityEngine;

namespace AetherBlade.Aeron
{
    /// <summary>
    /// Animates sweeping, feathered S-curve black ink shadow ribbons behind Aeron using
    /// pre-allocated LineRenderer buffers (zero per-frame GC allocations).
    /// Renders smoothly on frame 1 even during Idle or Pause, and trails back dynamically in motion.
    /// </summary>
    public sealed class AeronShadowRibbonVFX : MonoBehaviour
    {
        [System.Serializable]
        public struct RibbonConfig
        {
            public LineRenderer Line;
            public Vector3 AnchorLocalOffset;
            public float HeightSpan;
            public float SwayAmplitude;
            public float DepthOffset;
            public float PhaseOffset;
            public float Speed;
            public float SideSign;
        }

        [SerializeField] private Transform m_AnchorRoot;
        [SerializeField] private RibbonConfig[] m_Ribbons;
        [SerializeField] private int m_PointCount = 18;
        [SerializeField] private float m_VelocityDrag = 0.085f;
        [SerializeField] private float m_MaxDragOffset = 0.55f;

        private Vector3[][] m_PointBuffers;
        private Vector3 m_PrevAnchorPos;
        private Vector3 m_SmoothedVel;
        private bool m_Enabled = true;
        private bool _initialized;

        public bool RibbonsEnabled => m_Enabled;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            if (m_AnchorRoot != null) m_PrevAnchorPos = m_AnchorRoot.position;
            m_SmoothedVel = Vector3.zero;
            UpdateRibbons(0.0f);
        }

        public void Configure(Transform anchorRoot, RibbonConfig[] ribbons, int pointCount = 18)
        {
            m_AnchorRoot = anchorRoot;
            m_Ribbons = ribbons;
            m_PointCount = Mathf.Max(8, pointCount);
            _initialized = false;
            EnsureInitialized();
            UpdateRibbons(0.0f);
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            if (m_AnchorRoot == null) m_AnchorRoot = transform;
            int count = m_Ribbons != null ? m_Ribbons.Length : 0;
            int pts = Mathf.Max(8, m_PointCount);
            m_PointBuffers = new Vector3[count][];
            for (int i = 0; i < count; i++)
            {
                m_PointBuffers[i] = new Vector3[pts];
                LineRenderer lr = m_Ribbons[i].Line;
                if (lr != null)
                {
                    lr.useWorldSpace = true;
                    lr.positionCount = pts;
                    lr.alignment = LineAlignment.View;
                    lr.textureMode = LineTextureMode.Stretch;
                }
            }
            if (m_AnchorRoot != null) m_PrevAnchorPos = m_AnchorRoot.position;
            _initialized = true;
        }

        private void LateUpdate()
        {
            if (!m_Enabled || m_Ribbons == null || m_AnchorRoot == null) return;
            if (!_initialized) EnsureInitialized();

            float dt = Time.deltaTime;
            if (dt > 1e-5f)
            {
                Vector3 cur = m_AnchorRoot.position;
                Vector3 delta = cur - m_PrevAnchorPos;
                m_PrevAnchorPos = cur;
                if (delta.sqrMagnitude <= 6.25f)
                {
                    Vector3 instVel = Vector3.ClampMagnitude(delta / dt, 18.0f);
                    m_SmoothedVel = Vector3.Lerp(m_SmoothedVel, instVel, Mathf.Clamp01(dt * 7.5f));
                }
                else
                {
                    m_SmoothedVel = Vector3.zero;
                }
            }

            UpdateRibbons(Time.time);
        }

        private void UpdateRibbons(float tNow)
        {
            if (m_Ribbons == null || m_PointBuffers == null || m_AnchorRoot == null) return;

            Transform rootXf = m_AnchorRoot;
            Vector3 rootPos = rootXf.position;
            Vector3 rootRight = transform.right;
            Vector3 rootFwd = transform.forward;
            Vector3 worldUp = Vector3.up;
            Vector3 drag = Vector3.ClampMagnitude(-m_SmoothedVel * m_VelocityDrag, m_MaxDragOffset);

            for (int i = 0; i < m_Ribbons.Length; i++)
            {
                RibbonConfig cfg = m_Ribbons[i];
                if (cfg.Line == null) continue;

                Vector3[] buf = m_PointBuffers[i];
                int n = buf.Length;
                float inv = 1.0f / (n - 1);

                Vector3 baseOrigin = rootPos
                                   + rootRight * cfg.AnchorLocalOffset.x
                                   + worldUp * cfg.AnchorLocalOffset.y
                                   + rootFwd * cfg.AnchorLocalOffset.z;

                for (int p = 0; p < n; p++)
                {
                    float u = p * inv;
                    float wave = Mathf.Sin(u * Mathf.PI * 2.1f + tNow * cfg.Speed + cfg.PhaseOffset);
                    float wave2 = Mathf.Cos(u * Mathf.PI * 1.4f - tNow * (cfg.Speed * 0.65f) + cfg.PhaseOffset * 1.3f);
                    float arch = Mathf.Sin(u * Mathf.PI);

                    float lateral = cfg.SideSign * (cfg.SwayAmplitude * (0.55f + 0.45f * arch) * wave + 0.14f * arch);
                    float vertical = -u * cfg.HeightSpan + 0.035f * wave2 * arch;
                    float depth = -cfg.DepthOffset - 0.04f * Mathf.Abs(wave);

                    buf[p] = baseOrigin
                           + rootRight * lateral
                           + worldUp * vertical
                           + rootFwd * depth
                           + drag * (u * u);
                }

                cfg.Line.SetPositions(buf);
            }
        }

        public void SetRibbonsEnabled(bool enabled)
        {
            m_Enabled = enabled;
            if (m_Ribbons == null) return;
            for (int i = 0; i < m_Ribbons.Length; i++)
            {
                if (m_Ribbons[i].Line != null)
                {
                    m_Ribbons[i].Line.enabled = enabled;
                }
            }
            if (enabled)
            {
                UpdateRibbons(Time.time);
            }
        }
    }
}
