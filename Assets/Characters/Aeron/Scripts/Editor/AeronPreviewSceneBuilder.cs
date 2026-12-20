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
    /// <summary>
    /// One-click & batch-ready builder for Aeron's materials, 40-clip AnimatorController,
    /// PF_Aeron prefab (Body, HDR Eyes, AngelHalo, RightHand Sword, <=110 particle Ink Smoke),
    /// and the clean floor-platform preview scene (Assets/Scenes/Aeron_AnimPreview.unity).
    /// </summary>
    public static partial class AeronPreviewSceneBuilder
    {
        private const string AeronModelPath = "Assets/Characters/Aeron/Models/Aeron.fbx";
        private const string HaloModelPath = "Assets/Characters/Aeron/Models/Aeron_AngelHalo.fbx";
        private const string SwordModelPath = "Assets/Weapons/AeronSword/Models/Aeron_Sword.fbx";

        private const string AeronAlbedoPath = "Assets/Characters/Aeron/Models/Textures/TEX_Aeron_Albedo.png";
        private const string AeronMetallicSmoothPath = "Assets/Characters/Aeron/Models/Textures/TEX_Aeron_MetallicSmoothness.png";
        private const string AeronNormalPath = "Assets/Characters/Aeron/Models/Textures/TEX_Aeron_Normal.png";
        private const string AeronAOPath = "Assets/Characters/Aeron/Models/Textures/TEX_Aeron_AO.png";
        private const string EyeMaskTexPath = "Assets/Characters/Aeron/Models/Textures/TEX_Aeron_EyeMask.png";
        private const string SwordAlbedoPath = "Assets/Weapons/AeronSword/Models/Textures/TEX_Aeron_Sword_Albedo.png";
        private const string SwordMetallicSmoothPath = "Assets/Weapons/AeronSword/Models/Textures/TEX_Aeron_Sword_MetallicSmoothness.png";
        private const string SwordNormalPath = "Assets/Weapons/AeronSword/Models/Textures/TEX_Aeron_Sword_Normal.png";
        private const string SwordAOPath = "Assets/Weapons/AeronSword/Models/Textures/TEX_Aeron_Sword_AO.png";
        private const string PlumeTexPath = "Assets/Characters/Aeron/VFX/Textures/Aeron_SmokePlume_8x8.png";
        private const string WispsTexPath = "Assets/Characters/Aeron/VFX/Textures/Aeron_ShadowWisps_8x8.png";

        private const string HoverAnimFolder = "Assets/Characters/Aeron/Animations/Hover";
        private const string CombatAnimFolder = "Assets/Characters/Aeron/Animations/Combat";
        private const string EWFlyAnimFolder = "Assets/Characters/Aeron/Animations/EWFly";
        private const string ControllerPath = "Assets/Characters/Aeron/Animations/Aeron_AnimPreview.controller";

        private const string MatVoidBodyPath = "Assets/Characters/Aeron/Materials/MAT_Aeron_VoidBody.mat";
        private const string MatHaloPath = "Assets/Characters/Aeron/Materials/MAT_Aeron_Halo.mat";
        private const string MatPlumePath = "Assets/Characters/Aeron/Materials/MAT_Aeron_SmokePlume.mat";
        private const string MatWispsPath = "Assets/Characters/Aeron/Materials/MAT_Aeron_ShadowWisps.mat";
        private const string MatSparksPath = "Assets/Characters/Aeron/Materials/MAT_Aeron_SwordSparks.mat";
        private const string MatRibbonPath = "Assets/Characters/Aeron/Materials/MAT_Aeron_ShadowRibbon.mat";
        private const string MatShardPath = "Assets/Characters/Aeron/Materials/MAT_Aeron_ObsidianShard.mat";
        private const string ShardMeshPath = "Assets/Characters/Aeron/VFX/SM_ObsidianDiamondShard.asset";
        private const string MatSwordPath = "Assets/Weapons/AeronSword/Materials/MAT_Aeron_Sword.mat";
        private const string MatFloorPath = "Assets/Environment/PreviewStage/MAT_PreviewFloor.mat";
        private const string MatBackdropPath = "Assets/Environment/PreviewStage/MAT_NoirStudioBackdrop.mat";
        private const string ReflectionCubemapPath = "Assets/Environment/PreviewStage/TEX_NoirStudioReflection.asset";
        private const string VolumeProfilePath = "Assets/Environment/PreviewStage/AeronPreviewVolumeProfile.asset";

        private const string PrefabPath = "Assets/Characters/Aeron/Prefabs/PF_Aeron.prefab";
        private const string PreviewScenePath = "Assets/Scenes/Aeron_AnimPreview.unity";
        private const string AutoBuildMarkerPath = "Assets/Characters/Aeron/Scripts/Editor/.autobuild_pending";
        private const string ReportLogPath = "Logs/AeronPreviewBuildReport.txt";

        private static readonly string[] s_NonLoopClips =
        {
            "Aeron_Fly_S4_5B01_SprintToBrake",
            "Aeron_Slash_01",
            "Aeron_Slash_02",
            "Aeron_Slash_03_Finisher",
        };

        [InitializeOnLoadMethod]
        private static void CheckPendingAutoBuild()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }
            if (!File.Exists(AutoBuildMarkerPath))
            {
                return;
            }

            try
            {
                File.Delete(AutoBuildMarkerPath);
                string metaPath = AutoBuildMarkerPath + ".meta";
                if (File.Exists(metaPath)) File.Delete(metaPath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AeronPreviewBuilder] Could not remove marker: {ex.Message}");
            }

            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    BuildAll(openSceneInEditor: true);
                }
            };
        }

        [MenuItem("Tools/AetherBlade/Build Aeron Preview Setup")]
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
            sb.AppendLine("=== AETHERBLADE AERON PREVIEW BUILD REPORT ===");
            sb.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureCharacterAndWeaponImporters();
            ConfigureFlipbookTexture(PlumeTexPath);
            ConfigureFlipbookTexture(WispsTexPath);
            AssetDatabase.SaveAssets();

            Avatar aeronAvatar = LoadAvatarFromModel(AeronModelPath);
            List<ClipEntryInternal> allClips = ConfigureAndCollectAnimations(aeronAvatar, sb, out string sampleBindPath);

            BuildMaterials(out Material matBody, out Material matHalo, out Material matSword, out Material matPlume, out Material matWisps, out Material matSparks, out Material matRibbon, out Material matShard, out Material matFloor, out Material matBackdrop, sb);
            AnimatorController controller = BuildAnimatorController(allClips, sb);

            GameObject prefabAsset = BuildAeronPrefab(controller, matBody, matHalo, matSword, matPlume, matWisps, matSparks, matRibbon, matShard, sampleBindPath, sb);
            BuildPreviewScene(prefabAsset, allClips, matFloor, matBackdrop, openSceneInEditor, sb);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string reportDir = Path.GetDirectoryName(ReportLogPath);
            if (!string.IsNullOrEmpty(reportDir)) Directory.CreateDirectory(reportDir);
            File.WriteAllText(ReportLogPath, sb.ToString());
            Debug.Log($"[AeronPreviewBuilder] Complete! Clips={allClips.Count}, Prefab={PrefabPath}, Scene={PreviewScenePath}\n{sb}");
        }

        private static void ConfigureCharacterAndWeaponImporters()
        {
            // Keep Generic avatar derived from Aeron.fbx so all 65 Mixamo bones & custom finger curls play 1:1 with Blender
            var aeronImp = AssetImporter.GetAtPath(AeronModelPath) as ModelImporter;
            if (aeronImp != null)
            {
                bool changed = aeronImp.animationType != ModelImporterAnimationType.Generic
                            || aeronImp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                            || aeronImp.materialImportMode != ModelImporterMaterialImportMode.None;
                if (changed)
                {
                    aeronImp.animationType = ModelImporterAnimationType.Generic;
                    aeronImp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    aeronImp.materialImportMode = ModelImporterMaterialImportMode.None;
                    aeronImp.SaveAndReimport();
                }
            }

            var haloImp = AssetImporter.GetAtPath(HaloModelPath) as ModelImporter;
            if (haloImp != null && (haloImp.animationType != ModelImporterAnimationType.None || haloImp.materialImportMode != ModelImporterMaterialImportMode.None))
            {
                haloImp.animationType = ModelImporterAnimationType.None;
                haloImp.materialImportMode = ModelImporterMaterialImportMode.None;
                haloImp.SaveAndReimport();
            }

            var swordImp = AssetImporter.GetAtPath(SwordModelPath) as ModelImporter;
            if (swordImp != null && (swordImp.animationType != ModelImporterAnimationType.None || !swordImp.isReadable || swordImp.materialImportMode != ModelImporterMaterialImportMode.None))
            {
                swordImp.animationType = ModelImporterAnimationType.None;
                swordImp.isReadable = true;
                swordImp.materialImportMode = ModelImporterMaterialImportMode.None;
                swordImp.SaveAndReimport();
            }

            ConfigureSwordPBRTexture(AeronAlbedoPath, isSRGB: true, isNormal: false);
            ConfigureSwordPBRTexture(AeronMetallicSmoothPath, isSRGB: false, isNormal: false);
            ConfigureSwordPBRTexture(AeronNormalPath, isSRGB: false, isNormal: true);
            ConfigureSwordPBRTexture(AeronAOPath, isSRGB: false, isNormal: false);
            ConfigureSwordPBRTexture(EyeMaskTexPath, isSRGB: false, isNormal: false);

            ConfigureSwordPBRTexture(SwordAlbedoPath, isSRGB: true, isNormal: false);
            ConfigureSwordPBRTexture(SwordMetallicSmoothPath, isSRGB: false, isNormal: false);
            ConfigureSwordPBRTexture(SwordNormalPath, isSRGB: false, isNormal: true);
            ConfigureSwordPBRTexture(SwordAOPath, isSRGB: false, isNormal: false);
        }

        private static void ConfigureSwordPBRTexture(string texPath, bool isSRGB, bool isNormal)
        {
            var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti == null) return;

            TextureImporterType targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool need = ti.textureType != targetType
                     || ti.sRGBTexture != isSRGB
                     || ti.maxTextureSize != 2048
                     || !ti.mipmapEnabled
                     || ti.wrapMode != TextureWrapMode.Clamp;
            if (!need) return;

            ti.textureType = targetType;
            ti.sRGBTexture = isSRGB;
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Trilinear;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        private static void ConfigureFlipbookTexture(string texPath)
        {
            var ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti == null) return;

            bool dirty = ti.maxTextureSize != 1024
                      || !ti.alphaIsTransparency
                      || !ti.sRGBTexture
                      || ti.wrapMode != TextureWrapMode.Clamp
                      || !ti.mipmapEnabled
                      || ti.textureCompression != TextureImporterCompression.CompressedHQ;
            if (!dirty) return;

            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 1024;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        private static Avatar LoadAvatarFromModel(string fbxPath)
        {
            UnityEngine.Object[] objs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < objs.Length; i++)
            {
                if (objs[i] is Avatar av) return av;
            }
            return null;
        }

        private struct ClipEntryInternal
        {
            public AnimationClip Clip;
            public string ClipName;
            public string Category;
            public bool IsLooping;
        }

        private static List<ClipEntryInternal> ConfigureAndCollectAnimations(Avatar aeronAvatar, StringBuilder sb, out string sampleBindPath)
        {
            var results = new List<ClipEntryInternal>();
            CollectFolderAnimations(HoverAnimFolder, "Hover", aeronAvatar, results);
            CollectFolderAnimations(CombatAnimFolder, "Combat", aeronAvatar, results);
            CollectFolderAnimations(EWFlyAnimFolder, "Flight", aeronAvatar, results);
            sb.AppendLine($"Imported Animations: {results.Count} clips (Generic Avatar locked 1:1 from Aeron.fbx)");

            int zeroBindings = 0;
            int minCurves = results.Count > 0 ? int.MaxValue : 0;
            float maxArmatureScale = 1.0f;
            sampleBindPath = string.Empty;
            for (int i = 0; i < results.Count; i++)
            {
                EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(results[i].Clip);
                int count = bindings != null ? bindings.Length : 0;
                if (count < minCurves) minCurves = count;
                if (count == 0)
                {
                    zeroBindings++;
                    sb.AppendLine($"  [WARN] Zero curve bindings: {results[i].ClipName}");
                }
                else
                {
                    for (int b = 0; b < bindings.Length; b++)
                    {
                        if (string.IsNullOrEmpty(sampleBindPath) && !string.IsNullOrEmpty(bindings[b].path))
                        {
                            sampleBindPath = bindings[b].path;
                        }
                        if (bindings[b].path == "Armature" && bindings[b].propertyName.StartsWith("m_LocalScale.", StringComparison.Ordinal))
                        {
                            AnimationCurve sc = AnimationUtility.GetEditorCurve(results[i].Clip, bindings[b]);
                            if (sc != null && sc.length > 0)
                            {
                                float v = Mathf.Abs(sc.Evaluate(0.0f));
                                if (v > maxArmatureScale) maxArmatureScale = v;
                            }
                        }
                    }
                }
            }
            sb.AppendLine($"Animation Curves Audit: total={results.Count}, zeroBindings={zeroBindings}, minCurves={minCurves}, maxArmatureScale={maxArmatureScale:0.000}, samplePath={sampleBindPath}");
            return results;
        }

        private static void CollectFolderAnimations(string folder, string defaultGroup, Avatar aeronAvatar, List<ClipEntryInternal> output)
        {
            if (!Directory.Exists(folder)) return;
            string[] files = Directory.GetFiles(folder, "*.fbx", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string assetPath = files[i].Replace("\\", "/");
                string clipBase = Path.GetFileNameWithoutExtension(assetPath);
                bool shouldLoop = ShouldLoopClip(clipBase);

                var imp = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (imp != null)
                {
                    bool needReimport = imp.animationType != ModelImporterAnimationType.Generic
                                     || imp.avatarSetup != ModelImporterAvatarSetup.CopyFromOther
                                     || imp.sourceAvatar != aeronAvatar
                                     || imp.materialImportMode != ModelImporterMaterialImportMode.None;

                    ModelImporterClipAnimation[] defClips = imp.defaultClipAnimations;
                    ModelImporterClipAnimation[] clips = imp.clipAnimations;
                    if (clips == null || clips.Length == 0)
                    {
                        clips = defClips;
                        needReimport = true;
                    }
                    if (clips != null && clips.Length > 0)
                    {
                        bool frameRangeChanged = defClips != null && defClips.Length > 0
                            && (!Mathf.Approximately(clips[0].firstFrame, defClips[0].firstFrame)
                             || !Mathf.Approximately(clips[0].lastFrame, defClips[0].lastFrame));
                        if (clips[0].name != clipBase || clips[0].loopTime != shouldLoop || frameRangeChanged)
                        {
                            clips[0].name = clipBase;
                            clips[0].loopTime = shouldLoop;
                            if (defClips != null && defClips.Length > 0)
                            {
                                clips[0].firstFrame = defClips[0].firstFrame;
                                clips[0].lastFrame = defClips[0].lastFrame;
                            }
                            clips[0].lockRootRotation = false;
                            clips[0].lockRootHeightY = false;
                            clips[0].lockRootPositionXZ = false;
                            imp.clipAnimations = clips;
                            needReimport = true;
                        }
                    }

                    if (needReimport)
                    {
                        imp.animationType = ModelImporterAnimationType.Generic;
                        imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                        imp.sourceAvatar = aeronAvatar;
                        imp.materialImportMode = ModelImporterMaterialImportMode.None;
                        imp.SaveAndReimport();
                    }
                }

                AnimationClip loadedClip = null;
                UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                for (int s = 0; s < subs.Length; s++)
                {
                    if (subs[s] is AnimationClip c && !c.name.StartsWith("__preview__", StringComparison.Ordinal))
                    {
                        loadedClip = c;
                        break;
                    }
                }

                if (loadedClip != null)
                {
                    output.Add(new ClipEntryInternal
                    {
                        Clip = loadedClip,
                        ClipName = clipBase,
                        Category = ClassifyClipCategory(clipBase, defaultGroup),
                        IsLooping = shouldLoop,
                    });
                }
            }
        }

        private static bool ShouldLoopClip(string clipName)
        {
            for (int i = 0; i < s_NonLoopClips.Length; i++)
            {
                if (clipName.Equals(s_NonLoopClips[i], StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            return true;
        }

        private static string ClassifyClipCategory(string clipName, string fallback)
        {
            if (clipName.Contains("Slash_")) return "Combat 3-Hit";
            if (clipName.Contains("Hover_Idle")) return "Hover Idle";
            if (clipName.Contains("Hover_Walk")) return "Hover Glide";
            if (clipName.Contains("Hover_Run")) return "Hover Sprint";
            if (clipName.Contains("SprintToBrake")) return "Hover Brake";
            if (clipName.Contains("Idle")) return "Idle Custom";
            return fallback;
        }
    }
}
