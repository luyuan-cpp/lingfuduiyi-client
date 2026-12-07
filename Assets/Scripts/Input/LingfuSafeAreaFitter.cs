using UnityEngine;

namespace Lingfu.InputSystemBridge
{
    /// <summary>Adapts UI root RectTransform cleanly for notches, foldables, and 16:9 / 16:10 widescreen ratios.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class LingfuSafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rt;
        private Rect _lastSafe;

        private void Awake()
        {
            _rt = GetComponent<RectTransform>();
            Apply();
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafe) Apply();
        }

        public void Apply()
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            Rect safe = Screen.safeArea;
            _lastSafe = safe;
            if (Screen.width <= 0 || Screen.height <= 0) return;

            Vector2 anchorMin = safe.position;
            Vector2 anchorMax = safe.position + safe.size;
            anchorMin.x /= Screen.width;
            anchorMin.y /= Screen.height;
            anchorMax.x /= Screen.width;
            anchorMax.y /= Screen.height;
            _rt.anchorMin = anchorMin;
            _rt.anchorMax = anchorMax;
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }
    }
}
