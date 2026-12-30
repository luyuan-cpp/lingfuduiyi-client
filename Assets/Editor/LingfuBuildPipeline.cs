using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lingfu.Editor
{
    /// <summary>
    /// Cross-platform production player build pipeline for 《灵符对弈》:
    /// - Windows64 (PC: Steam / WeGame / Epic / TapTap PC)
    /// - WebGL / WASM (WeChat / Douyin / Kuaishou / QQ / Poki / Discord / YouTube Playables)
    /// - Android (TapTap / Google Play / Domestic Stores / HarmonyOS bridge)
    /// - iOS (App Store Xcode project export)
    /// </summary>
    public static class LingfuBuildPipeline
    {
        private const string MainScenePath = "Assets/Scenes/LingfuMain.unity";

        [Serializable]
        private class PlayerBuildReportDto
        {
            public bool ok;
            public string target;
            public string result;
            public string output_path;
            public long total_output_bytes;
            public int output_file_count;
            public int total_errors;
            public int total_warnings;
            public double duration_seconds;
        }

        [MenuItem("灵符对弈/2. 构建 Windows 64位 PC 客户端")]
        public static void BuildWindows64FromCli() =>
            RunBuild(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, "Windows64", "Builds/Windows64/LingfuDuiyi.exe");

        [MenuItem("灵符对弈/3. 构建 WebGL 小游戏与网页客户端")]
        public static void BuildWebGLFromCli()
        {
            // Single-thread WASM + decompression fallback for universal WeChat/Douyin/browser compatibility
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.threadsSupport = false;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
            RunBuild(BuildTarget.WebGL, BuildTargetGroup.WebGL, "WebGL", "Builds/WebGL");
        }

        [MenuItem("灵符对弈/4. 构建 Android 客户端")]
        public static void BuildAndroidFromCli()
        {
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            RunBuild(BuildTarget.Android, BuildTargetGroup.Android, "Android", "Builds/Android/LingfuDuiyi.apk");
        }

        [MenuItem("灵符对弈/5. 导出 iOS Xcode 工程")]
        public static void BuildIOSFromCli() =>
            RunBuild(BuildTarget.iOS, BuildTargetGroup.iOS, "iOS", "Builds/iOS");

        private static readonly string[] ThemeDefineSymbols =
        {
            "GAME_THEME_ALL", "GAME_THEME_DAO_Q", "GAME_THEME_COC_CARTOON", "GAME_THEME_NATIVE"
        };

        private static readonly string[] OrientationDefineSymbols =
        {
            "GAME_ORIENTATION_BOTH", "GAME_ORIENTATION_LANDSCAPE", "GAME_ORIENTATION_PORTRAIT"
        };

        public static string ApplyOrientationScriptingDefine(NamedBuildTarget namedTarget, string orientation)
        {
            string norm = string.IsNullOrEmpty(orientation) ? "both" : orientation.Trim().ToLowerInvariant();
            string activeDefine = norm switch
            {
                "landscape" => "GAME_ORIENTATION_LANDSCAPE",
                "portrait" => "GAME_ORIENTATION_PORTRAIT",
                _ => "GAME_ORIENTATION_BOTH"
            };
            string current = PlayerSettings.GetScriptingDefineSymbols(namedTarget);
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(current))
            {
                foreach (string sym in current.Split(';'))
                {
                    string s = sym.Trim();
                    if (string.IsNullOrEmpty(s)) continue;
                    bool isOrient = false;
                    foreach (string od in OrientationDefineSymbols)
                    {
                        if (string.Equals(s, od, StringComparison.OrdinalIgnoreCase)) { isOrient = true; break; }
                    }
                    if (!isOrient) parts.Add(s);
                }
            }
            parts.Add(activeDefine);
            PlayerSettings.SetScriptingDefineSymbols(namedTarget, string.Join(";", parts));
            return activeDefine;
        }

        public static string ApplyThemeScriptingDefine(NamedBuildTarget namedTarget, string theme)
        {
            string norm = string.IsNullOrEmpty(theme) ? "all" : theme.Trim().ToLowerInvariant();
            string activeDefine = norm switch
            {
                "dao_q" => "GAME_THEME_DAO_Q",
                "coc_cartoon" => "GAME_THEME_COC_CARTOON",
                "native" => "GAME_THEME_NATIVE",
                _ => "GAME_THEME_ALL"
            };
            string current = PlayerSettings.GetScriptingDefineSymbols(namedTarget);
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(current))
            {
                foreach (string sym in current.Split(';'))
                {
                    string s = sym.Trim();
                    if (string.IsNullOrEmpty(s)) continue;
                    bool isTheme = false;
                    foreach (string td in ThemeDefineSymbols)
                    {
                        if (string.Equals(s, td, StringComparison.OrdinalIgnoreCase)) { isTheme = true; break; }
                    }
                    if (!isTheme) parts.Add(s);
                }
            }
            parts.Add(activeDefine);
            PlayerSettings.SetScriptingDefineSymbols(namedTarget, string.Join(";", parts));
            return activeDefine;
        }

        private static void RunBuild(BuildTarget target, BuildTargetGroup group, string label, string relOutput)
        {
            try
            {
                string buildTheme = LingfuUiSpriteAtlasPrebuild.GetCliThemeOrAll();
                string buildOrient = LingfuUiSpriteAtlasPrebuild.GetCliOrientationOrBoth();
                var namedTarget = NamedBuildTarget.FromBuildTargetGroup(group);
                ApplyThemeScriptingDefine(namedTarget, buildTheme);
                ApplyOrientationScriptingDefine(namedTarget, buildOrient);
                LingfuSceneBuilder.BuildAllFromCli();

                PlayerSettings.companyName = "LingfuDuiyi";
                PlayerSettings.productName = "LingfuDuiyi";
                PlayerSettings.SetApplicationIdentifier(group, "com.lingfuduiyi.game");
                PlayerSettings.bundleVersion = "1.0.0";
                PlayerSettings.runInBackground = true;

                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                string absOutput = Path.Combine(projectRoot, relOutput);
                string outDir = Path.HasExtension(absOutput) ? Path.GetDirectoryName(absOutput) : absOutput;
                if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { MainScenePath },
                    locationPathName = absOutput,
                    target = target,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(opts);
                BuildSummary sum = report.summary;

                long bytes = 0;
                int files = 0;
                if (!string.IsNullOrEmpty(outDir) && Directory.Exists(outDir))
                {
                    foreach (string f in Directory.GetFiles(outDir, "*", SearchOption.AllDirectories))
                    {
                        bytes += new FileInfo(f).Length;
                        files++;
                    }
                }

                var dto = new PlayerBuildReportDto
                {
                    ok = sum.result == BuildResult.Succeeded,
                    target = label,
                    result = sum.result.ToString(),
                    output_path = relOutput.Replace("\\", "/"),
                    total_output_bytes = bytes,
                    output_file_count = files,
                    total_errors = sum.totalErrors,
                    total_warnings = sum.totalWarnings,
                    duration_seconds = Math.Round(sum.totalTime.TotalSeconds, 2)
                };

                string reportPath = Path.Combine(projectRoot, $"IntegrationReports/build_{label.ToLowerInvariant()}_report.json");
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                File.WriteAllText(reportPath, JsonUtility.ToJson(dto, true));
                Debug.Log($"[LingfuBuildPipeline] {label} build result: " + JsonUtility.ToJson(dto));

                if (!dto.ok)
                {
                    throw new Exception($"{label} player build failed: {sum.result} (errors={sum.totalErrors})");
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LingfuBuildPipeline] {label} FAILED: " + ex);
                EditorApplication.Exit(1);
            }
        }
    }
}
