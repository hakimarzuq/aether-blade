using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using AetherBlade.Combat;
using UnityEditor;
using UnityEngine;

namespace AetherBlade.Editor
{
    public readonly struct CombatVfxPrefabBundle
    {
        public readonly GameObject Slash01Prefab;
        public readonly GameObject Slash02Prefab;
        public readonly GameObject Slash03FinisherPrefab;
        public readonly GameObject HitImpactPrefab;
        public readonly Material BladeTrailMaterial;

        public CombatVfxPrefabBundle(GameObject s1, GameObject s2, GameObject s3, GameObject hit, Material trailMat)
        {
            Slash01Prefab = s1;
            Slash02Prefab = s2;
            Slash03FinisherPrefab = s3;
            HitImpactPrefab = hit;
            BladeTrailMaterial = trailMat;
        }
    }

    /// <summary>
    /// Configures the 15 exported Blender VFX meshes & 4 calligraphic 1024px brush textures,
    /// creates URP materials (AeronSlashArc & AeronStylizedSmoke), and builds 4 zero-GC combat VFX prefabs:
    /// VFX_Aeron_Slash_01, VFX_Aeron_Slash_02, VFX_Aeron_Slash_03_Finisher, and VFX_Aeron_HitImpact.
    /// </summary>
    public static class AeronCombatVfxPrefabBuilder
    {
        private const string ModelsDir = "Assets/Characters/Aeron/VFX/Combat/Models";
        private const string TexturesDir = "Assets/Characters/Aeron/VFX/Combat/Textures";
        private const string MaterialsDir = "Assets/Characters/Aeron/VFX/Combat/Materials";
        private const string PrefabsDir = "Assets/Characters/Aeron/VFX/Combat/Prefabs";

        private const string SlashArcShaderPath = "Assets/Characters/Aeron/Shaders/AeronSlashArc.shader";
        private const string SmokeShaderPath = "Assets/Characters/Aeron/Shaders/AeronStylizedSmoke.shader";
        private const string MatSparksPath = "Assets/Characters/Aeron/Materials/MAT_Aeron_SwordSparks.mat";

        private static readonly string[] s_VfxMeshNames =
        {
            "SM_VFX_Slash01_Main",
            "SM_VFX_Slash01_Echo",
            "SM_VFX_Slash01_Core",
            "SM_VFX_Slash02_Main",
            "SM_VFX_Slash02_Echo",
            "SM_VFX_Slash02_Core",
            "SM_VFX_Slash03_VortexMain",
            "SM_VFX_Slash03_VortexEcho",
            "SM_VFX_Slash03_Core",
            "SM_VFX_Slash03_GroundStar",
        };

        [MenuItem("Tools/AetherBlade/Build Combat Slash VFX Prefabs")]
        public static void BuildFromMenu()
        {
            var sb = new StringBuilder();
            BuildAllVfxPrefabs(sb);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AeronCombatVfxBuilder]\n{sb}");
        }

        public static CombatVfxPrefabBundle BuildAllVfxPrefabs(StringBuilder sb)
        {
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(PrefabsDir);

            ConfigureVfxTextures();
            ConfigureVfxMeshImporters(sb);

            Shader slashShader = LoadShader("AetherBlade/Aeron/SlashArc", SlashArcShaderPath);
            Shader smokeShader = LoadShader("AetherBlade/Aeron/StylizedSmoke", SmokeShaderPath);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            sb.AppendLine($"Combat VFX Shaders: SlashArc={slashShader != null && slashShader.isSupported}, StylizedSmoke={smokeShader != null && smokeShader.isSupported}");

            Texture2D texMain = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesDir}/TEX_VFX_SlashBrush_Main.png");
            Texture2D texCore = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesDir}/TEX_VFX_SlashBrush_Core.png");
            Texture2D texNoise = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesDir}/TEX_VFX_SlashErosion_Noise.png");

            // Create Void-Crimson & White-Hot HDR Materials matching our approved Blender Lookdev 1:1
            Material matMain = CreateSlashMat($"{MaterialsDir}/MAT_VFX_Slash_Main.mat", slashShader, texMain, texNoise, mode: 0.0f, emission: 2.3f);
            Material matEcho = CreateSlashMat($"{MaterialsDir}/MAT_VFX_Slash_Echo.mat", slashShader, texMain, texNoise, mode: 1.0f, emission: 1.15f);
            Material matCore = CreateSlashMat($"{MaterialsDir}/MAT_VFX_Slash_Core.mat", slashShader, texCore, texNoise, mode: 2.0f, emission: 9.5f);
            Material matBladeTrail = CreateSlashMat($"{MaterialsDir}/MAT_VFX_BladeTrail.mat", slashShader, texMain, texNoise, mode: 0.0f, emission: 3.4f);
            matBladeTrail.SetFloat("_WipeProgress", 1.35f);
            matBladeTrail.SetFloat("_Dissolve", 0.0f);
            EditorUtility.SetDirty(matBladeTrail);

            // Clean up obsolete smoke / spike / debris materials if present
            string[] obsoleteMats =
            {
                $"{MaterialsDir}/MAT_VFX_ShockwaveSmoke.mat",
                $"{MaterialsDir}/MAT_VFX_Slash_Spikes.mat",
                $"{MaterialsDir}/MAT_VFX_HitCross.mat",
                $"{MaterialsDir}/MAT_VFX_ObsidianDebris.mat",
            };
            for (int i = 0; i < obsoleteMats.Length; i++)
            {
                if (File.Exists(obsoleteMats[i])) AssetDatabase.DeleteAsset(obsoleteMats[i]);
            }

            Material matGroundStar = GetOrCreateMaterial($"{MaterialsDir}/MAT_VFX_GroundStar.mat", smokeShader);
            matGroundStar.SetColor("_LitColor", new Color(0.98f, 0.96f, 0.92f, 1.0f));
            matGroundStar.SetColor("_ShadowColor", new Color(0.85f, 0.82f, 0.78f, 1.0f));
            matGroundStar.SetFloat("_Opacity", 0.78f);
            matGroundStar.SetFloat("_FresnelSoftness", 0.05f);
            EditorUtility.SetDirty(matGroundStar);

            Material matSpark = AssetDatabase.LoadAssetAtPath<Material>(MatSparksPath);

            GameObject pS1 = BuildSlash01Prefab(matMain, matEcho, matCore, matSpark);
            GameObject pS2 = BuildSlash02Prefab(matMain, matEcho, matCore, matSpark);
            GameObject pS3 = BuildSlash03FinisherPrefab(matMain, matEcho, matCore, matGroundStar, matSpark);
            GameObject pHit = BuildHitImpactPrefab(matSpark);

            sb.AppendLine($"Combat VFX Prefabs Built: 4/4 (Slash_01={pS1 != null}, Slash_02={pS2 != null}, Slash_03={pS3 != null} [Clean: NoSmoke/NoSpikes/NoDebris], HitImpact={pHit != null}, BladeTrailMat={matBladeTrail != null})");
            return new CombatVfxPrefabBundle(pS1, pS2, pS3, pHit, matBladeTrail);
        }

        private static GameObject BuildSlash01Prefab(
            Material matMain, Material matEcho, Material matCore, Material matSpark)
        {
            var root = new GameObject("VFX_Aeron_Slash_01");
            var layers = new List<CombatVfxLayerTrack>();

            // Slash_01: Ascending Diagonal Cleave (Left-Low -X -> Front +Z -> Right-High +X => +26 deg Roll on Z!)
            layers.Add(AddMeshLayer(root.transform, "MainArc", "SM_VFX_Slash01_Main", matMain,
                new Vector3(0.0f, 0.96f, 0.15f), new Vector3(6.0f, -8.0f, 26.0f),
                delay: 0.0f, duration: 0.38f, wipeEnd: 0.24f, dissolveStart: 0.42f,
                startS: 0.72f, peakS: 1.02f, endS: 1.14f, spinYaw: 22.0f, isOpacityOnly: false, baseOpacity: 1.0f));

            layers.Add(AddMeshLayer(root.transform, "EchoArc", "SM_VFX_Slash01_Echo", matEcho,
                new Vector3(0.0f, 0.93f, 0.12f), new Vector3(8.0f, -14.0f, 24.0f),
                delay: 0.02f, duration: 0.44f, wipeEnd: 0.26f, dissolveStart: 0.38f,
                startS: 0.74f, peakS: 1.05f, endS: 1.18f, spinYaw: 26.0f, isOpacityOnly: false, baseOpacity: 0.90f));

            layers.Add(AddMeshLayer(root.transform, "RazorCore", "SM_VFX_Slash01_Core", matCore,
                new Vector3(0.0f, 0.98f, 0.16f), new Vector3(6.0f, -6.0f, 26.0f),
                delay: 0.0f, duration: 0.28f, wipeEnd: 0.22f, dissolveStart: 0.36f,
                startS: 0.75f, peakS: 1.02f, endS: 1.10f, spinYaw: 18.0f, isOpacityOnly: false, baseOpacity: 1.0f));

            ParticleSystem sparks = CreateDirectionalSparkBurst(
                root.transform, "PS_Slash01_Sparks", new Vector3(0.0f, 0.96f, 1.15f),
                Quaternion.LookRotation(new Vector3(0.82f, 0.48f, 0.32f)), matSpark,
                burstCount: 18, minSpeed: 6.5f, maxSpeed: 13.5f, lengthScale: 4.5f, delay: 0.04f);

            Light flash = CreateImpactLight(root.transform, new Vector3(0.0f, 1.05f, 1.10f), new Color(1.0f, 0.35f, 0.18f), 6.0f);

            AeronCombatVfxInstance inst = root.AddComponent<AeronCombatVfxInstance>();
            inst.Configure(layers.ToArray(), new[] { sparks }, flash, 0.03f, 9.5f, 0.14f, 0.85f);
            return SaveAndDestroyPrefab(root, $"{PrefabsDir}/VFX_Aeron_Slash_01.prefab");
        }

        private static GameObject BuildSlash02Prefab(
            Material matMain, Material matEcho, Material matCore, Material matSpark)
        {
            var root = new GameObject("VFX_Aeron_Slash_02");
            var layers = new List<CombatVfxLayerTrack>();

            // Slash_02: Reverse Descending Cross-Rip (Right-High +X -> Front +Z -> Left-Low -X)
            layers.Add(AddMeshLayer(root.transform, "MainArc", "SM_VFX_Slash02_Main", matMain,
                new Vector3(0.0f, 0.92f, 0.18f), new Vector3(10.0f, 10.0f, 24.0f),
                delay: 0.0f, duration: 0.40f, wipeEnd: 0.22f, dissolveStart: 0.40f,
                startS: 0.74f, peakS: 1.04f, endS: 1.18f, spinYaw: -22.0f, isOpacityOnly: false, baseOpacity: 1.0f));

            layers.Add(AddMeshLayer(root.transform, "EchoArc", "SM_VFX_Slash02_Echo", matEcho,
                new Vector3(0.0f, 0.88f, 0.15f), new Vector3(12.0f, 16.0f, 22.0f),
                delay: 0.02f, duration: 0.46f, wipeEnd: 0.24f, dissolveStart: 0.36f,
                startS: 0.76f, peakS: 1.06f, endS: 1.22f, spinYaw: -26.0f, isOpacityOnly: false, baseOpacity: 0.90f));

            layers.Add(AddMeshLayer(root.transform, "RazorCore", "SM_VFX_Slash02_Core", matCore,
                new Vector3(0.0f, 0.94f, 0.19f), new Vector3(10.0f, 8.0f, 24.0f),
                delay: 0.0f, duration: 0.28f, wipeEnd: 0.20f, dissolveStart: 0.35f,
                startS: 0.75f, peakS: 1.04f, endS: 1.12f, spinYaw: -18.0f, isOpacityOnly: false, baseOpacity: 1.0f));

            ParticleSystem sparks = CreateDirectionalSparkBurst(
                root.transform, "PS_Slash02_Sparks", new Vector3(0.0f, 0.86f, 1.15f),
                Quaternion.LookRotation(new Vector3(-0.84f, -0.22f, 0.42f)), matSpark,
                burstCount: 24, minSpeed: 7.5f, maxSpeed: 15.0f, lengthScale: 5.0f, delay: 0.035f);

            Light flash = CreateImpactLight(root.transform, new Vector3(0.0f, 0.95f, 1.15f), new Color(1.0f, 0.30f, 0.14f), 6.5f);

            AeronCombatVfxInstance inst = root.AddComponent<AeronCombatVfxInstance>();
            inst.Configure(layers.ToArray(), new[] { sparks }, flash, 0.03f, 11.5f, 0.15f, 0.90f);
            return SaveAndDestroyPrefab(root, $"{PrefabsDir}/VFX_Aeron_Slash_02.prefab");
        }

        private static GameObject BuildSlash03FinisherPrefab(
            Material matMain, Material matEcho, Material matCore,
            Material matGroundStar, Material matSpark)
        {
            var root = new GameObject("VFX_Aeron_Slash_03_Finisher");
            var layers = new List<CombatVfxLayerTrack>();

            // Colossal 315-degree Vortex Crescent (clean: NO smoke, NO spike cards, NO rock debris!)
            layers.Add(AddMeshLayer(root.transform, "VortexMain", "SM_VFX_Slash03_VortexMain", matMain,
                new Vector3(0.0f, 0.80f, 0.15f), new Vector3(10.0f, -18.0f, -10.0f),
                delay: 0.0f, duration: 0.56f, wipeEnd: 0.26f, dissolveStart: 0.44f,
                startS: 0.70f, peakS: 1.04f, endS: 1.20f, spinYaw: 42.0f, isOpacityOnly: false, baseOpacity: 1.0f));

            layers.Add(AddMeshLayer(root.transform, "VortexEcho", "SM_VFX_Slash03_VortexEcho", matEcho,
                new Vector3(0.0f, 0.75f, 0.12f), new Vector3(12.0f, -26.0f, -8.0f),
                delay: 0.025f, duration: 0.62f, wipeEnd: 0.28f, dissolveStart: 0.40f,
                startS: 0.74f, peakS: 1.08f, endS: 1.24f, spinYaw: 48.0f, isOpacityOnly: false, baseOpacity: 0.92f));

            layers.Add(AddMeshLayer(root.transform, "VortexCore", "SM_VFX_Slash03_Core", matCore,
                new Vector3(0.0f, 0.83f, 0.16f), new Vector3(10.0f, -14.0f, -10.0f),
                delay: 0.01f, duration: 0.42f, wipeEnd: 0.22f, dissolveStart: 0.36f,
                startS: 0.74f, peakS: 1.04f, endS: 1.14f, spinYaw: 32.0f, isOpacityOnly: false, baseOpacity: 1.0f));

            // Crisp Ground Radial Air-Slice Star Ring
            layers.Add(AddMeshLayer(root.transform, "GroundStar", "SM_VFX_Slash03_GroundStar", matGroundStar,
                new Vector3(0.0f, 0.02f, 1.15f), Vector3.zero,
                delay: 0.07f, duration: 0.42f, wipeEnd: 0.14f, dissolveStart: 0.36f,
                startS: 0.48f, peakS: 1.05f, endS: 1.38f, spinYaw: 0.0f, isOpacityOnly: true, baseOpacity: 0.78f));

            ParticleSystem sparks = CreateDirectionalSparkBurst(
                root.transform, "PS_Finisher_Sparks", new Vector3(0.0f, 0.72f, 1.22f),
                Quaternion.LookRotation(new Vector3(0.0f, 0.75f, 0.65f)), matSpark,
                burstCount: 44, minSpeed: 8.5f, maxSpeed: 19.5f, lengthScale: 5.8f, delay: 0.06f, coneAngle: 56.0f);

            Light flash = CreateImpactLight(root.transform, new Vector3(0.0f, 1.15f, 1.20f), new Color(1.0f, 0.42f, 0.18f), 9.0f);

            AeronCombatVfxInstance inst = root.AddComponent<AeronCombatVfxInstance>();
            inst.Configure(layers.ToArray(), new[] { sparks }, flash, 0.06f, 18.0f, 0.22f, 1.15f);
            return SaveAndDestroyPrefab(root, $"{PrefabsDir}/VFX_Aeron_Slash_03_Finisher.prefab");
        }

        private static GameObject BuildHitImpactPrefab(Material matSpark)
        {
            var root = new GameObject("VFX_Aeron_HitImpact");

            // Clean high-velocity metallic ember sparks spraying along +Z (= SlashTangent!) + HDR flash light (no flat spike cards!)
            ParticleSystem sparks = CreateDirectionalSparkBurst(
                root.transform, "PS_HitImpact_Sparks", Vector3.zero, Quaternion.identity, matSpark,
                burstCount: 34, minSpeed: 7.5f, maxSpeed: 17.0f, lengthScale: 5.2f, delay: 0.0f, coneAngle: 30.0f);

            Light flash = CreateImpactLight(root.transform, Vector3.zero, new Color(1.0f, 0.85f, 0.68f), 6.0f);

            AeronCombatVfxInstance inst = root.AddComponent<AeronCombatVfxInstance>();
            inst.Configure(Array.Empty<CombatVfxLayerTrack>(), new[] { sparks }, flash, 0.0f, 18.0f, 0.12f, 0.75f);
            return SaveAndDestroyPrefab(root, $"{PrefabsDir}/VFX_Aeron_HitImpact.prefab");
        }

        private static CombatVfxLayerTrack AddMeshLayer(
            Transform parent,
            string childName,
            string meshFbxName,
            Material mat,
            Vector3 localPos,
            Vector3 localEuler,
            float delay,
            float duration,
            float wipeEnd,
            float dissolveStart,
            float startS,
            float peakS,
            float endS,
            float spinYaw,
            bool isOpacityOnly,
            float baseOpacity)
        {
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, Quaternion.Euler(localEuler));
            go.transform.localScale = Vector3.one * startS;

            Mesh mesh = LoadMesh($"{ModelsDir}/{meshFbxName}.fbx");
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            return new CombatVfxLayerTrack
            {
                TargetRenderer = mr,
                TargetTransform = go.transform,
                Delay = delay,
                Duration = duration,
                WipeEndFraction = wipeEnd,
                DissolveStartFraction = dissolveStart,
                StartScale = Vector3.one * startS,
                PeakScale = Vector3.one * peakS,
                EndScale = Vector3.one * endS,
                SpinYawDeg = spinYaw,
                IsOpacityOnly = isOpacityOnly,
                BaseOpacity = baseOpacity,
            };
        }

        private static ParticleSystem CreateDirectionalSparkBurst(
            Transform parent,
            string name,
            Vector3 localPos,
            Quaternion localRot,
            Material sparkMat,
            int burstCount,
            float minSpeed,
            float maxSpeed,
            float lengthScale,
            float delay,
            float coneAngle = 32.0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, localRot);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.65f;
            main.startDelay = delay;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.068f);
            main.gravityModifier = 1.65f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = burstCount + 8;

            ParticleSystem.MinMaxGradient startCol = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.92f, 0.72f, 1.0f),
                new Color(1.0f, 0.28f, 0.06f, 1.0f));
            main.startColor = startCol;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0.0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0.0f, (short)burstCount) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = coneAngle;
            shape.radius = 0.14f;

            ParticleSystem.ColorOverLifetimeModule colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.95f, 0.80f), 0.0f),
                    new GradientColorKey(new Color(1.0f, 0.32f, 0.06f), 0.45f),
                    new GradientColorKey(new Color(0.75f, 0.05f, 0.02f), 1.0f),
                },
                new[]
                {
                    new GradientAlphaKey(1.0f, 0.0f),
                    new GradientAlphaKey(0.95f, 0.55f),
                    new GradientAlphaKey(0.0f, 1.0f),
                });
            colLife.color = grad;

            ParticleSystem.LimitVelocityOverLifetimeModule drag = ps.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.dampen = 0.22f;

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = lengthScale;
            psr.velocityScale = 0.12f;
            if (sparkMat != null) psr.sharedMaterial = sparkMat;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;

            return ps;
        }

        private static Light CreateImpactLight(Transform parent, Vector3 localPos, Color color, float range)
        {
            var go = new GameObject("ImpactFlashLight", typeof(Light));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light l = go.GetComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = 0.0f;
            l.shadows = LightShadows.None;
            return l;
        }

        private static Material CreateSlashMat(string path, Shader shader, Texture2D mainTex, Texture2D noiseTex, float mode, float emission)
        {
            Material mat = GetOrCreateMaterial(path, shader);
            mat.SetTexture("_MainTex", mainTex);
            mat.SetTexture("_NoiseTex", noiseTex);
            mat.SetColor("_InkColor", new Color(0.012f, 0.004f, 0.008f, 1.0f));
            mat.SetColor("_CrimsonColor", new Color(0.86f, 0.022f, 0.032f, 1.0f));
            mat.SetColor("_HotColor", new Color(1.0f, 0.92f, 0.78f, 1.0f));
            mat.SetFloat("_EmissionStrength", emission);
            mat.SetFloat("_WipeProgress", 1.2f);
            mat.SetFloat("_Dissolve", 0.0f);
            mat.SetFloat("_Opacity", 1.0f);
            mat.SetFloat("_Mode", mode);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateMaterial(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null && mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        private static Shader LoadShader(string shaderName, string assetPath)
        {
            Shader s = Shader.Find(shaderName);
            if (s != null) return s;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Shader>(assetPath) ?? Shader.Find(shaderName);
        }

        private static void ConfigureVfxTextures()
        {
            string[] names =
            {
                "TEX_VFX_SlashBrush_Main.png",
                "TEX_VFX_SlashBrush_Core.png",
                "TEX_VFX_SlashErosion_Noise.png",
            };
            for (int i = 0; i < names.Length; i++)
            {
                string p = $"{TexturesDir}/{names[i]}";
                if (!File.Exists(p)) continue;
                TextureImporter ti = AssetImporter.GetAtPath(p) as TextureImporter;
                if (ti == null) continue;
                bool isNoise = names[i].Contains("Noise");
                TextureWrapMode desiredWrap = isNoise ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                if (ti.sRGBTexture || ti.wrapMode != desiredWrap || ti.mipmapEnabled)
                {
                    ti.sRGBTexture = false;
                    ti.wrapMode = desiredWrap;
                    ti.mipmapEnabled = false;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.SaveAndReimport();
                }
            }
        }

        private static void ConfigureVfxMeshImporters(StringBuilder sb)
        {
            int ok = 0;
            for (int i = 0; i < s_VfxMeshNames.Length; i++)
            {
                string p = $"{ModelsDir}/{s_VfxMeshNames[i]}.fbx";
                if (!File.Exists(p)) continue;
                ModelImporter imp = AssetImporter.GetAtPath(p) as ModelImporter;
                if (imp == null) continue;
                if (imp.animationType != ModelImporterAnimationType.None || imp.importAnimation || imp.materialImportMode != ModelImporterMaterialImportMode.None)
                {
                    imp.animationType = ModelImporterAnimationType.None;
                    imp.importAnimation = false;
                    imp.materialImportMode = ModelImporterMaterialImportMode.None;
                    imp.SaveAndReimport();
                }
                ok++;
            }
            sb.AppendLine($"Combat VFX Mesh Importers Configured: {ok}/{s_VfxMeshNames.Length}");
        }

        private static Mesh LoadMesh(string fbxPath)
        {
            UnityEngine.Object[] subs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < subs.Length; i++)
            {
                if (subs[i] is Mesh m) return m;
            }
            Debug.LogWarning($"[AeronCombatVfxBuilder] Missing Mesh inside {fbxPath}");
            return null;
        }

        private static GameObject SaveAndDestroyPrefab(GameObject root, string prefabPath)
        {
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }
    }
}
