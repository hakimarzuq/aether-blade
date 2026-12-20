using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AetherBlade.Aeron
{
    /// <summary>
    /// Controls clip switching, playback speed, VFX smoke toggle, and UI readout inside Aeron_AnimPreview.
    /// Uses New Input System exclusively (no legacy Input calls).
    /// </summary>
    public sealed class AeronAnimPreviewController : MonoBehaviour
    {
        [Serializable]
        public struct PreviewClipItem
        {
            public string ClipName;
            public string Category;
            public bool IsLooping;
        }

        [Header("Scene References")]
        [SerializeField] private Animator m_Animator;
        [SerializeField] private Transform m_AeronRoot;
        [SerializeField] private AeronShadowVFXController m_SmokeController;
        [SerializeField] private AeronSwordGroundSparkController m_SparkController;
        [SerializeField] private AeronPreviewOrbitCamera m_OrbitCamera;

        [Header("UI References")]
        [SerializeField] private Text m_HeaderText;
        [SerializeField] private Text m_StatusText;
        [SerializeField] private Text m_PlayPauseLabel;
        [SerializeField] private Text m_SmokeToggleLabel;
        [SerializeField] private Text m_SpeedLabel;
        [SerializeField] private Text m_LoopLabel;
        [SerializeField] private Text m_GroundSkimLabel;
        [SerializeField] private RectTransform m_ListContent;
        [SerializeField] private List<PreviewClipItem> m_Clips = new List<PreviewClipItem>();

        private readonly List<Image> m_ItemBackgrounds = new List<Image>();
        private static readonly Color s_NormalBtnColor = new Color(0.14f, 0.16f, 0.21f, 0.92f);
        private static readonly Color s_ActiveBtnColor = new Color(0.28f, 0.38f, 0.56f, 1.0f);
        private static readonly float[] s_Speeds = { 0.25f, 0.5f, 1.0f, 1.5f };

        private int m_CurrentIndex;
        private int m_SpeedIndex = 2; // 1.0x default
        private bool m_IsPlaying = true;
        private bool m_AutoReplayOneShots = true;
        private bool m_GroundSkimMode = false;
        private float m_FpsTimer;
        private int m_FpsFrames;
        private float m_CurrentFps;
        private Font m_CachedFont;

        private void Awake()
        {
            m_CachedFont = ResolveBuiltinFont();
            BuildClipListUI();
        }

        private void Start()
        {
            if (m_Clips.Count > 0)
            {
                int defaultIdx = m_Clips.FindIndex(c => c.ClipName.Contains("Hover_Idle"));
                SelectClip(defaultIdx >= 0 ? defaultIdx : 0, true);
            }
            RefreshControlLabels();
        }

        private void Update()
        {
            HandleKeyboardShortcuts();
            UpdateOneShotReplay();
            UpdateStatusReadout();
        }

        private void HandleKeyboardShortcuts()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame)
            {
                PrevClip();
            }
            else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame)
            {
                NextClip();
            }
            else if (kb.spaceKey.wasPressedThisFrame)
            {
                TogglePlayPause();
            }
            else if (kb.vKey.wasPressedThisFrame)
            {
                ToggleSmokeVFX();
            }
            else if (kb.sKey.wasPressedThisFrame)
            {
                CycleSpeed();
            }
            else if (kb.gKey.wasPressedThisFrame)
            {
                ToggleGroundSkim();
            }
            else if (kb.escapeKey.wasPressedThisFrame)
            {
                ReturnToMainMenu();
            }
        }

        public void ReturnToMainMenu()
        {
            Time.timeScale = 1.0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SceneManager.LoadScene("Aeron_MainMenu", LoadSceneMode.Single);
        }

        private void UpdateOneShotReplay()
        {
            if (!m_IsPlaying || !m_AutoReplayOneShots || m_Animator == null || m_Clips.Count == 0) return;

            PreviewClipItem item = m_Clips[m_CurrentIndex];
            if (item.IsLooping) return;

            AnimatorStateInfo st = m_Animator.GetCurrentAnimatorStateInfo(0);
            if (!m_Animator.IsInTransition(0) && st.IsName(item.ClipName) && st.normalizedTime >= 1.05f)
            {
                m_Animator.Play(item.ClipName, 0, 0.0f);
            }
        }

        private void UpdateStatusReadout()
        {
            m_FpsTimer += Time.unscaledDeltaTime;
            m_FpsFrames++;
            if (m_FpsTimer >= 0.4f)
            {
                m_CurrentFps = m_FpsFrames / m_FpsTimer;
                m_FpsTimer = 0.0f;
                m_FpsFrames = 0;
            }

            if (m_StatusText == null || m_Animator == null || m_Clips.Count == 0) return;

            PreviewClipItem item = m_Clips[m_CurrentIndex];
            AnimatorStateInfo st = m_Animator.GetCurrentAnimatorStateInfo(0);
            float norm = item.IsLooping ? Mathf.Repeat(st.normalizedTime, 1.0f) : Mathf.Clamp01(st.normalizedTime);
            string scrapeTag = (m_SparkController != null && m_SparkController.IsScraping) ? "  |  SCRAPING!" : "";
            m_StatusText.text =
                $"Category: {item.Category}  |  Loop: {(item.IsLooping ? "Yes" : "One-Shot")}\n" +
                $"Progress: {Mathf.RoundToInt(norm * 100.0f)}%  |  FPS: {Mathf.RoundToInt(m_CurrentFps)}  |  VFX: {(m_SmokeController != null && m_SmokeController.IsSmokeEnabled ? "ON" : "OFF")}{scrapeTag}";
        }

        public void SetClipsAndRefs(
            Animator animator,
            Transform aeronRoot,
            AeronShadowVFXController smoke,
            AeronSwordGroundSparkController sparkCtrl,
            AeronPreviewOrbitCamera orbitCam,
            Text headerText,
            Text statusText,
            Text playPauseLabel,
            Text smokeToggleLabel,
            Text speedLabel,
            Text loopLabel,
            Text groundSkimLabel,
            RectTransform listContent,
            List<PreviewClipItem> clips)
        {
            m_Animator = animator;
            m_AeronRoot = aeronRoot;
            m_SmokeController = smoke;
            m_SparkController = sparkCtrl;
            m_OrbitCamera = orbitCam;
            m_HeaderText = headerText;
            m_StatusText = statusText;
            m_PlayPauseLabel = playPauseLabel;
            m_SmokeToggleLabel = smokeToggleLabel;
            m_SpeedLabel = speedLabel;
            m_LoopLabel = loopLabel;
            m_GroundSkimLabel = groundSkimLabel;
            m_ListContent = listContent;
            m_Clips = clips ?? new List<PreviewClipItem>();
        }

        public void PrevClip()
        {
            if (m_Clips.Count == 0) return;
            int idx = (m_CurrentIndex - 1 + m_Clips.Count) % m_Clips.Count;
            SelectClip(idx, false);
        }

        public void NextClip()
        {
            if (m_Clips.Count == 0) return;
            int idx = (m_CurrentIndex + 1) % m_Clips.Count;
            SelectClip(idx, false);
        }

        public void TogglePlayPause()
        {
            m_IsPlaying = !m_IsPlaying;
            ApplyAnimatorSpeed();
            RefreshControlLabels();
        }

        public void ToggleSmokeVFX()
        {
            if (m_SmokeController == null) return;
            m_SmokeController.SetSmokeEnabled(!m_SmokeController.IsSmokeEnabled);
            RefreshControlLabels();
        }

        public void CycleSpeed()
        {
            m_SpeedIndex = (m_SpeedIndex + 1) % s_Speeds.Length;
            ApplyAnimatorSpeed();
            RefreshControlLabels();
        }

        public void ToggleAutoReplay()
        {
            m_AutoReplayOneShots = !m_AutoReplayOneShots;
            RefreshControlLabels();
        }

        public void ToggleGroundSkim()
        {
            m_GroundSkimMode = !m_GroundSkimMode;
            ApplyGroundSkimTransform();
            RefreshControlLabels();
        }

        public void ResetCamera()
        {
            if (m_OrbitCamera != null) m_OrbitCamera.ResetCamera();
        }

        public void SelectClip(int index, bool immediate)
        {
            if (index < 0 || index >= m_Clips.Count || m_Animator == null) return;
            m_CurrentIndex = index;
            PreviewClipItem item = m_Clips[index];

            if (immediate)
            {
                m_Animator.Play(item.ClipName, 0, 0.0f);
            }
            else
            {
                m_Animator.CrossFadeInFixedTime(item.ClipName, 0.15f, 0, 0.0f);
            }

            ApplyGroundSkimTransform();

            if (m_HeaderText != null)
            {
                m_HeaderText.text = $"{index + 1:00} / {m_Clips.Count:00} — {item.ClipName}";
            }

            for (int i = 0; i < m_ItemBackgrounds.Count; i++)
            {
                if (m_ItemBackgrounds[i] != null)
                {
                    m_ItemBackgrounds[i].color = (i == index) ? s_ActiveBtnColor : s_NormalBtnColor;
                }
            }
        }

        private void ApplyGroundSkimTransform()
        {
            if (m_Clips.Count == 0) return;
            PreviewClipItem item = m_Clips[m_CurrentIndex];
            bool isGroundedPose = item.ClipName.Contains("_00_Rest") || item.ClipName.Contains("Walk");

            if (m_AeronRoot != null)
            {
                float yDrop = (m_GroundSkimMode && !isGroundedPose) ? -0.30f : 0.0f;
                m_AeronRoot.position = new Vector3(0.0f, yDrop, 0.0f);
            }
            if (m_SparkController != null)
            {
                m_SparkController.SetSimulatedGlideSpeed(m_GroundSkimMode ? (isGroundedPose ? 3.5f : 5.8f) : 0.0f);
            }
        }

        private void ApplyAnimatorSpeed()
        {
            if (m_Animator == null) return;
            m_Animator.speed = m_IsPlaying ? s_Speeds[m_SpeedIndex] : 0.0f;
        }

        private void RefreshControlLabels()
        {
            if (m_PlayPauseLabel != null) m_PlayPauseLabel.text = m_IsPlaying ? "Pause [Space]" : "Play [Space]";
            if (m_SmokeToggleLabel != null) m_SmokeToggleLabel.text = (m_SmokeController != null && m_SmokeController.IsSmokeEnabled) ? "Smoke: ON [V]" : "Smoke: OFF [V]";
            if (m_SpeedLabel != null) m_SpeedLabel.text = $"Speed: {s_Speeds[m_SpeedIndex]:0.##}x [S]";
            if (m_LoopLabel != null) m_LoopLabel.text = m_AutoReplayOneShots ? "Auto-Replay: ON" : "Auto-Replay: OFF";
            if (m_GroundSkimLabel != null) m_GroundSkimLabel.text = m_GroundSkimMode ? "Ground Skim: ON [G]" : "Ground Skim: OFF [G]";
        }

        private void BuildClipListUI()
        {
            if (m_ListContent == null) return;

            for (int i = m_ListContent.childCount - 1; i >= 0; i--)
            {
                Destroy(m_ListContent.GetChild(i).gameObject);
            }
            m_ItemBackgrounds.Clear();

            for (int i = 0; i < m_Clips.Count; i++)
            {
                int capturedIndex = i;
                PreviewClipItem item = m_Clips[i];

                GameObject go = new GameObject($"ClipBtn_{i:00}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                go.transform.SetParent(m_ListContent, false);

                LayoutElement le = go.GetComponent<LayoutElement>();
                le.minHeight = 28.0f;
                le.preferredHeight = 28.0f;

                Image bg = go.GetComponent<Image>();
                bg.color = s_NormalBtnColor;
                m_ItemBackgrounds.Add(bg);

                Button btn = go.GetComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => SelectClip(capturedIndex, false));

                GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
                lblGo.transform.SetParent(go.transform, false);
                RectTransform lblRt = lblGo.GetComponent<RectTransform>();
                lblRt.anchorMin = Vector2.zero;
                lblRt.anchorMax = Vector2.one;
                lblRt.offsetMin = new Vector2(8.0f, 0.0f);
                lblRt.offsetMax = new Vector2(-6.0f, 0.0f);

                Text txt = lblGo.GetComponent<Text>();
                txt.font = m_CachedFont;
                txt.fontSize = 13;
                txt.alignment = TextAnchor.MiddleLeft;
                txt.color = IsSparkRecommended(item.ClipName)
                    ? new Color(1.0f, 0.84f, 0.50f, 1.0f)
                    : new Color(0.92f, 0.94f, 0.98f, 1.0f);
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                string badge = IsSparkRecommended(item.ClipName) ? " [Spark]" : "";
                txt.text = $"{i + 1:00}. [{item.Category}] {item.ClipName}{badge}";
            }
        }

        private static bool IsSparkRecommended(string clipName)
        {
            return clipName.Contains("Hover_Run_F")
                || clipName.Contains("Hover_Run_R")
                || clipName.Contains("Hover_Walk_F")
                || clipName.Contains("SprintToBrake");
        }

        private static Font ResolveBuiltinFont()
        {
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f == null) f = Font.CreateDynamicFontFromOSFont("Arial", 14);
            return f;
        }
    }
}
