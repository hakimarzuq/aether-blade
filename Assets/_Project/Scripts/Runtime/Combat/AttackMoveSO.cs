using UnityEngine;

namespace AetherBlade.Combat
{
    public enum CombatVfxAnchor
    {
        CharacterRoot = 0,
        ChestForward = 1,
        WeaponSocket = 2,
        SwordTip = 3,
    }

    /// <summary>
    /// Pure value-type timing/lunge snapshot consumed by CombatComboSolver (Unit-testable without ScriptableObject).
    /// </summary>
    public readonly struct CombatMoveSpec
    {
        public readonly float EffectiveDuration;
        public readonly float ComboBufferStart;
        public readonly float ComboBranchTime;
        public readonly float MoveCancelTime;
        public readonly float HitboxStart;
        public readonly float HitboxEnd;
        public readonly float ForwardLungeDistance;
        public readonly float LungeStart;
        public readonly float LungeEnd;
        public readonly float VfxTriggerTime;
        public readonly bool UseBladeTrail;
        public readonly float TrailStart;
        public readonly float TrailEnd;

        public CombatMoveSpec(
            float effectiveDuration,
            float comboBufferStart,
            float comboBranchTime,
            float moveCancelTime,
            float hitboxStart,
            float hitboxEnd,
            float forwardLungeDistance,
            float lungeStart,
            float lungeEnd,
            float vfxTriggerTime,
            bool useBladeTrail,
            float trailStart,
            float trailEnd)
        {
            EffectiveDuration = Mathf.Max(0.05f, effectiveDuration);
            ComboBufferStart = Mathf.Clamp01(comboBufferStart);
            ComboBranchTime = Mathf.Clamp01(comboBranchTime);
            MoveCancelTime = Mathf.Clamp01(moveCancelTime);
            HitboxStart = Mathf.Clamp01(hitboxStart);
            HitboxEnd = Mathf.Clamp01(hitboxEnd);
            ForwardLungeDistance = Mathf.Max(0.0f, forwardLungeDistance);
            LungeStart = Mathf.Clamp01(lungeStart);
            LungeEnd = Mathf.Clamp(lungeEnd, LungeStart + 0.01f, 1.0f);
            VfxTriggerTime = Mathf.Clamp01(vfxTriggerTime);
            UseBladeTrail = useBladeTrail;
            TrailStart = Mathf.Clamp01(trailStart);
            TrailEnd = Mathf.Clamp01(trailEnd);
        }
    }

    /// <summary>
    /// Data-driven definition of a single Aeron attack move.
    /// Drop custom slash/impact VFX prefabs directly into the Inspector without touching combat scripts.
    /// </summary>
    [CreateAssetMenu(menuName = "AetherBlade/Combat/Attack Move", fileName = "ATK_NewAttack")]
    public sealed class AttackMoveSO : ScriptableObject
    {
        [Header("Animation & Heavy Phase Speed-Ramping")]
        public string MoveId = "Slash_01";
        public string AnimatorStateName = "Attack_Slash_01";
        [Min(0.05f)] public float ClipDuration = 1.50f;
        [Range(0.5f, 2.5f)] public float PlaybackSpeed = 1.35f;
        [Range(0.5f, 1.5f)] public float WindupSpeedMult = 0.88f;
        [Range(0.8f, 2.2f)] public float ActiveSpeedMult = 1.55f;
        [Range(0.6f, 1.6f)] public float RecoverySpeedMult = 1.10f;
        [Range(0.01f, 0.30f)] public float CrossfadeDuration = 0.08f;
        public bool IsFinisher = false;

        [Header("Normalized Combat Windows (0.0 - 1.0)")]
        [Range(0.0f, 1.0f)] public float ComboBufferStart = 0.22f;
        [Range(0.0f, 1.0f)] public float ComboBranchTime = 0.56f;
        [Range(0.0f, 1.0f)] public float MoveCancelTime = 0.72f;
        [Range(0.0f, 1.0f)] public float HitboxStart = 0.30f;
        [Range(0.0f, 1.0f)] public float HitboxEnd = 0.58f;

        [Header("In-Place Forward Lunge & Heavy Hit Feel")]
        [Min(0.0f)] public float ForwardLungeDistance = 0.75f;
        [Range(0.0f, 1.0f)] public float LungeStart = 0.22f;
        [Range(0.0f, 1.0f)] public float LungeEnd = 0.52f;
        [Min(1.0f)] public float Damage = 25.0f;
        [Range(0.0f, 1.2f)] public float KnockbackDistance = 0.18f;
        [Range(0.0f, 0.15f)] public float HitstopDuration = 0.055f;
        [Range(0.0f, 0.60f)] public float CameraShakeIntensity = 0.16f;
        [Range(0.0f, 0.50f)] public float CameraHitKick = 0.10f;
        [Range(-4.0f, 8.0f)] public float CameraFovPunch = 0.0f;

        [Header("Custom Slash VFX Hook (Drag Your Custom Prefab Here)")]
        public GameObject SlashVfxPrefab;
        public CombatVfxAnchor VfxAnchor = CombatVfxAnchor.ChestForward;
        public bool ParentVfxToAnchor = false;
        [Range(0.0f, 1.0f)] public float VfxTriggerTime = 0.38f;
        public Vector3 VfxLocalOffset = Vector3.zero;
        public Vector3 VfxLocalEuler = Vector3.zero;
        public Vector3 VfxLocalScale = Vector3.one;
        [Min(0.1f)] public float VfxLifetime = 1.4f;

        [Header("Custom Blade Trail & Hit Impact VFX")]
        public bool UseBladeTrail = true;
        [Range(0.0f, 1.0f)] public float TrailStart = 0.28f;
        [Range(0.0f, 1.0f)] public float TrailEnd = 0.60f;
        public GameObject HitImpactVfxPrefab;
        [Min(0.1f)] public float HitImpactLifetime = 1.0f;

        [Header("Combat Audio (Layered Swing + Fire Blaze + Hit Impact SFX)")]
        public AudioClip SwingSfx;
        [Range(0.0f, 1.5f)] public float SwingSfxVolume = 0.95f;
        [Range(0.5f, 1.5f)] public float SwingSfxPitch = 1.0f;
        public AudioClip FireLayerSfx;
        [Range(0.0f, 1.5f)] public float FireLayerVolume = 0.90f;
        [Range(0.5f, 1.5f)] public float FireLayerPitch = 1.0f;
        public AudioClip ImpactSfx;
        [Range(0.0f, 1.5f)] public float ImpactSfxVolume = 1.0f;

        public float EffectiveDuration => ClipDuration / Mathf.Max(0.1f, PlaybackSpeed);

        public CombatMoveSpec ToMoveSpec()
        {
            return new CombatMoveSpec(
                EffectiveDuration,
                ComboBufferStart,
                ComboBranchTime,
                MoveCancelTime,
                HitboxStart,
                HitboxEnd,
                ForwardLungeDistance,
                LungeStart,
                LungeEnd,
                VfxTriggerTime,
                UseBladeTrail,
                TrailStart,
                TrailEnd);
        }
    }
}
