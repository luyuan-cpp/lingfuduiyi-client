using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Lingfu.Network;
using UnityEngine;
using UnityEngine.Networking;

namespace Lingfu.Art
{
    /// <summary>
    /// Reads StreamingAssets/cdn_manifest.json & StreamingAssets/theme_delivery.json so single-theme
    /// builds keep the initial package lean (<= 4 MiB boot) while streaming non-builtin theme packs
    /// (dao_q / coc_cartoon / native) from their configured CDN source URL on demand with SHA-256
    /// verification, disk caching, and live Sprite + layout.json hot-injection into LingfuThemeResolver.
    /// </summary>
    public sealed class LingfuRemoteAssetLoader : MonoBehaviour
    {
        public string cdnBaseUrl = "https://cdn.example.com/lingfuduiyi";
        public CdnManifestDto Manifest { get; private set; }
        public ThemeDeliveryConfigDto ThemeDeliveryConfig { get; private set; }

        public void LoadManifest(Action<CdnManifestDto> onLoaded)
        {
            StartCoroutine(LoadStreamingJsonCoroutine<CdnManifestDto>("cdn_manifest.json", dto =>
            {
                Manifest = dto;
                if (dto != null && !string.IsNullOrEmpty(dto.cdn_base_url))
                {
                    cdnBaseUrl = dto.cdn_base_url.TrimEnd('/');
                }
                onLoaded?.Invoke(dto);
            }));
        }

        public void LoadThemeDeliveryConfig(Action<ThemeDeliveryConfigDto> onLoaded)
        {
            StartCoroutine(LoadStreamingJsonCoroutine<ThemeDeliveryConfigDto>("theme_delivery.json", dto =>
            {
                ThemeDeliveryConfig = dto;
                if (dto != null && !string.IsNullOrEmpty(dto.cdn_base_url))
                {
                    cdnBaseUrl = dto.cdn_base_url.TrimEnd('/');
                }
                onLoaded?.Invoke(dto);
            }));
        }

        private IEnumerator LoadStreamingJsonCoroutine<T>(string fileName, Action<T> onLoaded) where T : class
        {
            T result = null;
            string path = Path.Combine(Application.streamingAssetsPath, fileName);
            if (path.Contains("://") || path.Contains(":///"))
            {
                using var req = UnityWebRequest.Get(path);
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && !string.IsNullOrEmpty(req.downloadHandler.text))
                {
                    result = JsonUtility.FromJson<T>(req.downloadHandler.text);
                }
            }
            else if (File.Exists(path))
            {
                result = JsonUtility.FromJson<T>(File.ReadAllText(path, Encoding.UTF8));
            }
            onLoaded?.Invoke(result);
        }

        public string ResolveThemePackUrl(ThemeDeliveryEntryDto entry, string zipFile)
        {
            if (string.IsNullOrEmpty(zipFile)) return "";
            if (zipFile.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                zipFile.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                zipFile.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                return zipFile;
            }
            string baseUrl = !string.IsNullOrEmpty(entry?.source_url)
                ? entry.source_url.TrimEnd('/')
                : (!string.IsNullOrEmpty(ThemeDeliveryConfig?.cdn_base_url)
                    ? ThemeDeliveryConfig.cdn_base_url.TrimEnd('/')
                    : cdnBaseUrl.TrimEnd('/'));
            return $"{baseUrl}/{zipFile.TrimStart('/')}";
        }

        /// <summary>
        /// Downloads (or loads from persistent cache) the configured remote zip packs for `themeId`,
        /// verifies SHA-256 integrity, decodes sprites (with exact 9-slice borders) & layouts into
        /// `resolver`, and marks the theme ready for instant switching.
        /// </summary>
        public void EnsureThemeDownloaded(
            string themeId,
            bool includePortrait,
            LingfuThemeResolver resolver,
            Action<float, string> onProgress,
            Action<bool, string> onComplete)
        {
            StartCoroutine(EnsureThemeDownloadedCoroutine(themeId, includePortrait, resolver, onProgress, onComplete));
        }

        private IEnumerator EnsureThemeDownloadedCoroutine(
            string themeId,
            bool includePortrait,
            LingfuThemeResolver resolver,
            Action<float, string> onProgress,
            Action<bool, string> onComplete)
        {
            if (resolver == null || string.IsNullOrEmpty(themeId))
            {
                onComplete?.Invoke(false, "主题解析器未就绪");
                yield break;
            }
            if (resolver.IsThemeLocallyReady(themeId))
            {
                onProgress?.Invoke(1f, "已就绪");
                onComplete?.Invoke(true, "builtin");
                yield break;
            }
            var cfg = ThemeDeliveryConfig ?? resolver.DeliveryConfig;
            if (cfg == null || !cfg.allow_runtime_download)
            {
                onComplete?.Invoke(false, "当前构建配置未开放运行时远端拉包切换");
                yield break;
            }
            var entry = resolver.GetThemeDeliveryEntry(themeId);
            if (entry == null)
            {
                onComplete?.Invoke(false, $"配置中未找到主题源：{themeId}");
                yield break;
            }

            var jobs = new List<(string zipFile, string expectedSha, string label)>();
            if (!string.IsNullOrEmpty(entry.landscape_zip))
            {
                jobs.Add((entry.landscape_zip, entry.landscape_sha256, "横屏资源包"));
            }
            if (includePortrait && !string.IsNullOrEmpty(entry.portrait_zip))
            {
                jobs.Add((entry.portrait_zip, entry.portrait_sha256, "竖屏资源包"));
            }
            if (jobs.Count == 0)
            {
                onComplete?.Invoke(false, $"主题 {themeId} 未配置远端 zip 包");
                yield break;
            }

            int totalSprites = 0;
            int totalLayouts = 0;
            for (int i = 0; i < jobs.Count; i++)
            {
                var job = jobs[i];
                string url = ResolveThemePackUrl(entry, job.zipFile);
                byte[] zipBytes = TryReadCachedPack(themeId, job.zipFile, job.expectedSha);

                if (zipBytes == null)
                {
                    using var req = UnityWebRequest.Get(url);
                    req.timeout = 60;
                    var op = req.SendWebRequest();
                    while (!op.isDone)
                    {
                        float p = (i + Mathf.Clamp01(req.downloadProgress)) / jobs.Count;
                        onProgress?.Invoke(p, $"拉取 {entry.display_name} {job.label}...");
                        yield return null;
                    }
                    if (req.result != UnityWebRequest.Result.Success)
                    {
                        onComplete?.Invoke(false, $"拉取 {job.zipFile} 失败（{req.error}），源地址：{url}");
                        yield break;
                    }
                    zipBytes = req.downloadHandler.data;
                    if (zipBytes == null || zipBytes.Length == 0)
                    {
                        onComplete?.Invoke(false, $"远端资源包为空：{job.zipFile}");
                        yield break;
                    }
                    if (!VerifySha256IfProvided(zipBytes, job.expectedSha))
                    {
                        onComplete?.Invoke(false, $"远端资源包 SHA-256 校验失败：{job.zipFile}");
                        yield break;
                    }
                    TryWriteCachedPack(themeId, job.zipFile, job.expectedSha, zipBytes);
                }

                if (!InstallThemeZipBytes(themeId, zipBytes, resolver, out int spCnt, out int layCnt, out string err))
                {
                    onComplete?.Invoke(false, $"安装主题资源包失败：{err}");
                    yield break;
                }
                totalSprites += spCnt;
                totalLayouts += layCnt;
                onProgress?.Invoke((i + 1f) / jobs.Count, $"已装载 {job.label}");
            }

            resolver.MarkRuntimeThemeReady(themeId);
            onProgress?.Invoke(1f, "切换完成");
            onComplete?.Invoke(true, $"已按需拉取并装载 {totalSprites} 张贴图与 {totalLayouts} 份布局");
        }

        public static bool VerifySha256IfProvided(byte[] data, string expectedSha256)
        {
            if (string.IsNullOrEmpty(expectedSha256)) return true;
            if (data == null) return false;
            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(data);
            var sb = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
            return string.Equals(sb.ToString(), expectedSha256.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static string GetCacheFilePath(string themeId, string zipFile, string expectedSha)
        {
            string tag = !string.IsNullOrEmpty(expectedSha) && expectedSha.Length >= 8
                ? expectedSha.Substring(0, 8)
                : "latest";
            string safeName = Path.GetFileName(zipFile);
            return Path.Combine(Application.persistentDataPath, "theme_cache", themeId, $"{tag}_{safeName}");
        }

        private static byte[] TryReadCachedPack(string themeId, string zipFile, string expectedSha)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer) return null;
            try
            {
                string cachePath = GetCacheFilePath(themeId, zipFile, expectedSha);
                if (!File.Exists(cachePath)) return null;
                byte[] bytes = File.ReadAllBytes(cachePath);
                if (VerifySha256IfProvided(bytes, expectedSha)) return bytes;
            }
            catch
            {
                // Ignore corrupt cache and re-fetch cleanly from configured source
            }
            return null;
        }

        private static void TryWriteCachedPack(string themeId, string zipFile, string expectedSha, byte[] bytes)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer || bytes == null || bytes.Length == 0) return;
            try
            {
                string cachePath = GetCacheFilePath(themeId, zipFile, expectedSha);
                string dir = Path.GetDirectoryName(cachePath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(cachePath, bytes);
            }
            catch
            {
                // Non-fatal: runtime already has decoded textures in memory
            }
        }

        /// <summary>
        /// Pure-C# zip installer (no third-party dependencies): parses layout.json files first to
        /// preserve exact 9-slice borders and per-UI explicit anchors, then decodes PNG textures into
        /// Sprites and registers them into `resolver`. Callable both at runtime and in automated tests.
        /// </summary>
        public static bool InstallThemeZipBytes(
            string themeId,
            byte[] zipBytes,
            LingfuThemeResolver resolver,
            out int spritesLoaded,
            out int layoutsLoaded,
            out string error)
        {
            spritesLoaded = 0;
            layoutsLoaded = 0;
            error = "";
            if (resolver == null || zipBytes == null || zipBytes.Length == 0)
            {
                error = "empty zip payload or null resolver";
                return false;
            }

            try
            {
                var bordersBySpriteKey = new Dictionary<string, Vector4>(StringComparer.OrdinalIgnoreCase);
                var pngBlobs = new List<(string key, byte[] bytes)>();

                using (var ms = new MemoryStream(zipBytes, writable: false))
                using (var archive = new ZipArchive(ms, ZipArchiveMode.Read))
                {
                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;
                        string rel = entry.FullName.Replace("\\", "/").TrimStart('/');
                        if (rel.EndsWith("/layout.json", StringComparison.OrdinalIgnoreCase))
                        {
                            using var sr = new StreamReader(entry.Open(), Encoding.UTF8);
                            string json = sr.ReadToEnd();
                            var dto = JsonUtility.FromJson<MasterLayoutDto>(json);
                            if (dto != null)
                            {
                                string screenId = !string.IsNullOrEmpty(dto.screenId)
                                    ? dto.screenId
                                    : Path.GetFileName(Path.GetDirectoryName(rel));
                                bool isPortrait = rel.IndexOf("/ui/portrait/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                  string.Equals(dto.orientation, "portrait", StringComparison.OrdinalIgnoreCase);
                                string cacheKey = isPortrait ? $"{themeId}_portrait_{screenId}" : $"{themeId}_{screenId}";
                                resolver.RegisterRuntimeLayout(cacheKey, dto);
                                layoutsLoaded++;

                                string dirPrefix = rel.Substring(0, rel.Length - "/layout.json".Length);
                                if (dto.slices != null)
                                {
                                    foreach (var sl in dto.slices)
                                    {
                                        if (sl == null || sl.sliceBorder == null || sl.sliceBorder.Length != 4) continue;
                                        string fname = Path.GetFileNameWithoutExtension(sl.file);
                                        if (string.IsNullOrEmpty(fname)) fname = sl.id;
                                        if (string.IsNullOrEmpty(fname)) continue;
                                        string sk = $"{dirPrefix}/slices/{fname}";
                                        bordersBySpriteKey[sk] = new Vector4(sl.sliceBorder[0], sl.sliceBorder[1], sl.sliceBorder[2], sl.sliceBorder[3]);
                                    }
                                }
                            }
                        }
                        else if (rel.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                                 rel.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                        {
                            using var es = entry.Open();
                            using var buf = new MemoryStream((int)Math.Max(1024, entry.Length));
                            es.CopyTo(buf);
                            string key = rel.Substring(0, rel.Length - 4);
                            pngBlobs.Add((key, buf.ToArray()));
                        }
                    }
                }

                for (int i = 0; i < pngBlobs.Count; i++)
                {
                    var item = pngBlobs[i];
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: false);
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    if (!tex.LoadImage(item.bytes, markNonReadable: false))
                    {
                        UnityEngine.Object.DestroyImmediate(tex);
                        continue;
                    }
                    tex.name = item.key;
                    Vector4 border = bordersBySpriteKey.TryGetValue(item.key, out var b) ? b : Vector4.zero;
                    Sprite sp = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f,
                        0,
                        SpriteMeshType.FullRect,
                        border);
                    sp.name = Path.GetFileName(item.key);
                    resolver.RegisterRuntimeSprite(item.key, sp);
                    spritesLoaded++;
                }

                return spritesLoaded > 0 || layoutsLoaded > 0;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
