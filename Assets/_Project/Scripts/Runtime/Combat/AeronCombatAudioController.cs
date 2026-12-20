using UnityEngine;

namespace AetherBlade.Combat
{
    /// <summary>
    /// Zero-Update, event-driven multi-layer combat SFX controller for Aeron.
    /// Subscribes to <see cref="AeronCombatController"/> events without coupling gameplay logic to audio playback:
    /// - Layer 1 (Swing): crisp katana slice (<c>OnSlashVfxTriggered</c>)
    /// - Layer 2 (Fire Blaze): simultaneous roaring flame whoosh (<c>OnSlashVfxTriggered</c>)
    /// - Layer 3 (Impact): heavy hit-confirm boom/crunch/embers (<c>OnHitConfirmed</c>) ringing through global hitstop
    /// </summary>
    public sealed class AeronCombatAudioController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private AeronCombatController m_CombatController;

        [Header("Combat Mixing & Pitch Variation")]
        [SerializeField, Range(0.0f, 1.5f)] private float m_MasterCombatVolume = 1.0f;
        [SerializeField, Range(0.0f, 0.15f)] private float m_PitchJitter = 0.04f;

        private AudioSource _swingSource;
        private AudioSource _fireLayerSource;
        private AudioSource _impactSource;

        private void Awake()
        {
            if (m_CombatController == null) m_CombatController = GetComponent<AeronCombatController>();

            _swingSource = CreateManagedSource("SFX_Swing");
            _fireLayerSource = CreateManagedSource("SFX_FireLayer");
            _impactSource = CreateManagedSource("SFX_Impact");

            EnsureAllClipsLoaded();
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

        private AudioSource CreateManagedSource(string childName)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.volume = 1.0f;
            src.spatialBlend = 0.0f;
            src.dopplerLevel = 0.0f;
            return src;
        }

        private void EnsureAllClipsLoaded()
        {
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
