using System;
using System.Collections;
using System.IO;
using Lingfu.Network;
using UnityEngine;
using UnityEngine.Networking;

namespace Lingfu.Art
{
    /// <summary>
    /// Reads StreamingAssets/cdn_manifest.json so WebGL/Minigame builds stay strictly under the
    /// 4 MiB boot cap and stream extended card illustrations/boards/FX bundles from CDN on demand.
    /// </summary>
    public sealed class LingfuRemoteAssetLoader : MonoBehaviour
    {
        public string cdnBaseUrl = "https://cdn.example.com/lingfuduiyi";
        public CdnManifestDto Manifest { get; private set; }

        public void LoadManifest(Action<CdnManifestDto> onLoaded)
        {
            StartCoroutine(LoadManifestCoroutine(onLoaded));
        }

        private IEnumerator LoadManifestCoroutine(Action<CdnManifestDto> onLoaded)
        {
            string path = Path.Combine(Application.streamingAssetsPath, "cdn_manifest.json");
            if (path.Contains("://") || path.Contains(":///"))
            {
                using var req = UnityWebRequest.Get(path);
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    Manifest = JsonUtility.FromJson<CdnManifestDto>(req.downloadHandler.text);
                }
            }
            else if (File.Exists(path))
            {
                Manifest = JsonUtility.FromJson<CdnManifestDto>(File.ReadAllText(path));
            }
            onLoaded?.Invoke(Manifest);
        }
    }
}
