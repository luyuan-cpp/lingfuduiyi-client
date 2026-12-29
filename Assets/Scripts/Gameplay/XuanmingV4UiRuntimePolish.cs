using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lingfu.Gameplay
{
    /// <summary>
    /// Xuanming V4 UI fidelity runtime pass:
    /// 1) Locks ScaleWithScreenSize CanvasScaler to height-matched 1.0 integer scaling;
    /// 2) Guards Image.Type.Sliced strictly by sprite.border > 0;
    /// 3) Attaches zero-DrawCall contact shadows to buttons/cards and inner chamber depth to large modals;
    /// 4) Applies V4 dark-jade outline + drop shadow on light text over dark/jade controls.
    /// </summary>
    public static class XuanmingV4UiRuntimePolish
    {
        private static readonly Color InnerChamberWellColor = new Color(0.945f, 0.914f, 0.848f, 0.50f);
        private static readonly Color JadeShadowColor = new Color(0.03f, 0.14f, 0.10f, 0.28f);
        private static readonly Color WarmShadowColor = new Color(0.24f, 0.16f, 0.07f, 0.16f);
        private static readonly Color DarkJadeOutlineColor = new Color(0.04f, 0.16f, 0.11f, 0.90f);
        private static readonly Color TextShadowColor = new Color(0.02f, 0.10f, 0.06f, 0.72f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void ApplyToActiveScene()
        {
            var scalers = UnityEngine.Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < scalers.Length; i++)
            {
                var s = scalers[i];
                if (s == null || s.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) continue;
                s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                s.matchWidthOrHeight = 1f;
                ApplyToHierarchy(s.transform);
            }
        }

        public static void ApplyToHierarchy(Transform root)
        {
            if (root == null) return;
            var images = root.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                var img = images[i];
                if (img == null) continue;
                if (img.sprite != null && img.type == Image.Type.Sliced && img.sprite.border.sqrMagnitude <= 0f)
                    img.type = Image.Type.Simple;

                bool isButton = img.GetComponent<Button>() != null;
                var rt = img.rectTransform;
                bool isFullScreen = rt != null && rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one
                    && rt.offsetMin.sqrMagnitude < 4f && rt.offsetMax.sqrMagnitude < 4f;
                if (isButton && img.color.a >= 0.45f)
                {
                    AttachShadow(img.gameObject, -3f, jade: true);
                }
                else if (!isFullScreen && img.raycastTarget && img.color.a >= 0.65f && rt != null)
                {
                    Vector2 sz = rt.rect.size;
                    bool largeModal = sz.x >= 560f && sz.y >= 360f;
                    if (largeModal && img.transform.Find("InnerChamberWell") == null &&
                        img.name.IndexOf("Backdrop", StringComparison.OrdinalIgnoreCase) < 0 &&
                        img.name.IndexOf("Dim", StringComparison.OrdinalIgnoreCase) < 0 &&
                        img.name.IndexOf("Vignette", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        AttachShadow(img.gameObject, -5f, jade: true);
                    }
                }
            }

            var texts = root.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == null) continue;
                float luma = 0.299f * t.color.r + 0.587f * t.color.g + 0.114f * t.color.b;
                bool lightText = luma >= 0.72f && t.color.a > 0.2f;
                if (lightText)
                {
                    var o = t.GetComponent<Outline>() ?? t.gameObject.AddComponent<Outline>();
                    o.effectColor = DarkJadeOutlineColor;
                    o.effectDistance = new Vector2(1.1f, -1.1f);
                    var sh = t.GetComponent<Shadow>() ?? t.gameObject.AddComponent<Shadow>();
                    sh.effectColor = TextShadowColor;
                    sh.effectDistance = new Vector2(0f, -1.6f);
                }
                else if (t.fontSize >= 26 && t.GetComponent<Shadow>() == null)
                {
                    var sh = t.gameObject.AddComponent<Shadow>();
                    sh.effectColor = new Color(0.38f, 0.27f, 0.13f, 0.20f);
                    sh.effectDistance = new Vector2(0f, -1.2f);
                }
            }
        }

        private static void AttachShadow(GameObject go, float offsetY, bool jade)
        {
            if (go == null || go.GetComponent<Shadow>() != null) return;
            var s = go.AddComponent<Shadow>();
            s.effectColor = jade ? JadeShadowColor : WarmShadowColor;
            s.effectDistance = new Vector2(0f, offsetY);
            s.useGraphicAlpha = true;
        }
    }
}
