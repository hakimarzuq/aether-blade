using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AetherBlade.Aeron;
using AetherBlade.Camera;
using AetherBlade.Combat;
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
        private const string SandboxMaterialsDir = "Assets/_Project/Materials";
        private const string SandboxFloorGridTexPath = "Assets/_Project/Materials/TEX_SandboxFloorGrid.png";
        private const string SandboxFloorMatPath = "Assets/_Project/Materials/MAT_SandboxFloor.mat";
        private const string SandboxPillarMatPath = "Assets/_Project/Materials/MAT_SandboxPillar.mat";
        private const string SandboxDummyMatPath = "Assets/_Project/Materials/MAT_SandboxDummy.mat";
        private const string SandboxVolumeProfilePath = "Assets/_Project/ScriptableObjects/SandboxVolumeProfile.asset";

        private const string ControllerPath = "Assets/Characters/Aeron/Animations/AC_Aeron_Movement.controller";
        private const string ConfigAssetPath = "Assets/_Project/ScriptableObjects/DefaultLocomotionConfig.asset";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/PF_Aeron_Player.prefab";
        private const string SandboxScenePath = "Assets/Scenes/Aeron_MovementSandbox.unity";
        private const string AutoBuildMarkerPath = "Assets/_Project/Scripts/Editor/.movement_autobuild_pending";
        private const string ReportLogPath = "Logs/AeronMovementBuildReport.txt";

        private const string FlightAnimDir = "Assets/Characters/Aeron/Animations/EWFly";
        private const string HoverAnimDir = "Assets/Characters/Aeron/Animations/Hover";
        private const string CombatAnimDir = "Assets/Characters/Aeron/Animations/Combat";
        private const string CombatConfigDir = "Assets/_Project/ScriptableObjects/Combat";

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

        private static readonly string[] s_CombatFbxNames =
        {
            "Aeron_Slash_01",
            "Aeron_Slash_02",
            "Aeron_Slash_03_Finisher",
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
            ConfigureCombatFbxImporters(sb);

            CombatVfxPrefabBundle vfxBundle = AeronCombatVfxPrefabBuilder.BuildAllVfxPrefabs(sb);

            LocomotionConfigSO config = CreateOrLoadConfig(sb);
            AttackMoveSO[] comboChain = CreateOrLoadCombatMoves(vfxBundle, sb);
            AnimatorController controller = BuildMovementController(sb);
            GameObject playerPrefab = BuildPlayerPrefab(controller, config, comboChain, vfxBundle.BladeTrailMaterial, sb);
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
            Directory.CreateDirectory(CombatAnimDir);
            Directory.CreateDirectory(SandboxMaterialsDir);
            Directory.CreateDirectory("Assets/_Project/ScriptableObjects");
            Directory.CreateDirectory(CombatConfigDir);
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

        private static void ConfigureCombatFbxImporters(StringBuilder sb)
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
            for (int i = 0; i < s_CombatFbxNames.Length; i++)
            {
                string clipName = s_CombatFbxNames[i];
                string fbxPath = $"{CombatAnimDir}/{clipName}.fbx";
                if (!File.Exists(fbxPath))
                {
                    Debug.LogWarning($"[AeronMovementBuilder] Missing combat FBX: {fbxPath}");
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
                        existing[0].name != clipName || existing[0].loopTime || !existing[0].keepOriginalPositionY;
                    if (needsClipUpdate)
                    {
                        ModelImporterClipAnimation c = defaults[0];
                        c.name = clipName;
                        c.loopTime = false;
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
            for (int i = 0; i < s_CombatFbxNames.Length; i++)
            {
                AnimationClip clip = LoadClip($"{CombatAnimDir}/{s_CombatFbxNames[i]}.fbx");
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

            sb.AppendLine($"Combat FBX Importers Configured: {configured}/{s_CombatFbxNames.Length} (Generic Avatar={(sourceAvatar != null ? sourceAvatar.name : "Self")}, LoopTime=False, MaxArmatureScale={maxArmScale:0.000})");
        }

        private static AttackMoveSO[] CreateOrLoadCombatMoves(in CombatVfxPrefabBundle vfxBundle, StringBuilder sb)
        {
            AttackMoveSO s1 = CreateOrUpdateAttackMove(
                $"{CombatConfigDir}/ATK_Slash_01.asset",
                "Slash_01", "Attack_Slash_01",
                clipDur: 1.50f, speed: 1.32f, windupMult: 0.88f, activeMult: 1.55f, recovMult: 1.12f,
                crossfade: 0.08f, isFinisher: false,
                bufStart: 0.22f, branchT: 0.56f, cancelT: 0.72f, hitStart: 0.30f, hitEnd: 0.58f,
                lungeDist: 0.75f, lungeStart: 0.22f, lungeEnd: 0.52f,
                dmg: 25.0f, knockback: 0.18f, hitstop: 0.075f, shake: 0.18f, hitKick: 0.11f, fovPunch: 0.0f,
                vfxTriggerT: 0.26f, trailStart: 0.20f, trailEnd: 0.62f,
                slashVfxPrefab: vfxBundle.Slash01Prefab, hitImpactPrefab: vfxBundle.HitImpactPrefab, vfxLifetime: 0.90f);

            AttackMoveSO s2 = CreateOrUpdateAttackMove(
                $"{CombatConfigDir}/ATK_Slash_02.asset",
                "Slash_02", "Attack_Slash_02",
                clipDur: 1.47f, speed: 1.38f, windupMult: 0.86f, activeMult: 1.65f, recovMult: 1.12f,
                crossfade: 0.07f, isFinisher: false,
                bufStart: 0.20f, branchT: 0.52f, cancelT: 0.68f, hitStart: 0.26f, hitEnd: 0.54f,
                lungeDist: 0.90f, lungeStart: 0.18f, lungeEnd: 0.46f,
                dmg: 30.0f, knockback: 0.26f, hitstop: 0.092f, shake: 0.22f, hitKick: 0.14f, fovPunch: 0.8f,
                vfxTriggerT: 0.22f, trailStart: 0.18f, trailEnd: 0.58f,
                slashVfxPrefab: vfxBundle.Slash02Prefab, hitImpactPrefab: vfxBundle.HitImpactPrefab, vfxLifetime: 0.95f);

            AttackMoveSO s3 = CreateOrUpdateAttackMove(
                $"{CombatConfigDir}/ATK_Slash_03_Finisher.asset",
                "Slash_03_Finisher", "Attack_Slash_03_Finisher",
                clipDur: 1.50f, speed: 1.24f, windupMult: 0.82f, activeMult: 1.68f, recovMult: 1.05f,
                crossfade: 0.08f, isFinisher: true,
                bufStart: 0.50f, branchT: 0.82f, cancelT: 0.74f, hitStart: 0.22f, hitEnd: 0.56f,
                lungeDist: 1.25f, lungeStart: 0.15f, lungeEnd: 0.50f,
                dmg: 50.0f, knockback: 0.58f, hitstop: 0.135f, shake: 0.34f, hitKick: 0.24f, fovPunch: 3.4f,
                vfxTriggerT: 0.20f, trailStart: 0.14f, trailEnd: 0.62f,
                slashVfxPrefab: vfxBundle.Slash03FinisherPrefab, hitImpactPrefab: vfxBundle.HitImpactPrefab, vfxLifetime: 1.20f);

            sb.AppendLine($"Combat AttackMoveSOs: 3/3 ready in {CombatConfigDir} (Massive Slash VFX & Heavy Hit Feel wired)");
            return new[] { s1, s2, s3 };
        }

        private static AttackMoveSO CreateOrUpdateAttackMove(
            string assetPath,
            string moveId,
            string stateName,
            float clipDur,
            float speed,
            float windupMult,
            float activeMult,
            float recovMult,
            float crossfade,
            bool isFinisher,
            float bufStart,
            float branchT,
            float cancelT,
            float hitStart,
            float hitEnd,
            float lungeDist,
            float lungeStart,
            float lungeEnd,
            float dmg,
            float knockback,
            float hitstop,
            float shake,
            float hitKick,
            float fovPunch,
            float vfxTriggerT,
            float trailStart,
            float trailEnd,
            GameObject slashVfxPrefab,
            GameObject hitImpactPrefab,
            float vfxLifetime)
        {
            AttackMoveSO so = AssetDatabase.LoadAssetAtPath<AttackMoveSO>(assetPath);
            bool isNew = so == null;
            if (isNew)
            {
                so = ScriptableObject.CreateInstance<AttackMoveSO>();
                AssetDatabase.CreateAsset(so, assetPath);
            }

            so.MoveId = moveId;
            so.AnimatorStateName = stateName;
            so.ClipDuration = clipDur;
            so.PlaybackSpeed = speed;
            so.WindupSpeedMult = windupMult;
            so.ActiveSpeedMult = activeMult;
            so.RecoverySpeedMult = recovMult;
            so.CrossfadeDuration = crossfade;
            so.IsFinisher = isFinisher;

            so.ComboBufferStart = bufStart;
            so.ComboBranchTime = branchT;
            so.MoveCancelTime = cancelT;
            so.HitboxStart = hitStart;
            so.HitboxEnd = hitEnd;

            so.ForwardLungeDistance = lungeDist;
            so.LungeStart = lungeStart;
            so.LungeEnd = lungeEnd;
            so.Damage = dmg;
            so.KnockbackDistance = knockback;
            so.HitstopDuration = hitstop;
            so.CameraShakeIntensity = shake;
            so.CameraHitKick = hitKick;
            so.CameraFovPunch = fovPunch;

            so.VfxTriggerTime = vfxTriggerT;
            so.UseBladeTrail = true;
            so.TrailStart = trailStart;
            so.TrailEnd = trailEnd;

            // Wire default generated Blender->URP prefabs cleanly on CharacterRoot (parented so slash moves WITH lunge!)
            if (so.SlashVfxPrefab == null && slashVfxPrefab != null)
            {
                so.SlashVfxPrefab = slashVfxPrefab;
                so.VfxAnchor = CombatVfxAnchor.CharacterRoot;
                so.VfxLocalOffset = Vector3.zero;
                so.VfxLocalEuler = Vector3.zero;
                so.VfxLocalScale = Vector3.one;
                so.VfxLifetime = vfxLifetime;
            }
            if (so.SlashVfxPrefab == slashVfxPrefab)
            {
                so.VfxAnchor = CombatVfxAnchor.CharacterRoot;
                so.ParentVfxToAnchor = true;
            }
            if (so.HitImpactVfxPrefab == null && hitImpactPrefab != null)
            {
                so.HitImpactVfxPrefab = hitImpactPrefab;
                so.HitImpactLifetime = 0.80f;
            }

            EditorUtility.SetDirty(so);
            return so;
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

            // 3-Hit Light Combo Combat States (triggered via CrossFadeInFixedTime from AeronCombatController)
            AnimationClip slash01 = LoadClip($"{CombatAnimDir}/Aeron_Slash_01.fbx");
            AnimationClip slash02 = LoadClip($"{CombatAnimDir}/Aeron_Slash_02.fbx");
            AnimationClip slash03 = LoadClip($"{CombatAnimDir}/Aeron_Slash_03_Finisher.fbx");

            AnimatorState stSlash01 = sm.AddState("Attack_Slash_01");
            stSlash01.motion = slash01;
            AddSmoothTransition(stSlash01, stIdleHover, 0.14f, true, 0.96f);
            if (slash01 != null) wiredClips++;

            AnimatorState stSlash02 = sm.AddState("Attack_Slash_02");
            stSlash02.motion = slash02;
            AddSmoothTransition(stSlash02, stIdleHover, 0.14f, true, 0.96f);
            if (slash02 != null) wiredClips++;

            AnimatorState stSlash03 = sm.AddState("Attack_Slash_03_Finisher");
            stSlash03.motion = slash03;
            AddSmoothTransition(stSlash03, stIdleHover, 0.16f, true, 0.96f);
            if (slash03 != null) wiredClips++;

            EditorUtility.SetDirty(controller);
            sb.AppendLine($"Movement AnimatorController: {ControllerPath} (Always-Hover WASD + 3-Hit Combo, Active Clips={wiredClips}, Default=Idle_Hover)");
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

        private static GameObject BuildPlayerPrefab(
            AnimatorController controller,
            LocomotionConfigSO config,
            AttackMoveSO[] comboChain,
            Material bladeTrailMat,
            StringBuilder sb)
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
            AeronCombatController combatCtrl = root.AddComponent<AeronCombatController>();
            AeronCombatVfxBridge vfxBridge = root.AddComponent<AeronCombatVfxBridge>();
            AeronSwordBladeTrail bladeTrail = root.AddComponent<AeronSwordBladeTrail>();

            // Dedicated ChestForward anchor for custom slash VFX spawning
            var chestAnchorGo = new GameObject("ChestVfxAnchor");
            chestAnchorGo.transform.SetParent(root.transform, false);
            chestAnchorGo.transform.SetLocalPositionAndRotation(new Vector3(0.0f, 0.85f, 0.35f), Quaternion.identity);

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

            AeronSwordGroundSparkController sparkCtrl = visual.GetComponentInChildren<AeronSwordGroundSparkController>(true);
            if (sparkCtrl != null)
            {
                sparkCtrl.SetSimulatedGlideSpeed(0.0f);
            }

            Transform weaponSocket = sparkCtrl != null ? sparkCtrl.WeaponSocket : null;
            Transform swordTipSocket = sparkCtrl != null ? sparkCtrl.SwordTipSocket : null;
            if (weaponSocket == null) weaponSocket = FindDeepChild(visual.transform, "Hand_R_WeaponSocket");
            if (swordTipSocket == null) swordTipSocket = FindDeepChild(visual.transform, "SwordTip_Socket");

            var soMove = new SerializedObject(moveCtrl);
            soMove.FindProperty("m_Config").objectReferenceValue = config;
            soMove.FindProperty("m_VisualTransform").objectReferenceValue = visual.transform;
            soMove.FindProperty("m_Animator").objectReferenceValue = anim;
            soMove.FindProperty("m_SparkController").objectReferenceValue = sparkCtrl;
            soMove.FindProperty("m_CombatController").objectReferenceValue = combatCtrl;
            soMove.ApplyModifiedPropertiesWithoutUndo();

            var soCombat = new SerializedObject(combatCtrl);
            SerializedProperty chainProp = soCombat.FindProperty("m_LightComboChain");
            chainProp.arraySize = comboChain != null ? comboChain.Length : 0;
            for (int i = 0; i < chainProp.arraySize; i++)
            {
                chainProp.GetArrayElementAtIndex(i).objectReferenceValue = comboChain[i];
            }
            soCombat.FindProperty("m_Animator").objectReferenceValue = anim;
            soCombat.FindProperty("m_InputReader").objectReferenceValue = reader;
            soCombat.FindProperty("m_WeaponSocket").objectReferenceValue = weaponSocket;
            soCombat.FindProperty("m_SwordTipSocket").objectReferenceValue = swordTipSocket;
            soCombat.ApplyModifiedPropertiesWithoutUndo();

            var soTrail = new SerializedObject(bladeTrail);
            soTrail.FindProperty("m_WeaponSocket").objectReferenceValue = weaponSocket;
            soTrail.FindProperty("m_SwordTipSocket").objectReferenceValue = swordTipSocket;
            soTrail.FindProperty("m_TrailMaterial").objectReferenceValue = bladeTrailMat;
            soTrail.ApplyModifiedPropertiesWithoutUndo();

            var soVfx = new SerializedObject(vfxBridge);
            soVfx.FindProperty("m_CombatController").objectReferenceValue = combatCtrl;
            soVfx.FindProperty("m_CharacterRoot").objectReferenceValue = root.transform;
            soVfx.FindProperty("m_ChestAnchor").objectReferenceValue = chestAnchorGo.transform;
            soVfx.FindProperty("m_WeaponSocket").objectReferenceValue = weaponSocket;
            soVfx.FindProperty("m_SwordTipSocket").objectReferenceValue = swordTipSocket;
            soVfx.FindProperty("m_DynamicBladeTrail").objectReferenceValue = bladeTrail;
            soVfx.ApplyModifiedPropertiesWithoutUndo();

            float ccRadius = cc.radius;
            float ccHeight = cc.height;
            float ccSkinWidth = cc.skinWidth;
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            sb.AppendLine($"Player Prefab: {PlayerPrefabPath} (Child=Aeron_Visual, Animator={hasAnimator}, Combat3Hit=True, VfxBridge=True, WeaponSocket={weaponSocket != null}, SwordTip={swordTipSocket != null}, CC=({ccRadius},{ccHeight},{ccSkinWidth}))");
            return saved;
        }

        private static void BuildSandboxScene(GameObject playerPrefab, bool openSceneInEditor, StringBuilder sb)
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

            // Arena Floor (Y = 0 top surface)
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "ArenaFloor";
            floor.transform.position = new Vector3(0.0f, -0.25f, 0.0f);
            floor.transform.localScale = new Vector3(80.0f, 0.50f, 80.0f);
            if (matFloor != null) floor.GetComponent<MeshRenderer>().sharedMaterial = matFloor;

            // Spatial reference pillars so movement speed & sprint feel readable
            CreateObstacle("Pillar_NW", new Vector3(-8.0f, 2.0f, 10.0f), new Vector3(2.0f, 4.0f, 2.0f), matPillar);
            CreateObstacle("Pillar_NE", new Vector3(8.0f, 2.0f, 10.0f), new Vector3(2.0f, 4.0f, 2.0f), matPillar);
            CreateObstacle("Pillar_SW", new Vector3(-12.0f, 2.0f, -8.0f), new Vector3(2.0f, 4.0f, 2.0f), matPillar);
            CreateObstacle("Pillar_SE", new Vector3(12.0f, 2.0f, -8.0f), new Vector3(2.0f, 4.0f, 2.0f), matPillar);
            CreateObstacle("Monolith_CenterFar", new Vector3(0.0f, 2.5f, 22.0f), new Vector3(6.0f, 5.0f, 1.5f), matPillar);

            // Bright Daylight / Overcast Key + Cool Fill lighting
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

            // Spawn PF_Aeron_Player aligned to skinWidth so grounded soles sit flush at Y=0
            GameObject playerInst = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            playerInst.name = "Aeron_Player";
            playerInst.transform.SetPositionAndRotation(new Vector3(0.0f, CapsuleSkinWidth, 0.0f), Quaternion.identity);

            Animator playerAnim = playerInst.GetComponentInChildren<Animator>(true);
            AeronMovementController moveCtrl = playerInst.GetComponent<AeronMovementController>();
            AeronCombatController combatCtrl = playerInst.GetComponent<AeronCombatController>();
            MovementInputReader inputReader = playerInst.GetComponent<MovementInputReader>();
            AeronSwordGroundSparkController sparkCtrl = playerInst.GetComponentInChildren<AeronSwordGroundSparkController>(true);

            // Training Dummies right in front of Aeron for combo hitbox & lock-on testing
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

            // Minimal HUD + Elden Ring Lock-On Reticle
            RectTransform lockOnReticle = BuildSandboxHud(moveCtrl, combatCtrl, followCam, playerAnim, sparkCtrl);

            followCam.Configure(playerInst.transform, moveCtrl, inputReader, lockOnReticle);
            var soCam = new SerializedObject(followCam);
            soCam.FindProperty("m_Target").objectReferenceValue = playerInst.transform;
            soCam.FindProperty("m_MovementController").objectReferenceValue = moveCtrl;
            soCam.FindProperty("m_InputReader").objectReferenceValue = inputReader;
            soCam.FindProperty("m_LockOnReticle").objectReferenceValue = lockOnReticle;
            soCam.ApplyModifiedPropertiesWithoutUndo();

            // Wire camera references into AeronMovementController & AeronCombatController
            var soMove = new SerializedObject(moveCtrl);
            soMove.FindProperty("m_CameraTransform").objectReferenceValue = camGo.transform;
            soMove.FindProperty("m_FollowCamera").objectReferenceValue = followCam;
            soMove.ApplyModifiedPropertiesWithoutUndo();

            if (combatCtrl != null)
            {
                var soCombat = new SerializedObject(combatCtrl);
                soCombat.FindProperty("m_FollowCamera").objectReferenceValue = followCam;
                soCombat.ApplyModifiedPropertiesWithoutUndo();
            }

            AppendMovementAudit(playerInst, playerAnim, sb);

            EditorSceneManager.SaveScene(sc, SandboxScenePath);
            if (openSceneInEditor)
            {
                EditorSceneManager.OpenScene(SandboxScenePath, OpenSceneMode.Single);
            }
            sb.AppendLine($"Sandbox Scene: {SandboxScenePath} (BrightDaylight=True, TrainingDummies=2, FreeLookAttack=True)");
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

            // Pedestal base
            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "Pedestal";
            UnityEngine.Object.DestroyImmediate(pedestal.GetComponent<Collider>());
            pedestal.transform.SetParent(visualPivot.transform, false);
            pedestal.transform.localPosition = new Vector3(0.0f, 0.08f, 0.0f);
            pedestal.transform.localScale = new Vector3(0.75f, 0.08f, 0.75f);
            if (baseMat != null) pedestal.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

            // Torso pillar
            GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "Torso";
            UnityEngine.Object.DestroyImmediate(torso.GetComponent<Collider>());
            torso.transform.SetParent(visualPivot.transform, false);
            torso.transform.localPosition = new Vector3(0.0f, 0.96f, 0.0f);
            torso.transform.localScale = new Vector3(0.56f, 0.68f, 0.56f);
            if (baseMat != null) torso.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

            // Crossbar shoulders (silhouette readability)
            GameObject shoulders = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shoulders.name = "Shoulders";
            UnityEngine.Object.DestroyImmediate(shoulders.GetComponent<Collider>());
            shoulders.transform.SetParent(visualPivot.transform, false);
            shoulders.transform.localPosition = new Vector3(0.0f, 1.32f, 0.0f);
            shoulders.transform.localScale = new Vector3(0.95f, 0.16f, 0.24f);
            if (baseMat != null) shoulders.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

            // Head orb
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.transform.SetParent(visualPivot.transform, false);
            head.transform.localPosition = new Vector3(0.0f, 1.72f, 0.0f);
            head.transform.localScale = new Vector3(0.32f, 0.34f, 0.32f);
            if (baseMat != null) head.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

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

        private static Transform FindDeepChild(Transform parent, string name)
        {
            if (parent == null) return null;
            if (parent.name == name) return parent;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform hit = FindDeepChild(parent.GetChild(i), name);
                if (hit != null) return hit;
            }
            return null;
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

            // Elden Ring Style Glowing Lock-On Reticle (white diamond dot + subtle dark ring)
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
            hud.Configure(moveCtrl, anim, sparkCtrl, txt, combatCtrl, followCam);
            var soHud = new SerializedObject(hud);
            soHud.FindProperty("m_Controller").objectReferenceValue = moveCtrl;
            soHud.FindProperty("m_CombatController").objectReferenceValue = combatCtrl;
            soHud.FindProperty("m_FollowCamera").objectReferenceValue = followCam;
            soHud.FindProperty("m_Animator").objectReferenceValue = anim;
            soHud.FindProperty("m_SparkController").objectReferenceValue = sparkCtrl;
            soHud.FindProperty("m_StatusText").objectReferenceValue = txt;
            soHud.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(hud);

            return retRt;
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
