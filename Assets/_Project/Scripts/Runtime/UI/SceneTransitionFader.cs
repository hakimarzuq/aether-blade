using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AetherBlade.UI
{
    /// <summary>
    /// Smooth unscaled-time fade-to-black overlay for scene transitions (Main Menu &lt;-&gt; Sandbox &lt;-&gt; AnimPreview).
    /// Always resets <see cref="Time.timeScale"/> to 1.0 before loading the destination scene.
    /// </summary>
    public sealed class SceneTransitionFader : MonoBehaviour
    {
        [SerializeField] private CanvasGroup m_FadeOverlay;
        [SerializeField, Min(0.05f)] private float m_FadeInDuration = 0.45f;
        [SerializeField, Min(0.05f)] private float m_FadeOutDuration = 0.35f;

        private bool _isTransitioning;

        public bool IsTransitioning => _isTransitioning;

        private void Awake()
        {
            if (m_FadeOverlay != null)
            {
                m_FadeOverlay.alpha = 1.0f;
                m_FadeOverlay.blocksRaycasts = true;
                m_FadeOverlay.interactable = false;
            }
        }

        private void Start()
        {
            if (m_FadeOverlay != null)
            {
                StartCoroutine(FadeRoutine(1.0f, 0.0f, m_FadeInDuration, disableBlocksAtEnd: true));
            }
        }

        /// <summary>
        /// Fades the screen smoothly to black and loads <paramref name="sceneName"/>.
        /// </summary>
        public void TransitionToScene(string sceneName)
        {
            if (_isTransitioning || string.IsNullOrEmpty(sceneName))
            {
                return;
            }

            StartCoroutine(LoadSceneWithFadeRoutine(sceneName));
        }

        private IEnumerator LoadSceneWithFadeRoutine(string sceneName)
        {
            _isTransitioning = true;
            if (m_FadeOverlay != null)
            {
                m_FadeOverlay.blocksRaycasts = true;
                yield return FadeRoutine(m_FadeOverlay.alpha, 1.0f, m_FadeOutDuration, disableBlocksAtEnd: false);
            }

            Time.timeScale = 1.0f;
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        }

        private IEnumerator FadeRoutine(float from, float to, float duration, bool disableBlocksAtEnd)
        {
            float elapsed = 0.0f;
            float dur = Mathf.Max(0.05f, duration);
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float smooth = t * t * (3.0f - 2.0f * t);
                if (m_FadeOverlay != null)
                {
                    m_FadeOverlay.alpha = Mathf.Lerp(from, to, smooth);
                }
                yield return null;
            }

            if (m_FadeOverlay != null)
            {
                m_FadeOverlay.alpha = to;
                if (disableBlocksAtEnd)
                {
                    m_FadeOverlay.blocksRaycasts = false;
                }
            }
        }
    }
}
