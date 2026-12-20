using System;
using UnityEngine;

namespace AetherBlade.Combat
{
    [Serializable]
    public struct CombatVfxLayerTrack
    {
        public Renderer TargetRenderer;
        public Transform TargetTransform;
        public float Delay;
        public float Duration;
        [Range(0.05f, 0.8f)] public float WipeEndFraction;
        [Range(0.10f, 0.9f)] public float DissolveStartFraction;
        public Vector3 StartScale;
        public Vector3 PeakScale;
        public Vector3 EndScale;
        public float SpinYawDeg;
        public bool IsOpacityOnly;
        [Range(0.0f, 1.5f)] public float BaseOpacity;
    }

    /// <summary>
    /// Zero-GC runtime animator for Aeron's custom Blender->URP slash & impact VFX prefabs.
    /// Drives _WipeProgress, _Dissolve, _Opacity via MaterialPropertyBlock, plus scale punch,
    /// sweep momentum rotation, directional spark bursts, and brief impact point-light flash.
    /// </summary>
    public sealed class AeronCombatVfxInstance : MonoBehaviour
    {
        [SerializeField] private CombatVfxLayerTrack[] m_Layers;
        [SerializeField] private ParticleSystem[] m_BurstParticles;
        [SerializeField] private Light m_ImpactLight;
        [SerializeField] private float m_ImpactLightDelay = 0.04f;
        [SerializeField] private float m_ImpactLightPeakIntensity = 12.0f;
        [SerializeField] private float m_ImpactLightDuration = 0.14f;
        [SerializeField] private float m_TotalLifetime = 1.25f;

        private static readonly int s_WipeId = Shader.PropertyToID("_WipeProgress");
        private static readonly int s_DissolveId = Shader.PropertyToID("_Dissolve");
        private static readonly int s_OpacityId = Shader.PropertyToID("_Opacity");

        private MaterialPropertyBlock _mpb;
        private Quaternion[] _baseLocalRots;
        private bool[] _layerActivated;
        private float _elapsed;

        public void Configure(
            CombatVfxLayerTrack[] layers,
            ParticleSystem[] burstParticles,
            Light impactLight,
            float lightDelay,
            float lightPeakIntensity,
            float lightDuration,
            float totalLifetime)
        {
            m_Layers = layers;
            m_BurstParticles = burstParticles;
            m_ImpactLight = impactLight;
            m_ImpactLightDelay = lightDelay;
            m_ImpactLightPeakIntensity = lightPeakIntensity;
            m_ImpactLightDuration = lightDuration;
            m_TotalLifetime = totalLifetime;
        }

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            int count = m_Layers != null ? m_Layers.Length : 0;
            _baseLocalRots = new Quaternion[count];
            _layerActivated = new bool[count];
            for (int i = 0; i < count; i++)
            {
                Transform tf = m_Layers[i].TargetTransform;
                if (tf != null) _baseLocalRots[i] = tf.localRotation;
                if (m_Layers[i].TargetRenderer != null) m_Layers[i].TargetRenderer.enabled = false;
            }
            if (m_ImpactLight != null) m_ImpactLight.intensity = 0.0f;
        }

        private void Start()
        {
            if (m_BurstParticles != null)
            {
                for (int i = 0; i < m_BurstParticles.Length; i++)
                {
                    if (m_BurstParticles[i] != null) m_BurstParticles[i].Play(true);
                }
            }
            EvaluateAt(0.0f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            EvaluateAt(_elapsed);

            if (_elapsed >= m_TotalLifetime)
            {
                Destroy(gameObject);
            }
        }

        private void EvaluateAt(float t)
        {
            if (m_Layers != null)
            {
                for (int i = 0; i < m_Layers.Length; i++)
                {
                    ref CombatVfxLayerTrack layer = ref m_Layers[i];
                    Renderer rend = layer.TargetRenderer;
                    Transform tf = layer.TargetTransform;
                    if (rend == null && tf == null) continue;

                    float localT = t - layer.Delay;
                    float dur = Mathf.Max(0.05f, layer.Duration);
                    bool visible = localT >= 0.0f && localT <= dur;

                    if (rend != null && rend.enabled != visible)
                    {
                        rend.enabled = visible;
                    }
                    if (!visible) continue;

                    float u = Mathf.Clamp01(localT / dur);

                    // Scale punch: rapid pop to PeakScale by WipeEndFraction, then weighty expansion to EndScale
                    float peakT = Mathf.Clamp(layer.WipeEndFraction, 0.08f, 0.75f);
                    Vector3 curScale = u < peakT
                        ? Vector3.Lerp(layer.StartScale, layer.PeakScale, EaseOutCubic(u / peakT))
                        : Vector3.Lerp(layer.PeakScale, layer.EndScale, (u - peakT) / Mathf.Max(0.01f, 1.0f - peakT));

                    if (tf != null)
                    {
                        tf.localScale = curScale;
                        if (Mathf.Abs(layer.SpinYawDeg) > 0.01f)
                        {
                            tf.localRotation = _baseLocalRots[i] * Quaternion.Euler(0.0f, layer.SpinYawDeg * EaseOutQuad(u), 0.0f);
                        }
                    }

                    if (rend != null)
                    {
                        rend.GetPropertyBlock(_mpb);
                        if (layer.IsOpacityOnly)
                        {
                            // Smooth pop-in -> hold -> fade-out for stylized smoke & ground air-slice star
                            float fadeIn = Mathf.Clamp01(u / Mathf.Max(0.05f, peakT));
                            float fadeOut = 1.0f - Mathf.Clamp01((u - layer.DissolveStartFraction) / Mathf.Max(0.05f, 1.0f - layer.DissolveStartFraction));
                            _mpb.SetFloat(s_OpacityId, layer.BaseOpacity * fadeIn * fadeOut);
                        }
                        else
                        {
                            // Explosive Wipe-In -> crisp hold -> calligraphic streak erosion dissolve
                            float wipeU = Mathf.Clamp01(u / Mathf.Max(0.05f, peakT));
                            float wipeVal = Mathf.Lerp(0.0f, 1.25f, EaseOutCubic(wipeU));
                            float dissU = Mathf.Clamp01((u - layer.DissolveStartFraction) / Mathf.Max(0.05f, 1.0f - layer.DissolveStartFraction));
                            float dissVal = Mathf.Lerp(0.0f, 1.15f, dissU * dissU);
                            _mpb.SetFloat(s_WipeId, wipeVal);
                            _mpb.SetFloat(s_DissolveId, dissVal);
                            _mpb.SetFloat(s_OpacityId, layer.BaseOpacity);
                        }
                        rend.SetPropertyBlock(_mpb);
                    }
                }
            }

            if (m_ImpactLight != null)
            {
                float lt = t - m_ImpactLightDelay;
                if (lt >= 0.0f && lt <= m_ImpactLightDuration)
                {
                    float lu = lt / Mathf.Max(0.02f, m_ImpactLightDuration);
                    float env = lu < 0.2f ? (lu / 0.2f) : (1.0f - (lu - 0.2f) / 0.8f);
                    m_ImpactLight.intensity = m_ImpactLightPeakIntensity * env * env;
                }
                else
                {
                    m_ImpactLight.intensity = 0.0f;
                }
            }
        }

        private static float EaseOutCubic(float x)
        {
            float inv = 1.0f - Mathf.Clamp01(x);
            return 1.0f - inv * inv * inv;
        }

        private static float EaseOutQuad(float x)
        {
            float inv = 1.0f - Mathf.Clamp01(x);
            return 1.0f - inv * inv;
        }
    }
}
