using UnityEngine;

namespace AetherBlade.Aeron
{
    /// <summary>
    /// Controls bone-anchored silhouette Mantaflow flipbook ParticleSystems around Aeron
    /// cleanly within a strict <= 110 max active particle budget and zero per-frame allocations.
    /// </summary>
    public sealed class AeronShadowVFXController : MonoBehaviour
    {
        [SerializeField] private ParticleSystem[] m_SmokeEmitters;
        [SerializeField] private ParticleSystem m_DiamondShardEmitter;
        [SerializeField] private AeronShadowRibbonVFX m_ShadowRibbons;
        [SerializeField] private Transform m_TrackedRoot;
        [SerializeField] private float m_MaxSpeedReference = 12.0f;
        [SerializeField] private float m_SpeedEmissionBoost = 0.65f;
        [SerializeField] private float m_DragBackStrength = 0.25f;

        private float[] m_BaseRates;
        private Vector3 m_PrevPosition;
        private Vector3 m_SmoothedVelocity;
        private bool m_SmokeEnabled = true;

        public bool IsSmokeEnabled => m_SmokeEnabled;

        private void Awake()
        {
            EnsureModulesInitialized();
        }

        private void OnEnable()
        {
            EnsureModulesInitialized();
            if (m_TrackedRoot != null)
            {
                m_PrevPosition = m_TrackedRoot.position;
            }
            m_SmoothedVelocity = Vector3.zero;
        }

        private void EnsureModulesInitialized()
        {
            if (m_TrackedRoot == null)
            {
                m_TrackedRoot = transform;
            }
            if (m_SmokeEmitters == null || m_SmokeEmitters.Length == 0)
            {
                m_SmokeEmitters = GetComponentsInChildren<ParticleSystem>(true);
            }

            int count = m_SmokeEmitters.Length;
            if (m_BaseRates != null && m_BaseRates.Length == count)
            {
                return;
            }

            m_BaseRates = new float[count];
            for (int i = 0; i < count; i++)
            {
                ParticleSystem ps = m_SmokeEmitters[i];
                if (ps == null) continue;
                m_BaseRates[i] = ps.emission.rateOverTimeMultiplier;
            }

            if (m_TrackedRoot != null)
            {
                m_PrevPosition = m_TrackedRoot.position;
            }
        }

        private void LateUpdate()
        {
            if (!m_SmokeEnabled || m_SmokeEmitters == null || m_TrackedRoot == null)
            {
                return;
            }
            if (m_BaseRates == null || m_BaseRates.Length != m_SmokeEmitters.Length)
            {
                EnsureModulesInitialized();
            }

            float dt = Time.deltaTime;
            if (dt > 1e-5f)
            {
                Vector3 currentPos = m_TrackedRoot.position;
                Vector3 delta = currentPos - m_PrevPosition;
                m_PrevPosition = currentPos;

                // Ignore teleport jumps so velocity drift never flings particles away from Aeron.
                if (delta.sqrMagnitude <= 6.25f)
                {
                    float maxSpeedClamp = Mathf.Max(1.0f, m_MaxSpeedReference * 1.4f);
                    Vector3 instantVel = Vector3.ClampMagnitude(delta / dt, maxSpeedClamp);
                    m_SmoothedVelocity = Vector3.Lerp(m_SmoothedVelocity, instantVel, Mathf.Clamp01(dt * 8.0f));
                }
                else
                {
                    m_SmoothedVelocity = Vector3.zero;
                }
            }

            float speedNorm = Mathf.Clamp01(m_SmoothedVelocity.magnitude / Mathf.Max(0.1f, m_MaxSpeedReference));
            float rateMul = 1.0f + speedNorm * m_SpeedEmissionBoost;
            Vector3 drift = -m_SmoothedVelocity * m_DragBackStrength;

            for (int i = 0; i < m_SmokeEmitters.Length; i++)
            {
                ParticleSystem ps = m_SmokeEmitters[i];
                if (ps == null) continue;
                ParticleSystem.EmissionModule em = ps.emission;
                em.rateOverTimeMultiplier = m_BaseRates[i] * rateMul;

                ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
                if (vel.enabled)
                {
                    vel.x = drift.x;
                    vel.z = drift.z;
                }
            }
        }

        public void SetSmokeEnabled(bool enabled)
        {
            m_SmokeEnabled = enabled;
            if (m_ShadowRibbons != null)
            {
                m_ShadowRibbons.SetRibbonsEnabled(enabled);
            }
            if (m_DiamondShardEmitter != null)
            {
                if (enabled)
                {
                    if (!m_DiamondShardEmitter.isPlaying) m_DiamondShardEmitter.Play(false);
                }
                else
                {
                    m_DiamondShardEmitter.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
            if (m_SmokeEmitters == null) return;

            for (int i = 0; i < m_SmokeEmitters.Length; i++)
            {
                ParticleSystem ps = m_SmokeEmitters[i];
                if (ps == null) continue;
                if (enabled)
                {
                    if (!ps.isPlaying) ps.Play(false);
                }
                else
                {
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }
    }
}
