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
    public static class AeronPreviewSceneBuilder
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

        private static void BuildMaterials(
            out Material matBody,
            out Material matHalo,
            out Material matSword,
            out Material matPlume,
            out Material matWisps,
            out Material matSparks,
            out Material matRibbon,
            out Material matShard,
            out Material matFloor,
            out Material matBackdrop,
            StringBuilder sb)
        {
            Shader voidShader = FindOrImportShader("AetherBlade/Aeron/VoidBody", "Assets/Characters/Aeron/Shaders/AeronVoidBody.shader");
            Shader haloShader = FindOrImportShader("AetherBlade/Aeron/HaloGlow", "Assets/Characters/Aeron/Shaders/AeronHaloGlow.shader");
            Shader smokeShader = FindOrImportShader("AetherBlade/Aeron/ShadowSmokeFlipbook", "Assets/Characters/Aeron/Shaders/AeronShadowSmokeFlipbook.shader");
            Shader sparkShader = FindOrImportShader("AetherBlade/Aeron/SparkAdditive", "Assets/Characters/Aeron/Shaders/AeronSparkAdditive.shader");
            Shader ribbonShader = FindOrImportShader("AetherBlade/Aeron/ShadowRibbon", "Assets/Characters/Aeron/Shaders/AeronShadowRibbon.shader");
            Shader backdropShader = FindOrImportShader("AetherBlade/Aeron/StudioBackdrop", "Assets/Environment/PreviewStage/AeronStudioBackdrop.shader");
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");

            sb.AppendLine($"Shaders Loaded: Void={voidShader != null && voidShader.isSupported}, Halo={haloShader != null && haloShader.isSupported}, Smoke={smokeShader != null && smokeShader.isSupported}, Spark={sparkShader != null && sparkShader.isSupported}, Ribbon={ribbonShader != null && ribbonShader.isSupported}, Backdrop={backdropShader != null && backdropShader.isSupported}");

            Texture2D aeronAlbedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AeronAlbedoPath);
            Texture2D aeronMsTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AeronMetallicSmoothPath);
            Texture2D aeronNormTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AeronNormalPath);
            Texture2D aeronAoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AeronAOPath);
            Texture2D eyeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(EyeMaskTexPath);
            Texture2D swordAlbedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SwordAlbedoPath);
            Texture2D swordMsTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SwordMetallicSmoothPath);
            Texture2D swordNormTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SwordNormalPath);
            Texture2D swordAoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SwordAOPath);
            Texture2D plumeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(PlumeTexPath);
            Texture2D wispsTex = AssetDatabase.LoadAssetAtPath<Texture2D>(WispsTexPath);

            matBody = GetOrCreateMaterial(MatVoidBodyPath, voidShader);
            matBody.SetTexture("_BaseMap", aeronAlbedoTex);
            matBody.mainTexture = aeronAlbedoTex;
            matBody.SetFloat("_AlbedoBoost", 0.52f);
            matBody.SetTexture("_MetallicGlossMap", aeronMsTex);
            matBody.SetTexture("_BumpMap", aeronNormTex);
            matBody.SetFloat("_BumpScale", 0.85f);
            matBody.SetTexture("_OcclusionMap", aeronAoTex);
            matBody.SetFloat("_OcclusionStrength", 0.92f);
            matBody.SetFloat("_UsePBRMaps", 1.0f);
            matBody.SetTexture("_EyeMaskTex", eyeTex);
            matBody.SetFloat("_EyeMin", 0.25f);
            matBody.SetFloat("_EyeMax", 0.70f);
            matBody.SetColor("_BaseColor", new Color(0.002f, 0.0022f, 0.003f, 1.0f));
            matBody.SetColor("_RimColor", new Color(0.38f, 0.42f, 0.50f, 1.0f));
            matBody.SetFloat("_RimPower", 4.2f);
            matBody.SetFloat("_RimStrength", 1.65f);
            matBody.SetFloat("_RimBackMask", 0.55f);
            matBody.SetFloat("_SpecStrength", 0.24f);
            matBody.SetFloat("_SpecPower", 28.0f);
            matBody.SetColor("_EyeColor", Color.white);
            matBody.SetFloat("_EyeIntensity", 26.0f);
            EditorUtility.SetDirty(matBody);
            AssetDatabase.SaveAssetIfDirty(matBody);
            Texture boundBaseMap = matBody.GetTexture("_BaseMap");
            sb.AppendLine($"Aeron PBR Maps: Albedo={aeronAlbedoTex != null} (bound={AssetDatabase.GetAssetPath(boundBaseMap)}), MS={aeronMsTex != null}, Normal={aeronNormTex != null}, AO={aeronAoTex != null}, EyeMask={eyeTex != null}");

            matHalo = GetOrCreateMaterial(MatHaloPath, haloShader);
            matHalo.SetColor("_HaloColor", Color.white);
            matHalo.SetFloat("_HaloIntensity", 24.0f);
            matHalo.SetFloat("_CoreBoost", 0.45f);
            EditorUtility.SetDirty(matHalo);

            matSword = GetOrCreateMaterial(MatSwordPath, litShader);
            matSword.SetTexture("_BaseMap", swordAlbedoTex);
            matSword.SetColor("_BaseColor", Color.white);
            matSword.SetTexture("_MetallicGlossMap", swordMsTex);
            matSword.SetFloat("_Metallic", 1.0f);
            matSword.SetFloat("_Smoothness", 1.0f);
            matSword.SetFloat("_GlossMapScale", 1.0f);
            matSword.SetTexture("_BumpMap", swordNormTex);
            matSword.SetFloat("_BumpScale", 0.95f);
            matSword.SetTexture("_OcclusionMap", swordAoTex);
            matSword.SetFloat("_OcclusionStrength", 1.0f);
            if (swordMsTex != null) matSword.EnableKeyword("_METALLICSPECGLOSSMAP");
            if (swordNormTex != null) matSword.EnableKeyword("_NORMALMAP");
            if (swordAoTex != null) matSword.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(matSword);
            sb.AppendLine($"Sword PBR Maps: Albedo={swordAlbedoTex != null}, MS={swordMsTex != null}, Normal={swordNormTex != null}, AO={swordAoTex != null}");

            matPlume = GetOrCreateMaterial(MatPlumePath, smokeShader);
            ConfigureSmokeMaterial(matPlume, plumeTex, new Color(0.045f, 0.050f, 0.062f, 1.0f), 0.92f);

            matWisps = GetOrCreateMaterial(MatWispsPath, smokeShader);
            ConfigureSmokeMaterial(matWisps, wispsTex, new Color(0.045f, 0.050f, 0.062f, 1.0f), 0.95f);

            matRibbon = GetOrCreateMaterial(MatRibbonPath, ribbonShader);
            matRibbon.SetColor("_TintColor", new Color(0.014f, 0.016f, 0.022f, 1.0f));
            matRibbon.SetFloat("_AlphaScale", 0.80f);
            matRibbon.SetFloat("_NoiseScale", 6.5f);
            matRibbon.SetFloat("_ScrollSpeed", 0.85f);
            EditorUtility.SetDirty(matRibbon);

            matShard = GetOrCreateMaterial(MatShardPath, litShader);
            matShard.SetColor("_BaseColor", new Color(0.012f, 0.014f, 0.018f, 1.0f));
            matShard.SetFloat("_Metallic", 0.45f);
            matShard.SetFloat("_Smoothness", 0.72f);
            EditorUtility.SetDirty(matShard);

            matSparks = GetOrCreateMaterial(MatSparksPath, sparkShader);
            matSparks.SetColor("_BaseColor", new Color(1.0f, 0.62f, 0.18f, 1.0f));
            matSparks.SetFloat("_HdrIntensity", 4.2f);
            matSparks.SetFloat("_StreakSharpness", 4.5f);
            EditorUtility.SetDirty(matSparks);

            matFloor = GetOrCreateMaterial(MatFloorPath, litShader);
            matFloor.SetColor("_BaseColor", new Color(0.055f, 0.058f, 0.068f, 1.0f));
            matFloor.SetFloat("_Smoothness", 0.28f);
            matFloor.SetFloat("_Metallic", 0.05f);
            EditorUtility.SetDirty(matFloor);

            matBackdrop = GetOrCreateMaterial(MatBackdropPath, backdropShader);
            matBackdrop.SetColor("_MistColor", new Color(0.21f, 0.225f, 0.255f, 1.0f));
            matBackdrop.SetColor("_EdgeColor", new Color(0.015f, 0.017f, 0.022f, 1.0f));
            matBackdrop.SetColor("_FloorColor", new Color(0.025f, 0.027f, 0.034f, 1.0f));
            matBackdrop.SetFloat("_MistHeight", 0.04f);
            matBackdrop.SetFloat("_MistSpread", 0.34f);
            matBackdrop.SetFloat("_MistStrength", 1.0f);
            EditorUtility.SetDirty(matBackdrop);
        }

        private static void ConfigureSmokeMaterial(Material mat, Texture2D tex, Color tint, float alphaScale)
        {
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_TintColor", tint);
            mat.SetFloat("_AlphaScale", alphaScale);
            mat.SetFloat("_UseSoftParticles", 1.0f);
            mat.SetFloat("_InvFade", 2.4f);
            mat.EnableKeyword("_SOFTPARTICLES_ON");
            EditorUtility.SetDirty(mat);
        }

        private static Shader FindOrImportShader(string shaderName, string assetPath)
        {
            Shader s = Shader.Find(shaderName);
            if (s == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                s = Shader.Find(shaderName);
            }
            return s;
        }

        private static Material GetOrCreateMaterial(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null && File.Exists(path))
            {
                AssetDatabase.DeleteAsset(path);
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
            }
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static AnimatorController BuildAnimatorController(List<ClipEntryInternal> clips, StringBuilder sb)
        {
            if (File.Exists(ControllerPath))
            {
                AssetDatabase.DeleteAsset(ControllerPath);
                if (File.Exists(ControllerPath)) File.Delete(ControllerPath);
                if (File.Exists(ControllerPath + ".meta")) File.Delete(ControllerPath + ".meta");
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            for (int i = 0; i < clips.Count; i++)
            {
                AnimatorState st = sm.AddState(clips[i].ClipName);
                st.motion = clips[i].Clip;
                if (clips[i].ClipName.Contains("Hover_Idle"))
                {
                    sm.defaultState = st;
                }
            }

            EditorUtility.SetDirty(controller);
            sb.AppendLine($"AnimatorController: {ControllerPath} with {sm.states.Length} states");
            return controller;
        }

        private static GameObject BuildAeronPrefab(
            AnimatorController controller,
            Material matBody,
            Material matHalo,
            Material matSword,
            Material matPlume,
            Material matWisps,
            Material matSparks,
            Material matRibbon,
            Material matShard,
            string sampleBindPath,
            StringBuilder sb)
        {
            GameObject aeronFbx = AssetDatabase.LoadAssetAtPath<GameObject>(AeronModelPath);
            GameObject haloFbx = AssetDatabase.LoadAssetAtPath<GameObject>(HaloModelPath);
            GameObject swordFbx = AssetDatabase.LoadAssetAtPath<GameObject>(SwordModelPath);

            GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(aeronFbx);
            root.name = "PF_Aeron";
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (!string.IsNullOrEmpty(sampleBindPath))
            {
                Transform boundTarget = root.transform.Find(sampleBindPath);
                Transform hipsCheck = FindDeepChild(root.transform, "mixamorig:Hips");
                string actualHipsPath = hipsCheck != null ? AnimationUtility.CalculateTransformPath(hipsCheck, root.transform) : "<missing>";
                sb.AppendLine($"Binding Path Check: '{sampleBindPath}' resolved={boundTarget != null}, actualHipsPath='{actualHipsPath}'");
            }

            Animator anim = root.GetComponent<Animator>();
            if (anim == null) anim = root.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            SkinnedMeshRenderer smr = root.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null)
            {
                smr.sharedMaterial = matBody;
                smr.updateWhenOffscreen = true;
            }

            // Compute actual character height & facing basis directly from T-pose rig (zero axis guesswork)
            Transform hipsBone = FindDeepChild(root.transform, "mixamorig:Hips");
            Transform spine2Bone = FindDeepChild(root.transform, "mixamorig:Spine2");
            Transform headBone = FindDeepChild(root.transform, "mixamorig:Head");
            Transform leftArmBone = FindDeepChild(root.transform, "mixamorig:LeftArm");
            Transform rightArmBone = FindDeepChild(root.transform, "mixamorig:RightArm");
            Transform rightForearmBone = FindDeepChild(root.transform, "mixamorig:RightForeArm");
            Transform rightHandBone = FindDeepChild(root.transform, "mixamorig:RightHand");
            Transform rightMid1Bone = FindDeepChild(root.transform, "mixamorig:RightHandMiddle1");
            Transform rightThumb1Bone = FindDeepChild(root.transform, "mixamorig:RightHandThumb1");
            Transform rightFootBone = FindDeepChild(root.transform, "mixamorig:RightFoot");
            Transform rightToeBone = FindDeepChild(root.transform, "mixamorig:RightToeBase");

            float totalHeight = (headBone != null && headBone.position.y > 0.2f)
                ? (headBone.position.y / 0.8403f)
                : ((smr != null && smr.bounds.size.y > 0.2f) ? smr.bounds.size.y : 1.0f);
            float hScale = totalHeight; // Reference Blender height was 1.00 m

            Vector3 shoulderRight = (rightArmBone != null && leftArmBone != null)
                ? Vector3.ProjectOnPlane(rightArmBone.position - leftArmBone.position, Vector3.up).normalized
                : Vector3.right;
            Vector3 charForward = Vector3.Cross(shoulderRight, Vector3.up).normalized;
            if (rightFootBone != null && rightToeBone != null)
            {
                Vector3 footFwd = Vector3.ProjectOnPlane(rightToeBone.position - rightFootBone.position, Vector3.up);
                if (footFwd.sqrMagnitude > 1e-6f && Vector3.Dot(footFwd, charForward) < 0.0f)
                {
                    charForward = -charForward;
                    shoulderRight = -shoulderRight;
                }
            }

            // 1. Mount Head_HaloSocket + Aeron_AngelHalo onto mixamorig:Head (auto-align thinnest ring axis to UP!)
            if (headBone != null && haloFbx != null)
            {
                var haloSocket = new GameObject("Head_HaloSocket");
                haloSocket.transform.position = headBone.position + Vector3.up * (0.205f * hScale) - charForward * (0.020f * hScale);
                haloSocket.transform.rotation = Quaternion.AngleAxis(-10.0f, shoulderRight) * Quaternion.LookRotation(charForward, Vector3.up);
                haloSocket.transform.SetParent(headBone, true);

                GameObject haloInst = (GameObject)PrefabUtility.InstantiatePrefab(haloFbx);
                haloInst.name = "Aeron_AngelHalo";
                haloInst.transform.SetParent(haloSocket.transform, false);
                haloInst.transform.localPosition = Vector3.zero;
                // Halo local mesh thin axis is Z (0.1835 x 0.1835 x 0.0046) -> widen diameter 1.36x & thickness 1.50x!
                haloInst.transform.localScale = new Vector3(1.36f, 1.36f, 1.50f) * hScale;

                MeshFilter mfHalo = haloInst.GetComponentInChildren<MeshFilter>();
                Quaternion ringFlatRot = Quaternion.identity;
                if (mfHalo != null && mfHalo.sharedMesh != null)
                {
                    Vector3 hSize = mfHalo.sharedMesh.bounds.size;
                    Vector3 thinLocal = Vector3.up;
                    if (hSize.z <= hSize.x && hSize.z <= hSize.y) thinLocal = Vector3.forward;
                    else if (hSize.x <= hSize.y && hSize.x <= hSize.z) thinLocal = Vector3.right;
                    ringFlatRot = Quaternion.FromToRotation(thinLocal, Vector3.up);
                    sb.AppendLine($"Halo Align: bounds={hSize:F4}, thinAxis={thinLocal}, flatEuler={ringFlatRot.eulerAngles:F1}");
                }
                haloInst.transform.localRotation = ringFlatRot;

                MeshRenderer mrHalo = haloInst.GetComponentInChildren<MeshRenderer>();
                if (mrHalo != null)
                {
                    mrHalo.sharedMaterial = matHalo;
                    mrHalo.shadowCastingMode = ShadowCastingMode.Off;
                    mrHalo.receiveShadows = false;
                }
                sb.AppendLine($"Halo Mounted Horizontal: hScale={hScale:F3}, worldY={haloSocket.transform.position.y:F3}");
            }

            // 2. Mount Hand_R_WeaponSocket + Hero Longblade Aeron_Sword (1.08x) + SwordTip_Socket onto mixamorig:RightHand
            Transform weaponSocketTransform = null;
            Transform tipSocketTransform = null;
            if (rightHandBone != null && rightMid1Bone != null && rightThumb1Bone != null && swordFbx != null)
            {
                var swordSocket = new GameObject("Hand_R_WeaponSocket");
                swordSocket.transform.SetParent(rightHandBone, false);
                weaponSocketTransform = swordSocket.transform;

                GameObject swordInst = (GameObject)PrefabUtility.InstantiatePrefab(swordFbx);
                swordInst.name = "Aeron_Sword";

                MeshRenderer mrSword = swordInst.GetComponentInChildren<MeshRenderer>();
                MeshFilter mfSword = swordInst.GetComponentInChildren<MeshFilter>();
                if (mrSword != null) mrSword.sharedMaterial = matSword;

                // Baked razor-slim (0.66, 0.58, 0.96) + VG_Blade taper lives inside Aeron_Sword.fbx at clean (1,1,1) scale!
                float swScale = 1.0f * hScale;
                swordInst.transform.localScale = Vector3.one * swScale;

                ComputeSwordGripAxes(mfSword != null ? mfSword.sharedMesh : null, out Vector3 tipLocalDir, out Vector3 normalLocalDir, out Vector3 gripLocalPos, out Vector3 tipLocalPos);

                Vector3 distalDir = (rightMid1Bone.position - rightHandBone.position).normalized;
                Vector3 radialDir = Vector3.ProjectOnPlane(rightThumb1Bone.position - rightMid1Bone.position, distalDir).normalized;
                Vector3 palmDownDir = Vector3.Cross(distalDir, radialDir).normalized;
                if (Vector3.Dot(palmDownDir, Vector3.up) > 0.0f) palmDownDir = -palmDownDir;

                Vector3 desiredTipWorld = (radialDir * 0.6735f + distalDir * 0.6832f - palmDownDir * 0.2822f).normalized;
                Vector3 desiredNormalWorld = (radialDir * 0.6795f - distalDir * 0.4219f + palmDownDir * 0.6002f).normalized;
                Vector3 desiredPalmWorld = rightHandBone.position + (radialDir * 0.0108f + distalDir * 0.0437f + palmDownDir * 0.0146f) * hScale;

                Quaternion targetRot = Quaternion.LookRotation(desiredTipWorld, desiredNormalWorld)
                                     * Quaternion.Inverse(Quaternion.LookRotation(tipLocalDir, normalLocalDir));

                swordInst.transform.rotation = targetRot;
                Vector3 gripWorldOffset = targetRot * (gripLocalPos * swScale);
                swordInst.transform.position = desiredPalmWorld - gripWorldOffset;
                swordInst.transform.SetParent(swordSocket.transform, true);

                var tipGo = new GameObject("SwordTip_Socket");
                tipGo.transform.SetParent(swordInst.transform, false);
                tipGo.transform.localPosition = tipLocalPos;
                tipSocketTransform = tipGo.transform;

                float gripToTipWorld = Vector3.Distance(desiredPalmWorld, tipGo.transform.position);
                sb.AppendLine($"Sword Longblade Mounted: swScale={swScale:F3}, gripToTip={gripToTipWorld:F3}m, gripLocal={gripLocalPos:F3}");
            }

            // 3. Build Silhouette-Targeted Shadow Smoke VFX (<= 110 max particles total, zero front face/chest fogging!)
            var vfxRoot = new GameObject("VFX_ShadowSmoke");
            vfxRoot.transform.SetParent(root.transform, false);

            var emitters = new List<ParticleSystem>();
            Transform backParent = spine2Bone != null ? spine2Bone : root.transform;
            Transform headParent = headBone != null ? headBone : root.transform;
            Transform shoulderLParent = leftArmBone != null ? leftArmBone : root.transform;
            Transform shoulderRParent = rightArmBone != null ? rightArmBone : root.transform;
            Transform legParent = hipsBone != null ? hipsBone : root.transform;
            Transform flankParent = spine2Bone != null ? spine2Bone : root.transform;

            emitters.Add(CreateSmokeEmitter("PS_Smoke_BackUpper", backParent, -charForward * (0.09f * hScale), matPlume, 24, 8.0f, 1.35f, 0.24f * hScale, 0.42f * hScale, 0.08f * hScale, 0.12f));
            emitters.Add(CreateSmokeEmitter("PS_Smoke_Crown", headParent, (Vector3.up * 0.08f - charForward * 0.065f) * hScale, matWisps, 14, 6.0f, 0.95f, 0.16f * hScale, 0.30f * hScale, 0.05f * hScale, 0.14f));
            emitters.Add(CreateSmokeEmitter("PS_Smoke_ShoulderL", shoulderLParent, -charForward * (0.04f * hScale), matWisps, 16, 6.0f, 1.15f, 0.18f * hScale, 0.32f * hScale, 0.06f * hScale, 0.11f));
            emitters.Add(CreateSmokeEmitter("PS_Smoke_ShoulderR", shoulderRParent, -charForward * (0.04f * hScale), matWisps, 16, 6.0f, 1.15f, 0.18f * hScale, 0.32f * hScale, 0.06f * hScale, 0.11f));
            emitters.Add(CreateSmokeEmitter("PS_Smoke_LowerLimbs", legParent, (-Vector3.up * 0.24f - charForward * 0.05f) * hScale, matPlume, 20, 7.0f, 1.25f, 0.20f * hScale, 0.36f * hScale, 0.09f * hScale, 0.10f));
            emitters.Add(CreateSmokeEmitter("PS_Smoke_Flanks", flankParent, (-Vector3.up * 0.12f - charForward * 0.05f) * hScale, matWisps, 20, 7.0f, 1.10f, 0.20f * hScale, 0.34f * hScale, 0.11f * hScale, 0.10f));

            // 3b. Floating Obsidian Diamond Shards (18 low-poly octahedra, zero texture cost)
            Mesh shardMesh = GetOrCreateDiamondShardMesh();
            ParticleSystem shardPs = CreateDiamondShardEmitter(vfxRoot.transform, shardMesh, matShard, hScale);

            // 3c. Sweeping Feathered S-Curve Ink Shadow Ribbons (zero GC alloc LineRenderers)
            AeronShadowRibbonVFX ribbonVfx = CreateShadowRibbons(vfxRoot.transform, hipsBone != null ? hipsBone : root.transform, matRibbon, hScale);

            AeronShadowVFXController vfxCtrl = root.AddComponent<AeronShadowVFXController>();
            var soVfx = new SerializedObject(vfxCtrl);
            soVfx.FindProperty("m_TrackedRoot").objectReferenceValue = hipsBone != null ? hipsBone : root.transform;
            soVfx.FindProperty("m_DiamondShardEmitter").objectReferenceValue = shardPs;
            soVfx.FindProperty("m_ShadowRibbons").objectReferenceValue = ribbonVfx;
            SerializedProperty arrProp = soVfx.FindProperty("m_SmokeEmitters");
            arrProp.arraySize = emitters.Count;
            for (int i = 0; i < emitters.Count; i++)
            {
                arrProp.GetArrayElementAtIndex(i).objectReferenceValue = emitters[i];
            }
            soVfx.ApplyModifiedPropertiesWithoutUndo();

            int totalMaxParticles = 0;
            for (int i = 0; i < emitters.Count; i++) totalMaxParticles += emitters[i].main.maxParticles;
            sb.AppendLine($"Particle Emitters: {emitters.Count} smoke (Max={totalMaxParticles}) + Shards={shardPs.main.maxParticles} + Ribbons=3");

            // 4. Build Procedural Sword Ground-Scrape Sparks + Flash Light
            CreateSparkSystemAndFlash(root.transform, matSparks, hScale, out ParticleSystem sparkPs, out Light flashLight);
            AeronSwordGroundSparkController sparkCtrl = root.AddComponent<AeronSwordGroundSparkController>();
            var soSpark = new SerializedObject(sparkCtrl);
            soSpark.FindProperty("m_WeaponSocket").objectReferenceValue = weaponSocketTransform;
            soSpark.FindProperty("m_SwordTipSocket").objectReferenceValue = tipSocketTransform;
            soSpark.FindProperty("m_SparkParticles").objectReferenceValue = sparkPs;
            soSpark.FindProperty("m_ContactFlashLight").objectReferenceValue = flashLight;
            soSpark.ApplyModifiedPropertiesWithoutUndo();
            sb.AppendLine($"Sword Sparks Attached: MaxSparks={sparkPs.main.maxParticles}, TipLinked={tipSocketTransform != null}");

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return savedPrefab;
        }

        private static ParticleSystem CreateSmokeEmitter(
            string name,
            Transform parentBone,
            Vector3 worldOffsetAtRest,
            Material mat,
            int maxParticles,
            float rateOverTime,
            float lifetime,
            float minSize,
            float maxSize,
            float shapeRadius,
            float riseSpeed)
        {
            var go = new GameObject(name);
            go.transform.position = parentBone.position + worldOffsetAtRest;
            go.transform.rotation = Quaternion.identity;
            go.transform.SetParent(parentBone, true);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.duration = 2.0f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.80f, lifetime * 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(riseSpeed * 0.5f, riseSpeed * 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startRotation = new ParticleSystem.MinMaxCurve(0.0f, Mathf.PI * 2.0f);
            main.startColor = new Color(1.0f, 1.0f, 1.0f, 0.90f);
            main.gravityModifier = -0.045f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = maxParticles;

            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rateOverTime;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = shapeRadius;

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.0f);
            vel.y = new ParticleSystem.MinMaxCurve(riseSpeed * 0.35f);
            vel.z = new ParticleSystem.MinMaxCurve(0.0f);

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1.0f, new AnimationCurve(
                new Keyframe(0.0f, 0.55f),
                new Keyframe(0.35f, 1.05f),
                new Keyframe(1.0f, 1.35f)));

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0.0f), new GradientColorKey(Color.white, 1.0f) },
                new[] { new GradientAlphaKey(0.0f, 0.0f), new GradientAlphaKey(0.92f, 0.14f), new GradientAlphaKey(0.80f, 0.72f), new GradientAlphaKey(0.0f, 1.0f) }
            );
            col.color = grad;

            ParticleSystem.TextureSheetAnimationModule tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = 8;
            tsa.numTilesY = 8;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.cycleCount = 1;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0.0f, 1.0f);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.UV2,
                ParticleSystemVertexStream.AnimBlend,
            });

            return ps;
        }

        private static void CreateSparkSystemAndFlash(Transform root, Material matSparks, float hScale, out ParticleSystem sparkPs, out Light flashLight)
        {
            var sparksRoot = new GameObject("VFX_SwordGroundSparks");
            sparksRoot.transform.SetParent(root, false);

            var psGo = new GameObject("PS_SwordGroundSparks");
            psGo.transform.SetParent(sparksRoot.transform, false);
            sparkPs = psGo.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = sparkPs.main;
            main.duration = 1.0f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.26f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f * hScale, 0.060f * hScale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.88f, 0.50f, 1.0f), new Color(1.0f, 0.45f, 0.10f, 1.0f));
            main.gravityModifier = 0.85f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;

            ParticleSystem.EmissionModule em = sparkPs.emission;
            em.enabled = true;
            em.rateOverTime = 0.0f; // Dynamically modulated by AeronSwordGroundSparkController

            ParticleSystem.ShapeModule shape = sparkPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 24.0f;
            shape.radius = 0.014f * hScale;

            ParticleSystem.ColorOverLifetimeModule col = sparkPs.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1.0f, 0.92f, 0.68f), 0.0f), new GradientColorKey(new Color(1.0f, 0.38f, 0.06f), 0.55f), new GradientColorKey(new Color(0.55f, 0.12f, 0.02f), 1.0f) },
                new[] { new GradientAlphaKey(1.0f, 0.0f), new GradientAlphaKey(0.85f, 0.55f), new GradientAlphaKey(0.0f, 1.0f) }
            );
            col.color = grad;

            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.055f;
            psr.lengthScale = 2.2f;
            psr.sharedMaterial = matSparks;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            var flashGo = new GameObject("SparkContactFlash", typeof(Light));
            flashGo.transform.SetParent(sparksRoot.transform, false);
            flashLight = flashGo.GetComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = new Color(1.0f, 0.58f, 0.20f, 1.0f);
            flashLight.range = 1.65f * hScale;
            flashLight.intensity = 0.0f;
            flashLight.shadows = LightShadows.None;
        }

        private static void ComputeSwordGripAxes(Mesh mesh, out Vector3 tipLocal, out Vector3 normalLocal, out Vector3 gripLocal, out Vector3 tipPosLocal)
        {
            if (mesh == null)
            {
                tipLocal = Vector3.down;
                normalLocal = Vector3.forward;
                gripLocal = new Vector3(0.0f, 0.846f, 0.0f);
                tipPosLocal = Vector3.zero;
                return;
            }

            Vector3 size = mesh.bounds.size;
            int longAxis = 2;
            if (size.x >= size.y && size.x >= size.z) longAxis = 0;
            else if (size.y >= size.x && size.y >= size.z) longAxis = 1;

            int thinAxis = 0;
            if (size.y <= size.x && size.y <= size.z) thinAxis = 1;
            else if (size.z <= size.x && size.z <= size.y) thinAxis = 2;

            float minAxis = mesh.bounds.min[longAxis];
            float maxAxis = mesh.bounds.max[longAxis];
            float span = Mathf.Max(1e-4f, maxAxis - minAxis);

            // Crossguard & handle sit near the pommel side (wider span than sharp point end)
            Vector3[] verts = mesh.vertices;
            float lowMaxDist = 0.0f;
            float highMaxDist = 0.0f;
            for (int i = 0; i < verts.Length; i++)
            {
                float t = (verts[i][longAxis] - minAxis) / span;
                float crossDist = 0.0f;
                for (int a = 0; a < 3; a++)
                {
                    if (a != longAxis) crossDist += verts[i][a] * verts[i][a];
                }
                if (t < 0.30f && crossDist > lowMaxDist) lowMaxDist = crossDist;
                if (t > 0.70f && crossDist > highMaxDist) highMaxDist = crossDist;
            }

            bool pommelIsHigh = highMaxDist >= lowMaxDist;
            float tipCoord = pommelIsHigh ? minAxis : maxAxis;
            float pommelCoord = pommelIsHigh ? maxAxis : minAxis;

            tipLocal = Vector3.zero;
            tipLocal[longAxis] = pommelIsHigh ? -1.0f : 1.0f;

            normalLocal = Vector3.zero;
            normalLocal[thinAxis] = 1.0f;

            gripLocal = mesh.bounds.center;
            gripLocal[longAxis] = Mathf.Lerp(tipCoord, pommelCoord, 0.846f);

            tipPosLocal = mesh.bounds.center;
            tipPosLocal[longAxis] = tipCoord;
        }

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
