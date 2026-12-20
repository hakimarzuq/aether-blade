using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AetherBlade.UI
{
    /// <summary>
    /// Hollow Knight-style menu item presenter: animates luminous flanking filigree flourishes
    /// and crisp text brightening on mouse hover or keyboard/gamepad selection using unscaled time.
    /// </summary>
    public sealed class HollowMenuItemEffect : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        ISelectHandler,
        IDeselectHandler,
        IPointerClickHandler,
        ISubmitHandler
    {
        [SerializeField] private Text m_Label;
        [SerializeField] private RectTransform m_LeftFlourish;
        [SerializeField] private RectTransform m_RightFlourish;
        [SerializeField] private CanvasGroup m_LeftGroup;
        [SerializeField] private CanvasGroup m_RightGroup;
        [SerializeField] private Color m_IdleColor = new Color(0.70f, 0.74f, 0.80f, 0.92f);
        [SerializeField] private Color m_HighlightColor = new Color(1.0f, 1.0f, 1.0f, 1.0f);
        [SerializeField] private float m_FlourishSlideOffset = 14.0f;
        [SerializeField] private float m_AnimSpeed = 14.0f;

        [Header("UI Audio")]
        [SerializeField] private AudioSource m_UiAudioSource;
        [SerializeField] private AudioClip m_HoverSfx;
        [SerializeField] private AudioClip m_ConfirmSfx;

        private bool _isHighlighted;
        private float _blend;
        private Vector2 _leftRestPos;
        private Vector2 _rightRestPos;
        private bool _restCached;

        private void Awake()
        {
            CacheRestPositions();
            ApplyVisuals(0.0f);
        }

        private void OnEnable()
        {
            CacheRestPositions();
            _isHighlighted = false;
            _blend = 0.0f;
            ApplyVisuals(0.0f);
        }

        private void Update()
        {
            float target = _isHighlighted ? 1.0f : 0.0f;
            if (Mathf.Abs(_blend - target) > 0.001f)
            {
                float step = 1.0f - Mathf.Exp(-m_AnimSpeed * Time.unscaledDeltaTime);
                _blend = Mathf.Lerp(_blend, target, step);
                if (Mathf.Abs(_blend - target) <= 0.005f) _blend = target;
                ApplyVisuals(_blend);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            SetHighlighted(true, playHoverSound: true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetHighlighted(false, playHoverSound: false);
        }

        public void OnSelect(BaseEventData eventData)
        {
            SetHighlighted(true, playHoverSound: true);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            SetHighlighted(false, playHoverSound: false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            PlayUiClip(m_ConfirmSfx, 0.72f);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            PlayUiClip(m_ConfirmSfx, 0.72f);
        }

        private void SetHighlighted(bool highlighted, bool playHoverSound)
        {
            if (highlighted && !_isHighlighted && playHoverSound)
            {
                PlayUiClip(m_HoverSfx, 0.55f);
            }
            _isHighlighted = highlighted;
        }

        private void CacheRestPositions()
        {
            if (_restCached) return;
            if (m_LeftFlourish != null) _leftRestPos = m_LeftFlourish.anchoredPosition;
            if (m_RightFlourish != null) _rightRestPos = m_RightFlourish.anchoredPosition;
            _restCached = true;
        }

        private void ApplyVisuals(float t)
        {
            float ease = t * t * (3.0f - 2.0f * t);

            if (m_Label != null)
            {
                m_Label.color = Color.Lerp(m_IdleColor, m_HighlightColor, ease);
            }

            float scale = Mathf.Lerp(0.75f, 1.0f, ease);
            float slide = Mathf.Lerp(m_FlourishSlideOffset, 0.0f, ease);

            if (m_LeftFlourish != null)
            {
                m_LeftFlourish.anchoredPosition = _leftRestPos + new Vector2(-slide, 0.0f);
                m_LeftFlourish.localScale = new Vector3(scale, scale, 1.0f);
            }
            if (m_RightFlourish != null)
            {
                m_RightFlourish.anchoredPosition = _rightRestPos + new Vector2(slide, 0.0f);
                m_RightFlourish.localScale = new Vector3(scale, scale, 1.0f);
            }
            if (m_LeftGroup != null) m_LeftGroup.alpha = ease;
            if (m_RightGroup != null) m_RightGroup.alpha = ease;
        }

        private void PlayUiClip(AudioClip clip, float volume)
        {
            if (clip == null) return;
            if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            if (m_UiAudioSource != null)
            {
                m_UiAudioSource.pitch = 1.0f + Random.Range(-0.025f, 0.025f);
                m_UiAudioSource.PlayOneShot(clip, volume);
            }
        }
    }
}
