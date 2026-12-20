using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace AetherBlade.Editor
{
    /// <summary>
    /// One-click WebGL portfolio PlayerSettings configurator and build launcher for itch.io / GitHub Pages deployment.
    /// </summary>
    public static class AeronWebGlBuildTools
    {
        private const string WebGlOutputDir = "Builds/WebGL";

        [MenuItem("Tools/AetherBlade/Configure WebGL Settings")]
        public static void ConfigureWebGlSettings()
        {
            AeronMainMenuBuilder.EnsurePortfolioBuildSettingsOrder();

            // Optimal settings for itch.io & GitHub Pages (Gzip + Decompression Fallback prevents MIME header failures)
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            PlayerSettings.runInBackground = true;

            AssetDatabase.SaveAssets();
            Debug.Log(
                "[AetherBlade WebGL] Configured optimal WebGL portfolio settings:\n" +
                "- Build Scene Order: 0=Aeron_MainMenu, 1=Aeron_MovementSandbox\n" +
                "- Compression: Gzip + DecompressionFallback=True (itch.io & GitHub Pages compatible)\n" +
                "- Linker: WebAssembly (Wasm), Minimal full-canvas template.");
        }

        [MenuItem("Tools/AetherBlade/Build WebGL (Portfolio Release)")]
        public static void BuildWebGlPortfolio()
        {
            ConfigureWebGlSettings();

            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            {
                EditorUtility.DisplayDialog(
                    "WebGL Build Support Not Installed",
                    "Modul WebGL Build Support belum terinstal di Unity 6000.6.4f1.\n\n" +
                    "Cara install (1x saja):\n" +
                    "1. Buka Unity Hub -> tab Installs\n" +
                    "2. Klik ikon gerigi pada Unity 6000.6.4f1 -> Add modules\n" +
                    "3. Centang 'WebGL Build Support' -> Install\n" +
                    "4. Restart Unity Editor lalu jalankan menu ini lagi.\n\n" +
                    "(Pengaturan WebGL PlayerSettings & Scene Build Order sudah otomatis disimpan!)",
                    "OK");
                return;
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            {
                Debug.Log("[AetherBlade WebGL] Switching active build target to WebGL before building (required for URP WebGL Forward shader variants)...");
                if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                {
                    Debug.LogError("[AetherBlade WebGL] Failed to switch active build target to WebGL.");
                    return;
                }
            }

            // Clean previous hashed WebGL artifacts so old .unityweb files do not bloat the itch.io ZIP
            if (Directory.Exists(WebGlOutputDir))
            {
                Directory.Delete(WebGlOutputDir, true);
            }
            Directory.CreateDirectory(WebGlOutputDir);
            string[] scenes = new string[EditorBuildSettings.scenes.Length];
            for (int i = 0; i < EditorBuildSettings.scenes.Length; i++)
            {
                scenes[i] = EditorBuildSettings.scenes[i].path;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = WebGlOutputDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                long totalBytes = 0;
                foreach (string file in Directory.GetFiles(WebGlOutputDir, "*", SearchOption.AllDirectories))
                {
                    totalBytes += new FileInfo(file).Length;
                }
                Debug.Log($"[AetherBlade WebGL] Build SUCCEEDED -> {Path.GetFullPath(WebGlOutputDir)} ({totalBytes / (1024f * 1024f):0.0} MB)");
                EditorUtility.RevealInFinder(Path.Combine(WebGlOutputDir, "index.html"));
            }
            else
            {
                Debug.LogError($"[AetherBlade WebGL] Build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
            }
        }
    }
}
