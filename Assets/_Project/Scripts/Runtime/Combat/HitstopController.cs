using UnityEngine;

namespace AetherBlade.Combat
{
    /// <summary>
    /// Single-source-of-truth manager for global <see cref="Time.timeScale"/> combat hitstop.
    /// Uses real-time unscaled delta tracking and guarantees safe time-scale restoration.
    /// </summary>
    public sealed class HitstopController
    {
        public const float DefaultHitstopTimeScale = 0.035f;

        private float _remainingSeconds;
        private bool _ownsTimeScale;

        /// <summary>True while global hitstop freeze is currently active.</summary>
        public bool IsActive => _remainingSeconds > 0.0f;

        /// <summary>Remaining real-time seconds before time scale is restored.</summary>
        public float RemainingSeconds => _remainingSeconds;

        /// <summary>
        /// Triggers or extends a global micro-hitstop freeze for <paramref name="realDurationSeconds"/>.
        /// </summary>
        public void Trigger(float realDurationSeconds, float timeScale = DefaultHitstopTimeScale)
        {
            if (realDurationSeconds <= 0.001f)
            {
                return;
            }

            _remainingSeconds = Mathf.Max(_remainingSeconds, realDurationSeconds);
            _ownsTimeScale = true;
            Time.timeScale = Mathf.Clamp(timeScale, 0.005f, 1.0f);
        }

        /// <summary>
        /// Advances hitstop using unscaled real time. Returns true while hitstop remains active
        /// (caller should pause scaled combat stepping), and restores <see cref="Time.timeScale"/> when complete.
        /// </summary>
        public bool Tick(float unscaledDeltaTime, out bool endedThisFrame)
        {
            endedThisFrame = false;
            if (_remainingSeconds <= 0.0f)
            {
                return false;
            }

            _remainingSeconds -= Mathf.Max(0.0f, unscaledDeltaTime);
            if (_remainingSeconds <= 0.0f)
            {
                _remainingSeconds = 0.0f;
                ForceRestore();
                endedThisFrame = true;
                return false;
            }

            return true;
        }

        /// <summary>
        /// Immediately cancels any active hitstop and restores <see cref="Time.timeScale"/> to 1.0 if owned.
        /// Safe to call from <c>OnEnable</c>, <c>OnDisable</c>, <c>OnDestroy</c>, or attack cancellation.
        /// </summary>
        public void ForceRestore()
        {
            _remainingSeconds = 0.0f;
            if (_ownsTimeScale)
            {
                _ownsTimeScale = false;
                Time.timeScale = 1.0f;
            }
        }
    }
}
