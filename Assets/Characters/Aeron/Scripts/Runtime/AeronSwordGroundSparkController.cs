using UnityEngine;

namespace AetherBlade.Aeron
{
    /// <summary>
    /// Monitors SwordTip_Socket height relative to the ground, prevents blade floor penetration via
    /// procedural slide adjustment on Hand_R_WeaponSocket, and emits sparks when scraping at speed.
    /// Zero per-frame allocations or GetComponent calls.
    /// </summary>
    public sealed class AeronSwordGroundSparkController : MonoBehaviour
    {
        [Header("Sword & VFX References")]
        [SerializeField] private Transform m_WeaponSocket;
        [SerializeField] private Transform m_SwordTipSocket;
        [SerializeField] private ParticleSystem m_SparkParticles;
        [SerializeField] private Light m_ContactFlashLight;

        [Header("Scrape & Anti-Clip Tuning")]
        [SerializeField] private bool m_EnableAntiClipSlide = true;
        [SerializeField] private bool m_SparksEnabled = true;
        [SerializeField] private float m_GroundClearance = 0.015f;
        [SerializeField] private float m_ScrapeDistanceThreshold = 0.11f;
        [SerializeField] private float m_MinScrapeSpeed = 0.35f;
        [SerializeField] private float m_MaxSparkEmissionRate = 48.0f;
        [SerializeField] private float m_SimulatedGlideSpeed = 0.0f;
        [SerializeField] private LayerMask m_GroundMask = ~0;

        private Quaternion m_DefaultSocketLocalRot;
        private ParticleSystem m_CachedSparkSystem;
        private Transform m_SparkTransform;
        private Light m_CachedFlashLight;
        private Transform m_LightTransform;
        private Transform m_CachedWeaponSocket;
        private Vector3 m_PrevTipPos;
        private bool m_HasPrevTip;
        private bool m_IsScraping;
        private float m_ScrapeIntensity;
        private readonly RaycastHit[] _groundHits = new RaycastHit[6];

        public bool IsScraping => m_IsScraping;
        public float ScrapeIntensity => m_ScrapeIntensity;
        public bool SparksEnabled => m_SparksEnabled;
        public Transform WeaponSocket => m_WeaponSocket;
        public Transform SwordTipSocket => m_SwordTipSocket;

        private void Awake()
        {
            EnsureModulesInitialized(resetRate: true);
        }

        private void OnEnable()
        {
            EnsureModulesInitialized(resetRate: false);
            m_HasPrevTip = false;
            m_IsScraping = false;
        }

        private void EnsureModulesInitialized(bool resetRate)
        {
            if (m_WeaponSocket != null && m_CachedWeaponSocket != m_WeaponSocket)
            {
                m_CachedWeaponSocket = m_WeaponSocket;
                m_DefaultSocketLocalRot = m_WeaponSocket.localRotation;
            }
            if (m_SparkParticles != null && m_CachedSparkSystem != m_SparkParticles)
            {
                m_CachedSparkSystem = m_SparkParticles;
                m_SparkTransform = m_SparkParticles.transform;
                if (resetRate)
                {
                    ParticleSystem.EmissionModule emission = m_SparkParticles.emission;
                    emission.rateOverTimeMultiplier = 0.0f;
                }
            }
            if (m_ContactFlashLight != null && m_CachedFlashLight != m_ContactFlashLight)
            {
                m_CachedFlashLight = m_ContactFlashLight;
                m_LightTransform = m_ContactFlashLight.transform;
                if (resetRate) m_ContactFlashLight.intensity = 0.0f;
            }
        }

        public void ConfigureReferences(Transform weaponSocket, Transform tipSocket, ParticleSystem sparkParticles, Light flashLight)
        {
            m_WeaponSocket = weaponSocket;
            m_SwordTipSocket = tipSocket;
            m_SparkParticles = sparkParticles;
            m_ContactFlashLight = flashLight;
            m_CachedWeaponSocket = null;
            m_CachedSparkSystem = null;
            m_CachedFlashLight = null;
            EnsureModulesInitialized(resetRate: true);
        }

        public void SetSimulatedGlideSpeed(float speed)
        {
            m_SimulatedGlideSpeed = Mathf.Max(0.0f, speed);
        }

        public void SetSparksEnabled(bool enabled)
        {
            m_SparksEnabled = enabled;
            if (!enabled)
            {
                StopSparks();
            }
        }

        private void LateUpdate()
        {
            if (m_WeaponSocket == null || m_SwordTipSocket == null) return;
            EnsureModulesInitialized(resetRate: false);

            // Restore socket rotation each frame before procedural ground clamp so offsets never accumulate
            m_WeaponSocket.localRotation = m_DefaultSocketLocalRot;

            Vector3 tipPos = m_SwordTipSocket.position;
            Vector3 handPos = m_WeaponSocket.position;
            float groundY = SampleGroundHeight(tipPos, handPos);

            float minTipY = groundY + m_GroundClearance;
            if (m_EnableAntiClipSlide && tipPos.y < minTipY && handPos.y > minTipY + 0.05f)
            {
                Vector3 curVec = tipPos - handPos;
                float bladeLen = curVec.magnitude;
                if (bladeLen > 0.05f)
                {
                    float dy = minTipY - handPos.y;
                    float horizLen = Mathf.Sqrt(Mathf.Max(0.0004f, bladeLen * bladeLen - dy * dy));
                    Vector3 horizVec = new Vector3(curVec.x, 0.0f, curVec.z);
                    Vector3 horizDir = horizVec.sqrMagnitude > 1e-6f ? horizVec.normalized : -transform.forward;
                    Vector3 clampedVec = horizDir * horizLen + new Vector3(0.0f, dy, 0.0f);

                    m_WeaponSocket.rotation = Quaternion.FromToRotation(curVec.normalized, clampedVec.normalized) * m_WeaponSocket.rotation;
                    tipPos = m_SwordTipSocket.position;
                }
            }

            float dt = Time.deltaTime;
            Vector3 tipVel = Vector3.zero;
            if (m_HasPrevTip && dt > 1e-5f)
            {
                Vector3 delta = tipPos - m_PrevTipPos;
                if (delta.magnitude < 1.2f)
                {
                    tipVel = delta / dt;
                }
            }
            m_PrevTipPos = tipPos;
            m_HasPrevTip = true;

            Vector3 effectiveVel = tipVel + (-transform.forward * m_SimulatedGlideSpeed);
            float distToGround = tipPos.y - groundY;
            float speed = new Vector3(effectiveVel.x, 0.0f, effectiveVel.z).magnitude;

            if (m_SparksEnabled && distToGround <= m_ScrapeDistanceThreshold && speed >= m_MinScrapeSpeed)
            {
                m_IsScraping = true;
                float proximity = 1.0f - Mathf.Clamp01(distToGround / Mathf.Max(0.01f, m_ScrapeDistanceThreshold));
                float speedFactor = Mathf.Clamp01(speed / 5.5f);
                m_ScrapeIntensity = Mathf.Clamp01(Mathf.Max(0.35f, proximity) * Mathf.Max(0.40f, speedFactor));
                float rate = m_MaxSparkEmissionRate * Mathf.Max(0.35f, proximity) * Mathf.Max(0.45f, speedFactor);

                Vector3 contactPos = new Vector3(tipPos.x, groundY + 0.014f, tipPos.z);
                Vector3 backDir = effectiveVel.sqrMagnitude > 1e-4f ? -effectiveVel.normalized : -transform.forward;
                Vector3 sprayDir = (new Vector3(backDir.x, 0.0f, backDir.z).normalized + Vector3.up * 0.42f).normalized;

                if (m_SparkParticles != null)
                {
                    m_SparkTransform.SetPositionAndRotation(contactPos, Quaternion.LookRotation(sprayDir, Vector3.up));
                    ParticleSystem.EmissionModule emission = m_SparkParticles.emission;
                    emission.rateOverTimeMultiplier = rate;
                    if (!m_SparkParticles.isPlaying) m_SparkParticles.Play(false);
                }
                if (m_ContactFlashLight != null)
                {
                    m_LightTransform.position = contactPos + Vector3.up * 0.05f;
                    m_ContactFlashLight.intensity = 1.15f + proximity * 1.15f;
                }
            }
            else
            {
                StopSparks();
            }
        }

        private float SampleGroundHeight(Vector3 tipPos, Vector3 handPos)
        {
            float startY = Mathf.Max(tipPos.y + 0.6f, handPos.y + 0.3f);
            Vector3 origin = new Vector3(tipPos.x, startY, tipPos.z);
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, 5.0f, m_GroundMask, QueryTriggerInteraction.Ignore);

            float bestY = float.NegativeInfinity;
            Transform root = transform.root;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _groundHits[i];
                if (hit.collider == null) continue;
                if (hit.collider.transform == root || hit.collider.transform.IsChildOf(root))
                {
                    continue;
                }
                if (hit.point.y <= handPos.y + 0.25f && hit.point.y > bestY)
                {
                    bestY = hit.point.y;
                }
            }

            return bestY > float.NegativeInfinity ? bestY : 0.0f;
        }

        private void StopSparks()
        {
            m_IsScraping = false;
            m_ScrapeIntensity = 0.0f;
            if (m_SparkParticles != null)
            {
                ParticleSystem.EmissionModule emission = m_SparkParticles.emission;
                emission.rateOverTimeMultiplier = 0.0f;
            }
            if (m_ContactFlashLight != null)
            {
                m_ContactFlashLight.intensity = 0.0f;
            }
        }
    }
}
