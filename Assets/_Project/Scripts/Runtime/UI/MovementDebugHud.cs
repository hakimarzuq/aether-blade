using AetherBlade.Aeron;
using AetherBlade.Movement;
using UnityEngine;
using UnityEngine.UI;

namespace AetherBlade.UI
{
    /// <summary>
    /// Minimal sandbox HUD displaying active locomotion mode (Grounded Walk vs Hover Sprint),
    /// speed, tier, and controls on a throttled interval to avoid per-frame string allocations.
    /// </summary>
    public sealed class MovementDebugHud : MonoBehaviour
    {
        [SerializeField] private AeronMovementController m_Controller;
        [SerializeField] private Animator m_Animator;
        [SerializeField] private AeronSwordGroundSparkController m_SparkController;
        [SerializeField] private Text m_StatusText;
        [SerializeField] private float m_UpdateInterval = 0.08f;

        private float _timer;

        public void Configure(
            AeronMovementController controller,
            Animator animator,
            AeronSwordGroundSparkController sparkController,
            Text statusText)
        {
            m_Controller = controller;
            m_Animator = animator;
            m_SparkController = sparkController;
            m_StatusText = statusText;
        }

        private void Update()
        {
            if (m_StatusText == null || m_Controller == null) return;

            _timer += Time.unscaledDeltaTime;
            if (_timer < m_UpdateInterval) return;
            _timer = 0.0f;

            string modeLabel = m_Controller.UseHoverGlideMode
                ? "Angelic-Demon Low-Hover (Always Hover)"
                : "Walk -> Flight Sprint [Alt: Hover]";

            string controlsLabel = m_Controller.UseHoverGlideMode
                ? "WASD: Hover Glide  |  Shift: Hover Sprint  |  RMB / Tab: Orbit  |  Scroll: Zoom  |  R: Reset Cam"
                : "WASD: Walk  |  Shift: Hover Sprint  |  Alt: Toggle Hover  |  RMB / Tab: Orbit  |  Scroll: Zoom  |  R: Reset Cam";

            string stateLabel = ResolveStateName();
            string sparkLabel = m_SparkController != null && m_SparkController.IsScraping ? "  |  SPARKS" : "";

            m_StatusText.text =
                $"AERON MOVEMENT SANDBOX  |  {modeLabel}\n" +
                $"Speed: {m_Controller.CurrentSpeed:0.00} m/s  |  Tier: {m_Controller.CurrentSpeedTier:0.00} / 4.00  |  Anim: {stateLabel}{sparkLabel}\n" +
                controlsLabel;
        }

        private string ResolveStateName()
        {
            if (m_Animator == null) return "-";
            AnimatorStateInfo st = m_Animator.GetCurrentAnimatorStateInfo(0);
            if (st.IsName("Idle_Rest")) return "Idle_Rest (Breathing)";
            if (st.IsName("Idle_Hover")) return "Idle_Hover";
            if (st.IsName("Walk_Grounded")) return "Walk_Grounded";
            if (st.IsName("Locomotion_Flight")) return "Locomotion_Flight (S0..S4)";
            if (st.IsName("SprintToBrake")) return "SprintToBrake";
            return "Transition";
        }
    }
}
