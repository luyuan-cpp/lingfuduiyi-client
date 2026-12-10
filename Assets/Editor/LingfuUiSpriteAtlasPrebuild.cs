using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace Lingfu.Editor
{
    /// <summary>
    /// Ensures SpriteAtlas V2 batching is enabled for core UI controls (strictly separate from
    /// on-demand CDN cards/boards so the minigame first boot package stays &lt; 4 MiB).
    /// </summary>
    public sealed class LingfuUiSpriteAtlasPrebuild : IPreprocessBuildWithReport
    {
        private const string AtlasFolder = "Assets/Atlases";
        private const string UiControlsAtlasPath = "Assets/Atlases/LingfuUIControls.spriteatlasv2";
        private const string UiControlsFolderPath = "Assets/Art/ui/controls";

        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            EnsureUiControlsAtlas();
            SpriteAtlasUtility.PackAllAtlases(report.summary.platform, false);
        }

        public static bool EnsureUiControlsAtlas()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            string fullAtlasDir = Path.Combine(Application.dataPath, "Atlases");
            Directory.CreateDirectory(fullAtlasDir);

            DefaultAsset controlsFolder = AssetDatabase.LoadAssetAtPath<DefaultAsset>(UiControlsFolderPath);
            if (controlsFolder == null) return false;

            SpriteAtlasAsset atlas = SpriteAtlasAsset.Load(UiControlsAtlasPath);
            if (atlas == null)
            {
                atlas = new SpriteAtlasAsset();
            }

            atlas.SetPackingSettings(new SpriteAtlasPackingSettings
            {
                blockOffset = 1,
                enableRotation = false,
                enableTightPacking = false,
                padding = 4
            });
            atlas.SetTextureSettings(new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear
            });
            atlas.Add(new Object[] { controlsFolder });
            SpriteAtlasAsset.Save(atlas, UiControlsAtlasPath);
            AssetDatabase.ImportAsset(UiControlsAtlasPath, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<Object>(UiControlsAtlasPath) != null;
        }
    }
}
