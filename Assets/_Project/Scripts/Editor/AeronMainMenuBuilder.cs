using System;
using System.IO;
using System.Text;
using AetherBlade.Aeron;
using AetherBlade.Audio;
using AetherBlade.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AetherBlade.Editor
{
    /// <summary>
    /// Builds Assets/Scenes/Aeron_MainMenu.unity featuring a live 3D Noir Abyss stage (silhouetted Aeron hovering in mist,
    /// vertical volumetric light shafts, floating white luminous spores &amp; dark void motes) paired with Hollow Knight-inspired UI.
    /// </summary>
    public static class AeronMainMenuBuilder
    {
        public const string MainMenuScenePath = "Assets/Scenes/Aeron_MainMenu.unity";
        private const string SandboxScenePath = "Assets/Scenes/Aeron_MovementSandbox.unity";
        private const string AnimPreviewScenePath = "Assets/Scenes/Aeron_AnimPreview.unity";

        private const string BaseAeronPrefabPath = "Assets/Characters/Aeron/Prefabs/PF_Aeron.prefab";
        private const string MovementControllerPath = "Assets/Characters/Aeron/Animations/AC_Aeron_Movement.controller";
        private const string MainMenuVolumePath = "Assets/_Project/ScriptableObjects/MainMenuVolumeProfile.asset";
        private const string AmbienceWindLoopPath = "Assets/_Project/Audio/Ambience/AMB_Courtyard_Wind_Loop.wav";
        private const string AmbienceShimmerPath = "Assets/_Project/Audio/Ambience/AMB_Monolith_Shimmer.wav";

        [MenuItem("Tools/AetherBlade/Build Main Menu Scene")]
        public static void BuildFromMenu()
        {
            var sb = new StringBuilder();
            BuildMainMenuScene(openSceneInEditor: true, sb);
            EnsurePortfolioBuildSettingsOrder();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AeronMainMenuBuilder] Complete!\n{sb}");
        }

        public static void BuildMainMenuScene(bool openSceneInEditor, StringBuilder sb)
        {
            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Deep Hollow Knight void-noir atmosphere
            Color voidAbyssColor = new Color(0.028f, 0.033f, 0.045f, 1.0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.19f, 0.25f, 1.0f);
            RenderSettings.ambientEquatorColor = new Color(0.06f, 0.07f, 0.09f, 1.0f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.022f, 0.03f, 1.0f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = voidAbyssColor;
            RenderSettings.fogDensity = 0.095f;

            // Main Menu Camera
            var camGo = new GameObject("Main Camera", typeof(UnityEngine.Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.SetPositionAndRotation(new Vector3(0.0f, 1.18f, -3.25f), Quaternion.Euler(2.5f, 0.0f, 0.0f));
            UnityEngine.Camera cam = camGo.GetComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = voidAbyssColor;
            cam.fieldOfView = 36.0f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80.0f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            // Dramatic Overhead Back-Rim & Cool Mist Key Light (Silhouettes Aeron + illuminates white halo!)
            var topRimGo = new GameObject("Light_OverheadShaft", typeof(Light));
            Light topRim = topRimGo.GetComponent<Light>();
            topRim.type = LightType.Directional;
            topRim.color = new Color(0.86f, 0.91f, 1.0f, 1.0f);
            topRim.intensity = 1.65f;
            topRim.shadows = LightShadows.Soft;
            topRimGo.transform.rotation = Quaternion.Euler(72.0f, 165.0f, 0.0f);

            var sideRimGo = new GameObject("Light_MistRim", typeof(Light));
            Light sideRim = sideRimGo.GetComponent<Light>();
            sideRim.type = LightType.Directional;
            sideRim.color = new Color(0.55f, 0.65f, 0.80f, 1.0f);
            sideRim.intensity = 0.70f;
            sideRim.shadows = LightShadows.None;
            sideRimGo.transform.rotation = Quaternion.Euler(18.0f, -135.0f, 0.0f);

            // Post-Processing Volume (soft luminous bloom for halo, eyes, and spores)
            VolumeProfile vp = BuildOrUpdateMainMenuVolume();
            if (vp != null)
            {
                var volGo = new GameObject("Global Volume", typeof(Volume));
                Volume vol = volGo.GetComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = vp;
            }

            // Live 3D Aeron silhouetted subtly off-center in the misty abyss
            SpawnMenuAeron();

            // Atmospheric Floating Particles: Rising Luminous White Spores + Drifting Dark Void Ash
            CreateAtmosphericSpores("VFX_WhiteSpores", "Assets/_Project/Materials/MAT_MenuSpore_White.mat",
                new Vector3(0.0f, 0.1f, 0.8f), new Color(0.92f, 0.96f, 1.0f, 0.78f), 0.025f, 0.065f, 0.24f, 26);
            CreateAtmosphericSpores("VFX_DarkVoidMotes", "Assets/_Project/Materials/MAT_MenuSpore_Dark.mat",
                new Vector3(0.0f, 0.2f, -0.6f), new Color(0.03f, 0.035f, 0.045f, 0.88f), 0.04f, 0.10f, 0.14f, 20);

            // Soft Serene Courtyard Wind Ambience
            BuildMenuAmbience();

            // EventSystem
            var evGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            evGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

            // Hollow Knight UI Canvas
            BuildMainMenuCanvas(sb);

            EditorSceneManager.SaveScene(sc, MainMenuScenePath);
            if (openSceneInEditor)
            {
                EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
            }

            sb?.AppendLine($"Main Menu Scene: {MainMenuScenePath} (Live 3D Aeron Abyss + Hollow Knight Filigree UI + WebGL Safe)");
        }

        public static void EnsurePortfolioBuildSettingsOrder()
        {
            string[] desiredOrder = { MainMenuScenePath, SandboxScenePath };
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            for (int i = 0; i < desiredOrder.Length; i++)
            {
                if (File.Exists(desiredOrder[i]))
                {
                    list.Add(new EditorBuildSettingsScene(desiredOrder[i], true));
                }
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void SpawnMenuAeron()
        {
            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseAeronPrefabPath);
            if (basePrefab == null) return;

            GameObject aeron = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            aeron.name = "Aeron_MenuSilhouette";
            // Positioned gently off-center right, facing slightly inward in the misty depth
            aeron.transform.SetPositionAndRotation(new Vector3(1.55f, 0.05f, 1.65f), Quaternion.Euler(0.0f, 152.0f, 0.0f));

            Animator anim = aeron.GetComponent<Animator>();
            RuntimeAnimatorController ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(MovementControllerPath);
            if (anim != null && ctrl != null)
            {
                anim.runtimeAnimatorController = ctrl;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            AeronSwordGroundSparkController spark = aeron.GetComponentInChildren<AeronSwordGroundSparkController>(true);
            if (spark != null) spark.enabled = false;
        }

        private static void BuildMenuAmbience()
        {
            AudioClip windLoop = AssetDatabase.LoadAssetAtPath<AudioClip>(AmbienceWindLoopPath);
            AudioClip shimmer = AssetDatabase.LoadAssetAtPath<AudioClip>(AmbienceShimmerPath);
            if (windLoop == null) return;

            var ambGo = new GameObject("Menu_Ambience");
            EnvironmentAmbienceController ctrl = ambGo.AddComponent<EnvironmentAmbienceController>();
            var so = new SerializedObject(ctrl);
            so.FindProperty("m_WindBedLoop").objectReferenceValue = windLoop;
            so.FindProperty("m_WindBedVolume").floatValue = 0.20f;
            so.FindProperty("m_OneShotVolume").floatValue = 0.14f;
            if (shimmer != null)
            {
                SerializedProperty arr = so.FindProperty("m_AmbientOneShots");
                arr.arraySize = 1;
                arr.GetArrayElementAtIndex(0).objectReferenceValue = shimmer;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildMainMenuCanvas(StringBuilder sb)
        {
            AeronHollowUiBuilder.HollowUiAssets assets = AeronHollowUiBuilder.PrepareAndLoadAssets(sb);
            Canvas canvas = AeronHollowUiBuilder.CreateUiCanvas("MainMenu_Canvas", sortingOrder: 10);
            AudioSource uiAudio = AeronHollowUiBuilder.CreateUiAudioSource(canvas.transform);

            // 1. Soft vertical volumetric godrays descending from top center (Hollow Knight signature background depth)
            var beams = new RectTransform[3];
            beams[0] = CreateBeam(canvas.transform, "GodRay_Center", assets.VolumetricBeam, new Vector2(0.0f, 80.0f), new Vector2(540.0f, 1080.0f), new Color(0.84f, 0.88f, 0.96f, 0.16f));
            beams[1] = CreateBeam(canvas.transform, "GodRay_Left", assets.VolumetricBeam, new Vector2(-210.0f, 110.0f), new Vector2(360.0f, 960.0f), new Color(0.76f, 0.82f, 0.92f, 0.10f));
            beams[2] = CreateBeam(canvas.transform, "GodRay_Right", assets.VolumetricBeam, new Vector2(230.0f, 100.0f), new Vector2(380.0f, 980.0f), new Color(0.76f, 0.82f, 0.92f, 0.11f));

            // 2. Title Block (Top Filigree + Luminous "AETHERBLADE" + Bottom Aeron Halo/Blade Filigree)
            var titleGroupGo = new GameObject("TitleGroup", typeof(RectTransform), typeof(CanvasGroup));
            titleGroupGo.transform.SetParent(canvas.transform, false);
            RectTransform tgRt = titleGroupGo.GetComponent<RectTransform>();
            tgRt.anchorMin = new Vector2(0.5f, 0.5f);
            tgRt.anchorMax = new Vector2(0.5f, 0.5f);
            tgRt.anchoredPosition = new Vector2(0.0f, 200.0f);
            tgRt.sizeDelta = new Vector2(1180.0f, 360.0f);

            AeronHollowUiBuilder.CreateSpriteImage(titleGroupGo.transform, "TitleOrnament_Top", assets.TitleTop,
                new Vector2(0.0f, 108.0f), new Vector2(880.0f, 104.0f), new Color(1.0f, 1.0f, 1.0f, 0.95f));

            // Subtle outer glow text layer behind crisp foreground title
            AeronHollowUiBuilder.CreateSerifText(titleGroupGo.transform, "TitleText_Glow", "A E T H E R B L A D E", assets.SerifSemiBold, 84,
                new Color(0.84f, 0.90f, 1.0f, 0.24f), new Vector2(0.0f, 16.0f), new Vector2(1180.0f, 120.0f), TextAnchor.MiddleCenter);

            AeronHollowUiBuilder.CreateSerifText(titleGroupGo.transform, "TitleText_Main", "A E T H E R B L A D E", assets.SerifSemiBold, 82,
                new Color(0.98f, 0.99f, 1.0f, 1.0f), new Vector2(0.0f, 16.0f), new Vector2(1180.0f, 120.0f), TextAnchor.MiddleCenter);

            AeronHollowUiBuilder.CreateSpriteImage(titleGroupGo.transform, "TitleOrnament_Bottom", assets.TitleBottom,
                new Vector2(0.0f, -94.0f), new Vector2(960.0f, 156.0f), new Color(1.0f, 1.0f, 1.0f, 0.96f));

            // 3. Main Menu Vertical Button Stack (Centered below title, exactly like Hollow Knight)
            var btnGroupGo = new GameObject("MainButtonGroup", typeof(RectTransform));
            btnGroupGo.transform.SetParent(canvas.transform, false);
            RectTransform bgRt = btnGroupGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            Button btnStart = AeronHollowUiBuilder.CreateHollowButton(btnGroupGo.transform, "Btn_StartGame", "START GAME",
                new Vector2(0.0f, -108.0f), 460.0f, 54.0f, 28, assets, uiAudio, out _);

            Button btnOptions = AeronHollowUiBuilder.CreateHollowButton(btnGroupGo.transform, "Btn_Options", "OPTIONS",
                new Vector2(0.0f, -172.0f), 460.0f, 54.0f, 28, assets, uiAudio, out _);

            Button btnQuit = AeronHollowUiBuilder.CreateHollowButton(btnGroupGo.transform, "Btn_QuitGame", "QUIT GAME",
                new Vector2(0.0f, -236.0f), 460.0f, 54.0f, 28, assets, uiAudio, out Text quitLabel);

            // 4. Options & Controls Modal
            GameObject optionsPanel = AeronHollowUiBuilder.CreateOptionsPanel(
                canvas.transform, assets, uiAudio,
                out Slider volSlider, out Text volValueTxt,
                out Button fsBtn, out Text fsLabel, out Button optBackBtn);

            // 5. Corner Signature Metadata (matching Hollow Knight's balanced bottom-left / bottom-right badges)
            CreateCornerLabel(canvas.transform, "VersionBadge", "v1.0  •  Unity 6 URP", assets.SerifRegular, 16,
                new Vector2(0.0f, 0.0f), new Vector2(36.0f, 28.0f), TextAnchor.LowerLeft);

            CreateCornerLabel(canvas.transform, "CreatorSignature", "AETHERBLADE  /  hakimarzuq", assets.SerifRegular, 16,
                new Vector2(1.0f, 0.0f), new Vector2(-36.0f, 28.0f), TextAnchor.LowerRight);

            // 6. Scene Transition Fade Overlay (topmost)
            SceneTransitionFader fader = AeronHollowUiBuilder.CreateTransitionFader(canvas.transform);

            // Wire MainMenuController
            MainMenuController ctrl = canvas.gameObject.AddComponent<MainMenuController>();
            var so = new SerializedObject(ctrl);
            so.FindProperty("m_SandboxSceneName").stringValue = "Aeron_MovementSandbox";
            so.FindProperty("m_Fader").objectReferenceValue = fader;
            so.FindProperty("m_MainButtonGroup").objectReferenceValue = btnGroupGo;
            so.FindProperty("m_OptionsPanel").objectReferenceValue = optionsPanel;
            so.FindProperty("m_StartButton").objectReferenceValue = btnStart;
            so.FindProperty("m_OptionsButton").objectReferenceValue = btnOptions;
            so.FindProperty("m_QuitOrFullscreenButton").objectReferenceValue = btnQuit;
            so.FindProperty("m_QuitOrFullscreenLabel").objectReferenceValue = quitLabel;
            so.FindProperty("m_OptionsBackButton").objectReferenceValue = optBackBtn;
            so.FindProperty("m_MasterVolumeSlider").objectReferenceValue = volSlider;
            so.FindProperty("m_MasterVolumeValueText").objectReferenceValue = volValueTxt;
            so.FindProperty("m_FullscreenToggleButton").objectReferenceValue = fsBtn;
            so.FindProperty("m_FullscreenStatusText").objectReferenceValue = fsLabel;
            so.FindProperty("m_TitleGlowGroup").objectReferenceValue = titleGroupGo.GetComponent<CanvasGroup>();
            SerializedProperty beamProp = so.FindProperty("m_GodRayBeams");
            beamProp.arraySize = beams.Length;
            for (int i = 0; i < beams.Length; i++)
            {
                beamProp.GetArrayElementAtIndex(i).objectReferenceValue = beams[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform CreateBeam(Transform parent, string name, Sprite beamSprite, Vector2 pos, Vector2 size, Color tint)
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
            img.sprite = beamSprite;
            img.color = tint;
            img.raycastTarget = false;
            return rt;
        }

        private static void CreateCornerLabel(Transform parent, string name, string text, Font font, int fontSize, Vector2 anchor, Vector2 offset, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(420.0f, 36.0f);

            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.text = text;
            txt.alignment = alignment;
            txt.color = new Color(0.66f, 0.70f, 0.78f, 0.72f);
            txt.raycastTarget = false;
        }

        private static void CreateAtmosphericSpores(string name, string matAssetPath, Vector3 pos, Color color, float minSize, float maxSize, float speed, int maxParticles)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 9.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;
            main.maxParticles = maxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = maxParticles / 6.0f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(5.2f, 2.8f, 2.5f);

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.14f;
            noise.frequency = 0.35f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(color, 0.0f), new GradientColorKey(color, 1.0f) },
                new[] { new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(color.a, 0.25f), new GradientAlphaKey(color.a, 0.75f), new GradientAlphaKey(0.0f, 1.0f) });
            col.color = grad;

            ParticleSystemRenderer rend = ps.GetComponent<ParticleSystemRenderer>();
            Shader urpParticles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (urpParticles != null)
            {
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(matAssetPath);
                if (mat == null)
                {
                    mat = new Material(urpParticles);
                    AssetDatabase.CreateAsset(mat, matAssetPath);
                }
                else if (mat.shader != urpParticles)
                {
                    mat.shader = urpParticles;
                }
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Surface", 1.0f);
                mat.SetFloat("_Blend", 0.0f);
                mat.renderQueue = 3000;
                EditorUtility.SetDirty(mat);
                rend.sharedMaterial = mat;
            }
        }

        private static VolumeProfile BuildOrUpdateMainMenuVolume()
        {
            VolumeProfile vp = AssetDatabase.LoadAssetAtPath<VolumeProfile>(MainMenuVolumePath);
            if (vp == null)
            {
                vp = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(vp, MainMenuVolumePath);
            }

            if (!vp.TryGet(out Tonemapping tone)) tone = vp.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!vp.TryGet(out Bloom bloom)) bloom = vp.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.90f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.55f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.72f;

            if (!vp.TryGet(out Vignette vig)) vig = vp.Add<Vignette>(true);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.38f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.52f;

            EditorUtility.SetDirty(vp);
            return vp;
        }
    }
}
