using System;
using System.Collections.Generic;
using Lingfu.Network;
using UnityEngine;
using UnityEngine.U2D;

namespace Lingfu.Art
{
    [Serializable]
    public sealed class LingfuThemeManifestDto
    {
        public string theme_id;
        public string display_name;
        public string ui_master_prefix;
        public string board_preview_key;
        public string hero_preview_key;
        public string atlas_ui_common;
        public string atlas_icons;
        public string palette_accent_hex;
    }

    /// <summary>
    /// Unified theme asset resolver interface (Config-Driven Multi-Theme Delivery & On-Demand Switch):
    /// Gameplay, protocol, and board logic never hardcode theme folder paths.
    /// Runtime resolution checks downloaded remote theme packs first, then per-theme SpriteAtlas V2 /
    /// LingfuArtRegistry built-in assets, so single-theme builds stay lean while still allowing players
    /// to download and switch to another theme on demand via config/theme_delivery.json.
    /// </summary>
    public interface IThemeAssetResolver
    {
        string ActiveThemeId { get; }
        string ActiveThemeDisplayName { get; }
        string[] AvailableThemes { get; }
        ThemeDeliveryConfigDto DeliveryConfig { get; }
        event Action<string> OnThemeChanged;

        void ApplyDeliveryConfig(ThemeDeliveryConfigDto config);
        ThemeDeliveryEntryDto GetThemeDeliveryEntry(string themeId);
        bool IsThemeAvailable(string themeId);
        bool IsThemeLocallyReady(string themeId);
        string GetNextThemeId();
        void RegisterRuntimeSprite(string key, Sprite sprite);
        void RegisterRuntimeLayout(string cacheKey, MasterLayoutDto dto);
        void MarkRuntimeThemeReady(string themeId);

        bool SetTheme(string themeId);
        string CycleTheme();
        Sprite ResolveIcon(string logicalKey);
        Sprite ResolveMasterShell(string screenId);
        Sprite ResolveMasterShell(string screenId, bool portrait);
        Sprite ResolveMasterSlice(string screenId, string sliceId);
        Sprite ResolveMasterSlice(string screenId, string sliceId, bool portrait);
        MasterLayoutDto ResolveMasterLayout(string screenId);
        MasterLayoutDto ResolveMasterLayout(string screenId, bool portrait);
        Sprite ResolveBoardPreview(string boardId);
        Sprite ResolveHeroPreview(string heroId);
    }

    /// <summary>
    /// Concrete IThemeAssetResolver supporting:
    /// 1) Config-driven primary built-in theme (config/theme_delivery.json -> StreamingAssets/theme_delivery.json)
    /// 2) Build-flag physical stripping (GAME_THEME_DAO_Q / GAME_THEME_COC_CARTOON / GAME_THEME_NATIVE)
    /// 3) On-demand runtime remote pack injection (RegisterRuntimeSprite / RegisterRuntimeLayout / MarkRuntimeThemeReady)
    /// </summary>
    public sealed class LingfuThemeResolver : IThemeAssetResolver
    {
        public const string ThemeDaoQ = "dao_q";
        public const string ThemeCocCartoon = "coc_cartoon";
        public const string ThemeNative = "native";
        private const string PrefKeyActiveTheme = "lf_active_theme_v1";

        private static readonly string[] CanonicalOrder = { ThemeDaoQ, ThemeCocCartoon, ThemeNative };

        private readonly LingfuArtRegistry _registry;
        private readonly List<string> _availableThemes = new List<string>(3);
        private readonly HashSet<string> _builtinThemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _runtimeReadyThemes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SpriteAtlas> _commonAtlases = new Dictionary<string, SpriteAtlas>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SpriteAtlas> _iconAtlases = new Dictionary<string, SpriteAtlas>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, MasterLayoutDto> _layoutCache = new Dictionary<string, MasterLayoutDto>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Sprite> _runtimeSprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, MasterLayoutDto> _runtimeLayouts = new Dictionary<string, MasterLayoutDto>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ThemeDeliveryEntryDto> _deliveryEntries = new Dictionary<string, ThemeDeliveryEntryDto>(StringComparer.OrdinalIgnoreCase);

        public string ActiveThemeId { get; private set; }
        public string[] AvailableThemes => _availableThemes.ToArray();
        public ThemeDeliveryConfigDto DeliveryConfig { get; private set; }
        public event Action<string> OnThemeChanged;

        public string ActiveThemeDisplayName => GetDisplayName(ActiveThemeId);

        public LingfuThemeResolver(LingfuArtRegistry registry, ThemeDeliveryConfigDto deliveryConfig = null)
        {
            _registry = registry;
            DiscoverBuiltinThemes();
            if (deliveryConfig != null)
            {
                ApplyDeliveryConfig(deliveryConfig);
            }
            else
            {
                string compileDefault = GetCompileDefaultTheme();
                string saved = PlayerPrefs.GetString(PrefKeyActiveTheme, compileDefault);
                ActiveThemeId = IsThemeLocallyReady(saved) ? saved : (IsThemeLocallyReady(compileDefault) ? compileDefault : _availableThemes[0]);
                LoadThemeAtlases(ActiveThemeId);
            }
        }

        public static string GetCompileDefaultTheme()
        {
#if GAME_THEME_COC_CARTOON
            return ThemeCocCartoon;
#elif GAME_THEME_NATIVE
            return ThemeNative;
#else
            return ThemeDaoQ;
#endif
        }

        public static string GetDisplayName(string themeId)
        {
            if (string.Equals(themeId, ThemeCocCartoon, StringComparison.OrdinalIgnoreCase)) return "欧美卡通奇幻风";
            if (string.Equals(themeId, ThemeNative, StringComparison.OrdinalIgnoreCase)) return "青瓷星澜仙侠风";
            return "道家Q版新春风";
        }

        private bool HasRegistryAssetsForTheme(string tid)
        {
            if (_registry == null) return string.Equals(tid, ThemeDaoQ, StringComparison.OrdinalIgnoreCase);
            if (string.Equals(tid, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                return _registry.ContainsKey("ui/master1to1/hall/shell_empty") ||
                       _registry.ContainsKey("themes/dao_q/ui/portrait/hall/shell_empty");
            }
            return _registry.ContainsKey($"themes/{tid}/ui/hall/shell_empty") ||
                   _registry.ContainsKey($"themes/{tid}/ui/battle_hud/shell_empty") ||
                   _registry.ContainsKey($"themes/{tid}/ui/portrait/hall/shell_empty") ||
                   _registry.ContainsKey($"themes/{tid}/ui/portrait/battle_hud/shell_empty") ||
                   _registry.ContainsKey($"themes/{tid}/boards/board-01/preview") ||
                   _registry.ContainsKey($"themes/{tid}/characters/hero_preview");
        }

        private void DiscoverBuiltinThemes()
        {
            _availableThemes.Clear();
            _builtinThemes.Clear();
            for (int i = 0; i < CanonicalOrder.Length; i++)
            {
                string tid = CanonicalOrder[i];
                if (HasRegistryAssetsForTheme(tid))
                {
                    _builtinThemes.Add(tid);
                    _availableThemes.Add(tid);
                }
            }
            if (_availableThemes.Count == 0)
            {
                _builtinThemes.Add(ThemeDaoQ);
                _availableThemes.Add(ThemeDaoQ);
            }
        }

        public void ApplyDeliveryConfig(ThemeDeliveryConfigDto config)
        {
            DeliveryConfig = config;
            _deliveryEntries.Clear();
            if (config == null || config.themes == null || config.themes.Length == 0)
            {
                DiscoverBuiltinThemes();
                return;
            }

            // Sort configured themes by explicit priority ascending (primary theme first)
            var entries = new List<ThemeDeliveryEntryDto>();
            for (int i = 0; i < config.themes.Length; i++)
            {
                var e = config.themes[i];
                if (e != null && !string.IsNullOrEmpty(e.theme_id))
                {
                    entries.Add(e);
                    _deliveryEntries[e.theme_id] = e;
                }
            }
            entries.Sort((a, b) => a.priority.CompareTo(b.priority));

            _availableThemes.Clear();
            _builtinThemes.Clear();
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                bool isBuiltin = e.builtin && HasRegistryAssetsForTheme(e.theme_id);
                if (isBuiltin)
                {
                    _builtinThemes.Add(e.theme_id);
                }
                if (isBuiltin || config.allow_runtime_download || _runtimeReadyThemes.Contains(e.theme_id))
                {
                    _availableThemes.Add(e.theme_id);
                }
            }
            if (_availableThemes.Count == 0)
            {
                DiscoverBuiltinThemes();
            }

            string preferred = !string.IsNullOrEmpty(config.primary_theme) ? config.primary_theme : GetCompileDefaultTheme();
            string saved = PlayerPrefs.GetString(PrefKeyActiveTheme, preferred);
            string resolved = IsThemeLocallyReady(saved)
                ? saved
                : (IsThemeLocallyReady(preferred) ? preferred : (_availableThemes.Count > 0 ? _availableThemes[0] : ThemeDaoQ));

            bool changed = !string.Equals(ActiveThemeId, resolved, StringComparison.OrdinalIgnoreCase);
            ActiveThemeId = resolved;
            LoadThemeAtlases(ActiveThemeId);
            if (changed)
            {
                OnThemeChanged?.Invoke(ActiveThemeId);
            }
        }

        public ThemeDeliveryEntryDto GetThemeDeliveryEntry(string themeId)
        {
            if (string.IsNullOrEmpty(themeId)) return null;
            return _deliveryEntries.TryGetValue(themeId, out var entry) ? entry : null;
        }

        public bool IsThemeAvailable(string themeId)
        {
            if (string.IsNullOrEmpty(themeId)) return false;
            for (int i = 0; i < _availableThemes.Count; i++)
            {
                if (string.Equals(_availableThemes[i], themeId, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        public bool IsThemeLocallyReady(string themeId)
        {
            if (string.IsNullOrEmpty(themeId)) return false;
            if (_runtimeReadyThemes.Contains(themeId)) return true;
            if (_builtinThemes.Contains(themeId)) return true;
            return false;
        }

        public string GetNextThemeId()
        {
            if (_availableThemes.Count <= 1) return ActiveThemeId;
            int idx = 0;
            for (int i = 0; i < _availableThemes.Count; i++)
            {
                if (string.Equals(_availableThemes[i], ActiveThemeId, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            return _availableThemes[(idx + 1) % _availableThemes.Count];
        }

        public void RegisterRuntimeSprite(string key, Sprite sprite)
        {
            if (string.IsNullOrEmpty(key) || sprite == null) return;
            _runtimeSprites[key] = sprite;
        }

        public void RegisterRuntimeLayout(string cacheKey, MasterLayoutDto dto)
        {
            if (string.IsNullOrEmpty(cacheKey) || dto == null) return;
            _runtimeLayouts[cacheKey] = dto;
            _layoutCache[cacheKey] = dto;
        }

        public void MarkRuntimeThemeReady(string themeId)
        {
            if (string.IsNullOrEmpty(themeId)) return;
            _runtimeReadyThemes.Add(themeId);
            if (!IsThemeAvailable(themeId))
            {
                _availableThemes.Add(themeId);
            }
        }

        public bool SetTheme(string themeId)
        {
            if (!IsThemeLocallyReady(themeId)) return false;
            if (string.Equals(ActiveThemeId, themeId, StringComparison.OrdinalIgnoreCase)) return true;
            ActiveThemeId = themeId;
            PlayerPrefs.SetString(PrefKeyActiveTheme, ActiveThemeId);
            PlayerPrefs.Save();
            LoadThemeAtlases(ActiveThemeId);
            OnThemeChanged?.Invoke(ActiveThemeId);
            return true;
        }

        public string CycleTheme()
        {
            if (_availableThemes.Count <= 1) return ActiveThemeId;
            int startIdx = 0;
            for (int i = 0; i < _availableThemes.Count; i++)
            {
                if (string.Equals(_availableThemes[i], ActiveThemeId, StringComparison.OrdinalIgnoreCase))
                {
                    startIdx = i;
                    break;
                }
            }
            for (int step = 1; step <= _availableThemes.Count; step++)
            {
                string candidate = _availableThemes[(startIdx + step) % _availableThemes.Count];
                if (IsThemeLocallyReady(candidate))
                {
                    SetTheme(candidate);
                    return candidate;
                }
            }
            return ActiveThemeId;
        }

        private void LoadThemeAtlases(string themeId)
        {
            if (string.IsNullOrEmpty(themeId)) return;
            if (!_commonAtlases.ContainsKey(themeId))
            {
                var common = Resources.Load<SpriteAtlas>($"Atlases/Atlas_UI_Common_{themeId}");
                if (common != null) _commonAtlases[themeId] = common;
            }
            if (!_iconAtlases.ContainsKey(themeId))
            {
                var icons = Resources.Load<SpriteAtlas>($"Atlases/Atlas_Icons_{themeId}");
                if (icons != null) _iconAtlases[themeId] = icons;
            }
        }

        private Sprite TryGetRuntimeOrRegistrySprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_runtimeSprites.TryGetValue(key, out Sprite rSp) && rSp != null) return rSp;
            if (_registry != null && _registry.ContainsKey(key)) return _registry.GetSprite(key);
            return null;
        }

        public Sprite TryGetFromAtlas(string spriteName, bool preferIconAtlas)
        {
            if (string.IsNullOrEmpty(spriteName)) return null;
            LoadThemeAtlases(ActiveThemeId);
            SpriteAtlas first = null;
            SpriteAtlas second = null;
            if (preferIconAtlas)
            {
                _iconAtlases.TryGetValue(ActiveThemeId, out first);
                _commonAtlases.TryGetValue(ActiveThemeId, out second);
            }
            else
            {
                _commonAtlases.TryGetValue(ActiveThemeId, out first);
                _iconAtlases.TryGetValue(ActiveThemeId, out second);
            }
            Sprite sp = first != null ? first.GetSprite(spriteName) : null;
            if (sp != null) return sp;
            sp = second != null ? second.GetSprite(spriteName) : null;
            if (sp != null) return sp;

            // Fall back to baseline dao_q SpriteAtlas V2 when theme inherits shared icons
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                LoadThemeAtlases(ThemeDaoQ);
                if (_iconAtlases.TryGetValue(ThemeDaoQ, out var baseIcons))
                {
                    sp = baseIcons.GetSprite(spriteName);
                    if (sp != null) return sp;
                }
                if (_commonAtlases.TryGetValue(ThemeDaoQ, out var baseCommon))
                {
                    sp = baseCommon.GetSprite(spriteName);
                    if (sp != null) return sp;
                }
            }
            return null;
        }

        public Sprite ResolveIcon(string logicalKey)
        {
            if (string.IsNullOrEmpty(logicalKey)) return null;
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                Sprite rThemed = TryGetRuntimeOrRegistrySprite($"themes/{ActiveThemeId}/{logicalKey}");
                if (rThemed != null) return rThemed;
            }
            int slash = logicalKey.LastIndexOf('/');
            string shortName = slash >= 0 ? logicalKey.Substring(slash + 1) : logicalKey;
            Sprite fromAtlas = TryGetFromAtlas(shortName, preferIconAtlas: true);
            if (fromAtlas != null) return fromAtlas;
            return TryGetRuntimeOrRegistrySprite(logicalKey);
        }

        public Sprite ResolveMasterShell(string screenId) => ResolveMasterShell(screenId, portrait: false);

        public Sprite ResolveMasterShell(string screenId, bool portrait)
        {
            if (string.IsNullOrEmpty(screenId)) return null;
            if (portrait)
            {
                Sprite themedPortrait = TryGetRuntimeOrRegistrySprite($"themes/{ActiveThemeId}/ui/portrait/{screenId}/shell_empty");
                if (themedPortrait != null) return themedPortrait;
                Sprite basePortrait = TryGetRuntimeOrRegistrySprite($"themes/{ThemeDaoQ}/ui/portrait/{screenId}/shell_empty");
                if (basePortrait != null) return basePortrait;
            }
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                Sprite themed = TryGetRuntimeOrRegistrySprite($"themes/{ActiveThemeId}/ui/{screenId}/shell_empty");
                if (themed != null) return themed;
            }
            return TryGetRuntimeOrRegistrySprite($"ui/master1to1/{screenId}/shell_empty");
        }

        public Sprite ResolveMasterSlice(string screenId, string sliceId) => ResolveMasterSlice(screenId, sliceId, portrait: false);

        public Sprite ResolveMasterSlice(string screenId, string sliceId, bool portrait)
        {
            if (string.IsNullOrEmpty(screenId) || string.IsNullOrEmpty(sliceId)) return null;
            if (portrait)
            {
                Sprite themedPortrait = TryGetRuntimeOrRegistrySprite($"themes/{ActiveThemeId}/ui/portrait/{screenId}/slices/{sliceId}");
                if (themedPortrait != null) return themedPortrait;
                Sprite basePortrait = TryGetRuntimeOrRegistrySprite($"themes/{ThemeDaoQ}/ui/portrait/{screenId}/slices/{sliceId}");
                if (basePortrait != null) return basePortrait;
            }
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                Sprite themed = TryGetRuntimeOrRegistrySprite($"themes/{ActiveThemeId}/ui/{screenId}/slices/{sliceId}");
                if (themed != null) return themed;
            }
            Sprite baseSlice = TryGetRuntimeOrRegistrySprite($"ui/master1to1/{screenId}/slices/{sliceId}");
            if (baseSlice != null) return baseSlice;
            return TryGetFromAtlas(sliceId, preferIconAtlas: false);
        }

        public MasterLayoutDto ResolveMasterLayout(string screenId) => ResolveMasterLayout(screenId, portrait: false);

        public MasterLayoutDto ResolveMasterLayout(string screenId, bool portrait)
        {
            if (string.IsNullOrEmpty(screenId)) return null;
            string orientTag = portrait ? "portrait_" : "";
            string activeKey = $"{ActiveThemeId}_{orientTag}{screenId}";
            if (_runtimeLayouts.TryGetValue(activeKey, out var rtDto) && rtDto != null) return rtDto;
            if (_layoutCache.TryGetValue(activeKey, out var cached)) return cached;
            var ta = Resources.Load<TextAsset>($"ThemeLayouts/{activeKey}");
            if (ta == null && !string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                string daoKey = $"{ThemeDaoQ}_{orientTag}{screenId}";
                if (_runtimeLayouts.TryGetValue(daoKey, out var daoRt) && daoRt != null) return daoRt;
                ta = Resources.Load<TextAsset>($"ThemeLayouts/{daoKey}");
            }
            if (ta == null && portrait)
            {
                string fallbackLand = $"{ThemeDaoQ}_{screenId}";
                if (_runtimeLayouts.TryGetValue(fallbackLand, out var landRt) && landRt != null) return landRt;
                ta = Resources.Load<TextAsset>($"ThemeLayouts/{fallbackLand}");
            }
            if (ta == null || string.IsNullOrEmpty(ta.text)) return null;
            var dto = JsonUtility.FromJson<MasterLayoutDto>(ta.text);
            if (dto != null) _layoutCache[activeKey] = dto;
            return dto;
        }

        public Sprite ResolveBoardPreview(string boardId)
        {
            string bid = string.IsNullOrEmpty(boardId) ? "board-01" : boardId;
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                Sprite themed = TryGetRuntimeOrRegistrySprite($"themes/{ActiveThemeId}/boards/{bid}/preview");
                if (themed != null) return themed;
                Sprite fallbackBoard = TryGetRuntimeOrRegistrySprite($"themes/{ActiveThemeId}/boards/board-01/preview");
                if (fallbackBoard != null) return fallbackBoard;
            }
            return TryGetRuntimeOrRegistrySprite($"boards/{bid}/background");
        }

        public Sprite ResolveHeroPreview(string heroId)
        {
            string hid = string.IsNullOrEmpty(heroId) ? "hero-01" : heroId;
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                Sprite themed = TryGetRuntimeOrRegistrySprite($"themes/{ActiveThemeId}/characters/hero_preview");
                if (themed != null) return themed;
            }
            return TryGetRuntimeOrRegistrySprite($"characters/{hid}/avatar-512");
        }
    }
}
