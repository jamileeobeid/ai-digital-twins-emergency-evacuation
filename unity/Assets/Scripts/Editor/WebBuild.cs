using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EvacTwin.EditorTools
{
    /// <summary>
    /// Builds one scene as a Unity Web (WebGL) app that the EvacTwin web dashboard can embed.
    ///   Menu:  Tools > EvacTwin > Build for Dashboard (Web)   (builds the scene that is open now)
    ///   Batch: Unity.exe -batchmode -quit -projectPath unity -buildTarget WebGL
    ///          -executeMethod EvacTwin.EditorTools.WebBuild.BuildFromCommandLine
    ///          [-evactwinScene Assets/Scenes/Campus_BLD-CD_demo.unity] [-evactwinOut ../web-build/evactwin]
    /// Output: web-build/evactwin/ next to the unity/ folder. Copy its Build/ folder and build.json
    /// into the dashboard's unity/ folder.
    ///
    /// Uses gzip + "decompression fallback" so the build also works on static hosts that cannot set
    /// Content-Encoding headers (GitHub Pages, python -m http.server). Player Settings are restored afterwards,
    /// so this does not change ProjectSettings.asset.
    /// </summary>
    public static class WebBuild
    {
        const string DefaultScene = "Assets/Scenes/Campus_BLD-CD_demo.unity";
        const string DefaultOut = "../web-build/evactwin";

        [MenuItem("Tools/EvacTwin/Build for Dashboard (Web)")]
        public static void BuildFromMenu()
        {
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(scene)) scene = DefaultScene;
            Build(scene, DefaultOut);
        }

        public static void BuildFromCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            string Arg(string name, string fallback)
            {
                int i = Array.IndexOf(args, name);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
            }
            bool ok = Build(Arg("-evactwinScene", DefaultScene), Arg("-evactwinOut", DefaultOut));
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool Build(string scenePath, string outDir)
        {
            var oldCompression = PlayerSettings.WebGL.compressionFormat;
            bool oldFallback = PlayerSettings.WebGL.decompressionFallback;
            bool oldBackground = PlayerSettings.runInBackground;
            try
            {
                PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
                PlayerSettings.WebGL.decompressionFallback = true;
                PlayerSettings.runInBackground = true;

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { scenePath },
                    locationPathName = outDir,
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None,
                });
                if (report.summary.result != BuildResult.Succeeded)
                {
                    Debug.LogError($"[EvacTwin] Web build failed: {report.summary.result}, {report.summary.totalErrors} errors.");
                    return false;
                }
                WriteBuildInfo(outDir, scenePath);
                Debug.Log($"[EvacTwin] Web build OK: {Path.GetFullPath(outDir)} ({report.summary.totalSize / (1024 * 1024)} MB)");
                return true;
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat = oldCompression;
                PlayerSettings.WebGL.decompressionFallback = oldFallback;
                PlayerSettings.runInBackground = oldBackground;
            }
        }

        /// <summary>Writes build.json so the dashboard knows the exact file names (they change with the compression settings).</summary>
        static void WriteBuildInfo(string outDir, string scenePath)
        {
            string buildDir = Path.Combine(outDir, "Build");
            string[] files = Directory.GetFiles(buildDir).Select(Path.GetFileName).ToArray();
            string Find(Func<string, bool> match) => files.FirstOrDefault(match) ?? "";
            var info = new BuildInfo
            {
                loaderUrl = "Build/" + Find(f => f.EndsWith(".loader.js")),
                dataUrl = "Build/" + Find(f => f.Contains(".data")),
                frameworkUrl = "Build/" + Find(f => f.Contains(".framework.js")),
                codeUrl = "Build/" + Find(f => f.Contains(".wasm")),
                streamingAssetsUrl = "StreamingAssets",
                productName = PlayerSettings.productName,
                productVersion = PlayerSettings.bundleVersion,
                companyName = PlayerSettings.companyName,
                unityVersion = Application.unityVersion,
                scene = scenePath,
                builtAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
            };
            File.WriteAllText(Path.Combine(outDir, "build.json"), JsonUtility.ToJson(info, true));
        }

        [Serializable]
        class BuildInfo
        {
            public string loaderUrl, dataUrl, frameworkUrl, codeUrl, streamingAssetsUrl;
            public string productName, productVersion, companyName, unityVersion, scene, builtAt;
        }
    }
}
