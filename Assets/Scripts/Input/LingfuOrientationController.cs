using System;
using UnityEngine;

namespace Lingfu.InputSystemBridge
{
    /// <summary>
    /// Dual-orientation UI switcher managing two strictly separate 1:1 Canvases:
    /// - LandscapeCanvas (1920x1080, matchWidthOrHeight = 1.0f, scale = 1.000)
    /// - PortraitCanvas  (1080x1920, matchWidthOrHeight = 0.0f, scale = 1.000)
    /// Never squashes landscape into portrait or vice versa.
    /// </summary>
    public sealed class LingfuOrientationController : MonoBehaviour
    {
        public GameObject landscapeCanvasRoot;
        public GameObject portraitCanvasRoot;
        public bool lockManualOverride;

        public bool IsPortraitActive { get; private set; }
        public event Action<bool> OnOrientationChanged;

        private int _lastW;
        private int _lastH;

        private void Start()
        {
            bool initialPortrait = DetermineCompileOrScreenOrientation();
            SetPortrait(initialPortrait, manualOverride: false);
        }

        public static bool DetermineCompileOrScreenOrientation()
        {
#if GAME_ORIENTATION_PORTRAIT
            return true;
#elif GAME_ORIENTATION_LANDSCAPE
            return false;
#else
            return Screen.height > Screen.width;
#endif
        }

        public void SetPortrait(bool portrait, bool manualOverride = true)
        {
            if (manualOverride) lockManualOverride = true;
            if (portrait && portraitCanvasRoot == null) portrait = false;
            if (!portrait && landscapeCanvasRoot == null && portraitCanvasRoot != null) portrait = true;

            IsPortraitActive = portrait;
            if (landscapeCanvasRoot != null) landscapeCanvasRoot.SetActive(!portrait);
            if (portraitCanvasRoot != null) portraitCanvasRoot.SetActive(portrait);
            _lastW = Screen.width;
            _lastH = Screen.height;
            OnOrientationChanged?.Invoke(IsPortraitActive);
        }

        public void ToggleOrientation()
        {
            SetPortrait(!IsPortraitActive, manualOverride: true);
        }

        private void Update()
        {
            if (lockManualOverride) return;
            if (Screen.width != _lastW || Screen.height != _lastH)
            {
                _lastW = Screen.width;
                _lastH = Screen.height;
                bool wantPortrait = Screen.height > Screen.width;
                if (wantPortrait != IsPortraitActive)
                {
                    SetPortrait(wantPortrait, manualOverride: false);
                }
            }
        }
    }
}
