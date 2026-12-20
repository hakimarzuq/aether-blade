using UnityEngine;

namespace AetherBlade.Audio
{
    /// <summary>
    /// Drives a living 2-layer environment ambience soundscape for the courtyard sandbox:
    /// 1) Continuous seamless stereo wind bed with click-free fade-in on startup.
    /// 2) Randomized non-repeating directional wind gusts &amp; subtle monolith resonance with stereo pan/pitch variance.
    /// Runs on unscaled real time so ambience remains smooth even during global combat hitstop.
    /// </summary>
    public sealed class EnvironmentAmbienceController : MonoBehaviour
    {
        [Header("Layer 1 — Continuous Wind Bed")]
        [SerializeField] private AudioClip m_WindBedLoop;
        [SerializeField, Range(0.0f, 1.0f)] private float m_WindBedVolume = 0.24f;
        [SerializeField, Min(0.05f)] private float m_FadeInDuration = 1.25f;

        [Header("Layer 2 — Randomized Spatial Gusts")]
        [SerializeField] private AudioClip[] m_AmbientOneShots;
        [SerializeField, Range(0.0f, 1.0f)] private float m_OneShotVolume = 0.20f;
        [SerializeField, Min(1.0f)] private float m_MinGustInterval = 6.0f;
        [SerializeField, Min(2.0f)] private float m_MaxGustInterval = 13.5f;
        [SerializeField, Range(0.0f, 0.9f)] private float m_MaxStereoPan = 0.70f;
        [SerializeField, Range(0.0f, 0.2f)] private float m_PitchVariance = 0.08f;

        private AudioSource _windBedSource;
        private AudioSource _oneShotSource;

        private float _fadeElapsed;
        private float _nextGustTimer;
        private int _lastOneShotIndex = -1;

        private void Awake()
        {
            _windBedSource = CreateManagedSource("AMB_WindBed", loop: true);
            _oneShotSource = CreateManagedSource("AMB_OneShot", loop: false);

            EnsureAllClipsLoaded();

            if (m_WindBedLoop != null)
            {
                _windBedSource.clip = m_WindBedLoop;
                _windBedSource.volume = 0.0f;
            }
        }

        private void OnEnable()
        {
            EnsureAllClipsLoaded();
            _fadeElapsed = 0.0f;
            _nextGustTimer = Random.Range(2.5f, Mathf.Max(3.5f, m_MinGustInterval));

            if (_windBedSource != null && m_WindBedLoop != null)
            {
                _windBedSource.volume = 0.0f;
                if (!_windBedSource.isPlaying)
                {
                    _windBedSource.Play();
                }
            }
        }

        private void OnDisable()
        {
            if (_windBedSource != null && _windBedSource.isPlaying)
            {
                _windBedSource.Stop();
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_windBedSource != null && m_WindBedLoop != null)
            {
                if (_fadeElapsed < m_FadeInDuration)
                {
                    _fadeElapsed += dt;
                    float t = Mathf.Clamp01(_fadeElapsed / Mathf.Max(0.05f, m_FadeInDuration));
                    _windBedSource.volume = m_WindBedVolume * (t * t * (3.0f - 2.0f * t));
                }
                else
                {
                    _windBedSource.volume = m_WindBedVolume;
                }
            }

            if (m_AmbientOneShots == null || m_AmbientOneShots.Length == 0 || _oneShotSource == null)
            {
                return;
            }

            _nextGustTimer -= dt;
            if (_nextGustTimer <= 0.0f)
            {
                PlayRandomAmbientOneShot();
                float minInt = Mathf.Max(1.0f, m_MinGustInterval);
                float maxInt = Mathf.Max(minInt + 0.5f, m_MaxGustInterval);
                _nextGustTimer = Random.Range(minInt, maxInt);
            }
        }

        private void PlayRandomAmbientOneShot()
        {
            int count = m_AmbientOneShots.Length;
            int idx = count == 1 ? 0 : Random.Range(0, count);
            if (count > 1 && idx == _lastOneShotIndex)
            {
                idx = (idx + 1 + Random.Range(0, count - 1)) % count;
            }

            AudioClip clip = m_AmbientOneShots[idx];
            if (clip == null) return;

            _lastOneShotIndex = idx;
            EnsureClipLoaded(clip);
            _oneShotSource.panStereo = Random.Range(-m_MaxStereoPan, m_MaxStereoPan);
            _oneShotSource.pitch = 1.0f + Random.Range(-m_PitchVariance, m_PitchVariance);
            float vol = m_OneShotVolume * Random.Range(0.80f, 1.08f);
            _oneShotSource.PlayOneShot(clip, Mathf.Clamp01(vol));
        }

        private AudioSource CreateManagedSource(string childName, bool loop)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.volume = 1.0f;
            src.spatialBlend = 0.0f;
            src.dopplerLevel = 0.0f;
            return src;
        }

        private void EnsureAllClipsLoaded()
        {
            EnsureClipLoaded(m_WindBedLoop);
            if (m_AmbientOneShots == null) return;
            for (int i = 0; i < m_AmbientOneShots.Length; i++)
            {
                EnsureClipLoaded(m_AmbientOneShots[i]);
            }
        }

        private static void EnsureClipLoaded(AudioClip clip)
        {
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
        }
    }
}
