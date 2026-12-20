using AetherBlade.Aeron;
using UnityEngine;

namespace AetherBlade.Combat
{
    /// <summary>
    /// Real-time dynamic sword blade ribbon trail (zero per-frame GC allocations).
    /// Samples the live world-space positions of Hand_R_WeaponSocket (hilt) and SwordTip_Socket (tip)
    /// every LateUpdate and extrudes a wide, dramatic Void-Crimson + White-Hot Core ribbon directly off
    /// the moving katana blade so every millimeter of the slash is 100% glued to the sword.
    /// </summary>
    public sealed class AeronSwordBladeTrail : MonoBehaviour
    {
        [Header("Sword Sockets")]
        [SerializeField] private Transform m_WeaponSocket;
        [SerializeField] private Transform m_SwordTipSocket;
        [SerializeField] private Material m_TrailMaterial;

        [Header("Trail Shape & Feel")]
        [SerializeField] private int m_MaxSamples = 26;
        [SerializeField] private float m_SampleLifetime = 0.22f;
        [SerializeField] private float m_TipOutwardExtend = 0.65f;
        [SerializeField] private float m_BaseInwardInset = 0.08f;

        private struct BladeSample
        {
            public Vector3 BasePos;
            public Vector3 TipPos;
            public float SpawnTime;
        }

        private GameObject _meshGo;
        private Mesh _mesh;
        private MeshRenderer _renderer;
        private BladeSample[] _ring;
        private int _head;
        private int _count;
        private bool _emitting;

        private Vector3[] _verts;
        private Vector2[] _uvs;
        private Color32[] _colors;
        private int[] _tris;

        public bool IsEmitting => _emitting;

        public void Configure(Transform weaponSocket, Transform swordTipSocket, Material trailMaterial)
        {
            m_WeaponSocket = weaponSocket;
            m_SwordTipSocket = swordTipSocket;
            m_TrailMaterial = trailMaterial;
            if (_renderer != null && m_TrailMaterial != null)
            {
                _renderer.sharedMaterial = m_TrailMaterial;
            }
        }

        public void SetEmitting(bool emitting)
        {
            if (emitting && !_emitting)
            {
                // Fresh start for clean slash onset
                _count = 0;
                _head = 0;
            }
            _emitting = emitting;
        }

        private void Awake()
        {
            int maxS = Mathf.Clamp(m_MaxSamples, 8, 64);
            _ring = new BladeSample[maxS];
            _verts = new Vector3[maxS * 2];
            _uvs = new Vector2[maxS * 2];
            _colors = new Color32[maxS * 2];
            _tris = new int[(maxS - 1) * 6];

            for (int i = 0; i < maxS - 1; i++)
            {
                int v = i * 2;
                int t = i * 6;
                _tris[t + 0] = v;
                _tris[t + 1] = v + 1;
                _tris[t + 2] = v + 2;
                _tris[t + 3] = v + 1;
                _tris[t + 4] = v + 3;
                _tris[t + 5] = v + 2;
            }

            _mesh = new Mesh { name = "Aeron_DynamicSwordTrail" };
            _mesh.MarkDynamic();

            _meshGo = new GameObject("Aeron_SwordBladeTrail_Mesh");
            _meshGo.hideFlags = HideFlags.DontSave;
            MeshFilter mf = _meshGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _mesh;
            _renderer = _meshGo.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            if (m_TrailMaterial != null) _renderer.sharedMaterial = m_TrailMaterial;

            ResolveSocketsIfNeeded();
        }

        private void OnDisable()
        {
            _emitting = false;
            _count = 0;
            if (_mesh != null) _mesh.Clear(false);
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_meshGo != null) Destroy(_meshGo);
        }

        private void LateUpdate()
        {
            if (_mesh == null) return;
            if (m_WeaponSocket == null || m_SwordTipSocket == null)
            {
                ResolveSocketsIfNeeded();
                if (m_WeaponSocket == null || m_SwordTipSocket == null) return;
            }

            float now = Time.time;

            if (_emitting)
            {
                Vector3 hilt = m_WeaponSocket.position;
                Vector3 tip = m_SwordTipSocket.position;
                Vector3 dir = tip - hilt;
                float len = dir.magnitude;
                if (len > 1e-4f)
                {
                    Vector3 nDir = dir / len;
                    Vector3 bPos = hilt + nDir * m_BaseInwardInset;
                    Vector3 tPos = tip + nDir * m_TipOutwardExtend;
                    PushSample(bPos, tPos, now);
                }
            }

            // Expire old tail samples
            while (_count > 0)
            {
                int tailIdx = (_head - _count + _ring.Length) % _ring.Length;
                if (now - _ring[tailIdx].SpawnTime > m_SampleLifetime)
                {
                    _count--;
                }
                else
                {
                    break;
                }
            }

            if (_count < 2)
            {
                if (_renderer != null && _renderer.enabled) _renderer.enabled = false;
                return;
            }

            if (_renderer != null && !_renderer.enabled) _renderer.enabled = true;
            RebuildMesh(now);
        }

        private void PushSample(Vector3 basePos, Vector3 tipPos, float now)
        {
            _ring[_head] = new BladeSample
            {
                BasePos = basePos,
                TipPos = tipPos,
                SpawnTime = now,
            };
            _head = (_head + 1) % _ring.Length;
            if (_count < _ring.Length) _count++;
        }

        private void RebuildMesh(float now)
        {
            int n = _count;
            int tailStart = (_head - n + _ring.Length) % _ring.Length;
            float invN = 1.0f / Mathf.Max(1, n - 1);

            for (int i = 0; i < n; i++)
            {
                int idx = (tailStart + i) % _ring.Length;
                BladeSample s = _ring[idx];
                float u = i * invN; // 0 = oldest tail, 1 = live blade leading edge!
                float ageFrac = Mathf.Clamp01((now - s.SpawnTime) / Mathf.Max(0.02f, m_SampleLifetime));
                float alphaF = Mathf.Clamp01(Mathf.Sin(u * Mathf.PI * 0.5f) * (1.0f - ageFrac * ageFrac));
                byte aByte = (byte)Mathf.RoundToInt(alphaF * 255.0f);
                var col = new Color32(255, 255, 255, aByte);

                int v = i * 2;
                _verts[v] = s.BasePos;
                _verts[v + 1] = s.TipPos;
                _uvs[v] = new Vector2(u, 0.0f);
                _uvs[v + 1] = new Vector2(u, 1.0f);
                _colors[v] = col;
                _colors[v + 1] = col;
            }

            // Collapse unused vertices so we reuse the preallocated arrays with zero allocations
            Vector3 lastP = _verts[(n - 1) * 2];
            for (int i = n; i < _ring.Length; i++)
            {
                int v = i * 2;
                _verts[v] = lastP;
                _verts[v + 1] = lastP;
                _colors[v] = new Color32(255, 255, 255, 0);
                _colors[v + 1] = new Color32(255, 255, 255, 0);
            }

            _mesh.vertices = _verts;
            _mesh.uv = _uvs;
            _mesh.colors32 = _colors;
            if (_mesh.triangles.Length == 0)
            {
                _mesh.triangles = _tris;
            }
            _mesh.RecalculateBounds();
        }

        private void ResolveSocketsIfNeeded()
        {
            AeronSwordGroundSparkController spark = GetComponentInChildren<AeronSwordGroundSparkController>(true);
            if (spark != null)
            {
                if (m_WeaponSocket == null) m_WeaponSocket = spark.WeaponSocket;
                if (m_SwordTipSocket == null) m_SwordTipSocket = spark.SwordTipSocket;
            }
            if (m_WeaponSocket == null) m_WeaponSocket = FindDeepChild(transform, "Hand_R_WeaponSocket");
            if (m_SwordTipSocket == null) m_SwordTipSocket = FindDeepChild(transform, "SwordTip_Socket");
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            if (parent == null) return null;
            if (parent.name == targetName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform hit = FindDeepChild(parent.GetChild(i), targetName);
                if (hit != null) return hit;
            }
            return null;
        }
    }
}
