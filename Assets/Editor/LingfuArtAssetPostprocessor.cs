using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lingfu.Editor
{
    /// <summary>
    /// Automatic Unity Sprite importer for Assets/Art/:
    /// - Enforces Sprite Single + Full Rect + No Mipmaps for crisp 2D Daoist hand-painted UI/Cards/Boards.
    /// - Dynamically reads exact 9-slice borderLBRTPixels (Left, Bottom, Right, Top) from
    ///   Assets/Art/ui/controls/nine_slice_borders.json (46 Spring Festival UI controls).
    /// - Configures Android/iOS ASTC 6x6 and WebGL max-1024 compression profiles.
    /// </summary>
    public sealed class LingfuArtAssetPostprocessor : AssetPostprocessor
    {
        [Serializable]
        private class NineSliceBorderItem
        {
            public string file;
            public float l;
            public float b;
            public float r;
            public float t;
        }

        [Serializable]
        private class NineSliceBorderTable
        {
            public NineSliceBorderItem[] borders;
        }

        private static Dictionary<string, Vector4> _cachedBorders;

        private static Dictionary<string, Vector4> LoadNineSliceBorders()
        {
            if (_cachedBorders != null && _cachedBorders.Count > 0) return _cachedBorders;
            _cachedBorders = new Dictionary<string, Vector4>(StringComparer.OrdinalIgnoreCase);
            string jsonPath = Path.Combine(Application.dataPath, "Art/ui/controls/nine_slice_borders.json");
            if (!File.Exists(jsonPath)) return _cachedBorders;

            var table = JsonUtility.FromJson<NineSliceBorderTable>(File.ReadAllText(jsonPath));
            if (table?.borders == null) return _cachedBorders;
            foreach (var item in table.borders)
            {
                if (!string.IsNullOrEmpty(item.file))
                {
                    _cachedBorders[item.file] = new Vector4(item.l, item.b, item.r, item.t);
                }
            }
            return _cachedBorders;
        }

        public static void InvalidateCache() => _cachedBorders = null;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Art/", StringComparison.OrdinalIgnoreCase)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase);

            var tiSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(tiSettings);
            tiSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(tiSettings);

            if (assetPath.StartsWith("Assets/Art/ui/controls/", StringComparison.OrdinalIgnoreCase))
            {
                var borders = LoadNineSliceBorders();
                string fileName = Path.GetFileName(assetPath);
                if (borders.TryGetValue(fileName, out Vector4 border))
                {
                    importer.spriteBorder = border;
                }
            }
            else if (assetPath.StartsWith("Assets/Art/ui/master1to1/", StringComparison.OrdinalIgnoreCase))
            {
                var borders = LoadNineSliceBorders();
                string relKey = assetPath.Substring("Assets/Art/ui/".Length).Replace("\\", "/");
                if (borders.TryGetValue(relKey, out Vector4 border))
                {
                    importer.spriteBorder = border;
                }
            }
            else if (assetPath.StartsWith("Assets/Art/themes/", StringComparison.OrdinalIgnoreCase))
            {
                var borders = LoadNineSliceBorders();
                string relKey = assetPath.Substring("Assets/Art/".Length).Replace("\\", "/");
                if (borders.TryGetValue(relKey, out Vector4 border))
                {
                    importer.spriteBorder = border;
                }
            }

            bool isHiRes = assetPath.Contains("/boards/") || assetPath.Contains("/scenes/") ||
                           assetPath.Contains("/animations/") || assetPath.Contains("/ui/master1to1/") ||
                           assetPath.Contains("/themes/");
            int maxSize = isHiRes ? 2048 : 1024;
            importer.maxTextureSize = maxSize;

            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = maxSize;
            android.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);

            var ios = importer.GetPlatformTextureSettings("iPhone");
            ios.overridden = true;
            ios.maxTextureSize = maxSize;
            ios.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(ios);

            var webgl = importer.GetPlatformTextureSettings("WebGL");
            webgl.overridden = true;
            webgl.maxTextureSize = assetPath.Contains("/ui/master1to1/") ? 2048 : 1024;
            webgl.compressionQuality = assetPath.Contains("/ui/master1to1/") ? 80 : 50;
            importer.SetPlatformTextureSettings(webgl);
        }

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Art/audio/", StringComparison.OrdinalIgnoreCase)) return;

            var importer = (AudioImporter)assetImporter;
            bool isBgm = Path.GetFileNameWithoutExtension(assetPath).StartsWith("bgm_", StringComparison.OrdinalIgnoreCase);
            importer.forceToMono = !isBgm;
            importer.loadInBackground = isBgm;

            AudioImporterSampleSettings def = importer.defaultSampleSettings;
            def.loadType = isBgm ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            def.compressionFormat = isBgm ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            def.quality = isBgm ? 0.5f : 0.7f;
            importer.defaultSampleSettings = def;
        }
    }
}
