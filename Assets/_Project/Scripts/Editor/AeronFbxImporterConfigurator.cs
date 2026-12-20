using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AetherBlade.Editor
{
    /// <summary>
    /// Unified FBX importer configurator and scale-integrity auditor for Aeron animation batches.
    /// Eliminates duplicated Generic Avatar + clip setup logic across locomotion and combat FBX folders.
    /// </summary>
    internal static class AeronFbxImporterConfigurator
    {
        /// <summary>
        /// Configures all FBX animation assets in <paramref name="directory"/> to share the Generic Avatar
        /// from <paramref name="baseModelPath"/>, sets consistent loop/root flags, and audits Armature scale.
        /// </summary>
        public static void ConfigureBatch(
            string batchLabel,
            string directory,
            string[] clipNames,
            bool loopTime,
            string baseModelPath,
            StringBuilder sb)
        {
            if (clipNames == null || clipNames.Length == 0)
            {
                return;
            }

            Avatar sourceAvatar = LoadAvatarFromModel(baseModelPath);
            int configured = 0;

            for (int i = 0; i < clipNames.Length; i++)
            {
                string clipName = clipNames[i];
                string fbxPath = $"{directory}/{clipName}.fbx";
                if (!File.Exists(fbxPath))
                {
                    Debug.LogWarning($"[AeronFbxImporter] Missing {batchLabel} FBX: {fbxPath}");
                    continue;
                }

                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null)
                {
                    continue;
                }

                bool dirty = ConfigureSingleImporter(importer, clipName, loopTime, sourceAvatar);
                if (dirty)
                {
                    importer.SaveAndReimport();
                }

                configured++;
            }

            float maxArmScale = AuditMaxArmatureScale(directory, clipNames);
            sb.AppendLine(
                $"{batchLabel} FBX Importers Configured: {configured}/{clipNames.Length} " +
                $"(Generic Avatar={(sourceAvatar != null ? sourceAvatar.name : "Self")}, " +
                $"LoopTime={loopTime}, MaxArmatureScale={maxArmScale:0.000})");
        }

        /// <summary>
        /// Loads the primary non-preview <see cref="AnimationClip"/> embedded in an FBX asset.
        /// </summary>
        public static AnimationClip LoadClip(string fbxPath)
        {
            UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < subs.Length; i++)
            {
                if (subs[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                {
                    return clip;
                }
            }

            Debug.LogWarning($"[AeronFbxImporter] Missing AnimationClip inside {fbxPath}");
            return null;
        }

        private static Avatar LoadAvatarFromModel(string fbxPath)
        {
            UnityEngine.Object[] modelAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < modelAssets.Length; i++)
            {
                if (modelAssets[i] is Avatar av)
                {
                    return av;
                }
            }

            return null;
        }

        private static bool ConfigureSingleImporter(
            ModelImporter importer,
            string clipName,
            bool loopTime,
            Avatar sourceAvatar)
        {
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
                    existing[0].name != clipName || existing[0].loopTime != loopTime || !existing[0].keepOriginalPositionY;

                if (needsClipUpdate)
                {
                    ModelImporterClipAnimation c = defaults[0];
                    c.name = clipName;
                    c.loopTime = loopTime;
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

            return dirty;
        }

        private static float AuditMaxArmatureScale(string directory, string[] clipNames)
        {
            float maxArmScale = 1.0f;
            for (int i = 0; i < clipNames.Length; i++)
            {
                AnimationClip clip = LoadClip($"{directory}/{clipNames[i]}.fbx");
                if (clip == null) continue;

                EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
                for (int b = 0; b < bindings.Length; b++)
                {
                    if (bindings[b].path == "Armature" &&
                        bindings[b].propertyName.StartsWith("m_LocalScale.", StringComparison.Ordinal))
                    {
                        AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, bindings[b]);
                        if (curve != null && curve.length > 0)
                        {
                            float value = Mathf.Abs(curve.Evaluate(0.0f));
                            if (value > maxArmScale) maxArmScale = value;
                        }
                    }
                }
            }

            return maxArmScale;
        }
    }
}
