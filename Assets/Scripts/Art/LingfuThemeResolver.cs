using System;
using System.Collections.Generic;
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
    /// Unified theme asset resolver interface (One-Client Three-Themes Architecture):
    /// Gameplay, protocol, and board logic never hardcode theme folder paths.
    /// Runtime sprites resolve via per-theme SpriteAtlas V2 first, falling back to LingfuArtRegistry.
    /// </summary>
    public interface IThemeAssetResolver
    {
        string ActiveThemeId { get; }
        string ActiveThemeDisplayName { get; }
        string[] AvailableThemes { get; }
        event Action<string> OnThemeChanged;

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
    /// Concrete IThemeAssetResolver supporting runtime switching across dao_q / coc_cartoon / native
    /// and build-flag physical stripping (GAME_THEME_DAO_Q / GAME_THEME_COC_CARTOON / GAME_THEME_NATIVE).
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
        private readonly Dictionary<string, SpriteAtlas> _commonAtlases = new Dictionary<string, SpriteAtlas>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, SpriteAtlas> _iconAtlases = new Dictionary<string, SpriteAtlas>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, MasterLayoutDto> _layoutCache = new Dictionary<string, MasterLayoutDto>(StringComparer.OrdinalIgnoreCase);

        public string ActiveThemeId { get; private set; }
        public string[] AvailableThemes => _availableThemes.ToArray();
        public event Action<string> OnThemeChanged;

        public string ActiveThemeDisplayName => GetDisplayName(ActiveThemeId);

        public LingfuThemeResolver(LingfuArtRegistry registry)
        {
            _registry = registry;
            DiscoverAvailableThemes();
            string compileDefault = GetCompileDefaultTheme();
            string saved = PlayerPrefs.GetString(PrefKeyActiveTheme, compileDefault);
            ActiveThemeId = IsThemeAvailable(saved) ? saved : (IsThemeAvailable(compileDefault) ? compileDefault : _availableThemes[0]);
            LoadThemeAtlases(ActiveThemeId);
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

        private void DiscoverAvailableThemes()
        {
            _availableThemes.Clear();
            // dao_q is the canonical baseline whenever ui/master1to1 exists
            if (_registry == null || _registry.ContainsKey("ui/master1to1/hall/shell_empty"))
            {
                _availableThemes.Add(ThemeDaoQ);
            }
            for (int i = 1; i < CanonicalOrder.Length; i++)
            {
                string tid = CanonicalOrder[i];
                if (_registry != null && (
                        _registry.ContainsKey($"themes/{tid}/ui/hall/shell_empty") ||
                        _registry.ContainsKey($"themes/{tid}/ui/battle_hud/shell_empty") ||
                        _registry.ContainsKey($"themes/{tid}/ui/portrait/hall/shell_empty") ||
                        _registry.ContainsKey($"themes/{tid}/ui/portrait/battle_hud/shell_empty") ||
                        _registry.ContainsKey($"themes/{tid}/boards/board-01/preview") ||
                        _registry.ContainsKey($"themes/{tid}/characters/hero_preview")))
                {
                    _availableThemes.Add(tid);
                }
            }
            if (_availableThemes.Count == 0)
            {
                _availableThemes.Add(ThemeDaoQ);
            }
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

        public bool SetTheme(string themeId)
        {
            if (!IsThemeAvailable(themeId)) return false;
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
            int idx = 0;
            for (int i = 0; i < _availableThemes.Count; i++)
            {
                if (string.Equals(_availableThemes[i], ActiveThemeId, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            string next = _availableThemes[(idx + 1) % _availableThemes.Count];
            SetTheme(next);
            return next;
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
            int slash = logicalKey.LastIndexOf('/');
            string shortName = slash >= 0 ? logicalKey.Substring(slash + 1) : logicalKey;
            Sprite fromAtlas = TryGetFromAtlas(shortName, preferIconAtlas: true);
            if (fromAtlas != null) return fromAtlas;
            if (_registry == null) return null;
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                string themedKey = $"themes/{ActiveThemeId}/{logicalKey}";
                if (_registry.ContainsKey(themedKey)) return _registry.GetSprite(themedKey);
            }
            return _registry.GetSprite(logicalKey);
        }

        public Sprite ResolveMasterShell(string screenId) => ResolveMasterShell(screenId, portrait: false);

        public Sprite ResolveMasterShell(string screenId, bool portrait)
        {
            if (_registry == null || string.IsNullOrEmpty(screenId)) return null;
            if (portrait)
            {
                string themedPortrait = $"themes/{ActiveThemeId}/ui/portrait/{screenId}/shell_empty";
                if (_registry.ContainsKey(themedPortrait)) return _registry.GetSprite(themedPortrait);
                string basePortrait = $"themes/{ThemeDaoQ}/ui/portrait/{screenId}/shell_empty";
                if (_registry.ContainsKey(basePortrait)) return _registry.GetSprite(basePortrait);
            }
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                string themedKey = $"themes/{ActiveThemeId}/ui/{screenId}/shell_empty";
                if (_registry.ContainsKey(themedKey)) return _registry.GetSprite(themedKey);
            }
            return _registry.GetSprite($"ui/master1to1/{screenId}/shell_empty");
        }

        public Sprite ResolveMasterSlice(string screenId, string sliceId) => ResolveMasterSlice(screenId, sliceId, portrait: false);

        public Sprite ResolveMasterSlice(string screenId, string sliceId, bool portrait)
        {
            if (string.IsNullOrEmpty(screenId) || string.IsNullOrEmpty(sliceId)) return null;
            if (portrait && _registry != null)
            {
                string themedPortrait = $"themes/{ActiveThemeId}/ui/portrait/{screenId}/slices/{sliceId}";
                if (_registry.ContainsKey(themedPortrait)) return _registry.GetSprite(themedPortrait);
                string basePortrait = $"themes/{ThemeDaoQ}/ui/portrait/{screenId}/slices/{sliceId}";
                if (_registry.ContainsKey(basePortrait)) return _registry.GetSprite(basePortrait);
            }
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                string themedKey = $"themes/{ActiveThemeId}/ui/{screenId}/slices/{sliceId}";
                if (_registry != null && _registry.ContainsKey(themedKey))
                {
                    return _registry.GetSprite(themedKey);
                }
            }
            if (_registry != null)
            {
                string baseKey = $"ui/master1to1/{screenId}/slices/{sliceId}";
                if (_registry.ContainsKey(baseKey)) return _registry.GetSprite(baseKey);
            }
            return TryGetFromAtlas(sliceId, preferIconAtlas: false);
        }

        public MasterLayoutDto ResolveMasterLayout(string screenId) => ResolveMasterLayout(screenId, portrait: false);

        public MasterLayoutDto ResolveMasterLayout(string screenId, bool portrait)
        {
            if (string.IsNullOrEmpty(screenId)) return null;
            string orientTag = portrait ? "portrait_" : "";
            string activeKey = $"{ActiveThemeId}_{orientTag}{screenId}";
            if (_layoutCache.TryGetValue(activeKey, out var cached)) return cached;
            var ta = Resources.Load<TextAsset>($"ThemeLayouts/{activeKey}");
            if (ta == null && !string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                ta = Resources.Load<TextAsset>($"ThemeLayouts/{ThemeDaoQ}_{orientTag}{screenId}");
            }
            if (ta == null && portrait)
            {
                ta = Resources.Load<TextAsset>($"ThemeLayouts/{ThemeDaoQ}_{screenId}");
            }
            if (ta == null || string.IsNullOrEmpty(ta.text)) return null;
            var dto = JsonUtility.FromJson<MasterLayoutDto>(ta.text);
            if (dto != null) _layoutCache[activeKey] = dto;
            return dto;
        }

        public Sprite ResolveBoardPreview(string boardId)
        {
            if (_registry == null) return null;
            string bid = string.IsNullOrEmpty(boardId) ? "board-01" : boardId;
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                string themed = $"themes/{ActiveThemeId}/boards/{bid}/preview";
                if (_registry.ContainsKey(themed)) return _registry.GetSprite(themed);
                string fallbackBoard = $"themes/{ActiveThemeId}/boards/board-01/preview";
                if (_registry.ContainsKey(fallbackBoard)) return _registry.GetSprite(fallbackBoard);
            }
            return _registry.GetSprite($"boards/{bid}/background");
        }

        public Sprite ResolveHeroPreview(string heroId)
        {
            if (_registry == null) return null;
            string hid = string.IsNullOrEmpty(heroId) ? "hero-01" : heroId;
            if (!string.Equals(ActiveThemeId, ThemeDaoQ, StringComparison.OrdinalIgnoreCase))
            {
                string themed = $"themes/{ActiveThemeId}/characters/hero_preview";
                if (_registry.ContainsKey(themed)) return _registry.GetSprite(themed);
            }
            return _registry.GetSprite($"characters/{hid}/avatar-512");
        }
    }
}
