using System;
using System.IO;
using System.Text;
using AetherBlade.Aeron;
using AetherBlade.Audio;
using AetherBlade.Camera;
using AetherBlade.Combat;
using AetherBlade.Movement;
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
    /// Builds the bright daylight architectural courtyard sandbox scene, procedural grid floor texture,
    /// URP post-processing volume, training dummies, Elden Ring third-person camera rig, and minimal HUD.
    /// </summary>
    internal static class AeronSandboxEnvironmentBuilder
    {
        private const string SandboxFloorGridTexPath = "Assets/_Project/Materials/TEX_SandboxFloorGrid.png";
        private const string SandboxFloorMatPath = "Assets/_Project/Materials/MAT_SandboxFloor.mat";
        private const string SandboxPillarMatPath = "Assets/_Project/Materials/MAT_SandboxPillar.mat";
        private const string SandboxDummyMatPath = "Assets/_Project/Materials/MAT_SandboxDummy.mat";
        private const string SandboxVolumeProfilePath = "Assets/_Project/ScriptableObjects/SandboxVolumeProfile.asset";

        public static void BuildSandboxScene(
            GameObject playerPrefab,
            string sandboxScenePath,
            float capsuleSkinWidth,
            AudioClip windBedLoop,
            AudioClip[] ambientOneShots,
            bool openSceneInEditor,
            StringBuilder sb)
        {
            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Bright overcast architectural courtyard lighting so Aeron's pitch-black shadow silhouette & white halo pop clearly
            Color skyMistColor = new Color(0.70f, 0.76f, 0.84f, 1.0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.74f, 0.80f, 0.88f, 1.0f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.62f, 0.68f, 1.0f);
            RenderSettings.ambientGroundColor = new Color(0.38f, 0.40f, 0.44f, 1.0f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = skyMistColor;
            RenderSettings.fogDensity = 0.0055f;

            BuildSandboxMaterials(out Material matFloor, out Material matPillar, out Material matDummy);
            VolumeProfile profile = BuildOrUpdateSandboxVolumeProfile();

            BuildArenaGeometry(matFloor, matPillar);
            BuildLightingAndVolume(profile);
            bool hasAmbience = BuildEnvironmentAmbience(windBedLoop, ambientOneShots);

            // Spawn PF_Aeron_Player aligned to skinWidth so grounded soles sit flush at Y=0
            GameObject playerInst = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            playerInst.name = "Aeron_Player";
            playerInst.transform.SetPositionAndRotation(new Vector3(0.0f, capsuleSkinWidth, 0.0f), Quaternion.identity);

            Animator playerAnim = playerInst.GetComponentInChildren<Animator>(true);
            AeronMovementController moveCtrl = playerInst.GetComponent<AeronMovementController>();
            AeronCombatController combatCtrl = playerInst.GetComponent<AeronCombatController>();
            MovementInputReader inputReader = playerInst.GetComponent<MovementInputReader>();
            AeronSwordGroundSparkController sparkCtrl = playerInst.GetComponentInChildren<AeronSwordGroundSparkController>(true);

            // Training Dummies positioned in front of Aeron for combo hitbox & auto-lock testing
            CreateTrainingDummy("TrainingDummy_A", "Void Dummy A", new Vector3(0.0f, 0.0f, 4.2f), matDummy);
            CreateTrainingDummy("TrainingDummy_B", "Void Dummy B", new Vector3(3.1f, 0.0f, 5.4f), matDummy);

            // Elden Ring / AAA Third-Person Follow Camera
            var camGo = new GameObject("Main Camera", typeof(UnityEngine.Camera), typeof(AudioListener), typeof(AeronFollowCamera));
            camGo.tag = "MainCamera";
            UnityEngine.Camera cam = camGo.GetComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = skyMistColor;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 160.0f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            // EventSystem
            var evGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            evGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

            AeronFollowCamera followCam = camGo.GetComponent<AeronFollowCamera>();
            RectTransform lockOnReticle = BuildSandboxHud(moveCtrl, combatCtrl, followCam, playerAnim, sparkCtrl);

            // Hollow Knight-style Pause Menu overlay + SceneTransitionFader (WebGL PointerLock safe)
            AeronHollowUiBuilder.BuildPauseMenuInSandbox(followCam, combatCtrl, sb);

            WireCameraAndPlayerReferences(followCam, playerInst, moveCtrl, combatCtrl, inputReader, lockOnReticle, camGo.transform);
            AppendMovementAudit(playerInst, playerAnim, sb);

            EditorSceneManager.SaveScene(sc, sandboxScenePath);
            if (openSceneInEditor)
            {
                EditorSceneManager.OpenScene(sandboxScenePath, OpenSceneMode.Single);
            }

            sb.AppendLine($"Sandbox Scene: {sandboxScenePath} (BrightDaylight=True, TrainingDummies=2, FreeLookAttack=True, Ambience={hasAmbience})");
        }

        private static bool BuildEnvironmentAmbience(AudioClip windBedLoop, AudioClip[] ambientOneShots)
        {
            var ambGo = new GameObject("Environment_Ambience");
            EnvironmentAmbienceController ctrl = ambGo.AddComponent<EnvironmentAmbienceController>();

            var so = new SerializedObject(ctrl);
            so.FindProperty("m_WindBedLoop").objectReferenceValue = windBedLoop;
            SerializedProperty oneShotsProp = so.FindProperty("m_AmbientOneShots");
            int count = ambientOneShots != null ? ambientOneShots.Length : 0;
            oneShotsProp.arraySize = count;
            for (int i = 0; i < count; i++)
            {
                oneShotsProp.GetArrayElementAtIndex(i).objectReferenceValue = ambientOneShots[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            return windBedLoop != null;
        }

        private static void BuildArenaGeometry(Material matFloor, Material matPillar)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "ArenaFloor";
            floor.transform.position = new Vector3(0.0f, -0.25f, 0.0f);
            floor.transform.localScale = new Vector3(80.0f, 0.50f, 80.0f);
            if (matFloor != null) floor.GetComponent<MeshRenderer>().sharedMaterial = matFloor;

            CreateObstacle("Pillar_NW", new Vector3(-8.0f, 2.0f, 10.0f), new Vector3(2.0f, 4.0f, 2.0f), matPillar);
            CreateObstacle("Pillar_NE", new Vector3(8.0f, 2.0f, 10.0f), new Vector3(2.0f, 4.0f, 2.0f), matPillar);
            CreateObstacle("Pillar_SW", new Vector3(-12.0f, 2.0f, -8.0f), new Vector3(2.0f, 4.0f, 2.0f), matPillar);
            CreateObstacle("Pillar_SE", new Vector3(12.0f, 2.0f, -8.0f), new Vector3(2.0f, 4.0f, 2.0f), matPillar);
            CreateObstacle("Monolith_CenterFar", new Vector3(0.0f, 2.5f, 22.0f), new Vector3(6.0f, 5.0f, 1.5f), matPillar);
        }

        private static void BuildLightingAndVolume(VolumeProfile profile)
        {
            var keyGo = new GameObject("Directional Light (Key)", typeof(Light));
            Light keyLight = keyGo.GetComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(1.0f, 0.98f, 0.95f, 1.0f);
            keyLight.intensity = 2.25f;
            keyLight.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(48.0f, -32.0f, 0.0f);

            var rimGo = new GameObject("Directional Light (Fill)", typeof(Light));
            Light rimLight = rimGo.GetComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.84f, 0.91f, 1.0f, 1.0f);
            rimLight.intensity = 0.95f;
            rimLight.shadows = LightShadows.None;
            rimGo.transform.rotation = Quaternion.Euler(26.0f, 148.0f, 0.0f);

            if (profile != null)
            {
                var volGo = new GameObject("Global Volume", typeof(Volume));
                Volume vol = volGo.GetComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }
        }

        private static void WireCameraAndPlayerReferences(
            AeronFollowCamera followCam,
            GameObject playerInst,
            AeronMovementController moveCtrl,
            AeronCombatController combatCtrl,
            MovementInputReader inputReader,
            RectTransform lockOnReticle,
            Transform camTransform)
        {
            followCam.Configure(playerInst.transform, moveCtrl, inputReader, lockOnReticle);
            var soCam = new SerializedObject(followCam);
            soCam.FindProperty("m_Target").objectReferenceValue = playerInst.transform;
            soCam.FindProperty("m_MovementController").objectReferenceValue = moveCtrl;
            soCam.FindProperty("m_InputReader").objectReferenceValue = inputReader;
            soCam.FindProperty("m_LockOnReticle").objectReferenceValue = lockOnReticle;
            soCam.ApplyModifiedPropertiesWithoutUndo();

            var soMove = new SerializedObject(moveCtrl);
            soMove.FindProperty("m_CameraTransform").objectReferenceValue = camTransform;
            soMove.FindProperty("m_FollowCamera").objectReferenceValue = followCam;
            soMove.ApplyModifiedPropertiesWithoutUndo();

            if (combatCtrl != null)
            {
                var soCombat = new SerializedObject(combatCtrl);
                soCombat.FindProperty("m_FollowCamera").objectReferenceValue = followCam;
                soCombat.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildSandboxMaterials(out Material matFloor, out Material matPillar, out Material matDummy)
        {
            Texture2D gridTex = BuildOrLoadSandboxGridTexture();
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");

            matFloor = GetOrCreateLitMaterial(SandboxFloorMatPath, urpLit);
            matFloor.SetTexture("_BaseMap", gridTex);
            matFloor.mainTexture = gridTex;
            matFloor.SetTextureScale("_BaseMap", new Vector2(40.0f, 40.0f));
            matFloor.SetColor("_BaseColor", new Color(0.84f, 0.87f, 0.91f, 1.0f));
            matFloor.SetFloat("_Smoothness", 0.18f);
            matFloor.SetFloat("_Metallic", 0.0f);
            EditorUtility.SetDirty(matFloor);

            matPillar = GetOrCreateLitMaterial(SandboxPillarMatPath, urpLit);
            matPillar.SetColor("_BaseColor", new Color(0.62f, 0.66f, 0.72f, 1.0f));
            matPillar.SetFloat("_Smoothness", 0.22f);
            matPillar.SetFloat("_Metallic", 0.05f);
            EditorUtility.SetDirty(matPillar);

            matDummy = GetOrCreateLitMaterial(SandboxDummyMatPath, urpLit);
            matDummy.SetColor("_BaseColor", new Color(0.48f, 0.51f, 0.57f, 1.0f));
            matDummy.SetFloat("_Smoothness", 0.38f);
            matDummy.SetFloat("_Metallic", 0.18f);
            matDummy.EnableKeyword("_EMISSION");
            matDummy.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(matDummy);
        }

        private static Material GetOrCreateLitMaterial(string assetPath, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }

            return mat;
        }

        private static Texture2D BuildOrLoadSandboxGridTexture()
        {
            const int size = 512;
            if (!File.Exists(SandboxFloorGridTexPath))
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color tileA = new Color(0.82f, 0.85f, 0.89f, 1.0f);
                Color tileB = new Color(0.77f, 0.80f, 0.85f, 1.0f);
                Color minorLine = new Color(0.66f, 0.70f, 0.76f, 1.0f);
                Color majorLine = new Color(0.54f, 0.59f, 0.66f, 1.0f);

                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    bool isMajorY = y < 4 || y >= size - 4;
                    bool isMinorY = Math.Abs(y - size / 2) < 2;
                    int cellY = y < size / 2 ? 0 : 1;

                    for (int x = 0; x < size; x++)
                    {
                        bool isMajorX = x < 4 || x >= size - 4;
                        bool isMinorX = Math.Abs(x - size / 2) < 2;
                        int cellX = x < size / 2 ? 0 : 1;

                        Color c = ((cellX + cellY) % 2 == 0) ? tileA : tileB;
                        if (isMinorX || isMinorY) c = minorLine;
                        if (isMajorX || isMajorY) c = majorLine;
                        pixels[y * size + x] = c;
                    }
                }

                tex.SetPixels(pixels);
                tex.Apply();

                File.WriteAllBytes(SandboxFloorGridTexPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(SandboxFloorGridTexPath, ImportAssetOptions.ForceSynchronousImport);

                TextureImporter ti = AssetImporter.GetAtPath(SandboxFloorGridTexPath) as TextureImporter;
                if (ti != null)
                {
                    ti.sRGBTexture = true;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.anisoLevel = 8;
                    ti.SaveAndReimport();
                }
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(SandboxFloorGridTexPath);
        }

        private static VolumeProfile BuildOrUpdateSandboxVolumeProfile()
        {
            VolumeProfile vp = AssetDatabase.LoadAssetAtPath<VolumeProfile>(SandboxVolumeProfilePath);
            if (vp == null)
            {
                vp = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(vp, SandboxVolumeProfilePath);
            }

            if (!vp.TryGet(out Tonemapping tone)) tone = vp.Add<Tonemapping>(true);
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;

            if (!vp.TryGet(out Bloom bloom)) bloom = vp.Add<Bloom>(true);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.25f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.35f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;

            if (!vp.TryGet(out Vignette vig)) vig = vp.Add<Vignette>(true);
            vig.intensity.overrideState = true;
            vig.intensity.value = 0.10f;
            vig.smoothness.overrideState = true;
            vig.smoothness.value = 0.35f;

            if (!vp.TryGet(out ColorAdjustments adj)) adj = vp.Add<ColorAdjustments>(true);
            adj.postExposure.overrideState = true;
            adj.postExposure.value = 0.18f;
            adj.contrast.overrideState = true;
            adj.contrast.value = 6.0f;

            EditorUtility.SetDirty(vp);
            return vp;
        }

        private static void CreateTrainingDummy(string goName, string displayName, Vector3 worldPos, Material baseMat)
        {
            var root = new GameObject(goName);
            root.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0.0f, 180.0f, 0.0f));

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.radius = 0.42f;
            col.height = 1.95f;
            col.center = new Vector3(0.0f, 0.975f, 0.0f);

            var visualPivot = new GameObject("VisualPivot");
            visualPivot.transform.SetParent(root.transform, false);

            CreateDummyPart("Pedestal", PrimitiveType.Cylinder, visualPivot.transform, new Vector3(0.0f, 0.08f, 0.0f), new Vector3(0.75f, 0.08f, 0.75f), baseMat);
            CreateDummyPart("Torso", PrimitiveType.Capsule, visualPivot.transform, new Vector3(0.0f, 0.96f, 0.0f), new Vector3(0.56f, 0.68f, 0.56f), baseMat);
            CreateDummyPart("Shoulders", PrimitiveType.Cube, visualPivot.transform, new Vector3(0.0f, 1.32f, 0.0f), new Vector3(0.95f, 0.16f, 0.24f), baseMat);
            CreateDummyPart("Head", PrimitiveType.Sphere, visualPivot.transform, new Vector3(0.0f, 1.72f, 0.0f), new Vector3(0.32f, 0.34f, 0.32f), baseMat);

            var lockOnGo = new GameObject("LockOnPoint");
            lockOnGo.transform.SetParent(visualPivot.transform, false);
            lockOnGo.transform.localPosition = new Vector3(0.0f, 1.12f, 0.0f);

            Renderer[] rends = visualPivot.GetComponentsInChildren<Renderer>(true);
            CombatTrainingDummy dummy = root.AddComponent<CombatTrainingDummy>();
            dummy.Configure(displayName, lockOnGo.transform, visualPivot.transform, rends);

            var soDummy = new SerializedObject(dummy);
            soDummy.FindProperty("m_DisplayName").stringValue = displayName;
            soDummy.FindProperty("m_LockOnPoint").objectReferenceValue = lockOnGo.transform;
            soDummy.FindProperty("m_VisualPivot").objectReferenceValue = visualPivot.transform;
            SerializedProperty rProp = soDummy.FindProperty("m_FlashRenderers");
            rProp.arraySize = rends.Length;
            for (int i = 0; i < rends.Length; i++)
            {
                rProp.GetArrayElementAtIndex(i).objectReferenceValue = rends[i];
            }
            soDummy.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CreateDummyPart(
            string name,
            PrimitiveType primitive,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = localScale;
            if (mat != null) part.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void CreateObstacle(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static RectTransform BuildSandboxHud(
            AeronMovementController moveCtrl,
            AeronCombatController combatCtrl,
            AeronFollowCamera followCam,
            Animator anim,
            AeronSwordGroundSparkController sparkCtrl)
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 14);

            var canvasGo = new GameObject("SandboxHUD_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);

            var panelGo = new GameObject("TopBar", typeof(RectTransform), typeof(Image));
            panelGo.transform.SetParent(canvasGo.transform, false);
            RectTransform pRt = panelGo.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.0f, 1.0f);
            pRt.anchorMax = new Vector2(0.0f, 1.0f);
            pRt.pivot = new Vector2(0.0f, 1.0f);
            pRt.anchoredPosition = new Vector2(18.0f, -18.0f);
            pRt.sizeDelta = new Vector2(1060.0f, 84.0f);
            panelGo.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.07f, 0.82f);

            var txtGo = new GameObject("StatusText", typeof(RectTransform), typeof(Text));
            txtGo.transform.SetParent(panelGo.transform, false);
            RectTransform tRt = txtGo.GetComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(14.0f, 8.0f);
            tRt.offsetMax = new Vector2(-14.0f, -8.0f);

            Text txt = txtGo.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = 15;
            txt.color = new Color(0.92f, 0.95f, 0.99f, 1.0f);
            txt.alignment = TextAnchor.MiddleLeft;
            txt.text = "Initializing Aeron Combat & Hover Sandbox...";

            var reticleGo = new GameObject("LockOnReticle", typeof(RectTransform), typeof(Image));
            reticleGo.transform.SetParent(canvasGo.transform, false);
            RectTransform retRt = reticleGo.GetComponent<RectTransform>();
            retRt.sizeDelta = new Vector2(18.0f, 18.0f);
            retRt.localRotation = Quaternion.Euler(0.0f, 0.0f, 45.0f);
            Image retOuter = reticleGo.GetComponent<Image>();
            retOuter.color = new Color(0.05f, 0.05f, 0.07f, 0.80f);
            retOuter.raycastTarget = false;

            var innerDotGo = new GameObject("InnerCore", typeof(RectTransform), typeof(Image));
            innerDotGo.transform.SetParent(reticleGo.transform, false);
            RectTransform innerRt = innerDotGo.GetComponent<RectTransform>();
            innerRt.anchorMin = new Vector2(0.5f, 0.5f);
            innerRt.anchorMax = new Vector2(0.5f, 0.5f);
            innerRt.sizeDelta = new Vector2(10.0f, 10.0f);
            Image innerImg = innerDotGo.GetComponent<Image>();
            innerImg.color = new Color(1.0f, 1.0f, 1.0f, 0.98f);
            innerImg.raycastTarget = false;
            reticleGo.SetActive(false);

            MovementDebugHud hud = canvasGo.AddComponent<MovementDebugHud>();
            hud.Configure(moveCtrl, anim, sparkCtrl, txt, combatCtrl, followCam, panelGo);
            var soHud = new SerializedObject(hud);
            soHud.FindProperty("m_Controller").objectReferenceValue = moveCtrl;
            soHud.FindProperty("m_CombatController").objectReferenceValue = combatCtrl;
            soHud.FindProperty("m_FollowCamera").objectReferenceValue = followCam;
            soHud.FindProperty("m_Animator").objectReferenceValue = anim;
            soHud.FindProperty("m_SparkController").objectReferenceValue = sparkCtrl;
            soHud.FindProperty("m_PanelRoot").objectReferenceValue = panelGo;
            soHud.FindProperty("m_StatusText").objectReferenceValue = txt;
            soHud.FindProperty("m_StartHidden").boolValue = true;
            soHud.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);

            return retRt;
        }

        private static void AppendMovementAudit(GameObject playerInst, Animator anim, StringBuilder sb)
        {
            if (playerInst == null) return;

            CharacterController cc = playerInst.GetComponent<CharacterController>();
            Transform childVisual = playerInst.transform.Find("Aeron_Visual");
            Collider[] colliders = playerInst.GetComponentsInChildren<Collider>(true);
            Rigidbody[] rigidbodies = playerInst.GetComponentsInChildren<Rigidbody>(true);

            sb.AppendLine(
                $"Audit: Scale={playerInst.transform.lossyScale}, CC={(cc != null && cc.enabled)}, " +
                $"ChildVisual={(childVisual != null)}, ChildLocalPos={(childVisual != null ? childVisual.localPosition : Vector3.zero)}, " +
                $"AnimatorOnChild={(anim != null && childVisual != null && anim.transform == childVisual)}, " +
                $"Colliders={colliders.Length}, Rigidbodies={rigidbodies.Length}");
        }
    }
}
