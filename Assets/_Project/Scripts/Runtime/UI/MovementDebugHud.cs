using AetherBlade.Aeron;
using AetherBlade.Camera;
using AetherBlade.Combat;
using AetherBlade.Movement;
using UnityEngine;
using UnityEngine.UI;

namespace AetherBlade.UI
{
    /// <summary>
    /// Minimal sandbox HUD displaying active locomotion mode, Elden Ring lock-on status,
    /// 3-hit combo phase/hits, and controls on a throttled interval to avoid per-frame allocations.
    /// </summary>
    public sealed class MovementDebugHud : MonoBehaviour
    {
        [SerializeField] private AeronMovementController m_Controller;
        [SerializeField] private AeronCombatController m_CombatController;
        [SerializeField] private AeronFollowCamera m_FollowCamera;
        [SerializeField] private Animator m_Animator;
        [SerializeField] private AeronSwordGroundSparkController m_SparkController;
        [SerializeField] private Text m_StatusText;
        [SerializeField] private float m_UpdateInterval = 0.06f;

        private float _timer;

        public void Configure(
            AeronMovementController controller,
            Animator animator,
            AeronSwordGroundSparkController sparkController,
            Text statusText,
            AeronCombatController combatController = null,
            AeronFollowCamera followCamera = null)
        {
            m_Controller = controller;
            m_Animator = animator;
            m_SparkController = sparkController;
            m_StatusText = statusText;
            m_CombatController = combatController;
            m_FollowCamera = followCamera;
        }

        private void Update()
        {
            if (m_StatusText == null || m_Controller == null) return;

            _timer += Time.unscaledDeltaTime;
            if (_timer < m_UpdateInterval) return;
            _timer = 0.0f;

            string lockLabel = m_FollowCamera != null && m_FollowCamera.IsLockedOn
                ? $"LOCKED: {m_FollowCamera.LockedTargetName}"
                : (m_FollowCamera != null && m_FollowCamera.IsCursorLocked ? "Free Look" : "Cursor Free [Click Viewport]");

            string combatLabel = "Ready";
            if (m_CombatController != null && m_CombatController.IsAttacking)
            {
                AttackMoveSO mv = m_CombatController.CurrentMove;
                string moveName = mv != null ? mv.MoveId : "Attack";
                string buf = m_CombatController.HasBufferedNext ? " +QUEUED" : "";
                combatLabel = $"{moveName} [{m_CombatController.CurrentPhase} {m_CombatController.NormalizedTime * 100.0f:0}%{buf}]";
            }

            string hitLabel = m_CombatController != null && m_CombatController.TotalHitsLanded > 0
                ? $"  |  Hits: {m_CombatController.TotalHitsLanded} ({m_CombatController.LastHitSummary})"
                : "";

            string stateLabel = ResolveStateName();
            string sparkLabel = m_SparkController != null && m_SparkController.IsScraping ? "  |  SPARKS" : "";

            m_StatusText.text =
                $"AERON COMBAT & HOVER SANDBOX  |  Cam: {lockLabel}\n" +
                $"Speed: {m_Controller.CurrentSpeed:0.00} m/s (T{m_Controller.CurrentSpeedTier:0.0})  |  Anim: {stateLabel}  |  Combat: {combatLabel}{hitLabel}{sparkLabel}\n" +
                "WASD: Hover  |  Shift: Sprint  |  LMB: 3-Hit Combo (Auto-Lock)  |  MMB / Q: Toggle Lock  |  Mouse: Look  |  Esc/Tab: Cursor";
        }

        private string ResolveStateName()
        {
            if (m_Animator == null) return "-";
            AnimatorStateInfo st = m_Animator.GetCurrentAnimatorStateInfo(0);
            if (st.IsName("Attack_Slash_01")) return "Attack_Slash_01";
            if (st.IsName("Attack_Slash_02")) return "Attack_Slash_02";
            if (st.IsName("Attack_Slash_03_Finisher")) return "Attack_Slash_03_Finisher";
            if (st.IsName("Idle_Hover")) return "Idle_Hover";
            if (st.IsName("Locomotion_Flight")) return "Locomotion_Flight";
            if (st.IsName("SprintToBrake")) return "SprintToBrake";
            return "Transition";
        }
    }
}
