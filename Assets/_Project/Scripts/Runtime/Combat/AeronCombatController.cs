using System;
using System.Collections.Generic;
using AetherBlade.Aeron;
using AetherBlade.Camera;
using AetherBlade.Movement;
using UnityEngine;

namespace AetherBlade.Combat
{
    /// <summary>
    /// Drives Aeron's 3-hit light combo, directional attack aiming (lock-on or WASD/camera-relative),
    /// sword capsule hitbox sweeps, micro-hitstop, and decoupled C# VFX events.
    /// Zero per-frame heap allocations.
    /// </summary>
    [RequireComponent(typeof(MovementInputReader))]
    public sealed class AeronCombatController : MonoBehaviour
    {
        [Header("Combo Configuration")]
        [SerializeField] private AttackMoveSO[] m_LightComboChain;
        [SerializeField] private float m_SwordHitRadius = 0.30f;
        [SerializeField] private float m_SwordTipExtend = 0.18f;
        [SerializeField] private LayerMask m_HitMask = ~0;
        [SerializeField] private float m_ReturnCrossfade = 0.16f;

        [Header("Auto-Lock & Anti-Overshoot Magnetism")]
        [SerializeField] private bool m_AutoLockOnAttack = true;
        [SerializeField] private bool m_AutoEngageCameraLockOn = false;
        [SerializeField] private float m_AutoLockRange = 6.5f;
        [SerializeField] private float m_IdealStrikeDistance = 1.25f;

        [Header("References")]
        [SerializeField] private Animator m_Animator;
        [SerializeField] private MovementInputReader m_InputReader;
        [SerializeField] private AeronFollowCamera m_FollowCamera;
        [SerializeField] private Transform m_WeaponSocket;
        [SerializeField] private Transform m_SwordTipSocket;

        public event Action<AttackMoveSO> OnAttackStarted;
        public event Action<AttackMoveSO> OnSlashVfxTriggered;
        public event Action<bool> OnTrailActiveChanged;
        public event Action<bool> OnHitboxActiveChanged;
        public event Action<AttackMoveSO, DamageInfo> OnHitConfirmed;
        public event Action OnAttackEnded;

        private readonly CombatComboSolver _solver = new CombatComboSolver();
        private readonly Collider[] _overlapBuffer = new Collider[16];
        private readonly HashSet<IDamageable> _hitTargetsThisSwing = new HashSet<IDamageable>();

        private Transform _selfTransform;
        private int[] _stateHashes = Array.Empty<int>();
        private CombatStepOutput _lastOutput;
        private Vector3 _attackFacingXZ = Vector3.forward;
        private Vector3 _clampedCombatVelocity = Vector3.zero;
        private IDamageable _activeCombatTarget;
        private bool _prevHitboxActive;
        private bool _prevTrailActive;
        private float _hitstopTimer;
        private bool _globalHitstopActive;
        private float _activePlaybackSpeed = 1.0f;
        private Vector3 _prevSwordTipPos;
        private bool _hasPrevSwordTip;
        private Vector3 _liveSlashTangent = Vector3.right;

        private static readonly int s_IdleHoverHash = Animator.StringToHash("Idle_Hover");
        private static readonly int s_LocomotionFlightHash = Animator.StringToHash("Locomotion_Flight");

        public bool IsAttacking => _lastOutput.IsAttacking;
        public CombatPhase CurrentPhase => _lastOutput.Phase;
        public float NormalizedTime => _lastOutput.NormalizedTime;
        public bool HasBufferedNext => _lastOutput.HasBufferedNextAttack;
        public Vector3 AttackFacingXZ => _attackFacingXZ;
        public Vector3 CombatHorizontalVelocity => _lastOutput.IsAttacking ? _clampedCombatVelocity : Vector3.zero;
        public IDamageable ActiveCombatTarget => _activeCombatTarget;
        public AttackMoveSO CurrentMove =>
            _lastOutput.IsAttacking && m_LightComboChain != null &&
            _lastOutput.ActiveMoveIndex >= 0 && _lastOutput.ActiveMoveIndex < m_LightComboChain.Length
                ? m_LightComboChain[_lastOutput.ActiveMoveIndex]
                : null;
        public string LastHitSummary { get; private set; } = "-";
        public int TotalHitsLanded { get; private set; }

        public void ConfigureReferences(
            AttackMoveSO[] comboChain,
            Animator animator,
            MovementInputReader inputReader,
            AeronFollowCamera followCamera,
            Transform weaponSocket,
            Transform swordTipSocket)
        {
            m_LightComboChain = comboChain;
            m_Animator = animator;
            m_InputReader = inputReader;
            m_FollowCamera = followCamera;
            m_WeaponSocket = weaponSocket;
            m_SwordTipSocket = swordTipSocket;
            RebuildSolverChain();
        }

        private void Awake()
        {
            _selfTransform = transform;
            if (m_InputReader == null) m_InputReader = GetComponent<MovementInputReader>();
            if (m_Animator == null) m_Animator = GetComponentInChildren<Animator>(true);
            if (m_FollowCamera == null && UnityEngine.Camera.main != null)
            {
                m_FollowCamera = UnityEngine.Camera.main.GetComponent<AeronFollowCamera>();
            }
            ResolveSwordSocketsIfNeeded();
            RebuildSolverChain();
        }

        private void OnEnable()
        {
            _solver.Reset();
            _lastOutput = default;
            _hitstopTimer = 0.0f;
            _prevHitboxActive = false;
            _prevTrailActive = false;
            _clampedCombatVelocity = Vector3.zero;
            _activeCombatTarget = null;
            _hitTargetsThisSwing.Clear();
            if (m_Animator != null) m_Animator.speed = 1.0f;
        }

        private void OnDisable()
        {
            RestoreGlobalTimeScale();
            if (m_Animator != null) m_Animator.speed = 1.0f;
            EmitWindowChanges(false, false);
        }

        private void OnDestroy()
        {
            RestoreGlobalTimeScale();
        }

        private void Update()
        {
            if (m_LightComboChain == null || m_LightComboChain.Length == 0) return;

            bool allowCombatInput = m_FollowCamera == null || m_FollowCamera.IsCombatInputAllowed;
            bool attackPressed = allowCombatInput && m_InputReader != null && m_InputReader.AttackPressedThisFrame;
            Vector2 moveInput = m_InputReader != null ? m_InputReader.MoveInput : Vector2.zero;
            bool hasMove = moveInput.sqrMagnitude > 0.04f;
            bool sprintHeld = m_InputReader != null && m_InputReader.SprintHeld;

            // True AAA Global Micro-Hitstop: freezes world, blade, slash VFX & sparks in real-time (unscaledDeltaTime),
            // while still reading buffered LMB inputs seamlessly!
            float dt = Time.deltaTime;
            float phaseMult = ResolvePhaseSpeedMultiplier(CurrentMove, _lastOutput.Phase);
            if (_hitstopTimer > 0.0f)
            {
                _hitstopTimer -= Time.unscaledDeltaTime;
                if (_hitstopTimer <= 0.0f)
                {
                    _hitstopTimer = 0.0f;
                    RestoreGlobalTimeScale();
                    if (m_Animator != null && _lastOutput.IsAttacking)
                    {
                        m_Animator.speed = _activePlaybackSpeed * phaseMult;
                    }
                }
                else
                {
                    dt = 0.0f;
                }
            }
            else if (_lastOutput.IsAttacking && m_Animator != null)
            {
                m_Animator.speed = _activePlaybackSpeed * phaseMult;
                dt *= phaseMult;
            }

            UpdateSwordTipTangent();

            var stepInput = new CombatStepInput
            {
                AttackPressed = attackPressed,
                HasMoveInput = hasMove,
                SprintHeld = sprintHeld,
            };

            _lastOutput = _solver.Step(in stepInput, dt);

            if (_lastOutput.StartedMoveThisStep)
            {
                HandleMoveStarted(_lastOutput.ActiveMoveIndex, moveInput);
            }

            UpdateAttackTrackingAndMagnetism(dt);

            if (_lastOutput.TriggerSlashVfxThisStep)
            {
                AttackMoveSO activeMove = CurrentMove;
                if (activeMove != null)
                {
                    OnSlashVfxTriggered?.Invoke(activeMove);
                }
            }

            EmitWindowChanges(_lastOutput.IsHitboxActive, _lastOutput.IsTrailActive);

            if (_lastOutput.IsHitboxActive && _hitstopTimer <= 0.0f)
            {
                EvaluateSwordHitbox(CurrentMove);
            }

            if (_lastOutput.EndedAttackThisStep)
            {
                HandleAttackEnded(hasMove);
            }
        }

        private void HandleMoveStarted(int moveIndex, Vector2 moveInput)
        {
            if (m_LightComboChain == null || moveIndex < 0 || moveIndex >= m_LightComboChain.Length) return;

            AttackMoveSO move = m_LightComboChain[moveIndex];
            _hitTargetsThisSwing.Clear();
            _hitstopTimer = 0.0f;
            _activePlaybackSpeed = Mathf.Max(0.1f, move.PlaybackSpeed);
            AcquireAutoLockTarget();
            _attackFacingXZ = ResolveAttackFacing(moveInput);

            if (m_Animator != null)
            {
                m_Animator.speed = _activePlaybackSpeed;
                int hash = moveIndex < _stateHashes.Length
                    ? _stateHashes[moveIndex]
                    : Animator.StringToHash(move.AnimatorStateName);
                m_Animator.CrossFadeInFixedTime(hash, move.CrossfadeDuration, 0, 0.0f);
            }

            if (m_FollowCamera != null && Mathf.Abs(move.CameraFovPunch) > 0.01f)
            {
                m_FollowCamera.TriggerFovPunch(move.CameraFovPunch);
            }

            OnAttackStarted?.Invoke(move);
        }

        private void HandleAttackEnded(bool hasMoveInput)
        {
            _hitstopTimer = 0.0f;
            RestoreGlobalTimeScale();
            _activePlaybackSpeed = 1.0f;
            _clampedCombatVelocity = Vector3.zero;
            _activeCombatTarget = null;
            _hitTargetsThisSwing.Clear();
            EmitWindowChanges(false, false);

            if (m_Animator != null)
            {
                m_Animator.speed = 1.0f;
                int targetHash = hasMoveInput ? s_LocomotionFlightHash : s_IdleHoverHash;
                m_Animator.CrossFadeInFixedTime(targetHash, m_ReturnCrossfade, 0);
            }

            OnAttackEnded?.Invoke();
        }

        private void EmitWindowChanges(bool hitboxActive, bool trailActive)
        {
            if (hitboxActive != _prevHitboxActive)
            {
                _prevHitboxActive = hitboxActive;
                OnHitboxActiveChanged?.Invoke(hitboxActive);
            }
            if (trailActive != _prevTrailActive)
            {
                _prevTrailActive = trailActive;
                OnTrailActiveChanged?.Invoke(trailActive);
            }
        }

        private void EvaluateSwordHitbox(AttackMoveSO move)
        {
            if (move == null) return;

            Vector3 p0;
            Vector3 p1;
            if (m_WeaponSocket != null && m_SwordTipSocket != null)
            {
                p0 = m_WeaponSocket.position;
                Vector3 dir = m_SwordTipSocket.position - p0;
                p1 = dir.sqrMagnitude > 1e-5f
                    ? m_SwordTipSocket.position + dir.normalized * m_SwordTipExtend
                    : p0 + _attackFacingXZ * 1.1f;
            }
            else
            {
                p0 = _selfTransform.position + Vector3.up * 0.85f + _attackFacingXZ * 0.25f;
                p1 = p0 + _attackFacingXZ * 1.25f;
            }

            int hitCount = Physics.OverlapCapsuleNonAlloc(
                p0, p1, m_SwordHitRadius, _overlapBuffer, m_HitMask, QueryTriggerInteraction.Collide);

            bool landedAny = false;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null) continue;
                if (col.transform == _selfTransform || col.transform.IsChildOf(_selfTransform)) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || !target.CanTakeDamage || _hitTargetsThisSwing.Contains(target))
                {
                    continue;
                }

                _hitTargetsThisSwing.Add(target);
                Vector3 hitPoint = col.ClosestPoint(p1);
                Vector3 hitNormal = (p0 - hitPoint);
                hitNormal = hitNormal.sqrMagnitude > 1e-5f ? hitNormal.normalized : -_attackFacingXZ;

                var info = new DamageInfo(
                    move.Damage,
                    hitPoint,
                    hitNormal,
                    _attackFacingXZ,
                    move.HitstopDuration,
                    move.MoveId,
                    move.IsFinisher,
                    _liveSlashTangent,
                    move.KnockbackDistance);

                target.ApplyDamage(in info);
                TotalHitsLanded++;
                LastHitSummary = $"{move.MoveId} -> {target.DisplayName} ({move.Damage:0} dmg)";
                landedAny = true;

                OnHitConfirmed?.Invoke(move, info);
            }

            if (landedAny)
            {
                if (move.HitstopDuration > 0.005f)
                {
                    TriggerGlobalHitstop(move.HitstopDuration);
                }
                if (m_FollowCamera != null)
                {
                    if (move.CameraShakeIntensity > 0.001f)
                    {
                        m_FollowCamera.TriggerHitShake(move.CameraShakeIntensity, move.IsFinisher ? 0.24f : 0.14f);
                    }
                    if (move.CameraHitKick > 0.001f)
                    {
                        m_FollowCamera.TriggerHitKick(-_attackFacingXZ * move.CameraHitKick + Vector3.down * (move.CameraHitKick * 0.25f));
                    }
                    m_FollowCamera.TriggerFovPunch(move.IsFinisher ? 3.4f : 1.4f);
                }
            }
        }

        private void TriggerGlobalHitstop(float realDurationSeconds)
        {
            _hitstopTimer = Mathf.Max(_hitstopTimer, realDurationSeconds);
            _globalHitstopActive = true;
            Time.timeScale = 0.035f;
        }

        private void RestoreGlobalTimeScale()
        {
            if (_globalHitstopActive)
            {
                _globalHitstopActive = false;
                Time.timeScale = 1.0f;
            }
        }

        private static float ResolvePhaseSpeedMultiplier(AttackMoveSO move, CombatPhase phase)
        {
            if (move == null) return 1.0f;
            switch (phase)
            {
                case CombatPhase.Windup: return Mathf.Max(0.4f, move.WindupSpeedMult);
                case CombatPhase.Active: return Mathf.Max(0.5f, move.ActiveSpeedMult);
                case CombatPhase.ComboWindow:
                case CombatPhase.Recovery: return Mathf.Max(0.5f, move.RecoverySpeedMult);
                default: return 1.0f;
            }
        }

        private void UpdateSwordTipTangent()
        {
            if (m_SwordTipSocket == null)
            {
                _liveSlashTangent = Vector3.Cross(Vector3.up, _attackFacingXZ).normalized;
                return;
            }
            Vector3 curTip = m_SwordTipSocket.position;
            if (_hasPrevSwordTip)
            {
                Vector3 delta = curTip - _prevSwordTipPos;
                if (delta.sqrMagnitude > 1e-5f)
                {
                    _liveSlashTangent = delta.normalized;
                }
            }
            _prevSwordTipPos = curTip;
            _hasPrevSwordTip = true;
        }

        private Vector3 ResolveAttackFacing(Vector2 moveInput)
        {
            // Priority 1: Active Auto-Lock / Hard-Lock Target
            if (IsValidTarget(_activeCombatTarget))
            {
                Vector3 toTarget = _activeCombatTarget.LockOnPoint.position - _selfTransform.position;
                toTarget.y = 0.0f;
                if (toTarget.sqrMagnitude > 1e-4f)
                {
                    return toTarget.normalized;
                }
            }

            // Priority 2: Camera Lock-On target tracking
            if (m_FollowCamera != null && m_FollowCamera.IsLockedOn)
            {
                Vector3 toTarget = m_FollowCamera.LockedTargetPosition - _selfTransform.position;
                toTarget.y = 0.0f;
                if (toTarget.sqrMagnitude > 1e-4f)
                {
                    return toTarget.normalized;
                }
            }

            Transform camTf = m_FollowCamera != null
                ? m_FollowCamera.transform
                : (UnityEngine.Camera.main != null ? UnityEngine.Camera.main.transform : null);

            if (camTf != null)
            {
                Vector3 fwd = camTf.forward;
                fwd.y = 0.0f;
                fwd = fwd.sqrMagnitude > 1e-5f ? fwd.normalized : _selfTransform.forward;

                Vector3 right = camTf.right;
                right.y = 0.0f;
                right = right.sqrMagnitude > 1e-5f ? right.normalized : _selfTransform.right;

                // Priority 3: Camera-relative WASD direction so player can redirect mid-combo
                if (moveInput.sqrMagnitude > 0.04f)
                {
                    Vector3 aim = fwd * moveInput.y + right * moveInput.x;
                    if (aim.sqrMagnitude > 1e-5f) return aim.normalized;
                }

                // Priority 4: Aim toward camera forward when attacking from idle
                return fwd;
            }

            Vector3 cur = _selfTransform.forward;
            cur.y = 0.0f;
            return cur.sqrMagnitude > 1e-5f ? cur.normalized : Vector3.forward;
        }

        private void AcquireAutoLockTarget()
        {
            if (m_FollowCamera != null && m_FollowCamera.IsLockedOn)
            {
                _activeCombatTarget = m_FollowCamera.LockedTarget;
                return;
            }

            if (!m_AutoLockOnAttack)
            {
                _activeCombatTarget = null;
                return;
            }

            IDamageable best = FindNearestAutoLockTarget();
            _activeCombatTarget = best;

            if (best != null && m_AutoEngageCameraLockOn && m_FollowCamera != null)
            {
                m_FollowCamera.SetLockedTarget(best);
            }
        }

        private IDamageable FindNearestAutoLockTarget()
        {
            IReadOnlyList<IDamageable> candidates = CombatTargetRegistry.ActiveTargets;
            if (candidates == null || candidates.Count == 0) return null;

            Vector3 myPos = _selfTransform.position;
            Vector3 refFwd = m_FollowCamera != null ? m_FollowCamera.transform.forward : _selfTransform.forward;
            refFwd.y = 0.0f;
            refFwd = refFwd.sqrMagnitude > 1e-5f ? refFwd.normalized : Vector3.forward;

            IDamageable best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < candidates.Count; i++)
            {
                IDamageable c = candidates[i];
                if (!IsValidTarget(c)) continue;

                Vector3 delta = c.LockOnPoint.position - myPos;
                delta.y = 0.0f;
                float dist = delta.magnitude;
                if (dist > m_AutoLockRange || dist < 0.05f) continue;

                float dot = Vector3.Dot(refFwd, delta / dist);
                // Mild preference for targets in front of camera, while still catching nearby flanking enemies
                float anglePenalty = (1.0f - dot) * 1.35f;
                float score = dist + anglePenalty;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }

            return best;
        }

        private void UpdateAttackTrackingAndMagnetism(float dt)
        {
            if (!_lastOutput.IsAttacking)
            {
                _clampedCombatVelocity = Vector3.zero;
                return;
            }

            if (m_FollowCamera != null && m_FollowCamera.IsLockedOn)
            {
                _activeCombatTarget = m_FollowCamera.LockedTarget;
            }

            float rawSpeed = _lastOutput.ForwardLungeSpeed;
            if (IsValidTarget(_activeCombatTarget))
            {
                Vector3 toTarget = _activeCombatTarget.LockOnPoint.position - _selfTransform.position;
                toTarget.y = 0.0f;
                float dist = toTarget.magnitude;

                // Continuous facing lock during windup & active swing so slashes never drift off target
                if (dist > 0.05f && (_lastOutput.Phase == CombatPhase.Windup || _lastOutput.Phase == CombatPhase.Active))
                {
                    _attackFacingXZ = toTarget / dist;
                }

                // Distance-clamped lunge: stops cleanly at m_IdealStrikeDistance so Aeron NEVER overshoots the enemy!
                float clampedSpeed = ComputeClampedLungeSpeed(rawSpeed, dist, m_IdealStrikeDistance, dt);
                _clampedCombatVelocity = _attackFacingXZ * clampedSpeed;
                return;
            }

            _clampedCombatVelocity = _attackFacingXZ * rawSpeed;
        }

        /// <summary>
        /// Pure anti-overshoot lunge clamp (unit-tested): halts forward lunge once within idealStrikeDistance
        /// and caps per-frame speed so Aeron closes the gap cleanly without sliding past the enemy.
        /// </summary>
        public static float ComputeClampedLungeSpeed(
            float rawLungeSpeed,
            float distanceToTarget,
            float idealStrikeDistance,
            float dt)
        {
            if (rawLungeSpeed <= 0.0f) return 0.0f;
            float remainingGap = distanceToTarget - Mathf.Max(0.25f, idealStrikeDistance);
            if (remainingGap <= 0.0f) return 0.0f;
            if (dt <= 1e-5f) return rawLungeSpeed;
            return Mathf.Min(rawLungeSpeed, remainingGap / dt);
        }

        private static bool IsValidTarget(IDamageable target)
        {
            return target != null && target.CanTakeDamage && target.LockOnPoint != null;
        }

        private void RebuildSolverChain()
        {
            if (m_LightComboChain == null || m_LightComboChain.Length == 0)
            {
                _solver.SetComboChain(Array.Empty<CombatMoveSpec>());
                _stateHashes = Array.Empty<int>();
                return;
            }

            var specs = new CombatMoveSpec[m_LightComboChain.Length];
            _stateHashes = new int[m_LightComboChain.Length];
            for (int i = 0; i < m_LightComboChain.Length; i++)
            {
                AttackMoveSO so = m_LightComboChain[i];
                if (so != null)
                {
                    specs[i] = so.ToMoveSpec();
                    _stateHashes[i] = Animator.StringToHash(so.AnimatorStateName);
                }
                else
                {
                    specs[i] = new CombatMoveSpec(1.0f, 0.25f, 0.55f, 0.72f, 0.28f, 0.55f, 0.75f, 0.2f, 0.5f, 0.35f, true, 0.25f, 0.55f);
                    _stateHashes[i] = s_IdleHoverHash;
                }
            }
            _solver.SetComboChain(specs);
        }

        private void ResolveSwordSocketsIfNeeded()
        {
            if (m_WeaponSocket == null || m_SwordTipSocket == null)
            {
                AeronSwordGroundSparkController spark = GetComponentInChildren<AeronSwordGroundSparkController>(true);
                if (spark != null)
                {
                    if (m_WeaponSocket == null) m_WeaponSocket = spark.WeaponSocket;
                    if (m_SwordTipSocket == null) m_SwordTipSocket = spark.SwordTipSocket;
                }
            }
            if (m_WeaponSocket == null) m_WeaponSocket = FindDeepChild(_selfTransform, "Hand_R_WeaponSocket");
            if (m_SwordTipSocket == null) m_SwordTipSocket = FindDeepChild(_selfTransform, "SwordTip_Socket");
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
