using AetherBlade.Camera;
using AetherBlade.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace AetherBlade.UI
{
    /// <summary>
    /// Hollow Knight-style Pause Menu overlay with full WebGL Pointer Lock compatibility.
    /// Triggers on ESC or P (and automatically detects browser Pointer Lock unlock in WebGL so a single ESC pauses cleanly).
    /// Safely coordinates pause state with <see cref="AeronFollowCamera"/> and <see cref="AeronCombatController"/>.
    /// </summary>
    public sealed class PauseMenuController : MonoBehaviour
    {
        private const string MasterVolumeKey = "AetherBlade_MasterVolume";

        [Header("Scene & Gameplay References")]
        [SerializeField] private string m_MainMenuSceneName = "Aeron_MainMenu";
        [SerializeField] private AeronFollowCamera m_FollowCamera;
        [SerializeField] private AeronCombatController m_CombatController;
        [SerializeField] private SceneTransitionFader m_Fader;

        [Header("UI Panels & Buttons")]
        [SerializeField] private GameObject m_PauseRoot;
        [SerializeField] private GameObject m_MainPauseButtons;
        [SerializeField] private GameObject m_OptionsPanel;
        [SerializeField] private GameObject m_PauseHintBadge;
        [SerializeField] private Button m_ResumeButton;
        [SerializeField] private Button m_OptionsButton;
        [SerializeField] private Button m_ReturnToMenuButton;
        [SerializeField] private Button m_QuitGameButton;
        [SerializeField] private Button m_OptionsBackButton;

        [Header("Options Controls")]
        [SerializeField] private Slider m_MasterVolumeSlider;
        [SerializeField] private Text m_MasterVolumeValueText;
        [SerializeField] private Button m_FullscreenToggleButton;
        [SerializeField] private Text m_FullscreenStatusText;

        [Header("Audio")]
        [SerializeField] private AudioSource m_UiAudioSource;
        [SerializeField] private AudioClip m_PauseOpenSfx;

        private bool _isPaused;
        private bool _optionsOpen;
        private bool _wasCursorLockedLastFrame;
        private float _resumeGraceTimer;

        public bool IsPaused => _isPaused;

        private void Awake()
        {
            if (m_FollowCamera == null && UnityEngine.Camera.main != null)
            {
                m_FollowCamera = UnityEngine.Camera.main.GetComponent<AeronFollowCamera>();
            }

            if (m_CombatController == null)
            {
                m_CombatController = FindFirstObjectByType<AeronCombatController>();
            }

            float savedVolume = PlayerPrefs.GetFloat(MasterVolumeKey, 1.0f);
            AudioListener.volume = Mathf.Clamp01(savedVolume);

            if (m_PauseRoot != null) m_PauseRoot.SetActive(false);
            if (m_OptionsPanel != null) m_OptionsPanel.SetActive(false);
        }

        private void OnEnable()
        {
            if (m_ResumeButton != null) m_ResumeButton.onClick.AddListener(ResumeGame);
            if (m_OptionsButton != null) m_OptionsButton.onClick.AddListener(OpenOptions);
            if (m_ReturnToMenuButton != null) m_ReturnToMenuButton.onClick.AddListener(ReturnToMainMenu);
            if (m_QuitGameButton != null) m_QuitGameButton.onClick.AddListener(QuitGame);
            if (m_OptionsBackButton != null) m_OptionsBackButton.onClick.AddListener(CloseOptions);
            if (m_FullscreenToggleButton != null) m_FullscreenToggleButton.onClick.AddListener(ToggleFullscreen);

            if (m_MasterVolumeSlider != null)
            {
                m_MasterVolumeSlider.SetValueWithoutNotify(AudioListener.volume);
                m_MasterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            }
        }

        private void OnDisable()
        {
            if (m_ResumeButton != null) m_ResumeButton.onClick.RemoveListener(ResumeGame);
            if (m_OptionsButton != null) m_OptionsButton.onClick.RemoveListener(OpenOptions);
            if (m_ReturnToMenuButton != null) m_ReturnToMenuButton.onClick.RemoveListener(ReturnToMainMenu);
            if (m_QuitGameButton != null) m_QuitGameButton.onClick.RemoveListener(QuitGame);
            if (m_OptionsBackButton != null) m_OptionsBackButton.onClick.RemoveListener(CloseOptions);
            if (m_FullscreenToggleButton != null) m_FullscreenToggleButton.onClick.RemoveListener(ToggleFullscreen);
            if (m_MasterVolumeSlider != null) m_MasterVolumeSlider.onValueChanged.RemoveListener(OnMasterVolumeChanged);

            if (_isPaused)
            {
                Time.timeScale = 1.0f;
            }
        }

        private void OnDestroy()
        {
            if (_isPaused)
            {
                Time.timeScale = 1.0f;
            }
        }

        private void Update()
        {
            if (m_Fader != null && m_Fader.IsTransitioning) return;

            if (_resumeGraceTimer > 0.0f)
            {
                _resumeGraceTimer = Mathf.Max(0.0f, _resumeGraceTimer - Time.unscaledDeltaTime);
            }

            Keyboard kb = Keyboard.current;
            bool escPressed = kb != null && kb.escapeKey.wasPressedThisFrame;
            bool pPressed = kb != null && kb.pKey.wasPressedThisFrame;

            bool browserUnlockedPointer = false;
#if UNITY_WEBGL && !UNITY_EDITOR
            // In WebGL, pressing ESC releases browser Pointer Lock natively (often swallowing escapeKey).
            bool currentlyLocked = Cursor.lockState == CursorLockMode.Locked;
            if (!_isPaused && _resumeGraceTimer <= 0.0f && _wasCursorLockedLastFrame && !currentlyLocked)
            {
                browserUnlockedPointer = true;
            }
            _wasCursorLockedLastFrame = currentlyLocked;
#endif

            if (_isPaused)
            {
                if (escPressed || pPressed)
                {
                    if (_optionsOpen)
                    {
                        CloseOptions();
                    }
                    else
                    {
                        ResumeGame();
                    }
                }
            }
            else if (escPressed || pPressed || browserUnlockedPointer)
            {
                PauseGame();
            }
        }

        public void PauseGame()
        {
            if (_isPaused) return;
            _isPaused = true;
            _optionsOpen = false;

            if (m_CombatController != null) m_CombatController.SetPaused(true);
            if (m_FollowCamera != null) m_FollowCamera.SetPaused(true);

            Time.timeScale = 0.0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (m_PauseRoot != null) m_PauseRoot.SetActive(true);
            if (m_MainPauseButtons != null) m_MainPauseButtons.SetActive(true);
            if (m_OptionsPanel != null) m_OptionsPanel.SetActive(false);
            if (m_PauseHintBadge != null) m_PauseHintBadge.SetActive(false);

            RefreshOptionsUi();
            PlayPauseOpenSfx();
        }

        public void ResumeGame()
        {
            if (!_isPaused) return;
            _isPaused = false;
            _optionsOpen = false;
            _resumeGraceTimer = 0.25f;

            if (m_PauseRoot != null) m_PauseRoot.SetActive(false);
            if (m_OptionsPanel != null) m_OptionsPanel.SetActive(false);
            if (m_PauseHintBadge != null) m_PauseHintBadge.SetActive(true);

            Time.timeScale = 1.0f;

            if (m_CombatController != null) m_CombatController.SetPaused(false);
            if (m_FollowCamera != null) m_FollowCamera.SetPaused(false);
        }

        private void OpenOptions()
        {
            _optionsOpen = true;
            RefreshOptionsUi();
            if (m_MainPauseButtons != null) m_MainPauseButtons.SetActive(false);
            if (m_OptionsPanel != null) m_OptionsPanel.SetActive(true);
        }

        private void CloseOptions()
        {
            _optionsOpen = false;
            if (m_OptionsPanel != null) m_OptionsPanel.SetActive(false);
            if (m_MainPauseButtons != null) m_MainPauseButtons.SetActive(true);
        }

        private void ReturnToMainMenu()
        {
            _isPaused = false;
            Time.timeScale = 1.0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (m_Fader != null)
            {
                m_Fader.TransitionToScene(m_MainMenuSceneName);
            }
            else
            {
                UnityEngine.SceneManagement.SceneManager.LoadScene(m_MainMenuSceneName);
            }
        }

        private void QuitGame()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            if (m_PauseRoot != null) m_PauseRoot.SetActive(false);
            Font uiFont = m_MasterVolumeValueText != null ? m_MasterVolumeValueText.font : null;
            WebGlExitOverlay.Show(uiFont, ReturnToMainMenu);
#elif UNITY_EDITOR
            Time.timeScale = 1.0f;
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Time.timeScale = 1.0f;
            Application.Quit();
#endif
        }

        private void OnMasterVolumeChanged(float value)
        {
            float clamped = Mathf.Clamp01(value);
            AudioListener.volume = clamped;
            PlayerPrefs.SetFloat(MasterVolumeKey, clamped);
            RefreshVolumeText(clamped);
        }

        private void ToggleFullscreen()
        {
            Screen.fullScreen = !Screen.fullScreen;
            RefreshFullscreenText(!Screen.fullScreen);
        }

        private void RefreshOptionsUi()
        {
            if (m_MasterVolumeSlider != null) m_MasterVolumeSlider.SetValueWithoutNotify(AudioListener.volume);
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

        private void PlayPauseOpenSfx()
        {
            if (m_UiAudioSource == null || m_PauseOpenSfx == null) return;
            if (m_PauseOpenSfx.loadState == AudioDataLoadState.Unloaded) m_PauseOpenSfx.LoadAudioData();
            m_UiAudioSource.pitch = 1.0f;
            m_UiAudioSource.PlayOneShot(m_PauseOpenSfx, 0.65f);
        }
    }
}
