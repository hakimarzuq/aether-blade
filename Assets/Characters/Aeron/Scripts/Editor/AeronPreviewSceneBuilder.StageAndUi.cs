using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using AetherBlade.Aeron;

namespace AetherBlade.Aeron.Editor
{
    public static partial class AeronPreviewSceneBuilder
    {
        private static void BuildPreviewScene(
            GameObject aeronPrefab,
            List<ClipEntryInternal> clips,
            Material matFloor,
            Material matBackdrop,
            bool openSceneInEditor,
            StringBuilder sb)
        {
            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Seamless 360-degree monochrome radial-mist studio cyclorama skybox + exponential fog
            RenderSettings.skybox = matBackdrop;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.045f, 0.050f, 0.062f, 1.0f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.025f, 0.027f, 0.034f, 1.0f);
            RenderSettings.fogDensity = 0.065f;

            // High-contrast monochrome Studio Softbox Reflection Cubemap for hairline razor katana sheen!
            Cubemap studioCube = GetOrCreateNoirReflectionCubemap();
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = studioCube;
            RenderSettings.reflectionIntensity = 1.25f;

            // Matte Dark Slate Floor Platform (Y=0 top surface) dissolving cleanly into fog
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "PreviewFloorPlatform";
            floor.transform.position = new Vector3(0.0f, -0.10f, 0.0f);
            floor.transform.localScale = new Vector3(48.0f, 0.20f, 48.0f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = matFloor;

            // 3-Point Monochrome Noir Lighting
            var keyGo = new GameObject("Directional Light (Key)", typeof(Light));
            Light keyLight = keyGo.GetComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.94f, 0.96f, 1.0f, 1.0f);
            keyLight.intensity = 2.15f;
            keyLight.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(52.0f, -42.0f, 0.0f);

            var rimGo = new GameObject("Directional Light (Razor Rim)", typeof(Light));
            Light rimLight = rimGo.GetComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.90f, 0.94f, 1.0f, 1.0f);
            rimLight.intensity = 2.50f;
            rimLight.shadows = LightShadows.None;
            rimGo.transform.rotation = Quaternion.Euler(18.0f, 158.0f, 0.0f);

            var bladeGo = new GameObject("Directional Light (Blade Edge Catch)", typeof(Light));
            Light bladeLight = bladeGo.GetComponent<Light>();
            bladeLight.type = LightType.Directional;
            bladeLight.color = new Color(0.95f, 0.97f, 1.0f, 1.0f);
            bladeLight.intensity = 0.65f;
            bladeLight.shadows = LightShadows.None;
            bladeGo.transform.rotation = Quaternion.Euler(12.0f, -125.0f, 0.0f);

            // Rebuild VolumeProfile cleanly & persist sub-assets via AssetDatabase.AddObjectToAsset (fixes {fileID: 0}!)
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath) != null || File.Exists(VolumeProfilePath))
            {
                AssetDatabase.DeleteAsset(VolumeProfilePath);
            }
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            Tonemapping tonemap = AddPersistentVolumeComponent<Tonemapping>(profile);
            tonemap.mode.Override(TonemappingMode.ACES);

            Bloom bloom = AddPersistentVolumeComponent<Bloom>(profile);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.72f);
            bloom.scatter.Override(0.72f);
            bloom.highQualityFiltering.Override(true);

            Vignette vignette = AddPersistentVolumeComponent<Vignette>(profile);
            vignette.color.Override(new Color(0.01f, 0.01f, 0.015f, 1.0f));
            vignette.intensity.Override(0.42f);
            vignette.smoothness.Override(0.62f);

            ColorAdjustments colorAdj = AddPersistentVolumeComponent<ColorAdjustments>(profile);
            colorAdj.postExposure.Override(0.15f);
            colorAdj.contrast.Override(18.0f);
            colorAdj.saturation.Override(-26.0f);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
            sb.AppendLine($"VolumeProfile Components Valid: {profile.components.Count}/4 (ACES, Bloom, Vignette, ColorAdjustments)");

            var volGo = new GameObject("Global Volume", typeof(Volume));
            Volume vol = volGo.GetComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            // Spawn PF_Aeron
            GameObject aeronInst = (GameObject)PrefabUtility.InstantiatePrefab(aeronPrefab);
            aeronInst.name = "Aeron";
            aeronInst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Animator aeronAnim = aeronInst.GetComponent<Animator>();
            AeronShadowVFXController aeronVfx = aeronInst.GetComponent<AeronShadowVFXController>();
            AeronSwordGroundSparkController sparkCtrl = aeronInst.GetComponent<AeronSwordGroundSparkController>();
            SkinnedMeshRenderer aeronSmr = aeronInst.GetComponentInChildren<SkinnedMeshRenderer>();
            float height = aeronSmr != null ? aeronSmr.bounds.size.y : 1.0f;

            // Main Camera with URP PostProcessing ON + Heroic Low-Angle Orbit Camera
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(AeronPreviewOrbitCamera));
            camGo.tag = "MainCamera";
            Camera cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.018f, 0.020f, 0.026f, 1.0f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 100.0f;
            UniversalAdditionalCameraData camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;

            AeronPreviewOrbitCamera orbitCam = camGo.GetComponent<AeronPreviewOrbitCamera>();
            orbitCam.ConfigureTarget(aeronInst.transform, new Vector3(0.0f, 0.56f * height, 0.0f), 2.08f * height);

            // EventSystem using InputSystemUIInputModule
            var evGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            InputSystemUIInputModule uiInput = evGo.GetComponent<InputSystemUIInputModule>();
            uiInput.AssignDefaultActions();

            // Build Minimal Overlay Preview UI & Wire Persistent Listeners
            var ctrlGo = new GameObject("PreviewController", typeof(AeronAnimPreviewController));
            AeronAnimPreviewController previewCtrl = ctrlGo.GetComponent<AeronAnimPreviewController>();

            BuildPreviewCanvasUI(previewCtrl, aeronAnim, aeronInst.transform, aeronVfx, sparkCtrl, orbitCam, clips);

            EditorSceneManager.SaveScene(sc, PreviewScenePath);
            if (openSceneInEditor)
            {
                EditorSceneManager.OpenScene(PreviewScenePath, OpenSceneMode.Single);
            }
            sb.AppendLine($"Preview Scene Saved: {PreviewScenePath}");
        }

        private static void BuildPreviewCanvasUI(
            AeronAnimPreviewController previewCtrl,
            Animator aeronAnim,
            Transform aeronRoot,
            AeronShadowVFXController aeronVfx,
            AeronSwordGroundSparkController sparkCtrl,
            AeronPreviewOrbitCamera orbitCam,
            List<ClipEntryInternal> clips)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 14);

            var canvasGo = new GameObject("PreviewUI_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            // Left Sidebar Panel
            GameObject panelGo = CreatePanel("SidebarPanel", canvasGo.transform, new Vector2(0.0f, 0.0f), new Vector2(0.0f, 1.0f), new Vector2(16.0f, 16.0f), new Vector2(360.0f, -16.0f), new Color(0.07f, 0.08f, 0.11f, 0.88f));

            Text titleTxt = CreateText("Title", panelGo.transform, font, 16, FontStyle.Bold, new Color(0.95f, 0.97f, 1.0f, 1.0f), new Vector2(12, -12), new Vector2(320, 26), "AERON ANIMATION PREVIEW");
            Text headerTxt = CreateText("ActiveClipText", panelGo.transform, font, 13, FontStyle.Bold, new Color(0.55f, 0.80f, 1.0f, 1.0f), new Vector2(12, -40), new Vector2(320, 22), "Loading...");
            Text statusTxt = CreateText("StatusText", panelGo.transform, font, 12, FontStyle.Normal, new Color(0.80f, 0.83f, 0.89f, 1.0f), new Vector2(12, -64), new Vector2(320, 38), "Controls: RMB Drag = Orbit | Scroll = Zoom | R = Reset");

            // Transport & VFX Buttons Grid (2 rows x 3 columns)
            CreateButton("Btn_Prev", panelGo.transform, font, "< Prev [A]", new Vector2(12, -108), new Vector2(102, 30), out _, btn => UnityEventTools.AddPersistentListener(btn.onClick, previewCtrl.PrevClip));
            CreateButton("Btn_PlayPause", panelGo.transform, font, "Pause [Space]", new Vector2(120, -108), new Vector2(104, 30), out Text playLbl, btn => UnityEventTools.AddPersistentListener(btn.onClick, previewCtrl.TogglePlayPause));
            CreateButton("Btn_Next", panelGo.transform, font, "Next [D] >", new Vector2(230, -108), new Vector2(102, 30), out _, btn => UnityEventTools.AddPersistentListener(btn.onClick, previewCtrl.NextClip));

            CreateButton("Btn_Smoke", panelGo.transform, font, "Smoke: ON [V]", new Vector2(12, -144), new Vector2(104, 30), out Text smokeLbl, btn => UnityEventTools.AddPersistentListener(btn.onClick, previewCtrl.ToggleSmokeVFX));
            CreateButton("Btn_Speed", panelGo.transform, font, "Speed: 1x [S]", new Vector2(122, -144), new Vector2(102, 30), out Text speedLbl, btn => UnityEventTools.AddPersistentListener(btn.onClick, previewCtrl.CycleSpeed));
            CreateButton("Btn_ResetCam", panelGo.transform, font, "Cam Reset [R]", new Vector2(230, -144), new Vector2(102, 30), out _, btn => UnityEventTools.AddPersistentListener(btn.onClick, previewCtrl.ResetCamera));

            CreateButton("Btn_LoopToggle", panelGo.transform, font, "Auto-Replay: ON", new Vector2(12, -180), new Vector2(156, 26), out Text loopLbl, btn => UnityEventTools.AddPersistentListener(btn.onClick, previewCtrl.ToggleAutoReplay));
            CreateButton("Btn_GroundSkim", panelGo.transform, font, "Ground Skim: OFF [G]", new Vector2(174, -180), new Vector2(158, 26), out Text skimLbl, btn => UnityEventTools.AddPersistentListener(btn.onClick, previewCtrl.ToggleGroundSkim));

            // Top-Right Return to Main Menu Button (for seamless WebGL & portfolio navigation)
            var backPanelGo = CreatePanel("MainMenuReturnPanel", canvasGo.transform, new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(-216.0f, -58.0f), new Vector2(-16.0f, -16.0f), new Color(0.05f, 0.06f, 0.09f, 0.86f));
            CreateButton("Btn_ReturnMainMenu", backPanelGo.transform, font, "< Main Menu [ESC]", new Vector2(6, -6), new Vector2(188, 30), out _, btn => UnityEventTools.AddPersistentListener(btn.onClick, previewCtrl.ReturnToMainMenu));

            // ScrollRect for Clip List
            GameObject scrollGo = CreatePanel("ClipScrollView", panelGo.transform, new Vector2(0.0f, 0.0f), new Vector2(1.0f, 1.0f), new Vector2(12.0f, 44.0f), new Vector2(-12.0f, -214.0f), new Color(0.04f, 0.05f, 0.07f, 0.72f));
            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28.0f;

            var vpGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            vpGo.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = vpGo.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = Vector2.zero;
            vpRt.offsetMax = Vector2.zero;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(vpGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0.0f, 1.0f);
            contentRt.anchorMax = new Vector2(1.0f, 1.0f);
            contentRt.pivot = new Vector2(0.5f, 1.0f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            VerticalLayoutGroup vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4.0f;
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sr.viewport = vpRt;
            sr.content = contentRt;

            // Camera Help Footer inside Sidebar bottom
            var footerGo = new GameObject("CamHint", typeof(RectTransform), typeof(Text));
            footerGo.transform.SetParent(panelGo.transform, false);
            RectTransform fRt = footerGo.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0, 0);
            fRt.anchorMax = new Vector2(1, 0);
            fRt.offsetMin = new Vector2(12, 10);
            fRt.offsetMax = new Vector2(-12, 38);
            Text fTxt = footerGo.GetComponent<Text>();
            fTxt.font = font;
            fTxt.fontSize = 11;
            fTxt.color = new Color(0.68f, 0.72f, 0.80f, 1.0f);
            fTxt.text = "Right-Mouse Drag: Orbit  |  Wheel: Zoom  |  A/D: Switch";

            var serializedClips = new List<AeronAnimPreviewController.PreviewClipItem>(clips.Count);
            for (int i = 0; i < clips.Count; i++)
            {
                serializedClips.Add(new AeronAnimPreviewController.PreviewClipItem
                {
                    ClipName = clips[i].ClipName,
                    Category = clips[i].Category,
                    IsLooping = clips[i].IsLooping,
                });
            }

            previewCtrl.SetClipsAndRefs(
                aeronAnim, aeronRoot, aeronVfx, sparkCtrl, orbitCam,
                headerTxt, statusTxt, playLbl, smokeLbl, speedLbl, loopLbl, skimLbl,
                contentRt, serializedClips);
            EditorUtility.SetDirty(previewCtrl);
            _ = titleTxt;
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            go.GetComponent<Image>().color = col;
            return go;
        }

        private static Text CreateText(string name, Transform parent, Font font, int size, FontStyle style, Color col, Vector2 anchoredPosTopLeft, Vector2 boxSize, string content)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.0f, 1.0f);
            rt.anchorMax = new Vector2(0.0f, 1.0f);
            rt.pivot = new Vector2(0.0f, 1.0f);
            rt.anchoredPosition = anchoredPosTopLeft;
            rt.sizeDelta = boxSize;

            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.color = col;
            txt.text = content;
            return txt;
        }

        private static void CreateButton(string name, Transform parent, Font font, string labelText, Vector2 posTopLeft, Vector2 size, out Text labelOut, Action<Button> wireAction)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.0f, 1.0f);
            rt.anchorMax = new Vector2(0.0f, 1.0f);
            rt.pivot = new Vector2(0.0f, 1.0f);
            rt.anchoredPosition = posTopLeft;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            img.color = new Color(0.20f, 0.25f, 0.34f, 0.96f);

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            wireAction?.Invoke(btn);

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            lblGo.transform.SetParent(go.transform, false);
            RectTransform lRt = lblGo.GetComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = Vector2.zero;

            labelOut = lblGo.GetComponent<Text>();
            labelOut.font = font;
            labelOut.fontSize = 12;
            labelOut.alignment = TextAnchor.MiddleCenter;
            labelOut.color = Color.white;
            labelOut.text = labelText;
        }

        private static T AddPersistentVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T comp = profile.Add<T>(true);
            comp.active = true;
            comp.name = typeof(T).Name;
            if (!AssetDatabase.Contains(comp))
            {
                AssetDatabase.AddObjectToAsset(comp, profile);
            }
            return comp;
        }

        private static Cubemap GetOrCreateNoirReflectionCubemap()
        {
            Cubemap existing = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionCubemapPath);
            if (existing != null) AssetDatabase.DeleteAsset(ReflectionCubemapPath);

            const int res = 128;
            var cube = new Cubemap(res, TextureFormat.RGBA32, true);
            Color[] pixels = new Color[res * res];
            CubemapFace[] faces =
            {
                CubemapFace.PositiveX, CubemapFace.NegativeX,
                CubemapFace.PositiveY, CubemapFace.NegativeY,
                CubemapFace.PositiveZ, CubemapFace.NegativeZ,
            };

            for (int f = 0; f < faces.Length; f++)
            {
                CubemapFace face = faces[f];
                for (int y = 0; y < res; y++)
                {
                    float v = (y + 0.5f) / res;
                    for (int x = 0; x < res; x++)
                    {
                        float u = (x + 0.5f) / res;
                        // Dark charcoal studio base + razor-thin overhead & side white softbox strips for katana ha sheen!
                        float baseVal = 0.04f;
                        if (face == CubemapFace.PositiveY)
                        {
                            float strip = Mathf.Exp(-Mathf.Pow((v - 0.5f) / 0.14f, 2.0f));
                            baseVal += 0.95f * strip;
                        }
                        else if (face == CubemapFace.PositiveZ || face == CubemapFace.NegativeZ || face == CubemapFace.PositiveX || face == CubemapFace.NegativeX)
                        {
                            float hStrip = Mathf.Exp(-Mathf.Pow((v - 0.68f) / 0.055f, 2.0f)) * 0.92f;
                            float vStrip = Mathf.Exp(-Mathf.Pow((u - 0.30f) / 0.06f, 2.0f)) * 0.45f;
                            baseVal += hStrip + vStrip;
                        }
                        float c = Mathf.Clamp01(baseVal);
                        pixels[y * res + x] = new Color(c * 0.96f, c * 0.98f, c, 1.0f);
                    }
                }
                cube.SetPixels(pixels, face);
            }
            cube.Apply(true, false);
            AssetDatabase.CreateAsset(cube, ReflectionCubemapPath);
            return cube;
        }

        private static Mesh GetOrCreateDiamondShardMesh()
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(ShardMeshPath);
            if (existing != null) return existing;

            string dir = Path.GetDirectoryName(ShardMeshPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            // Razor-sharp 8-triangle octahedron (matching Blender SM_ObsidianDiamondShard, zero bowtie!)
            Vector3[] raw =
            {
                new Vector3( 0.42f,  0.00f,  0.00f), new Vector3( 0.00f,  0.00f,  0.42f), new Vector3( 0.00f,  1.00f,  0.00f),
                new Vector3( 0.00f,  0.00f,  0.42f), new Vector3(-0.42f,  0.00f,  0.00f), new Vector3( 0.00f,  1.00f,  0.00f),
                new Vector3(-0.42f,  0.00f,  0.00f), new Vector3( 0.00f,  0.00f, -0.42f), new Vector3( 0.00f,  1.00f,  0.00f),
                new Vector3( 0.00f,  0.00f, -0.42f), new Vector3( 0.42f,  0.00f,  0.00f), new Vector3( 0.00f,  1.00f,  0.00f),

                new Vector3( 0.00f,  0.00f,  0.42f), new Vector3( 0.42f,  0.00f,  0.00f), new Vector3( 0.00f, -1.00f,  0.00f),
                new Vector3(-0.42f,  0.00f,  0.00f), new Vector3( 0.00f,  0.00f,  0.42f), new Vector3( 0.00f, -1.00f,  0.00f),
                new Vector3( 0.00f,  0.00f, -0.42f), new Vector3(-0.42f,  0.00f,  0.00f), new Vector3( 0.00f, -1.00f,  0.00f),
                new Vector3( 0.42f,  0.00f,  0.00f), new Vector3( 0.00f,  0.00f, -0.42f), new Vector3( 0.00f, -1.00f,  0.00f),
            };
            int[] tris = new int[raw.Length];
            for (int i = 0; i < tris.Length; i++) tris[i] = i;

            var mesh = new Mesh { name = "SM_ObsidianDiamondShard" };
            mesh.vertices = raw;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, ShardMeshPath);
            return mesh;
        }

        private static ParticleSystem CreateDiamondShardEmitter(Transform parent, Mesh shardMesh, Material matShard, float hScale)
        {
            var go = new GameObject("PS_ObsidianShards");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * (0.50f * hScale);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.duration = 4.0f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 5.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f * hScale, 0.08f * hScale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f * hScale, 0.038f * hScale);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0.0f, Mathf.PI * 2.0f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            main.gravityModifier = -0.012f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 18;

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 4.5f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = 0.34f * hScale;
            shape.donutRadius = 0.14f * hScale;
            shape.rotation = new Vector3(90.0f, 0.0f, 0.0f);

            ParticleSystem.RotationOverLifetimeModule rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.separateAxes = true;
            rot.y = new ParticleSystem.MinMaxCurve(-0.85f, 0.85f);

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1.0f, new AnimationCurve(
                new Keyframe(0.0f, 0.0f),
                new Keyframe(0.15f, 1.0f),
                new Keyframe(0.85f, 1.0f),
                new Keyframe(1.0f, 0.0f)));

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            psr.mesh = shardMesh;
            psr.sharedMaterial = matShard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        private static AeronShadowRibbonVFX CreateShadowRibbons(Transform parent, Transform anchorRoot, Material matRibbon, float hScale)
        {
            var holder = new GameObject("ShadowInkRibbons");
            holder.transform.SetParent(parent, false);
            AeronShadowRibbonVFX ctrl = holder.AddComponent<AeronShadowRibbonVFX>();

            AnimationCurve taper = new AnimationCurve(
                new Keyframe(0.0f, 0.006f * hScale),
                new Keyframe(0.28f, 0.088f * hScale),
                new Keyframe(0.65f, 0.072f * hScale),
                new Keyframe(1.0f, 0.005f * hScale));

            var cfgs = new AeronShadowRibbonVFX.RibbonConfig[3];
            (string name, Vector3 offset, float hSpan, float amp, float depth, float phase, float spd, float side)[] defs =
            {
                ("Ribbon_LeftSweep",  new Vector3(-0.08f, 0.34f, -0.05f) * hScale, 0.72f * hScale, 0.24f * hScale, 0.14f * hScale, 0.0f, 1.05f, -1.0f),
                ("Ribbon_RightSweep", new Vector3( 0.07f, 0.28f, -0.06f) * hScale, 0.62f * hScale, 0.21f * hScale, 0.16f * hScale, 2.2f, 0.88f,  1.0f),
                ("Ribbon_LowerMist",  new Vector3( 0.00f, 0.02f, -0.05f) * hScale, 0.32f * hScale, 0.28f * hScale, 0.12f * hScale, 4.1f, 0.72f, -1.0f),
            };

            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                var go = new GameObject(d.name);
                go.transform.SetParent(holder.transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = matRibbon;
                lr.widthCurve = taper;
                lr.widthMultiplier = 1.0f;
                lr.numCapVertices = 2;
                lr.numCornerVertices = 2;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.useWorldSpace = true;

                cfgs[i] = new AeronShadowRibbonVFX.RibbonConfig
                {
                    Line = lr,
                    AnchorLocalOffset = d.offset,
                    HeightSpan = d.hSpan,
                    SwayAmplitude = d.amp,
                    DepthOffset = d.depth,
                    PhaseOffset = d.phase,
                    Speed = d.spd,
                    SideSign = d.side,
                };
            }

            ctrl.Configure(anchorRoot, cfgs, 18);
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static Transform FindDeepChild(Transform parent, string targetName)
        {
            if (parent.name == targetName) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform res = FindDeepChild(parent.GetChild(i), targetName);
                if (res != null) return res;
            }
            return null;
        }
    }
}
