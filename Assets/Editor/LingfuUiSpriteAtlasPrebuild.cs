// [UNITY-SKILL:SPRITEATLAS]
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Lingfu.Editor
{
    /// <summary>
    /// Unity SpriteAtlas V2 Prebuild Pipeline (Icon Mode + Multi-Theme Physical Stripping):
    /// - Enforces SpritePackerMode.SpriteAtlasV2 and reads back EditorSettings.spritePackerMode.
    /// - Produces per-theme Atlas_UI_Common_<theme>.spriteatlasv2 & Atlas_Icons_<theme>.spriteatlasv2
    ///   under Assets/Resources/Atlases/ for runtime SpriteAtlas.GetSprite(key) loading.
    /// - Hard settings: padding=4, enableRotation=false, enableTightPacking=false, generateMipMaps=false,
    ///   sRGB=true, ASTC 6x6 / WebGL crisp overrides, and EXPLICIT exclusion of giant shell_empty.png.
    /// </summary>
    public sealed class LingfuUiSpriteAtlasPrebuild : IPreprocessBuildWithReport
    {
        private const string ResourcesAtlasFolder = "Assets/Resources/Atlases";
        private static readonly string[] AllThemes = { "dao_q", "coc_cartoon", "native" };

        public int callbackOrder => 0;

        public struct AtlasVerificationSummary
        {
            public bool ok;
            public string packerModeReadback;
            public int atlasCount;
            public int totalPackedSprites;
        }

        public void OnPreprocessBuild(BuildReport report)
        {
            string buildTheme = GetCliThemeOrAll();
            var summary = EnsureThemeAtlases(buildTheme, report.summary.platform);
            if (!summary.ok)
            {
                throw new BuildFailedException($"[LingfuUiSpriteAtlasPrebuild] SpriteAtlas V2 prebuild failed (packer={summary.packerModeReadback}, atlases={summary.atlasCount}, sprites={summary.totalPackedSprites})");
            }
        }

        public static bool EnsureUiControlsAtlas()
        {
            var summary = EnsureThemeAtlases(GetCliThemeOrAll(), EditorUserBuildSettings.activeBuildTarget);
            return summary.ok;
        }

        public static AtlasVerificationSummary EnsureThemeAtlases(string buildTheme, BuildTarget target)
        {
            // Step 1: Enable SpriteAtlas V2 & read back to guarantee packing is NOT Disabled
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
            SpritePackerMode readback = EditorSettings.spritePackerMode;
            if (readback == SpritePackerMode.Disabled)
            {
                Debug.LogError("[SpriteAtlasV2] EditorSettings.spritePackerMode remained Disabled!");
                return new AtlasVerificationSummary { ok = false, packerModeReadback = readback.ToString() };
            }

            Directory.CreateDirectory(Path.Combine(Application.dataPath, "Resources/Atlases"));
            string normalizedTheme = string.IsNullOrEmpty(buildTheme) ? "all" : buildTheme.Trim().ToLowerInvariant();
            bool singleTheme = normalizedTheme != "all";

            var builtPaths = new List<string>();
            foreach (string theme in AllThemes)
            {
                string commonPath = $"{ResourcesAtlasFolder}/Atlas_UI_Common_{theme}.spriteatlasv2";
                string iconsPath = $"{ResourcesAtlasFolder}/Atlas_Icons_{theme}.spriteatlasv2";

                if (singleTheme && !string.Equals(theme, normalizedTheme, StringComparison.OrdinalIgnoreCase))
                {
                    DeleteAtlasIfExists(commonPath);
                    DeleteAtlasIfExists(iconsPath);
                    continue;
                }

                // Collect UI common controls + landscape & portrait 1:1 slices (NEVER include giant shell_empty.png in 2048 icon atlases)
                string orientation = GetCliOrientationOrBoth();
                var commonSprites = new List<UnityEngine.Object>();
                CollectSpritesFromFolder("Assets/Art/ui/controls", commonSprites, excludeShellEmpty: true);
                if (theme == "dao_q")
                {
                    if (orientation != "portrait")
                    {
                        CollectSpritesFromFolder("Assets/Art/ui/master1to1", commonSprites, excludeShellEmpty: true);
                    }
                    string daoPortrait = "Assets/Art/themes/dao_q/ui/portrait";
                    if (orientation != "landscape" && AssetDatabase.IsValidFolder(daoPortrait))
                    {
                        CollectSpritesFromFolder(daoPortrait, commonSprites, excludeShellEmpty: true);
                    }
                }
                else
                {
                    string themeUiDir = $"Assets/Art/themes/{theme}/ui";
                    if (AssetDatabase.IsValidFolder(themeUiDir))
                    {
                        CollectSpritesFromFolder(themeUiDir, commonSprites, excludeShellEmpty: true,
                            skipSubpath: orientation == "landscape" ? "/ui/portrait/" : (orientation == "portrait" ? null : null));
                    }
                }

                if (commonSprites.Count > 0 && (theme == "dao_q" || AssetDatabase.IsValidFolder($"Assets/Art/themes/{theme}")))
                {
                    if (BuildOrUpdateAtlas(commonPath, commonSprites))
                    {
                        builtPaths.Add(commonPath);
                    }
                }

                // Collect Icons atlas (ui/icons, ui/rank, ui/empty, cards/components, and theme icons)
                var iconSprites = new List<UnityEngine.Object>();
                CollectSpritesFromFolder("Assets/Art/ui/icons", iconSprites, excludeShellEmpty: true);
                CollectSpritesFromFolder("Assets/Art/ui/rank", iconSprites, excludeShellEmpty: true);
                CollectSpritesFromFolder("Assets/Art/ui/empty", iconSprites, excludeShellEmpty: true);
                CollectSpritesFromFolder("Assets/Art/cards/components", iconSprites, excludeShellEmpty: true);
                string themeIconsDir = $"Assets/Art/themes/{theme}/icons";
                if (AssetDatabase.IsValidFolder(themeIconsDir))
                {
                    CollectSpritesFromFolder(themeIconsDir, iconSprites, excludeShellEmpty: true);
                }

                if (iconSprites.Count > 0 && (theme == "dao_q" || AssetDatabase.IsValidFolder($"Assets/Art/themes/{theme}")))
                {
                    if (BuildOrUpdateAtlas(iconsPath, iconSprites))
                    {
                        builtPaths.Add(iconsPath);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // Pack and verify spriteCount > 0 (manage-sprite-atlas Final Step)
            var runtimeAtlases = new List<SpriteAtlas>();
            foreach (string p in builtPaths)
            {
                var sa = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(p);
                if (sa != null) runtimeAtlases.Add(sa);
            }
            if (runtimeAtlases.Count > 0)
            {
                SpriteAtlasUtility.PackAtlases(runtimeAtlases.ToArray(), target, false);
            }

            int totalPacked = 0;
            bool allNonEmpty = runtimeAtlases.Count > 0;
            foreach (var sa in runtimeAtlases)
            {
                int cnt = sa.spriteCount;
                totalPacked += cnt;
                if (cnt <= 0) allNonEmpty = false;
                Debug.Log($"[SpriteAtlasV2] Packed {sa.name}: spriteCount={cnt}");
            }

            return new AtlasVerificationSummary
            {
                ok = allNonEmpty && readback != SpritePackerMode.Disabled,
                packerModeReadback = readback.ToString(),
                atlasCount = runtimeAtlases.Count,
                totalPackedSprites = totalPacked
            };
        }

        private static bool BuildOrUpdateAtlas(string atlasPath, List<UnityEngine.Object> sprites)
        {
            var unique = sprites.Where(s => s != null).Distinct().ToArray();
            if (unique.Length == 0) return false;

            SpriteAtlasAsset atlasAsset;
            if (File.Exists(Path.Combine(Directory.GetParent(Application.dataPath).FullName, atlasPath)))
            {
                atlasAsset = SpriteAtlasAsset.Load(atlasPath);
                var existing = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
                if (existing != null)
                {
                    var prev = existing.GetPackables();
                    if (prev != null && prev.Length > 0) atlasAsset.Remove(prev);
                }
            }
            else
            {
                atlasAsset = new SpriteAtlasAsset();
            }

            atlasAsset.Add(unique);
            SpriteAtlasAsset.Save(atlasAsset, atlasPath);
            AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            if (importer == null) return false;

            var packing = importer.packingSettings;
            packing.blockOffset = 1;
            packing.padding = 4;
            packing.enableRotation = false;
            packing.enableTightPacking = false;
            packing.enableAlphaDilation = false;
            importer.packingSettings = packing;

            var tex = importer.textureSettings;
            tex.readable = false;
            tex.generateMipMaps = false;
            tex.sRGB = true;
            tex.filterMode = FilterMode.Bilinear;
            importer.textureSettings = tex;

            importer.includeInBuild = true;
            SetPlatformSettings(importer, "Android", TextureImporterFormat.ASTC_6x6, 2048);
            SetPlatformSettings(importer, "iPhone", TextureImporterFormat.ASTC_6x6, 2048);
            SetPlatformSettings(importer, "WebGL", TextureImporterFormat.Automatic, 2048);
            importer.SaveAndReimport();
            return true;
        }

        private static void SetPlatformSettings(SpriteAtlasImporter importer, string platform, TextureImporterFormat format, int maxSize)
        {
            var ps = new TextureImporterPlatformSettings
            {
                name = platform,
                overridden = true,
                maxTextureSize = maxSize,
                format = format,
                compressionQuality = 80
            };
            importer.SetPlatformSettings(ps);
        }

        private static void CollectSpritesFromFolder(string folderPath, List<UnityEngine.Object> output, bool excludeShellEmpty, string skipSubpath = null)
        {
            if (!AssetDatabase.IsValidFolder(folderPath)) return;
            string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { folderPath });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || path.Contains("/Packages/")) continue;
                if (excludeShellEmpty && path.EndsWith("shell_empty.png", StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(skipSubpath) && path.IndexOf(skipSubpath, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sp != null) output.Add(sp);
            }
        }

        public static string GetCliOrientationOrBoth()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-orientation", StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1].Trim().ToLowerInvariant();
                }
            }
            return "both";
        }

        private static void DeleteAtlasIfExists(string atlasPath)
        {
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(atlasPath) != null)
            {
                AssetDatabase.DeleteAsset(atlasPath);
            }
        }

        public static string GetCliThemeOrAll()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-gameTheme", StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1].Trim().ToLowerInvariant();
                }
            }
            return "all";
        }
    }
}
