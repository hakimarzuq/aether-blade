using System;
using System.IO;
using System.Text;
using AetherBlade.Camera;
using AetherBlade.Combat;
using AetherBlade.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace AetherBlade.Editor
{
    /// <summary>
    /// Shared Hollow Knight-inspired UI factory used by both <see cref="AeronMainMenuBuilder"/>
    /// and <see cref="AeronSandboxEnvironmentBuilder"/> so Main Menu and Pause Menu share identical art direction.
    /// </summary>
    internal static class AeronHollowUiBuilder
    {
        public const string UiSpritesDir = "Assets/_Project/UI/Sprites";
        public const string UiFontsDir = "Assets/_Project/UI/Fonts";
        public const string UiAudioDir = "Assets/_Project/Audio/UI";

        public struct HollowUiAssets
        {
            public Font SerifRegular;
            public Font SerifSemiBold;
            public Sprite TitleTop;
            public Sprite TitleBottom;
            public Sprite FlourishLeft;
            public Sprite FlourishRight;
            public Sprite Divider;
            public Sprite VolumetricBeam;
            public AudioClip HoverSfx;
            public AudioClip ConfirmSfx;
        }

        public static HollowUiAssets PrepareAndLoadAssets(StringBuilder sb)
        {
            ConfigureSpriteImporters();
            ConfigureUiAudioImporters();

            Font regular = AssetDatabase.LoadAssetAtPath<Font>($"{UiFontsDir}/Cinzel-Regular.ttf");
            Font semiBold = AssetDatabase.LoadAssetAtPath<Font>($"{UiFontsDir}/Cinzel-SemiBold.ttf");
            Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (regular == null) regular = fallback;
            if (semiBold == null) semiBold = regular;

            var assets = new HollowUiAssets
            {
                SerifRegular = regular,
                SerifSemiBold = semiBold,
                TitleTop = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiSpritesDir}/UI_TitleOrnament_Top.png"),
                TitleBottom = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiSpritesDir}/UI_TitleOrnament_Bottom.png"),
                FlourishLeft = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiSpritesDir}/UI_CursorFlourish_L.png"),
                FlourishRight = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiSpritesDir}/UI_CursorFlourish_R.png"),
                Divider = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiSpritesDir}/UI_Divider_Ornament.png"),
                VolumetricBeam = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiSpritesDir}/UI_VolumetricBeam.png"),
                HoverSfx = AssetDatabase.LoadAssetAtPath<AudioClip>($"{UiAudioDir}/SFX_UI_Hover.wav"),
                ConfirmSfx = AssetDatabase.LoadAssetAtPath<AudioClip>($"{UiAudioDir}/SFX_UI_Confirm.wav"),
            };

            sb?.AppendLine(
                $"Hollow UI Assets: Cinzel={(regular != fallback)}, TitleTop={assets.TitleTop != null}, " +
                $"TitleBottom={assets.TitleBottom != null}, Flourishes={assets.FlourishLeft != null && assets.FlourishRight != null}, " +
                $"UiAudio={assets.HoverSfx != null && assets.ConfirmSfx != null}");

            return assets;
        }

        public static Canvas CreateUiCanvas(string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920.0f, 1080.0f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static AudioSource CreateUiAudioSource(Transform parent)
        {
            var go = new GameObject("UI_AudioSource");
            go.transform.SetParent(parent, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0.0f;
            src.ignoreListenerPause = true;
            return src;
        }

        public static SceneTransitionFader CreateTransitionFader(Transform canvasRoot)
        {
            var go = new GameObject("SceneTransitionFade", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(canvasRoot, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image img = go.GetComponent<Image>();
            img.color = new Color(0.02f, 0.02f, 0.03f, 1.0f);
            img.raycastTarget = true;

            CanvasGroup cg = go.GetComponent<CanvasGroup>();
            cg.alpha = 0.0f;
            cg.blocksRaycasts = false;
            cg.interactable = false;

            SceneTransitionFader fader = go.AddComponent<SceneTransitionFader>();
            var so = new SerializedObject(fader);
            so.FindProperty("m_FadeOverlay").objectReferenceValue = cg;
            so.ApplyModifiedPropertiesWithoutUndo();
            return fader;
        }

        public static Button CreateHollowButton(
            Transform parent,
            string goName,
            string labelText,
            Vector2 anchoredPos,
            float width,
            float height,
            int fontSize,
            in HollowUiAssets assets,
            AudioSource uiAudioSource,
            out Text labelOut)
        {
            var btnGo = new GameObject(goName, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(width, height);

            // Transparent hit target so only crisp text + flanking filigree flourishes are visible (Hollow Knight signature!)
            Image hitBg = btnGo.GetComponent<Image>();
            hitBg.color = new Color(1.0f, 1.0f, 1.0f, 0.0f);
            hitBg.raycastTarget = true;

            Button btn = btnGo.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;

            // Label
            var txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Shadow));
            txtGo.transform.SetParent(btnGo.transform, false);
            RectTransform tRt = txtGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = Vector2.zero;
            tRt.offsetMax = Vector2.zero;

            Text txt = txtGo.GetComponent<Text>();
            txt.font = assets.SerifRegular;
            txt.fontSize = fontSize;
            txt.text = labelText;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = new Color(0.72f, 0.76f, 0.82f, 0.94f);
            txt.raycastTarget = false;

            Shadow shadow = txtGo.GetComponent<Shadow>();
            shadow.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.75f);
            shadow.effectDistance = new Vector2(0.0f, -2.0f);

            // Calculate compact flourish offset around text length
            float halfTextSpan = Mathf.Clamp(labelText.Length * fontSize * 0.34f + 46.0f, 115.0f, width * 0.44f);
            float flourishW = 66.0f;
            float flourishH = 30.0f;

            RectTransform leftRt = CreateFlourish(btnGo.transform, "Flourish_L", assets.FlourishLeft, new Vector2(-halfTextSpan, 0.0f), new Vector2(flourishW, flourishH), out CanvasGroup leftCg);
            RectTransform rightRt = CreateFlourish(btnGo.transform, "Flourish_R", assets.FlourishRight, new Vector2(halfTextSpan, 0.0f), new Vector2(flourishW, flourishH), out CanvasGroup rightCg);

            HollowMenuItemEffect fx = btnGo.AddComponent<HollowMenuItemEffect>();
            var soFx = new SerializedObject(fx);
            soFx.FindProperty("m_Label").objectReferenceValue = txt;
            soFx.FindProperty("m_LeftFlourish").objectReferenceValue = leftRt;
            soFx.FindProperty("m_RightFlourish").objectReferenceValue = rightRt;
            soFx.FindProperty("m_LeftGroup").objectReferenceValue = leftCg;
            soFx.FindProperty("m_RightGroup").objectReferenceValue = rightCg;
            soFx.FindProperty("m_UiAudioSource").objectReferenceValue = uiAudioSource;
            soFx.FindProperty("m_HoverSfx").objectReferenceValue = assets.HoverSfx;
            soFx.FindProperty("m_ConfirmSfx").objectReferenceValue = assets.ConfirmSfx;
            soFx.ApplyModifiedPropertiesWithoutUndo();

            labelOut = txt;
            return btn;
        }

        public static GameObject CreateOptionsPanel(
            Transform parent,
            in HollowUiAssets assets,
            AudioSource uiAudioSource,
            out Slider volumeSlider,
            out Text volumeValueText,
            out Button fullscreenButton,
            out Text fullscreenLabel,
            out Button backButton)
        {
            var panelGo = new GameObject("OptionsPanel", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(parent, false);
            RectTransform rt = panelGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0.0f, -20.0f);
            rt.sizeDelta = new Vector2(760.0f, 520.0f);

            Image bg = panelGo.GetComponent<Image>();
            bg.color = new Color(0.03f, 0.035f, 0.05f, 0.86f);

            // Title
            CreateSerifText(panelGo.transform, "OptionsTitle", "OPTIONS  &  CONTROLS", assets.SerifSemiBold, 34,
                new Color(0.96f, 0.98f, 1.0f, 1.0f), new Vector2(0.0f, 210.0f), new Vector2(680.0f, 48.0f), TextAnchor.MiddleCenter);

            // Divider
            CreateSpriteImage(panelGo.transform, "OptionsDivider", assets.Divider, new Vector2(0.0f, 174.0f), new Vector2(560.0f, 34.0f), new Color(1.0f, 1.0f, 1.0f, 0.90f));

            // Master Volume Row
            CreateSerifText(panelGo.transform, "VolLabel", "MASTER VOLUME", assets.SerifRegular, 22,
                new Color(0.84f, 0.88f, 0.94f, 1.0f), new Vector2(-190.0f, 114.0f), new Vector2(260.0f, 36.0f), TextAnchor.MiddleRight);

            volumeSlider = CreateHollowSlider(panelGo.transform, "MasterVolumeSlider", new Vector2(75.0f, 114.0f), new Vector2(240.0f, 22.0f));

            volumeValueText = CreateSerifText(panelGo.transform, "VolValue", "100%", assets.SerifRegular, 20,
                new Color(0.95f, 0.97f, 1.0f, 1.0f), new Vector2(252.0f, 114.0f), new Vector2(86.0f, 36.0f), TextAnchor.MiddleLeft);

            // Fullscreen Button
            fullscreenButton = CreateHollowButton(panelGo.transform, "Btn_Fullscreen", "FULLSCREEN : OFF",
                new Vector2(0.0f, 52.0f), 460.0f, 48.0f, 22, assets, uiAudioSource, out fullscreenLabel);

            // Controls Cheat Sheet
            CreateSpriteImage(panelGo.transform, "ControlsDivider", assets.Divider, new Vector2(0.0f, 4.0f), new Vector2(460.0f, 26.0f), new Color(1.0f, 1.0f, 1.0f, 0.55f));

            const string controlsBody =
                "W A S D   —   Hover Glide\n" +
                "LEFT SHIFT   —   Aerial Sprint  &  Brake\n" +
                "LEFT CLICK   —   3-Hit Combo (Auto-Lock)\n" +
                "MIDDLE CLICK / Q   —   Toggle Hard Lock-On\n" +
                "ESC / P   —   Pause Menu    |    F3   —   Debug Telemetry";

            CreateSerifText(panelGo.transform, "ControlsList", controlsBody, assets.SerifRegular, 18,
                new Color(0.76f, 0.80f, 0.86f, 0.94f), new Vector2(0.0f, -88.0f), new Vector2(680.0f, 155.0f), TextAnchor.MiddleCenter);

            // Back Button
            backButton = CreateHollowButton(panelGo.transform, "Btn_OptionsBack", "BACK",
                new Vector2(0.0f, -206.0f), 320.0f, 52.0f, 26, assets, uiAudioSource, out _);

            panelGo.SetActive(false);
            return panelGo;
        }

        public static void BuildPauseMenuInSandbox(
            AeronFollowCamera followCamera,
            AeronCombatController combatController,
            StringBuilder sb)
        {
            HollowUiAssets assets = PrepareAndLoadAssets(null);
            Canvas canvas = CreateUiCanvas("PauseMenu_Canvas", sortingOrder: 50);
            AudioSource uiAudio = CreateUiAudioSource(canvas.transform);

            // Subtle top-right hint badge during gameplay
            var hintGo = new GameObject("PauseHintBadge", typeof(RectTransform), typeof(Text), typeof(Shadow));
            hintGo.transform.SetParent(canvas.transform, false);
            RectTransform hRt = hintGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(1.0f, 1.0f);
            hRt.anchorMax = new Vector2(1.0f, 1.0f);
            hRt.pivot = new Vector2(1.0f, 1.0f);
            hRt.anchoredPosition = new Vector2(-24.0f, -18.0f);
            hRt.sizeDelta = new Vector2(360.0f, 34.0f);

            Text hintTxt = hintGo.GetComponent<Text>();
            hintTxt.font = assets.SerifRegular;
            hintTxt.fontSize = 16;
            hintTxt.alignment = TextAnchor.MiddleRight;
            hintTxt.color = new Color(0.92f, 0.95f, 0.99f, 0.82f);
            hintTxt.text = "ESC / P  —  PAUSE    |    F3  —  HUD";
            hintTxt.raycastTarget = false;
            Shadow hSh = hintGo.GetComponent<Shadow>();
            hSh.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.85f);
            hSh.effectDistance = new Vector2(0.0f, -1.5f);

            // Pause Root Overlay (dark Hollow Knight mist shroud)
            var pauseRoot = new GameObject("PauseRoot", typeof(RectTransform), typeof(Image));
            pauseRoot.transform.SetParent(canvas.transform, false);
            RectTransform pRt = pauseRoot.GetComponent<RectTransform>();
            pRt.anchorMin = Vector2.zero;
            pRt.anchorMax = Vector2.one;
            pRt.offsetMin = Vector2.zero;
            pRt.offsetMax = Vector2.zero;
            pauseRoot.GetComponent<Image>().color = new Color(0.02f, 0.024f, 0.036f, 0.80f);

            // Main Pause Stack
            var mainGroup = new GameObject("MainPauseButtons", typeof(RectTransform));
            mainGroup.transform.SetParent(pauseRoot.transform, false);
            RectTransform mgRt = mainGroup.GetComponent<RectTransform>();
            mgRt.anchorMin = Vector2.zero;
            mgRt.anchorMax = Vector2.one;
            mgRt.offsetMin = Vector2.zero;
            mgRt.offsetMax = Vector2.zero;

            CreateSpriteImage(mainGroup.transform, "PauseTopOrnament", assets.Divider, new Vector2(0.0f, 184.0f), new Vector2(520.0f, 34.0f), new Color(1.0f, 1.0f, 1.0f, 0.88f));
            CreateSerifText(mainGroup.transform, "PauseHeader", "P A U S E D", assets.SerifSemiBold, 54,
                new Color(0.97f, 0.99f, 1.0f, 1.0f), new Vector2(0.0f, 126.0f), new Vector2(640.0f, 68.0f), TextAnchor.MiddleCenter);
            CreateSpriteImage(mainGroup.transform, "PauseBottomOrnament", assets.Divider, new Vector2(0.0f, 70.0f), new Vector2(620.0f, 36.0f), new Color(1.0f, 1.0f, 1.0f, 0.92f));

            Button btnResume = CreateHollowButton(mainGroup.transform, "Btn_Resume", "RESUME", new Vector2(0.0f, -12.0f), 420.0f, 54.0f, 28, assets, uiAudio, out _);
            Button btnOptions = CreateHollowButton(mainGroup.transform, "Btn_Options", "OPTIONS", new Vector2(0.0f, -76.0f), 420.0f, 54.0f, 28, assets, uiAudio, out _);
            Button btnMenu = CreateHollowButton(mainGroup.transform, "Btn_ReturnToMenu", "RETURN TO MENU", new Vector2(0.0f, -140.0f), 460.0f, 54.0f, 28, assets, uiAudio, out _);
            Button btnQuit = CreateHollowButton(mainGroup.transform, "Btn_QuitGame", "QUIT GAME", new Vector2(0.0f, -204.0f), 420.0f, 54.0f, 28, assets, uiAudio, out _);

            GameObject optionsPanel = CreateOptionsPanel(
                pauseRoot.transform, assets, uiAudio,
                out Slider volSlider, out Text volValueTxt,
                out Button fsBtn, out Text fsLabel, out Button optBackBtn);

            SceneTransitionFader fader = CreateTransitionFader(canvas.transform);

            pauseRoot.SetActive(false);

            PauseMenuController pauseCtrl = canvas.gameObject.AddComponent<PauseMenuController>();
            var so = new SerializedObject(pauseCtrl);
            so.FindProperty("m_MainMenuSceneName").stringValue = "Aeron_MainMenu";
            so.FindProperty("m_FollowCamera").objectReferenceValue = followCamera;
            so.FindProperty("m_CombatController").objectReferenceValue = combatController;
            so.FindProperty("m_Fader").objectReferenceValue = fader;
            so.FindProperty("m_PauseRoot").objectReferenceValue = pauseRoot;
            so.FindProperty("m_MainPauseButtons").objectReferenceValue = mainGroup;
            so.FindProperty("m_OptionsPanel").objectReferenceValue = optionsPanel;
            so.FindProperty("m_PauseHintBadge").objectReferenceValue = hintGo;
            so.FindProperty("m_ResumeButton").objectReferenceValue = btnResume;
            so.FindProperty("m_OptionsButton").objectReferenceValue = btnOptions;
            so.FindProperty("m_ReturnToMenuButton").objectReferenceValue = btnMenu;
            so.FindProperty("m_QuitGameButton").objectReferenceValue = btnQuit;
            so.FindProperty("m_OptionsBackButton").objectReferenceValue = optBackBtn;
            so.FindProperty("m_MasterVolumeSlider").objectReferenceValue = volSlider;
            so.FindProperty("m_MasterVolumeValueText").objectReferenceValue = volValueTxt;
            so.FindProperty("m_FullscreenToggleButton").objectReferenceValue = fsBtn;
            so.FindProperty("m_FullscreenStatusText").objectReferenceValue = fsLabel;
            so.FindProperty("m_UiAudioSource").objectReferenceValue = uiAudio;
            so.FindProperty("m_PauseOpenSfx").objectReferenceValue = assets.ConfirmSfx;
            so.ApplyModifiedPropertiesWithoutUndo();

            sb?.AppendLine("Sandbox Pause Menu: Hollow Knight Overlay Wired (ESC/P + WebGL PointerLock Safe + SceneTransitionFader)");
        }

        public static Image CreateSpriteImage(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, Color tint)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        public static Text CreateSerifText(Transform parent, string name, string content, Font font, int size, Color color, Vector2 pos, Vector2 boxSize, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = boxSize;

            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.text = content;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;

            Shadow sh = go.GetComponent<Shadow>();
            sh.effectColor = new Color(0.0f, 0.0f, 0.0f, 0.80f);
            sh.effectDistance = new Vector2(0.0f, -2.0f);
            return txt;
        }

        private static RectTransform CreateFlourish(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size, out CanvasGroup cg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;

            cg = go.GetComponent<CanvasGroup>();
            cg.alpha = 0.0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
            return rt;
        }

        private static Slider CreateHollowSlider(Transform parent, string name, Vector2 pos, Vector2 size)
        {
            var sliderGo = new GameObject(name, typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            RectTransform rt = sliderGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            // Track background
            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0.0f, 0.35f);
            bgRt.anchorMax = new Vector2(1.0f, 0.65f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bgGo.GetComponent<Image>().color = new Color(0.26f, 0.29f, 0.36f, 0.85f);

            // Fill area
            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0.0f, 0.35f);
            faRt.anchorMax = new Vector2(1.0f, 0.65f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillArea.transform, false);
            RectTransform fRt = fillGo.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            fillGo.GetComponent<Image>().color = new Color(0.95f, 0.97f, 1.0f, 0.96f);

            // Handle slide area (diamond jewel handle!)
            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = Vector2.zero;
            haRt.offsetMax = Vector2.zero;

            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleArea.transform, false);
            RectTransform hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(16.0f, 16.0f);
            hRt.localRotation = Quaternion.Euler(0.0f, 0.0f, 45.0f);
            Image hImg = handleGo.GetComponent<Image>();
            hImg.color = Color.white;

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.minValue = 0.0f;
            slider.maxValue = 1.0f;
            slider.value = 1.0f;
            return slider;
        }

        private static void ConfigureSpriteImporters()
        {
            if (!Directory.Exists(UiSpritesDir)) return;
            string[] pngs = Directory.GetFiles(UiSpritesDir, "*.png", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < pngs.Length; i++)
            {
                string path = pngs[i].Replace('\\', '/');
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static void ConfigureUiAudioImporters()
        {
            if (!Directory.Exists(UiAudioDir)) return;
            string[] wavs = Directory.GetFiles(UiAudioDir, "*.wav", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < wavs.Length; i++)
            {
                string path = wavs[i].Replace('\\', '/');
                AudioImporter imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp == null) continue;
                AudioImporterSampleSettings s = imp.defaultSampleSettings;
                bool dirty = false;
                if (s.loadType != AudioClipLoadType.DecompressOnLoad) { s.loadType = AudioClipLoadType.DecompressOnLoad; dirty = true; }
                if (s.compressionFormat != AudioCompressionFormat.PCM) { s.compressionFormat = AudioCompressionFormat.PCM; dirty = true; }
                if (!s.preloadAudioData) { s.preloadAudioData = true; dirty = true; }
                if (imp.loadInBackground) { imp.loadInBackground = false; dirty = true; }
                if (dirty) { imp.defaultSampleSettings = s; imp.SaveAndReimport(); }
            }
        }
    }
}
