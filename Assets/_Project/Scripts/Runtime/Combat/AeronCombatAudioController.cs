using AetherBlade.Aeron;
using UnityEngine;

namespace AetherBlade.Combat
{
    /// <summary>
    /// Event-driven multi-layer combat &amp; sword-drag SFX controller for Aeron.
    /// - Layer 1 (Swing): crisp katana slice (<c>OnSlashVfxTriggered</c>)
    /// - Layer 2 (Fire Blaze): simultaneous roaring flame whoosh (<c>OnSlashVfxTriggered</c>)
    /// - Layer 3 (Impact): heavy hit-confirm boom/crunch/embers (<c>OnHitConfirmed</c>) ringing through global hitstop
    /// - Layer 4 (Ground Scrape): continuous metallic blade-drag loop driven dynamically by <see cref="AeronSwordGroundSparkController"/>
    /// </summary>
    public sealed class AeronCombatAudioController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private AeronCombatController m_CombatController;
        [SerializeField] private AeronSwordGroundSparkController m_SparkController;

        [Header("Sword Ground-Drag Loop (Slice-Derived Metallic Scrape)")]
        [SerializeField] private AudioClip m_SwordDragLoop;
        [SerializeField, Range(0.0f, 1.0f)] private float m_SwordDragMaxVolume = 0.42f;
        [SerializeField, Range(0.5f, 1.5f)] private float m_SwordDragMinPitch = 0.86f;
        [SerializeField, Range(0.7f, 1.8f)] private float m_SwordDragMaxPitch = 1.22f;

        [Header("Combat Mixing & Pitch Variation")]
        [SerializeField, Range(0.0f, 1.5f)] private float m_MasterCombatVolume = 1.0f;
        [SerializeField, Range(0.0f, 0.15f)] private float m_PitchJitter = 0.04f;

        private AudioSource _swingSource;
        private AudioSource _fireLayerSource;
        private AudioSource _impactSource;
        private AudioSource _swordDragSource;

        private void Awake()
        {
            if (m_CombatController == null) m_CombatController = GetComponent<AeronCombatController>();
            if (m_SparkController == null) m_SparkController = GetComponentInChildren<AeronSwordGroundSparkController>(true);

            _swingSource = CreateManagedSource("SFX_Swing", loop: false);
            _fireLayerSource = CreateManagedSource("SFX_FireLayer", loop: false);
            _impactSource = CreateManagedSource("SFX_Impact", loop: false);
            _swordDragSource = CreateManagedSource("SFX_SwordDrag", loop: true);

            EnsureAllClipsLoaded();

            if (m_SwordDragLoop != null)
            {
                _swordDragSource.clip = m_SwordDragLoop;
                _swordDragSource.volume = 0.0f;
                _swordDragSource.pitch = m_SwordDragMinPitch;
            }
        }

        private void OnEnable()
        {
            EnsureAllClipsLoaded();

            if (m_CombatController != null)
            {
                m_CombatController.OnSlashVfxTriggered += HandleSlashVfxTriggered;
                m_CombatController.OnHitConfirmed += HandleHitConfirmed;
            }
        }

        private void OnDisable()
        {
            if (m_CombatController != null)
            {
                m_CombatController.OnSlashVfxTriggered -= HandleSlashVfxTriggered;
                m_CombatController.OnHitConfirmed -= HandleHitConfirmed;
            }

            if (_swordDragSource != null && _swordDragSource.isPlaying)
            {
                _swordDragSource.Stop();
                _swordDragSource.volume = 0.0f;
            }
        }

        private void LateUpdate()
        {
            if (_swordDragSource == null || m_SwordDragLoop == null) return;
            if (m_SparkController == null) m_SparkController = GetComponentInChildren<AeronSwordGroundSparkController>(true);

            bool shouldScrape = Time.timeScale > 0.01f &&
                                m_SparkController != null &&
                                m_SparkController.IsScraping &&
                                (m_CombatController == null || !m_CombatController.IsAttacking);

            float intensity = shouldScrape ? m_SparkController.ScrapeIntensity : 0.0f;
            float targetVol = shouldScrape
                ? Mathf.Lerp(m_SwordDragMaxVolume * 0.35f, m_SwordDragMaxVolume, intensity) * m_MasterCombatVolume
                : 0.0f;
            float targetPitch = Mathf.Lerp(m_SwordDragMinPitch, m_SwordDragMaxPitch, intensity);

            float dt = Time.unscaledDeltaTime;
            float rate = shouldScrape ? 15.0f : 11.0f;
            float blend = 1.0f - Mathf.Exp(-rate * dt);

            if (shouldScrape && !_swordDragSource.isPlaying)
            {
                EnsureClipLoaded(m_SwordDragLoop);
                _swordDragSource.time = Random.Range(0.0f, Mathf.Max(0.0f, m_SwordDragLoop.length - 0.1f));
                _swordDragSource.Play();
            }

            _swordDragSource.volume = Mathf.Lerp(_swordDragSource.volume, targetVol, blend);
            _swordDragSource.pitch = Mathf.Lerp(_swordDragSource.pitch, targetPitch, blend);

            if (!shouldScrape && _swordDragSource.isPlaying && _swordDragSource.volume < 0.004f)
            {
                _swordDragSource.volume = 0.0f;
                _swordDragSource.Stop();
            }
        }

        private void HandleSlashVfxTriggered(AttackMoveSO move)
        {
            if (move == null) return;

            if (move.SwingSfx != null)
            {
                PlayOneShotWithPitch(
                    _swingSource,
                    move.SwingSfx,
                    move.SwingSfxVolume * m_MasterCombatVolume,
                    move.SwingSfxPitch,
                    m_PitchJitter);
            }

            if (move.FireLayerSfx != null)
            {
                PlayOneShotWithPitch(
                    _fireLayerSource,
                    move.FireLayerSfx,
                    move.FireLayerVolume * m_MasterCombatVolume,
                    move.FireLayerPitch,
                    m_PitchJitter);
            }
        }

        private void HandleHitConfirmed(AttackMoveSO move, DamageInfo info)
        {
            if (move == null || move.ImpactSfx == null) return;

            float jitter = move.IsFinisher ? m_PitchJitter * 0.5f : m_PitchJitter;
            PlayOneShotWithPitch(
                _impactSource,
                move.ImpactSfx,
                move.ImpactSfxVolume * m_MasterCombatVolume,
                1.0f,
                jitter);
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
            EnsureClipLoaded(m_SwordDragLoop);

            if (m_CombatController == null || m_CombatController.LightComboChain == null) return;
            AttackMoveSO[] chain = m_CombatController.LightComboChain;
            for (int i = 0; i < chain.Length; i++)
            {
                AttackMoveSO move = chain[i];
                if (move == null) continue;
                EnsureClipLoaded(move.SwingSfx);
                EnsureClipLoaded(move.FireLayerSfx);
                EnsureClipLoaded(move.ImpactSfx);
            }
        }

        private static void EnsureClipLoaded(AudioClip clip)
        {
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            {
                clip.LoadAudioData();
            }
        }

        private static void PlayOneShotWithPitch(AudioSource source, AudioClip clip, float volume, float basePitch, float jitter)
        {
            if (source == null || clip == null || volume <= 0.001f) return;
            EnsureClipLoaded(clip);
            source.pitch = Mathf.Clamp(basePitch + Random.Range(-jitter, jitter), 0.5f, 2.0f);
            source.PlayOneShot(clip, Mathf.Clamp(volume, 0.0f, 1.5f));
        }
    }
}
