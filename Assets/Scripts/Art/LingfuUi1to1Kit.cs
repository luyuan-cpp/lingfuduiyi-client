using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lingfu.Art
{
    /// <summary>
    /// Xuanming 1:1 Commercial UI Layout DTOs (JsonUtility-compatible flat schema matching
    /// tools/slice_ui_master_1to1.py output `layout.json`).
    /// </summary>
    [Serializable]
    public sealed class MasterSliceRecordDto
    {
        public string id;
        public string file;
        public int[] rect;
        public int width;
        public int height;
        public string sha256;
        public int[] sliceBorder;
    }

    [Serializable]
    public sealed class MasterNodeRecordDto
    {
        public string id;
        public string kind;
        public int x;
        public int y;
        public int w;
        public int h;
        public string sprite;
        public string label;
        public int fontSize;
        public string colorHex;
        public string alignment;
        public bool preserveAspect;
        public int padLeft;
        public string anchorPreset;
        public float[] anchorMin;
        public float[] anchorMax;
        public float[] pivot;
        public bool safeAreaBound;
    }

    [Serializable]
    public sealed class MasterLayoutDto
    {
        public string screenId;
        public string orientation;
        public int masterWidth;
        public int masterHeight;
        public bool isFullscreen;
        public string rootAnchorPreset;
        public float[] rootAnchorMin;
        public float[] rootAnchorMax;
        public float[] rootPivot;
        public string safeAreaZone;
        public string masterFile;
        public string masterSha256;
        public string shellFile;
        public string shellSha256;
        public string fontFile;
        public MasterSliceRecordDto[] slices;
        public MasterNodeRecordDto[] nodes;

        public MasterNodeRecordDto FindNode(string nodeId)
        {
            if (nodes == null || string.IsNullOrEmpty(nodeId)) return null;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && string.Equals(nodes[i].id, nodeId, StringComparison.OrdinalIgnoreCase))
                {
                    return nodes[i];
                }
            }
            return null;
        }
    }

    /// <summary>
    /// Unified bundled CJK typography & 1:1 top-left pixel placement helpers (Xuanming Stage C):
    /// - Eliminates LegacyRuntime.ttf (Arial) and scattered `.font =` overrides.
    /// - Places every control at exact top-left integer coordinates `(x, -y, w, h)` at scale = 1.000.
    /// </summary>
    public static class LingfuUi1to1Kit
    {
        public const string PrimaryFontResourcePath = "Fonts/LXGWWenKaiLite-Medium";
        public const float ModalDimAlpha = 0.85f;
        private static Font _cachedPrimaryFont;

        public static Font GetPrimaryFont()
        {
            if (_cachedPrimaryFont != null) return _cachedPrimaryFont;
            _cachedPrimaryFont = Resources.Load<Font>(PrimaryFontResourcePath);
            if (_cachedPrimaryFont == null)
            {
                // Fallback only if font has not yet been imported in an uninitialized checkout
                _cachedPrimaryFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
            return _cachedPrimaryFont;
        }

        public static bool HasBundledCjkFont()
        {
            return Resources.Load<Font>(PrimaryFontResourcePath) != null;
        }

        public static void ApplyTypography(Text txt, int fontSize, TextAnchor align, string colorHex = "#2D221C", bool warmOutline = false)
        {
            if (txt == null) return;
            txt.font = GetPrimaryFont();
            txt.fontSize = Mathf.Max(14, fontSize);
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.raycastTarget = false;
            if (ColorUtility.TryParseHtmlString(string.IsNullOrEmpty(colorHex) ? "#2D221C" : colorHex, out Color c))
            {
                txt.color = c;
            }
            var sh = txt.GetComponent<Shadow>();
            if (sh == null) sh = txt.gameObject.AddComponent<Shadow>();
            bool lightText = (txt.color.r + txt.color.g + txt.color.b) > 1.8f;
            sh.effectColor = lightText
                ? new Color(0.08f, 0.14f, 0.10f, warmOutline ? 0.85f : 0.72f)
                : new Color(0.99f, 0.96f, 0.88f, 0.55f);
            sh.effectDistance = lightText ? new Vector2(1.4f, -1.6f) : new Vector2(0.8f, -0.8f);
        }

        public static TextAnchor ParseAlignment(string align)
        {
            if (string.IsNullOrEmpty(align)) return TextAnchor.MiddleCenter;
            if (Enum.TryParse(align, true, out TextAnchor parsed)) return parsed;
            return TextAnchor.MiddleCenter;
        }

        /// <summary>
        /// Exact top-left coordinate placement inside a 1:1 master shell container (zero rounding drift).
        /// </summary>
        public static RectTransform PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(Mathf.Round(x), -Mathf.Round(y));
            rt.sizeDelta = new Vector2(Mathf.Round(w), Mathf.Round(h));
            rt.localScale = Vector3.one;
            return rt;
        }

        public static RectTransform PlaceCenteredExact(RectTransform rt, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(Mathf.Round(w), Mathf.Round(h));
            rt.localScale = Vector3.one;
            return rt;
        }

        /// <summary>
        /// Places a control using its explicit per-UI anchorMin / anchorMax / pivot contract from
        /// layout.landscape.json / layout.portrait.json. Exact 0px diff at native resolution while
        /// pinning edges cleanly across 16:9 / 16:10 / 21:9 / 9:16 / 9:19.5 / foldable screens.
        /// </summary>
        public static RectTransform PlaceWithExplicitAnchor(RectTransform rt, MasterLayoutDto layout, MasterNodeRecordDto nd)
        {
            if (rt == null || nd == null) return rt;
            if (layout == null || layout.masterWidth <= 0 || layout.masterHeight <= 0 ||
                nd.anchorMin == null || nd.anchorMin.Length < 2 ||
                nd.anchorMax == null || nd.anchorMax.Length < 2 ||
                nd.pivot == null || nd.pivot.Length < 2)
            {
                return PlaceTopLeft(rt, nd.x, nd.y, nd.w, nd.h);
            }

            float ax0 = nd.anchorMin[0], ay0 = nd.anchorMin[1];
            float ax1 = nd.anchorMax[0], ay1 = nd.anchorMax[1];
            float px = nd.pivot[0], py = nd.pivot[1];

            rt.anchorMin = new Vector2(ax0, ay0);
            rt.anchorMax = new Vector2(ax1, ay1);
            rt.pivot = new Vector2(px, py);
            rt.localScale = Vector3.one;

            if (Mathf.Approximately(ax0, ax1) && Mathf.Approximately(ay0, ay1))
            {
                float mw = layout.masterWidth;
                float mh = layout.masterHeight;
                float anchorRefX = ax0 * mw;
                float anchorRefY = ay0 * mh;
                float pivotXInMaster = nd.x + px * nd.w;
                float pivotYBottomUp = mh - nd.y - (1f - py) * nd.h;
                rt.anchoredPosition = new Vector2(Mathf.Round(pivotXInMaster - anchorRefX), Mathf.Round(pivotYBottomUp - anchorRefY));
                rt.sizeDelta = new Vector2(Mathf.Round(nd.w), Mathf.Round(nd.h));
            }
            else
            {
                rt.offsetMin = new Vector2(Mathf.Round(nd.x), Mathf.Round(layout.masterHeight - nd.y - nd.h));
                rt.offsetMax = new Vector2(-Mathf.Round(layout.masterWidth - nd.x - nd.w), -Mathf.Round(nd.y));
            }
            return rt;
        }

        public static bool HasValidExplicitAnchors(MasterLayoutDto layout)
        {
            if (layout == null || string.IsNullOrEmpty(layout.rootAnchorPreset)) return false;
            if (layout.rootAnchorMin == null || layout.rootAnchorMin.Length < 2) return false;
            if (layout.rootAnchorMax == null || layout.rootAnchorMax.Length < 2) return false;
            if (layout.rootPivot == null || layout.rootPivot.Length < 2) return false;
            if (layout.nodes == null || layout.nodes.Length == 0) return false;
            for (int i = 0; i < layout.nodes.Length; i++)
            {
                var nd = layout.nodes[i];
                if (nd == null || string.IsNullOrEmpty(nd.anchorPreset)) return false;
                if (nd.anchorMin == null || nd.anchorMin.Length < 2) return false;
                if (nd.anchorMax == null || nd.anchorMax.Length < 2) return false;
                if (nd.pivot == null || nd.pivot.Length < 2) return false;
            }
            return true;
        }

        /// <summary>
        /// Creates pixel-measured text overlays aligned to frame-minion/spell/relic (600x800):
        /// Cost orb (top-left), Name ribbon (center), Desc parchment (lower), Atk/Hp orbs (bottom corners).
        /// </summary>
        public static Text CreateCardTextOverlays(Transform cardRoot, float cardH)
        {
            int orbFont = cardH >= 240f ? 22 : 18;
            int nameFont = cardH >= 240f ? 16 : 13;
            int descFont = cardH >= 240f ? 15 : 13;

            CreateAnchoredCardText(cardRoot, "Name", new Vector2(0.22f, 0.345f), new Vector2(0.78f, 0.428f), nameFont, "#2D221C", FontStyle.Bold);
            Text descTxt = CreateAnchoredCardText(cardRoot, "Label", new Vector2(0.24f, 0.165f), new Vector2(0.76f, 0.335f), descFont, "#4A3A2E", FontStyle.Normal);
            CreateAnchoredCardText(cardRoot, "Cost", new Vector2(0.092f, 0.739f), new Vector2(0.298f, 0.894f), orbFont, "#1F4F3B", FontStyle.Bold);
            CreateAnchoredCardText(cardRoot, "Atk", new Vector2(0.092f, 0.095f), new Vector2(0.265f, 0.219f), orbFont, "#5A3210", FontStyle.Bold);
            CreateAnchoredCardText(cardRoot, "Hp", new Vector2(0.733f, 0.095f), new Vector2(0.907f, 0.219f), orbFont, "#8C231D", FontStyle.Bold);
            return descTxt;
        }

        private static Text CreateAnchoredCardText(Transform parent, string name, Vector2 aMin, Vector2 aMax, int fontSize, string colorHex, FontStyle style)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var txt = go.AddComponent<Text>();
            txt.fontStyle = style;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 10;
            txt.resizeTextMaxSize = fontSize;
            ApplyTypography(txt, fontSize, TextAnchor.MiddleCenter, colorHex);
            return txt;
        }

        public static void BindCardVisual(Transform cardRoot, string cardName, int cost, int atk, int hp, string subtitle, bool showAtkHp)
        {
            if (cardRoot == null) return;
            SetChildText(cardRoot, "Name", cardName ?? "");
            SetChildText(cardRoot, "Label", subtitle ?? "");
            SetChildText(cardRoot, "Cost", Mathf.Max(0, cost).ToString());
            SetChildText(cardRoot, "Atk", showAtkHp ? atk.ToString() : "", showAtkHp);
            SetChildText(cardRoot, "Hp", showAtkHp ? hp.ToString() : "", showAtkHp);
        }

        private static void SetChildText(Transform root, string childName, string value, bool visible = true)
        {
            Transform tr = root.Find(childName);
            if (tr == null) return;
            tr.gameObject.SetActive(visible);
            var txt = tr.GetComponent<Text>();
            if (txt != null) txt.text = value;
        }
    }

    /// <summary>
    /// Subtle commercial press-bounce micro-feedback (0.97x scale, unscaled time, zero light pollution).
    /// </summary>
    public sealed class LingfuUiButtonBounce : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressedScale = 0.97f;
        private Vector3 _baseScale = Vector3.one;
        private Vector3 _targetScale = Vector3.one;
        private bool _captured;

        private void OnEnable()
        {
            if (!_captured)
            {
                _baseScale = transform.localScale;
                _captured = true;
            }
            _targetScale = _baseScale;
            transform.localScale = _baseScale;
        }

        public void OnPointerDown(PointerEventData eventData) => _targetScale = _baseScale * pressedScale;
        public void OnPointerUp(PointerEventData eventData) => _targetScale = _baseScale;
        public void OnPointerExit(PointerEventData eventData) => _targetScale = _baseScale;

        private void Update()
        {
            if ((transform.localScale - _targetScale).sqrMagnitude > 0.00001f)
            {
                float t = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
                transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, t);
            }
        }
    }
}
