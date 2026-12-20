using System;
using System.IO;
using System.Text;
using AetherBlade.Aeron;
using AetherBlade.Combat;
using AetherBlade.Core;
using AetherBlade.Movement;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AetherBlade.Editor
{
    /// <summary>
    /// Orchestrates Aeron's movement & combat setup pipeline:
    /// FBX importer configuration, custom slash VFX prefabs, AttackMoveSO & audio hook wiring,
    /// AC_Aeron_Movement.controller, PF_Aeron_Player.prefab, and Aeron_MovementSandbox.unity.
    /// </summary>
    public static class AeronMovementSetupBuilder
    {
        private const string BaseAeronPrefabPath = "Assets/Characters/Aeron/Prefabs/PF_Aeron.prefab";
        private const string BaseAeronModelPath = "Assets/Characters/Aeron/Models/Aeron.fbx";
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string SandboxMaterialsDir = "Assets/_Project/Materials";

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
        private const string AudioSfxDir = "Assets/_Project/Audio/SFX";
        private const string AudioAmbienceDir = "Assets/_Project/Audio/Ambience";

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
            if (Application.isBatchMode || !File.Exists(AutoBuildMarkerPath))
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

            AeronFbxImporterConfigurator.ConfigureBatch("Hover", HoverAnimDir, s_HoverFbxNames, loopTime: true, BaseAeronModelPath, sb);
            AeronFbxImporterConfigurator.ConfigureBatch("Combat", CombatAnimDir, s_CombatFbxNames, loopTime: false, BaseAeronModelPath, sb);
            ConfigureAudioImporters(sb);
            ConfigureAmbienceImporters(sb);

            CombatVfxPrefabBundle vfxBundle = AeronCombatVfxPrefabBuilder.BuildAllVfxPrefabs(sb);

            LocomotionConfigSO config = CreateOrLoadConfig(sb);
            AttackMoveSO[] comboChain = CreateOrLoadCombatMoves(vfxBundle, sb);
            AnimatorController controller = BuildMovementController(sb);
            GameObject playerPrefab = BuildPlayerPrefab(controller, config, comboChain, vfxBundle.BladeTrailMaterial, sb);

            AudioClip windBedLoop = LoadAudioClip($"{AudioAmbienceDir}/AMB_Courtyard_Wind_Loop.wav");
            AudioClip[] ambientOneShots = LoadAmbienceOneShots();

            AeronSandboxEnvironmentBuilder.BuildSandboxScene(
                playerPrefab,
                SandboxScenePath,
                CapsuleSkinWidth,
                windBedLoop,
                ambientOneShots,
                openSceneInEditor: false,
                sb);

            AeronMainMenuBuilder.BuildMainMenuScene(openSceneInEditor, sb);
            AeronWebGlBuildTools.ConfigureWebGlSettings();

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
            Directory.CreateDirectory(AudioSfxDir);
            Directory.CreateDirectory(AudioAmbienceDir);
            Directory.CreateDirectory("Assets/Scenes");
        }

        private static AttackMoveSO[] CreateOrLoadCombatMoves(in CombatVfxPrefabBundle vfxBundle, StringBuilder sb)
        {
            AudioClip slice1 = LoadAudioClip($"{AudioSfxDir}/slice 1.mp3");
            AudioClip slice2 = LoadAudioClip($"{AudioSfxDir}/slice 2.mp3");

            AudioClip blaze1 = LoadAudioClip($"{AudioSfxDir}/SFX_Blaze_01.wav");
            AudioClip blaze2 = LoadAudioClip($"{AudioSfxDir}/SFX_Blaze_02.wav");
            AudioClip blaze3 = LoadAudioClip($"{AudioSfxDir}/SFX_Blaze_03_Finisher.wav");

            AudioClip hitLight = LoadAudioClip($"{AudioSfxDir}/SFX_Aeron_Hit_Light.wav");
            AudioClip hitHeavy = LoadAudioClip($"{AudioSfxDir}/SFX_Aeron_Hit_Heavy.wav");
            AudioClip hitFinisher = LoadAudioClip($"{AudioSfxDir}/SFX_Aeron_Hit_Finisher.wav");

            AttackMoveSO s1 = CreateOrUpdateAttackMove(
                $"{CombatConfigDir}/ATK_Slash_01.asset",
                "Slash_01", "Attack_Slash_01",
                clipDur: 1.50f, speed: 1.32f, windupMult: 0.88f, activeMult: 1.55f, recovMult: 1.12f,
                crossfade: 0.08f, isFinisher: false,
                bufStart: 0.22f, branchT: 0.56f, cancelT: 0.72f, hitStart: 0.30f, hitEnd: 0.58f,
                lungeDist: 0.75f, lungeStart: 0.22f, lungeEnd: 0.52f,
                dmg: 25.0f, knockback: 0.18f, hitstop: 0.075f, shake: 0.18f, hitKick: 0.11f, fovPunch: 0.0f,
                vfxTriggerT: 0.26f, trailStart: 0.20f, trailEnd: 0.62f,
                slashVfxPrefab: vfxBundle.Slash01Prefab, hitImpactPrefab: vfxBundle.HitImpactPrefab, vfxLifetime: 0.90f,
                swingSfx: slice1, swingPitch: 1.00f,
                fireLayerSfx: blaze1, fireVolume: 0.85f, firePitch: 1.04f,
                impactSfx: hitLight);

            AttackMoveSO s2 = CreateOrUpdateAttackMove(
                $"{CombatConfigDir}/ATK_Slash_02.asset",
                "Slash_02", "Attack_Slash_02",
                clipDur: 1.47f, speed: 1.38f, windupMult: 0.86f, activeMult: 1.65f, recovMult: 1.12f,
                crossfade: 0.07f, isFinisher: false,
                bufStart: 0.20f, branchT: 0.52f, cancelT: 0.68f, hitStart: 0.26f, hitEnd: 0.54f,
                lungeDist: 0.90f, lungeStart: 0.18f, lungeEnd: 0.46f,
                dmg: 30.0f, knockback: 0.26f, hitstop: 0.092f, shake: 0.22f, hitKick: 0.14f, fovPunch: 0.8f,
                vfxTriggerT: 0.22f, trailStart: 0.18f, trailEnd: 0.58f,
                slashVfxPrefab: vfxBundle.Slash02Prefab, hitImpactPrefab: vfxBundle.HitImpactPrefab, vfxLifetime: 0.95f,
                swingSfx: slice2, swingPitch: 0.98f,
                fireLayerSfx: blaze2, fireVolume: 0.94f, firePitch: 0.98f,
                impactSfx: hitHeavy);

            AttackMoveSO s3 = CreateOrUpdateAttackMove(
                $"{CombatConfigDir}/ATK_Slash_03_Finisher.asset",
                "Slash_03_Finisher", "Attack_Slash_03_Finisher",
                clipDur: 1.50f, speed: 1.24f, windupMult: 0.82f, activeMult: 1.68f, recovMult: 1.05f,
                crossfade: 0.08f, isFinisher: true,
                bufStart: 0.50f, branchT: 0.82f, cancelT: 0.74f, hitStart: 0.22f, hitEnd: 0.56f,
                lungeDist: 1.25f, lungeStart: 0.15f, lungeEnd: 0.50f,
                dmg: 50.0f, knockback: 0.58f, hitstop: 0.135f, shake: 0.34f, hitKick: 0.24f, fovPunch: 3.4f,
                vfxTriggerT: 0.20f, trailStart: 0.14f, trailEnd: 0.62f,
                slashVfxPrefab: vfxBundle.Slash03FinisherPrefab, hitImpactPrefab: vfxBundle.HitImpactPrefab, vfxLifetime: 1.20f,
                swingSfx: slice2, swingPitch: 0.80f,
                fireLayerSfx: blaze3, fireVolume: 1.08f, firePitch: 0.88f,
                impactSfx: hitFinisher);

            int wiredAudioCount =
                (slice1 != null ? 1 : 0) + (slice2 != null ? 2 : 0) +
                (blaze1 != null ? 1 : 0) + (blaze2 != null ? 1 : 0) + (blaze3 != null ? 1 : 0) +
                (hitLight != null ? 1 : 0) + (hitHeavy != null ? 1 : 0) + (hitFinisher != null ? 1 : 0);

            sb.AppendLine($"Combat AttackMoveSOs: 3/3 ready in {CombatConfigDir} (Slash VFX wired, Layered Audio={wiredAudioCount}/9 [Slice + Blaze + Hits])");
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
            float vfxLifetime,
            AudioClip swingSfx,
            float swingPitch,
            AudioClip fireLayerSfx,
            float fireVolume,
            float firePitch,
            AudioClip impactSfx)
        {
            AttackMoveSO so = AssetDatabase.LoadAssetAtPath<AttackMoveSO>(assetPath);
            if (so == null)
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

            so.SwingSfx = swingSfx;
            so.SwingSfxVolume = isFinisher ? 1.0f : 0.94f;
            so.SwingSfxPitch = swingPitch;
            so.FireLayerSfx = fireLayerSfx;
            so.FireLayerVolume = fireVolume;
            so.FireLayerPitch = firePitch;
            so.ImpactSfx = impactSfx;
            so.ImpactSfxVolume = isFinisher ? 1.05f : 0.95f;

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

            AnimationClip idleHover = AeronFbxImporterConfigurator.LoadClip($"{HoverAnimDir}/Aeron_Hover_Idle.fbx");
            AnimationClip sprintBrake = AeronFbxImporterConfigurator.LoadClip($"{FlightAnimDir}/Aeron_Fly_S4_5B01_SprintToBrake.fbx");

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState stIdleHover = sm.AddState("Idle_Hover");
            stIdleHover.motion = idleHover;
            sm.defaultState = stIdleHover;

            AnimatorState stBrake = sm.AddState("SprintToBrake");
            stBrake.motion = sprintBrake;

            AnimatorState stFlight = controller.CreateBlendTreeInController("Locomotion_Flight", out BlendTree rootTree, 0);
            rootTree.blendType = BlendTreeType.Simple1D;
            rootTree.blendParameter = "SpeedTier";
            rootTree.useAutomaticThresholds = false;

            int wiredClips = 2;

            AnimationClip hoverWalkFwd = AeronFbxImporterConfigurator.LoadClip($"{HoverAnimDir}/Aeron_Hover_Walk_F.fbx");
            AnimationClip hoverWalkRight = AeronFbxImporterConfigurator.LoadClip($"{HoverAnimDir}/Aeron_Hover_Walk_R.fbx");
            AnimationClip hoverWalkLeft = AeronFbxImporterConfigurator.LoadClip($"{HoverAnimDir}/Aeron_Hover_Walk_L.fbx");
            AnimationClip hoverWalkBack = AeronFbxImporterConfigurator.LoadClip($"{HoverAnimDir}/Aeron_Hover_Walk_B.fbx");

            AnimationClip hoverRunFwd = AeronFbxImporterConfigurator.LoadClip($"{HoverAnimDir}/Aeron_Hover_Run_F.fbx");
            AnimationClip hoverRunRight = AeronFbxImporterConfigurator.LoadClip($"{HoverAnimDir}/Aeron_Hover_Run_R.fbx");
            AnimationClip hoverRunLeft = AeronFbxImporterConfigurator.LoadClip($"{HoverAnimDir}/Aeron_Hover_Run_L.fbx");
            AnimationClip hoverRunBack = AeronFbxImporterConfigurator.LoadClip($"{HoverAnimDir}/Aeron_Hover_Run_B.fbx");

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

            wiredClips += AddCombatState(sm, "Attack_Slash_01", $"{CombatAnimDir}/Aeron_Slash_01.fbx", stIdleHover, 0.14f);
            wiredClips += AddCombatState(sm, "Attack_Slash_02", $"{CombatAnimDir}/Aeron_Slash_02.fbx", stIdleHover, 0.14f);
            wiredClips += AddCombatState(sm, "Attack_Slash_03_Finisher", $"{CombatAnimDir}/Aeron_Slash_03_Finisher.fbx", stIdleHover, 0.16f);

            EditorUtility.SetDirty(controller);
            sb.AppendLine($"Movement AnimatorController: {ControllerPath} (Always-Hover WASD + 3-Hit Combo, Active Clips={wiredClips}, Default=Idle_Hover)");
            return controller;
        }

        private static int AddCombatState(
            AnimatorStateMachine sm,
            string stateName,
            string clipFbxPath,
            AnimatorState returnIdleState,
            float returnDuration)
        {
            AnimationClip clip = AeronFbxImporterConfigurator.LoadClip(clipFbxPath);
            AnimatorState st = sm.AddState(stateName);
            st.motion = clip;
            AddSmoothTransition(st, returnIdleState, returnDuration, true, 0.96f);
            return clip != null ? 1 : 0;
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
            if (centerIdle != null) tierTree.AddChild(centerIdle, new Vector2(0.0f, 0.0f));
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
            if (hasExitTime) t.exitTime = exitTime;
            t.duration = duration;
            t.hasFixedDuration = true;
            t.interruptionSource = TransitionInterruptionSource.Source;
            t.orderedInterruption = true;
            for (int i = 0; i < conditions.Length; i++)
            {
                t.AddCondition(conditions[i].mode, 0.0f, conditions[i].param);
            }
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

            var chestAnchorGo = new GameObject("ChestVfxAnchor");
            chestAnchorGo.transform.SetParent(root.transform, false);
            chestAnchorGo.transform.SetLocalPositionAndRotation(new Vector3(0.0f, 0.85f, 0.35f), Quaternion.identity);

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
            if (sparkCtrl != null) sparkCtrl.SetSimulatedGlideSpeed(0.0f);

            Transform weaponSocket = sparkCtrl != null ? sparkCtrl.WeaponSocket : null;
            Transform swordTipSocket = sparkCtrl != null ? sparkCtrl.SwordTipSocket : null;
            if (weaponSocket == null) weaponSocket = TransformHierarchyUtility.FindDeepChild(visual.transform, "Hand_R_WeaponSocket");
            if (swordTipSocket == null) swordTipSocket = TransformHierarchyUtility.FindDeepChild(visual.transform, "SwordTip_Socket");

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

            WireCombatAudioController(root, combatCtrl, sparkCtrl, sb);

            float ccRadius = cc.radius;
            float ccHeight = cc.height;
            float ccSkinWidth = cc.skinWidth;
            bool hasWeaponSocket = weaponSocket != null;
            bool hasSwordTip = swordTipSocket != null;
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            sb.AppendLine($"Player Prefab: {PlayerPrefabPath} (Child=Aeron_Visual, Animator={hasAnimator}, Combat3Hit=True, VfxBridge=True, WeaponSocket={hasWeaponSocket}, SwordTip={hasSwordTip}, CC=({ccRadius},{ccHeight},{ccSkinWidth}))");
            return saved;
        }

        private static void WireCombatAudioController(
            GameObject root,
            AeronCombatController combatCtrl,
            AeronSwordGroundSparkController sparkCtrl,
            StringBuilder sb)
        {
            AeronCombatAudioController audioCtrl = root.AddComponent<AeronCombatAudioController>();
            AudioClip swordDragLoop = LoadAudioClip($"{AudioSfxDir}/SFX_Aeron_SwordDrag_Loop.wav");
            var soAudio = new SerializedObject(audioCtrl);
            soAudio.FindProperty("m_CombatController").objectReferenceValue = combatCtrl;
            soAudio.FindProperty("m_SparkController").objectReferenceValue = sparkCtrl;
            soAudio.FindProperty("m_SwordDragLoop").objectReferenceValue = swordDragLoop;
            soAudio.ApplyModifiedPropertiesWithoutUndo();

            sb.AppendLine($"Combat Audio Controller: Wired (Event-Driven Combat SFX + SwordDragLoop={swordDragLoop != null})");
        }

        private static AudioClip LoadAudioClip(string assetPath)
        {
            return File.Exists(assetPath) ? AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath) : null;
        }

        private static void ConfigureAudioImporters(StringBuilder sb)
        {
            if (!Directory.Exists(AudioSfxDir)) return;

            string[] allFiles = Directory.GetFiles(AudioSfxDir, "*.*", SearchOption.TopDirectoryOnly);
            int totalAudio = 0;
            int configured = 0;
            for (int i = 0; i < allFiles.Length; i++)
            {
                string ext = Path.GetExtension(allFiles[i]);
                bool isWav = string.Equals(ext, ".wav", StringComparison.OrdinalIgnoreCase);
                bool isMp3 = string.Equals(ext, ".mp3", StringComparison.OrdinalIgnoreCase);
                if (!isWav && !isMp3) continue;

                totalAudio++;
                string assetPath = allFiles[i].Replace('\\', '/');
                AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
                if (importer == null) continue;

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool dirty = false;

                if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
                {
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    dirty = true;
                }
                if (settings.compressionFormat != AudioCompressionFormat.PCM)
                {
                    settings.compressionFormat = AudioCompressionFormat.PCM;
                    dirty = true;
                }
                if (!settings.preloadAudioData)
                {
                    settings.preloadAudioData = true;
                    dirty = true;
                }
                if (importer.loadInBackground)
                {
                    importer.loadInBackground = false;
                    dirty = true;
                }

                if (dirty)
                {
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }

                configured++;
            }

            if (EditorUtility.audioMasterMute)
            {
                EditorUtility.audioMasterMute = false;
            }

            sb.AppendLine($"Combat Audio Importers Configured: {configured}/{totalAudio} (.wav/.mp3 DecompressOnLoad, PCM, PreloadAudioData=True, MasterMute=False)");
        }

        private static void ConfigureAmbienceImporters(StringBuilder sb)
        {
            if (!Directory.Exists(AudioAmbienceDir)) return;

            string[] allFiles = Directory.GetFiles(AudioAmbienceDir, "*.*", SearchOption.TopDirectoryOnly);
            int totalAudio = 0;
            int configured = 0;
            for (int i = 0; i < allFiles.Length; i++)
            {
                string ext = Path.GetExtension(allFiles[i]);
                bool isAudio = string.Equals(ext, ".wav", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(ext, ".mp3", StringComparison.OrdinalIgnoreCase) ||
                               string.Equals(ext, ".ogg", StringComparison.OrdinalIgnoreCase);
                if (!isAudio) continue;

                totalAudio++;
                string assetPath = allFiles[i].Replace('\\', '/');
                AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
                if (importer == null) continue;

                bool isLongLoop = Path.GetFileNameWithoutExtension(assetPath).EndsWith("_Loop", StringComparison.OrdinalIgnoreCase);
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool dirty = false;

                AudioClipLoadType targetLoad = isLongLoop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                AudioCompressionFormat targetFormat = isLongLoop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;

                if (settings.loadType != targetLoad) { settings.loadType = targetLoad; dirty = true; }
                if (settings.compressionFormat != targetFormat) { settings.compressionFormat = targetFormat; dirty = true; }
                if (isLongLoop && Mathf.Abs(settings.quality - 0.85f) > 0.02f) { settings.quality = 0.85f; dirty = true; }
                if (!settings.preloadAudioData) { settings.preloadAudioData = true; dirty = true; }
                if (importer.loadInBackground) { importer.loadInBackground = false; dirty = true; }

                if (dirty)
                {
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }

                configured++;
            }

            sb.AppendLine($"Environment Ambience Importers Configured: {configured}/{totalAudio} (Loop=Vorbis/CompressedInMemory, Gusts=PCM/DecompressOnLoad, PreloadAudioData=True)");
        }

        private static AudioClip[] LoadAmbienceOneShots()
        {
            var list = new System.Collections.Generic.List<AudioClip>();
            string[] names = { "AMB_Wind_Gust_01.wav", "AMB_Wind_Gust_02.wav", "AMB_Monolith_Shimmer.wav" };
            for (int i = 0; i < names.Length; i++)
            {
                AudioClip clip = LoadAudioClip($"{AudioAmbienceDir}/{names[i]}");
                if (clip != null) list.Add(clip);
            }
            return list.ToArray();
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
    }
}
