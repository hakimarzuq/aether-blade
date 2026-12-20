using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AetherBlade.UI
{
    /// <summary>
    /// Drives AetherBlade's Hollow Knight-inspired live 3D Main Menu:
    /// START GAME (Sandbox), ANIMATION GALLERY (Noir Studio), OPTIONS (Volume/Fullscreen/Controls),
    /// and platform-aware QUIT GAME (switches cleanly to FULLSCREEN toggle in WebGL builds).
    /// </summary>
    public sealed class MainMenuController : MonoBehaviour
    {
        private const string MasterVolumeKey = "AetherBlade_MasterVolume";

        [Header("Scene Names")]
        [SerializeField] private string m_SandboxSceneName = "Aeron_MovementSandbox";

        [Header("Navigation & Panels")]
        [SerializeField] private SceneTransitionFader m_Fader;
        [SerializeField] private GameObject m_MainButtonGroup;
        [SerializeField] private GameObject m_OptionsPanel;
        [SerializeField] private Button m_StartButton;
        [SerializeField] private Button m_OptionsButton;
        [SerializeField] private Button m_QuitOrFullscreenButton;
        [SerializeField] private Text m_QuitOrFullscreenLabel;
        [SerializeField] private Button m_OptionsBackButton;

        [Header("Options Controls")]
        [SerializeField] private Slider m_MasterVolumeSlider;
        [SerializeField] private Text m_MasterVolumeValueText;
        [SerializeField] private Button m_FullscreenToggleButton;
        [SerializeField] private Text m_FullscreenStatusText;

        [Header("Atmospheric Drift (Optional)")]
        [SerializeField] private RectTransform[] m_GodRayBeams;
        [SerializeField] private CanvasGroup m_TitleGlowGroup;

        private bool _optionsOpen;
        private Vector2[] _beamRestPositions;

        private void Awake()
        {
            Time.timeScale = 1.0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            float savedVolume = PlayerPrefs.GetFloat(MasterVolumeKey, 1.0f);
            AudioListener.volume = Mathf.Clamp01(savedVolume);

            if (m_GodRayBeams != null && m_GodRayBeams.Length > 0)
            {
                _beamRestPositions = new Vector2[m_GodRayBeams.Length];
                for (int i = 0; i < m_GodRayBeams.Length; i++)
                {
                    if (m_GodRayBeams[i] != null)
                    {
                        _beamRestPositions[i] = m_GodRayBeams[i].anchoredPosition;
                    }
                }
            }
        }

        private void OnEnable()
        {
            if (m_StartButton != null) m_StartButton.onClick.AddListener(OnStartGameClicked);
            if (m_OptionsButton != null) m_OptionsButton.onClick.AddListener(OnOpenOptionsClicked);
            if (m_QuitOrFullscreenButton != null) m_QuitOrFullscreenButton.onClick.AddListener(OnQuitOrFullscreenClicked);
            if (m_OptionsBackButton != null) m_OptionsBackButton.onClick.AddListener(OnCloseOptionsClicked);
            if (m_FullscreenToggleButton != null) m_FullscreenToggleButton.onClick.AddListener(OnToggleFullscreenClicked);

            if (m_MasterVolumeSlider != null)
            {
                m_MasterVolumeSlider.SetValueWithoutNotify(AudioListener.volume);
                m_MasterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            }

            ConfigurePlatformQuitButton();
            RefreshOptionsUi();
            SetOptionsVisible(false);
        }

        private void OnDisable()
        {
            if (m_StartButton != null) m_StartButton.onClick.RemoveListener(OnStartGameClicked);
            if (m_OptionsButton != null) m_OptionsButton.onClick.RemoveListener(OnOpenOptionsClicked);
            if (m_QuitOrFullscreenButton != null) m_QuitOrFullscreenButton.onClick.RemoveListener(OnQuitOrFullscreenClicked);
            if (m_OptionsBackButton != null) m_OptionsBackButton.onClick.RemoveListener(OnCloseOptionsClicked);
            if (m_FullscreenToggleButton != null) m_FullscreenToggleButton.onClick.RemoveListener(OnToggleFullscreenClicked);
            if (m_MasterVolumeSlider != null) m_MasterVolumeSlider.onValueChanged.RemoveListener(OnMasterVolumeChanged);
        }

        private void Update()
        {
            float t = Time.unscaledTime;

            // Gentle atmospheric godray breathing drift (Hollow Knight menu mood)
            if (m_GodRayBeams != null && _beamRestPositions != null)
            {
                for (int i = 0; i < m_GodRayBeams.Length; i++)
                {
                    if (m_GodRayBeams[i] == null) continue;
                    float sway = Mathf.Sin(t * (0.28f + i * 0.09f) + i * 1.7f) * 14.0f;
                    m_GodRayBeams[i].anchoredPosition = _beamRestPositions[i] + new Vector2(sway, 0.0f);
                }
            }

            if (m_TitleGlowGroup != null)
            {
                m_TitleGlowGroup.alpha = 0.90f + 0.10f * Mathf.Sin(t * 1.15f);
            }

            Keyboard kb = Keyboard.current;
            if (_optionsOpen && kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                SetOptionsVisible(false);
            }
        }

        private void OnStartGameClicked()
        {
            LoadSceneSmooth(m_SandboxSceneName);
        }

        private void OnOpenOptionsClicked()
        {
            RefreshOptionsUi();
            SetOptionsVisible(true);
        }

        private void OnCloseOptionsClicked()
        {
            SetOptionsVisible(false);
        }

        private void OnMasterVolumeChanged(float value)
        {
            float clamped = Mathf.Clamp01(value);
            AudioListener.volume = clamped;
            PlayerPrefs.SetFloat(MasterVolumeKey, clamped);
            RefreshVolumeText(clamped);
        }

        private void OnToggleFullscreenClicked()
        {
            Screen.fullScreen = !Screen.fullScreen;
            RefreshFullscreenText(!Screen.fullScreen);
        }

        private void OnQuitOrFullscreenClicked()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Screen.fullScreen = !Screen.fullScreen;
            ConfigurePlatformQuitButton();
#elif UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ConfigurePlatformQuitButton()
        {
            if (m_QuitOrFullscreenLabel == null) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            m_QuitOrFullscreenLabel.text = Screen.fullScreen ? "EXIT FULLSCREEN" : "FULLSCREEN";
#else
            m_QuitOrFullscreenLabel.text = "QUIT GAME";
#endif
        }

        private void SetOptionsVisible(bool visible)
        {
            _optionsOpen = visible;
            if (m_OptionsPanel != null) m_OptionsPanel.SetActive(visible);
            if (m_MainButtonGroup != null) m_MainButtonGroup.SetActive(!visible);
        }

        private void RefreshOptionsUi()
        {
            RefreshVolumeText(AudioListener.volume);
            RefreshFullscreenText(Screen.fullScreen);
        }

        private void RefreshVolumeText(float volume)
        {
            if (m_MasterVolumeValueText != null)
            {
                m_MasterVolumeValueText.text = $"{Mathf.RoundToInt(volume * 100.0f)}%";
            }
        }

        private void RefreshFullscreenText(bool isFullscreen)
        {
            if (m_FullscreenStatusText != null)
            {
                m_FullscreenStatusText.text = isFullscreen ? "FULLSCREEN : ON" : "FULLSCREEN : OFF";
            }
        }

        private void LoadSceneSmooth(string sceneName)
        {
            if (m_Fader != null)
            {
                m_Fader.TransitionToScene(sceneName);
            }
            else
            {
                Time.timeScale = 1.0f;
                UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
            }
        }
    }
}
