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
    }
}
