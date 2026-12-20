using UnityEngine;

namespace AetherBlade.Combat
{
    /// <summary>
    /// Decoupled VFX hook bridge for Aeron's combat moves.
    /// Listens to AeronCombatController events and spawns whatever custom VFX prefabs you assign
    /// on each AttackMoveSO asset — plus toggles an optional custom TrailRenderer on the blade.
    /// </summary>
    public sealed class AeronCombatVfxBridge : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private AeronCombatController m_CombatController;
        [SerializeField] private Transform m_CharacterRoot;
        [SerializeField] private Transform m_ChestAnchor;
        [SerializeField] private Transform m_WeaponSocket;
        [SerializeField] private Transform m_SwordTipSocket;

        [Header("Optional Custom Blade Trail")]
        [SerializeField] private TrailRenderer m_CustomBladeTrail;
        [SerializeField] private AeronSwordBladeTrail m_DynamicBladeTrail;

        [Header("Scene-View Authoring Gizmos")]
        [SerializeField] private bool m_DrawDebugGizmos = true;

        private bool _trailActive;
        private bool _hitboxActive;
        private float _vfxFlashTimer;

        public void ConfigureReferences(
            AeronCombatController combatController,
            Transform characterRoot,
            Transform chestAnchor,
            Transform weaponSocket,
            Transform swordTipSocket)
        {
            m_CombatController = combatController;
            m_CharacterRoot = characterRoot;
            m_ChestAnchor = chestAnchor;
            m_WeaponSocket = weaponSocket;
            m_SwordTipSocket = swordTipSocket;
        }

        private void Awake()
        {
            if (m_CombatController == null) m_CombatController = GetComponent<AeronCombatController>();
            if (m_DynamicBladeTrail == null) m_DynamicBladeTrail = GetComponent<AeronSwordBladeTrail>();
            if (m_CharacterRoot == null) m_CharacterRoot = transform;
            if (m_CustomBladeTrail != null) m_CustomBladeTrail.emitting = false;
            if (m_DynamicBladeTrail != null) m_DynamicBladeTrail.SetEmitting(false);
        }

        private void OnEnable()
        {
            if (m_CombatController == null) return;
            m_CombatController.OnSlashVfxTriggered += HandleSlashVfx;
            m_CombatController.OnTrailActiveChanged += HandleTrailChanged;
            m_CombatController.OnHitboxActiveChanged += HandleHitboxChanged;
            m_CombatController.OnHitConfirmed += HandleHitConfirmed;
            m_CombatController.OnAttackEnded += HandleAttackEnded;
        }

        private void OnDisable()
        {
            if (m_CombatController == null) return;
            m_CombatController.OnSlashVfxTriggered -= HandleSlashVfx;
            m_CombatController.OnTrailActiveChanged -= HandleTrailChanged;
            m_CombatController.OnHitboxActiveChanged -= HandleHitboxChanged;
            m_CombatController.OnHitConfirmed -= HandleHitConfirmed;
            m_CombatController.OnAttackEnded -= HandleAttackEnded;
            SetTrailEmitting(false);
        }

        private void Update()
        {
            if (_vfxFlashTimer > 0.0f)
            {
                _vfxFlashTimer = Mathf.Max(0.0f, _vfxFlashTimer - Time.deltaTime);
            }
        }

        private void HandleSlashVfx(AttackMoveSO move)
        {
            _vfxFlashTimer = 0.14f;
            if (move == null || move.SlashVfxPrefab == null) return;

            Transform anchor = ResolveAnchor(move.VfxAnchor);
            Vector3 pos = anchor.TransformPoint(move.VfxLocalOffset);
            Quaternion rot = anchor.rotation * Quaternion.Euler(move.VfxLocalEuler);

            GameObject inst = move.ParentVfxToAnchor
                ? Instantiate(move.SlashVfxPrefab, pos, rot, anchor)
                : Instantiate(move.SlashVfxPrefab, pos, rot);

            inst.transform.localScale = Vector3.Scale(inst.transform.localScale, move.VfxLocalScale);
            Destroy(inst, Mathf.Max(0.1f, move.VfxLifetime));
        }

        private void HandleHitConfirmed(AttackMoveSO move, DamageInfo info)
        {
            if (move == null || move.HitImpactVfxPrefab == null) return;

            Vector3 fwd = info.SlashTangent.sqrMagnitude > 1e-4f
                ? info.SlashTangent
                : (info.HitNormal.sqrMagnitude > 1e-4f ? info.HitNormal : Vector3.forward);
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            GameObject inst = Instantiate(move.HitImpactVfxPrefab, info.HitPoint, rot);
            Destroy(inst, Mathf.Max(0.15f, move.HitImpactLifetime));
        }

        private void HandleTrailChanged(bool active)
        {
            _trailActive = active;
            SetTrailEmitting(active);
        }

        private void HandleHitboxChanged(bool active)
        {
            _hitboxActive = active;
        }

        private void HandleAttackEnded()
        {
            _trailActive = false;
            _hitboxActive = false;
            SetTrailEmitting(false);
        }

        private void SetTrailEmitting(bool emitting)
        {
            if (m_CustomBladeTrail != null)
            {
                m_CustomBladeTrail.emitting = emitting;
            }
            if (m_DynamicBladeTrail != null)
            {
                m_DynamicBladeTrail.SetEmitting(emitting);
            }
        }

        private Transform ResolveAnchor(CombatVfxAnchor anchorType)
        {
            switch (anchorType)
            {
                case CombatVfxAnchor.ChestForward:
                    return m_ChestAnchor != null ? m_ChestAnchor : (m_CharacterRoot != null ? m_CharacterRoot : transform);
                case CombatVfxAnchor.WeaponSocket:
                    return m_WeaponSocket != null ? m_WeaponSocket : transform;
                case CombatVfxAnchor.SwordTip:
                    return m_SwordTipSocket != null ? m_SwordTipSocket : (m_WeaponSocket != null ? m_WeaponSocket : transform);
                default:
                    return m_CharacterRoot != null ? m_CharacterRoot : transform;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!m_DrawDebugGizmos) return;
            if (m_WeaponSocket != null && m_SwordTipSocket != null)
            {
                Gizmos.color = _hitboxActive
                    ? new Color(1.0f, 0.25f, 0.25f, 0.95f)
                    : (_trailActive ? new Color(0.95f, 0.85f, 0.35f, 0.8f) : new Color(0.45f, 0.85f, 1.0f, 0.45f));
                Gizmos.DrawLine(m_WeaponSocket.position, m_SwordTipSocket.position);
                Gizmos.DrawWireSphere(m_SwordTipSocket.position, _hitboxActive ? 0.16f : 0.06f);
            }
            if (_vfxFlashTimer > 0.0f && m_ChestAnchor != null)
            {
                Gizmos.color = new Color(1.0f, 1.0f, 1.0f, 0.9f);
                Gizmos.DrawWireSphere(m_ChestAnchor.position, 0.28f);
            }
        }
    }
}
