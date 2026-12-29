using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lingfu.Art
{
    /// <summary>
    /// Frame-by-frame spritesheet FX player driving all 31 accepted 《灵符对弈》 FX atlases
    /// baked into LingfuArtRegistry (zero runtime disk IO — safe across PC, Mobile, WebGL/Minigame & Console).
    /// </summary>
    public sealed class LingfuSpriteSheetAnimator : MonoBehaviour
    {
        public LingfuArtRegistry artRegistry;
        public Image targetImage;
        public bool hideTargetOnStop = true;
        public string autoReturnClipKey;

        public event Action<string> OnClipCompleted;
        public string LastPlayedKey { get; private set; }
        public bool IsPlaying { get; private set; }

        private readonly Dictionary<string, Sprite[]> _runtimeFrameCache = new Dictionary<string, Sprite[]>(StringComparer.OrdinalIgnoreCase);
        private FxClipEntry _currentClip;
        private Sprite[] _currentFrames;
        private int _frameIndex;
        private float _elapsedMs;

        private void Awake()
        {
            if (targetImage == null) targetImage = GetComponent<Image>();
            if (targetImage != null && hideTargetOnStop) targetImage.enabled = false;
        }

        public bool Play(string fxKey)
        {
            if (artRegistry == null || targetImage == null || string.IsNullOrEmpty(fxKey)) return false;
            FxClipEntry clip = artRegistry.GetFxClip(fxKey);
            if (clip == null || clip.atlasSprite == null || clip.atlasSprite.texture == null || clip.frames == null || clip.frames.Length == 0)
            {
                return false;
            }

            Sprite[] frames = GetOrBuildFrames(clip);
            if (frames == null || frames.Length == 0) return false;

            _currentClip = clip;
            _currentFrames = frames;
            _frameIndex = 0;
            _elapsedMs = 0f;
            LastPlayedKey = fxKey;
            IsPlaying = true;

            targetImage.sprite = _currentFrames[0];
            targetImage.preserveAspect = true;
            if (targetImage.color.a < 0.05f) targetImage.color = Color.white;
            targetImage.enabled = true;
            return true;
        }

        public void Stop()
        {
            string finishedKey = _currentClip != null ? _currentClip.key : LastPlayedKey;
            IsPlaying = false;
            _currentClip = null;
            _currentFrames = null;
            if (targetImage != null && hideTargetOnStop) targetImage.enabled = false;
            OnClipCompleted?.Invoke(finishedKey);
            if (!string.IsNullOrEmpty(autoReturnClipKey) && !string.Equals(finishedKey, autoReturnClipKey, StringComparison.OrdinalIgnoreCase))
            {
                Play(autoReturnClipKey);
            }
        }

        private void Update()
        {
            if (!IsPlaying || _currentClip == null || _currentFrames == null || _currentFrames.Length == 0) return;

            _elapsedMs += Time.unscaledDeltaTime * 1000f;
            int curDur = Mathf.Max(30, _currentClip.frames[_frameIndex].durationMs);
            if (_elapsedMs < curDur) return;

            _elapsedMs -= curDur;
            _frameIndex++;
            if (_frameIndex >= _currentFrames.Length)
            {
                if (_currentClip.loop)
                {
                    _frameIndex = 0;
                }
                else
                {
                    Stop();
                    return;
                }
            }
            if (targetImage != null) targetImage.sprite = _currentFrames[_frameIndex];
        }

        private Sprite[] GetOrBuildFrames(FxClipEntry clip)
        {
            if (_runtimeFrameCache.TryGetValue(clip.key, out Sprite[] cached)) return cached;

            Texture2D tex = clip.atlasSprite.texture;
            float sx = clip.atlasWidth > 0 ? (float)tex.width / clip.atlasWidth : 1f;
            float sy = clip.atlasHeight > 0 ? (float)tex.height / clip.atlasHeight : 1f;

            var list = new Sprite[clip.frames.Length];
            for (int i = 0; i < clip.frames.Length; i++)
            {
                FxFrameSpec f = clip.frames[i];
                float rx = Mathf.Clamp(f.x * sx, 0f, tex.width - 1f);
                float ry = Mathf.Clamp(f.y * sy, 0f, tex.height - 1f);
                float rw = Mathf.Clamp(f.w * sx, 1f, tex.width - rx);
                float rh = Mathf.Clamp(f.h * sy, 1f, tex.height - ry);
                Vector2 pivot = (f.pivotX > 0f || f.pivotY > 0f)
                    ? new Vector2(Mathf.Clamp01(f.pivotX), Mathf.Clamp01(f.pivotY))
                    : new Vector2(0.5f, 0.5f);
                list[i] = Sprite.Create(tex, new Rect(rx, ry, rw, rh), pivot, 100f);
            }
            _runtimeFrameCache[clip.key] = list;
            return list;
        }

        private void OnDestroy()
        {
            foreach (var kv in _runtimeFrameCache)
            {
                if (kv.Value == null) continue;
                foreach (var sp in kv.Value)
                {
                    if (sp != null) Destroy(sp);
                }
            }
            _runtimeFrameCache.Clear();
        }
    }
}
