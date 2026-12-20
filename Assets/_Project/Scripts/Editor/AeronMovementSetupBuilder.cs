using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AetherBlade.Aeron;
using AetherBlade.Camera;
using AetherBlade.Movement;
using AetherBlade.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AetherBlade.Editor
{
    /// <summary>
    /// Generates AC_Aeron_Movement.controller (Always-Hover WASD + Shift Sprint + Brake with smooth interruptible crossfades),
    /// DefaultLocomotionConfig.asset, PF_Aeron_Player.prefab (wrapping PF_Aeron as child Aeron_Visual),
    /// and Aeron_MovementSandbox.unity.
    /// </summary>
    public static class AeronMovementSetupBuilder
    {
        private const string BaseAeronPrefabPath = "Assets/Characters/Aeron/Prefabs/PF_Aeron.prefab";
        private const string BaseAeronModelPath = "Assets/Characters/Aeron/Models/Aeron.fbx";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string MatFloorPath = "Assets/Environment/PreviewStage/MAT_PreviewFloor.mat";
        private const string VolumeProfilePath = "Assets/Environment/PreviewStage/AeronPreviewVolumeProfile.asset";

        private const string ControllerPath = "Assets/Characters/Aeron/Animations/AC_Aeron_Movement.controller";
        private const string ConfigAssetPath = "Assets/_Project/ScriptableObjects/DefaultLocomotionConfig.asset";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/PF_Aeron_Player.prefab";
        private const string SandboxScenePath = "Assets/Scenes/Aeron_MovementSandbox.unity";
        private const string AutoBuildMarkerPath = "Assets/_Project/Scripts/Editor/.movement_autobuild_pending";
        private const string ReportLogPath = "Logs/AeronMovementBuildReport.txt";

        private const string FlightAnimDir = "Assets/Characters/Aeron/Animations/EWFly";
        private const string HoverAnimDir = "Assets/Characters/Aeron/Animations/Hover";

        private static readonly string[] s_HoverFbxNames =
        {
            "Aeron_Hover_Idle",
            "Aeron_Hover_Walk_F",
            "Aeron_Hover_Walk_B",
            "Aeron_Hover_Walk_L",
            "Aeron_Hover_Walk_R",
            "Aeron_Hover_Run_F",
            "Aeron_Hover_Run_B",
            "Aeron_Hover_Run_L",
            "Aeron_Hover_Run_R",
        };

        private const float CapsuleRadius = 0.28f;
        private const float CapsuleHeight = 1.15f;
        private const float CapsuleSkinWidth = 0.02f;

        [InitializeOnLoadMethod]
        private static void CheckPendingAutoBuild()
        {
            if (Application.isBatchMode)
            {
                return;
            }
            if (!File.Exists(AutoBuildMarkerPath))
            {
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeChangedForPendingBuild;
                EditorApplication.playModeStateChanged += OnPlayModeChangedForPendingBuild;
                return;
            }

            ConsumeMarkerAndBuild();
        }

        private static void OnPlayModeChangedForPendingBuild(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.playModeStateChanged -= OnPlayModeChangedForPendingBuild;
            if (File.Exists(AutoBuildMarkerPath))
            {
                ConsumeMarkerAndBuild();
            }
        }

        private static void ConsumeMarkerAndBuild()
        {
            try
            {
                File.Delete(AutoBuildMarkerPath);
                string metaPath = AutoBuildMarkerPath + ".meta";
                if (File.Exists(metaPath)) File.Delete(metaPath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AeronMovementBuilder] Could not remove marker: {ex.Message}");
            }

            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    BuildAll(openSceneInEditor: true);
                }
            };
        }

        [MenuItem("Tools/AetherBlade/Build Aeron Movement Sandbox")]
        public static void BuildFromMenu()
        {
            BuildAll(openSceneInEditor: true);
        }

        public static void BuildAllFromBatch()
        {
            BuildAll(openSceneInEditor: false);
        }

        public static void BuildAll(bool openSceneInEditor)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== AETHERBLADE AERON MOVEMENT SETUP REPORT ===");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            EnsureDirectories();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureHoverFbxImporters(sb);

            LocomotionConfigSO config = CreateOrLoadConfig(sb);
            AnimatorController controller = BuildMovementController(sb);
            GameObject playerPrefab = BuildPlayerPrefab(controller, config, sb);
            BuildSandboxScene(playerPrefab, openSceneInEditor, sb);
            EnsureSceneInBuildSettings(SandboxScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string reportDir = Path.GetDirectoryName(ReportLogPath);
            if (!string.IsNullOrEmpty(reportDir)) Directory.CreateDirectory(reportDir);
            File.WriteAllText(ReportLogPath, sb.ToString());
            Debug.Log($"[AeronMovementBuilder] Complete!\n{sb}");
        }

        private static void EnsureDirectories()
        {
            Directory.CreateDirectory(HoverAnimDir);
            Directory.CreateDirectory("Assets/_Project/ScriptableObjects");
            Directory.CreateDirectory("Assets/_Project/Prefabs");
            Directory.CreateDirectory("Assets/Scenes");
        }

        private static void ConfigureHoverFbxImporters(StringBuilder sb)
        {
            Avatar sourceAvatar = null;
            UnityEngine.Object[] modelAssets = AssetDatabase.LoadAllAssetsAtPath(BaseAeronModelPath);
            for (int i = 0; i < modelAssets.Length; i++)
            {
                if (modelAssets[i] is Avatar av)
                {
                    sourceAvatar = av;
                    break;
                }
            }

            int configured = 0;
            for (int i = 0; i < s_HoverFbxNames.Length; i++)
            {
                string clipName = s_HoverFbxNames[i];
                string fbxPath = $"{HoverAnimDir}/{clipName}.fbx";
                if (!File.Exists(fbxPath))
                {
                    Debug.LogWarning($"[AeronMovementBuilder] Missing hover FBX: {fbxPath}");
                    continue;
                }

                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null) continue;

                bool dirty = false;
                if (importer.animationType != ModelImporterAnimationType.Generic)
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                    dirty = true;
                }
                if (sourceAvatar != null)
                {
                    if (importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther)
                    {
                        importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                        dirty = true;
                    }
                    if (importer.sourceAvatar != sourceAvatar)
                    {
                        importer.sourceAvatar = sourceAvatar;
                        dirty = true;
                    }
                }
                if (!importer.importAnimation)
                {
                    importer.importAnimation = true;
                    dirty = true;
                }
                if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
                {
                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    dirty = true;
                }

                ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
                if (defaults != null && defaults.Length > 0)
                {
                    ModelImporterClipAnimation[] existing = importer.clipAnimations;
                    bool needsClipUpdate = existing == null || existing.Length != 1 ||
                        existing[0].name != clipName || !existing[0].loopTime || !existing[0].keepOriginalPositionY;
                    if (needsClipUpdate)
                    {
                        ModelImporterClipAnimation c = defaults[0];
                        c.name = clipName;
                        c.loopTime = true;
                        c.loopPose = false;
                        c.keepOriginalPositionY = true;
                        c.keepOriginalOrientation = true;
                        c.lockRootRotation = false;
                        c.lockRootHeightY = false;
                        c.lockRootPositionXZ = false;
                        importer.clipAnimations = new[] { c };
                        dirty = true;
                    }
                }

                if (dirty)
                {
                    importer.SaveAndReimport();
                }
                configured++;
            }

            float maxArmScale = 1.0f;
            for (int i = 0; i < s_HoverFbxNames.Length; i++)
            {
                AnimationClip clip = LoadClip($"{HoverAnimDir}/{s_HoverFbxNames[i]}.fbx");
                if (clip == null) continue;
                EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
                for (int b = 0; b < bindings.Length; b++)
                {
                    if (bindings[b].path == "Armature" && bindings[b].propertyName.StartsWith("m_LocalScale.", StringComparison.Ordinal))
                    {
                        AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, bindings[b]);
                        if (curve != null && curve.length > 0)
                        {
                            float v = Mathf.Abs(curve.Evaluate(0.0f));
                            if (v > maxArmScale) maxArmScale = v;
                        }
                    }
                }
            }

            sb.AppendLine($"Hover FBX Importers Configured: {configured}/{s_HoverFbxNames.Length} (Generic Avatar={(sourceAvatar != null ? sourceAvatar.name : "Self")}, LoopTime=True, MaxArmatureScale={maxArmScale:0.000})");
        }

        private static LocomotionConfigSO CreateOrLoadConfig(StringBuilder sb)
        {
            LocomotionConfigSO cfg = AssetDatabase.LoadAssetAtPath<LocomotionConfigSO>(ConfigAssetPath);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<LocomotionConfigSO>();
                AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
            }

            // Align Aeron_Visual root flush with floor Y=0 (countering CharacterController skinWidth) so
            // our baked 16-20cm low-hover clearance in Hover/*.fbx reads accurately above the arena floor.
            float hoverVisualOffsetY = -CapsuleSkinWidth;

            cfg.DefaultStyle = LocomotionStyle.AlwaysHoverGlide;
            cfg.WalkSpeed = 1.75f;
            cfg.HoverCruiseSpeed = 3.80f;
            cfg.SprintMaxSpeed = 7.40f;
            cfg.HoverMaxTier = 2.0f;
            cfg.Acceleration = 10.5f;
            cfg.SprintAcceleration = 6.8f;
            cfg.Deceleration = 10.5f;
            cfg.BrakeDeceleration = 15.0f;
            cfg.TurnSpeedDegPerSec = 380.0f;
            cfg.BankFullAngleDeg = 42.0f;
            cfg.AnimParamSmoothing = 7.5f;
            cfg.AnimDampTime = 0.06f;
            cfg.InputDeadzone = 0.08f;
            cfg.BrakeTriggerSpeedTier = 2.65f;
            cfg.BrakeTriggerMinSpeedRatio = 0.55f;
            cfg.BrakeCooldown = 0.65f;
            cfg.GroundedVisualOffsetY = hoverVisualOffsetY;
            cfg.HoverVisualOffsetY = hoverVisualOffsetY;
            cfg.VisualHeightSmoothTime = 0.16f;
            cfg.Gravity = 22.0f;
            cfg.GroundStickVelocity = 2.0f;
            EditorUtility.SetDirty(cfg);

            sb.AppendLine(
                $"LocomotionConfig: {ConfigAssetPath} (DefaultStyle={cfg.DefaultStyle}, HoverMaxTier={cfg.HoverMaxTier:0.0}, " +
                $"HoverVisualOffsetY={cfg.HoverVisualOffsetY:0.0000}m)");
            return cfg;
        }

        private static AnimatorController BuildMovementController(StringBuilder sb)
        {
            if (File.Exists(ControllerPath))
            {
                AssetDatabase.DeleteAsset(ControllerPath);
                if (File.Exists(ControllerPath)) File.Delete(ControllerPath);
                if (File.Exists(ControllerPath + ".meta")) File.Delete(ControllerPath + ".meta");
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("SpeedTier", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("HasInput", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsSprinting", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsGroundedWalk", AnimatorControllerParameterType.Bool);
            controller.AddParameter("PreferHoverIdle", AnimatorControllerParameterType.Bool);
            controller.AddParameter("BrakeTrigger", AnimatorControllerParameterType.Trigger);

            AnimatorControllerParameter[] prms = controller.parameters;
            for (int i = 0; i < prms.Length; i++)
            {
                if (prms[i].name == "MoveZ") prms[i].defaultFloat = 1.0f;
                if (prms[i].name == "IsGroundedWalk") prms[i].defaultBool = false;
                if (prms[i].name == "PreferHoverIdle") prms[i].defaultBool = true;
            }
            controller.parameters = prms;

            AnimationClip idleHover = LoadClip($"{HoverAnimDir}/Aeron_Hover_Idle.fbx");
            AnimationClip sprintBrake = LoadClip($"{FlightAnimDir}/Aeron_Fly_S4_5B01_SprintToBrake.fbx");

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // Default state is Always-Hover Idle (no grounded walk on WASD!)
            AnimatorState stIdleHover = sm.AddState("Idle_Hover");
            stIdleHover.motion = idleHover;
            sm.defaultState = stIdleHover;

            AnimatorState stBrake = sm.AddState("SprintToBrake");
            stBrake.motion = sprintBrake;

            // Nested 1D (SpeedTier 0..4) -> 5x 2D Freeform Directional (MoveX, MoveZ) BlendTrees
            // Tier 0..2 (WASD Hover Glide): Aeron_Hover_Walk_F/R/L/B (low-hover EWFly S1, 18cm)
            // Tier 3..4 (Shift Hover Sprint): Aeron_Hover_Run_F/R/L/B (low-hover EWFly S2, 20cm)
            AnimatorState stFlight = controller.CreateBlendTreeInController("Locomotion_Flight", out BlendTree rootTree, 0);
            rootTree.blendType = BlendTreeType.Simple1D;
            rootTree.blendParameter = "SpeedTier";
            rootTree.useAutomaticThresholds = false;

            int wiredClips = 2; // idleHover + sprintBrake

            AnimationClip hoverWalkFwd = LoadClip($"{HoverAnimDir}/Aeron_Hover_Walk_F.fbx");
            AnimationClip hoverWalkRight = LoadClip($"{HoverAnimDir}/Aeron_Hover_Walk_R.fbx");
            AnimationClip hoverWalkLeft = LoadClip($"{HoverAnimDir}/Aeron_Hover_Walk_L.fbx");
            AnimationClip hoverWalkBack = LoadClip($"{HoverAnimDir}/Aeron_Hover_Walk_B.fbx");

            AnimationClip hoverRunFwd = LoadClip($"{HoverAnimDir}/Aeron_Hover_Run_F.fbx");
            AnimationClip hoverRunRight = LoadClip($"{HoverAnimDir}/Aeron_Hover_Run_R.fbx");
            AnimationClip hoverRunLeft = LoadClip($"{HoverAnimDir}/Aeron_Hover_Run_L.fbx");
            AnimationClip hoverRunBack = LoadClip($"{HoverAnimDir}/Aeron_Hover_Run_B.fbx");

            wiredClips += AddTierBlendTree(controller, rootTree, "Tier_0_Hover", 0.0f, idleHover,
                hoverWalkFwd, hoverWalkRight, hoverWalkLeft, hoverWalkBack);

            wiredClips += AddTierBlendTree(controller, rootTree, "Tier_1_Slow", 1.0f, null,
                hoverWalkFwd, hoverWalkRight, hoverWalkLeft, hoverWalkBack);

            wiredClips += AddTierBlendTree(controller, rootTree, "Tier_2_Cruise", 2.0f, null,
                hoverWalkFwd, hoverWalkRight, hoverWalkLeft, hoverWalkBack);

            wiredClips += AddTierBlendTree(controller, rootTree, "Tier_3_Fast", 3.0f, null,
                hoverRunFwd, hoverRunRight, hoverRunLeft, hoverRunBack);

            wiredClips += AddTierBlendTree(controller, rootTree, "Tier_4_Sprint", 4.0f, null,
                hoverRunFwd, hoverRunRight, hoverRunLeft, hoverRunBack);

            // Smooth interruptible crossfades for Always-Hover WASD + Shift Sprint
            AddSmoothTransition(stIdleHover, stFlight, 0.22f, false, 0.0f, (AnimatorConditionMode.If, "IsMoving"));
            AddSmoothTransition(stFlight, stIdleHover, 0.30f, false, 0.0f, (AnimatorConditionMode.IfNot, "IsMoving"));

            AnimatorStateTransition anyToBrake = sm.AddAnyStateTransition(stBrake);
            anyToBrake.hasExitTime = false;
            anyToBrake.duration = 0.20f;
            anyToBrake.hasFixedDuration = true;
            anyToBrake.canTransitionToSelf = false;
            anyToBrake.interruptionSource = TransitionInterruptionSource.None;
            anyToBrake.AddCondition(AnimatorConditionMode.If, 0.0f, "BrakeTrigger");

            AddSmoothTransition(stBrake, stFlight, 0.24f, false, 0.0f, (AnimatorConditionMode.If, "HasInput"));
            AddSmoothTransition(stBrake, stIdleHover, 0.32f, true, 0.72f, (AnimatorConditionMode.IfNot, "HasInput"));

            EditorUtility.SetDirty(controller);
            sb.AppendLine($"Movement AnimatorController: {ControllerPath} (Always-Hover WASD, Active Clips={wiredClips}, Default=Idle_Hover)");
            return controller;
        }

        private static int AddTierBlendTree(
            AnimatorController controller,
            BlendTree parentTree,
            string treeName,
            float speedTierThreshold,
            AnimationClip centerIdle,
            AnimationClip forward,
            AnimationClip right,
            AnimationClip left,
            AnimationClip back)
        {
            var tierTree = new BlendTree
            {
                name = treeName,
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveZ",
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(tierTree, controller);

            int added = 0;
            if (centerIdle != null) { tierTree.AddChild(centerIdle, new Vector2(0.0f, 0.0f)); }
            if (forward != null) { tierTree.AddChild(forward, new Vector2(0.0f, 1.0f)); added++; }
            if (right != null) { tierTree.AddChild(right, new Vector2(1.0f, 0.0f)); added++; }
            if (left != null) { tierTree.AddChild(left, new Vector2(-1.0f, 0.0f)); added++; }
            if (back != null) { tierTree.AddChild(back, new Vector2(0.0f, -1.0f)); added++; }

            parentTree.AddChild(tierTree, speedTierThreshold);
            return added;
        }

        private static void AddSmoothTransition(
            AnimatorState from,
            AnimatorState to,
            float duration,
            bool hasExitTime,
            float exitTime,
            params (AnimatorConditionMode mode, string param)[] conditions)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = hasExitTime;
            if (hasExitTime)
            {
                t.exitTime = exitTime;
            }
            t.duration = duration;
            t.hasFixedDuration = true;
            t.interruptionSource = TransitionInterruptionSource.Source;
            t.orderedInterruption = true;
            for (int i = 0; i < conditions.Length; i++)
            {
                t.AddCondition(conditions[i].mode, 0.0f, conditions[i].param);
            }
        }

        private static AnimationClip LoadClip(string fbxPath)
        {
            UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < subs.Length; i++)
            {
                if (subs[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                {
                    return clip;
                }
            }
            Debug.LogWarning($"[AeronMovementBuilder] Missing AnimationClip inside {fbxPath}");
            return null;
        }

        private static GameObject BuildPlayerPrefab(AnimatorController controller, LocomotionConfigSO config, StringBuilder sb)
        {
            GameObject basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BaseAeronPrefabPath);
            if (basePrefab == null)
            {
                throw new FileNotFoundException($"Base Aeron prefab not found at {BaseAeronPrefabPath}");
            }

            var root = new GameObject("PF_Aeron_Player");
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.radius = CapsuleRadius;
            cc.height = CapsuleHeight;
            cc.center = new Vector3(0.0f, CapsuleHeight * 0.5f, 0.0f);
            cc.slopeLimit = 45.0f;
            cc.stepOffset = 0.30f;
            cc.skinWidth = CapsuleSkinWidth;
            cc.minMoveDistance = 0.0f;
            cc.detectCollisions = true;
            cc.enableOverlapRecovery = true;

            MovementInputReader reader = root.AddComponent<MovementInputReader>();
            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (inputAsset != null)
            {
                var soReader = new SerializedObject(reader);
                soReader.FindProperty("m_InputActions").objectReferenceValue = inputAsset;
                soReader.ApplyModifiedPropertiesWithoutUndo();
            }

            AeronMovementController moveCtrl = root.AddComponent<AeronMovementController>();

            // Wrap PF_Aeron as child Aeron_Visual so Animator root transforms evaluate cleanly in local space.
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab, root.transform);
            visual.name = "Aeron_Visual";
            visual.transform.SetLocalPositionAndRotation(new Vector3(0.0f, config.HoverVisualOffsetY, 0.0f), Quaternion.identity);
            visual.transform.localScale = Vector3.one;

            Animator anim = visual.GetComponent<Animator>();
            bool hasAnimator = anim != null;
            if (hasAnimator)
            {
                anim.runtimeAnimatorController = controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            AeronSwordGroundSparkController sparkCtrl = visual.GetComponent<AeronSwordGroundSparkController>();
            if (sparkCtrl != null)
            {
                sparkCtrl.SetSimulatedGlideSpeed(0.0f);
            }

            var soMove = new SerializedObject(moveCtrl);
            soMove.FindProperty("m_Config").objectReferenceValue = config;
            soMove.FindProperty("m_VisualTransform").objectReferenceValue = visual.transform;
            soMove.FindProperty("m_Animator").objectReferenceValue = anim;
            soMove.FindProperty("m_SparkController").objectReferenceValue = sparkCtrl;
            soMove.ApplyModifiedPropertiesWithoutUndo();

            float ccRadius = cc.radius;
            float ccHeight = cc.height;
            float ccSkinWidth = cc.skinWidth;
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            sb.AppendLine($"Player Prefab: {PlayerPrefabPath} (Child=Aeron_Visual, Animator={hasAnimator}, CC=({ccRadius},{ccHeight},{ccSkinWidth}))");
            return saved;
        }

        private static void BuildSandboxScene(GameObject playerPrefab, bool openSceneInEditor, StringBuilder sb)
        {
            Scene sc = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.18f, 0.20f, 0.24f, 1.0f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.09f, 0.105f, 0.135f, 1.0f);
            RenderSettings.fogDensity = 0.012f;

            Material matFloor = AssetDatabase.LoadAssetAtPath<Material>(MatFloorPath);

            // Arena Floor (Y = 0 top surface)
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "ArenaFloor";
            floor.transform.position = new Vector3(0.0f, -0.25f, 0.0f);
            floor.transform.localScale = new Vector3(80.0f, 0.50f, 80.0f);
            if (matFloor != null) floor.GetComponent<MeshRenderer>().sharedMaterial = matFloor;

            // Spatial reference pillars so movement speed & sprint feel readable
            CreateObstacle("Pillar_NW", new Vector3(-8.0f, 2.0f, 10.0f), new Vector3(2.0f, 4.0f, 2.0f), matFloor);
            CreateObstacle("Pillar_NE", new Vector3(8.0f, 2.0f, 10.0f), new Vector3(2.0f, 4.0f, 2.0f), matFloor);
            CreateObstacle("Pillar_SW", new Vector3(-12.0f, 2.0f, -8.0f), new Vector3(2.0f, 4.0f, 2.0f), matFloor);
            CreateObstacle("Pillar_SE", new Vector3(12.0f, 2.0f, -8.0f), new Vector3(2.0f, 4.0f, 2.0f), matFloor);
            CreateObstacle("Monolith_CenterFar", new Vector3(0.0f, 2.5f, 22.0f), new Vector3(6.0f, 5.0f, 1.5f), matFloor);

            // Lighting matching Aeron lookdev
            var keyGo = new GameObject("Directional Light (Key)", typeof(Light));
            Light keyLight = keyGo.GetComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.96f, 0.98f, 1.0f, 1.0f);
            keyLight.intensity = 1.45f;
            keyLight.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(46.0f, -32.0f, 0.0f);

            var rimGo = new GameObject("Directional Light (Rim)", typeof(Light));
            Light rimLight = rimGo.GetComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.75f, 0.84f, 1.0f, 1.0f);
            rimLight.intensity = 0.85f;
            rimLight.shadows = LightShadows.None;
            rimGo.transform.rotation = Quaternion.Euler(22.0f, 152.0f, 0.0f);

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null)
            {
                var volGo = new GameObject("Global Volume", typeof(Volume));
                Volume vol = volGo.GetComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            // Spawn PF_Aeron_Player aligned to skinWidth so grounded soles sit flush at Y=0
            GameObject playerInst = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            playerInst.name = "Aeron_Player";
            playerInst.transform.SetPositionAndRotation(new Vector3(0.0f, CapsuleSkinWidth, 0.0f), Quaternion.identity);

            Animator playerAnim = playerInst.GetComponentInChildren<Animator>(true);
            AeronMovementController moveCtrl = playerInst.GetComponent<AeronMovementController>();
            MovementInputReader inputReader = playerInst.GetComponent<MovementInputReader>();
            AeronSwordGroundSparkController sparkCtrl = playerInst.GetComponentInChildren<AeronSwordGroundSparkController>(true);

            // Follow Camera
            var camGo = new GameObject("Main Camera", typeof(UnityEngine.Camera), typeof(AudioListener), typeof(AeronFollowCamera));
            camGo.tag = "MainCamera";
            UnityEngine.Camera cam = camGo.GetComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.115f, 0.145f, 1.0f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 160.0f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            AeronFollowCamera followCam = camGo.GetComponent<AeronFollowCamera>();
            followCam.Configure(playerInst.transform, moveCtrl, inputReader);
            var soCam = new SerializedObject(followCam);
            soCam.FindProperty("m_Target").objectReferenceValue = playerInst.transform;
            soCam.FindProperty("m_MovementController").objectReferenceValue = moveCtrl;
            soCam.FindProperty("m_InputReader").objectReferenceValue = inputReader;
            soCam.ApplyModifiedPropertiesWithoutUndo();

            // Wire camera transform into AeronMovementController
            var soMove = new SerializedObject(moveCtrl);
            soMove.FindProperty("m_CameraTransform").objectReferenceValue = camGo.transform;
            soMove.ApplyModifiedPropertiesWithoutUndo();

            // EventSystem
            var evGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            evGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

            // Minimal HUD
            BuildSandboxHud(moveCtrl, playerAnim, sparkCtrl);

            AppendMovementAudit(playerInst, playerAnim, sb);

            EditorSceneManager.SaveScene(sc, SandboxScenePath);
            if (openSceneInEditor)
            {
                EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Single);
            }
            sb.AppendLine($"Sandbox Scene: {SandboxScenePath}");
        }

        private static void CreateObstacle(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void BuildSandboxHud(AeronMovementController moveCtrl, Animator anim, AeronSwordGroundSparkController sparkCtrl)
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
            pRt.sizeDelta = new Vector2(820.0f, 76.0f);
            panelGo.GetComponent<Image>().color = new Color(0.05f, 0.06f, 0.08f, 0.80f);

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
            txt.text = "Initializing Aeron Movement Sandbox...";

            MovementDebugHud hud = canvasGo.AddComponent<MovementDebugHud>();
            hud.Configure(moveCtrl, anim, sparkCtrl, txt);
            var soHud = new SerializedObject(hud);
            soHud.FindProperty("m_Controller").objectReferenceValue = moveCtrl;
            soHud.FindProperty("m_Animator").objectReferenceValue = anim;
            soHud.FindProperty("m_SparkController").objectReferenceValue = sparkCtrl;
            soHud.FindProperty("m_StatusText").objectReferenceValue = txt;
            soHud.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            EditorBuildSettingsScene[] existing = EditorBuildSettings.scenes;
            for (int i = 0; i < existing.Length; i++)
            {
                if (existing[i].path == scenePath) return;
            }

            var updated = new EditorBuildSettingsScene[existing.Length + 1];
            Array.Copy(existing, updated, existing.Length);
            updated[existing.Length] = new EditorBuildSettingsScene(scenePath, true);
            EditorBuildSettings.scenes = updated;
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
