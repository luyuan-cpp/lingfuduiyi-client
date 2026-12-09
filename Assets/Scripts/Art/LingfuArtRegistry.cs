using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lingfu.Art
{
    [Serializable]
    public struct ArtSpriteEntry
    {
        public string key;
        public Sprite sprite;
    }

    [Serializable]
    public struct FxFrameSpec
    {
        public float x;
        public float y;
        public float w;
        public float h;
        public int durationMs;
    }

    [Serializable]
    public sealed class FxClipEntry
    {
        public string key;
        public string displayName;
        public Sprite atlasSprite;
        public int atlasWidth;
        public int atlasHeight;
        public bool loop;
        public FxFrameSpec[] frames;
    }

    [CreateAssetMenu(fileName = "LingfuArtRegistry", menuName = "Lingfu/Art Registry")]
    public sealed class LingfuArtRegistry : ScriptableObject
    {
        public List<ArtSpriteEntry> entries = new List<ArtSpriteEntry>();
        public List<FxClipEntry> fxClips = new List<FxClipEntry>();
        public Sprite fallbackSprite;

        private Dictionary<string, Sprite> _index;
        private Dictionary<string, FxClipEntry> _fxIndex;

        public void RebuildIndex()
        {
            _index = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in entries)
            {
                if (!string.IsNullOrEmpty(e.key) && e.sprite != null)
                {
                    _index[e.key] = e.sprite;
                }
            }
            _fxIndex = new Dictionary<string, FxClipEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in fxClips)
            {
                if (c != null && !string.IsNullOrEmpty(c.key) && c.atlasSprite != null && c.frames != null && c.frames.Length > 0)
                {
                    _fxIndex[c.key] = c;
                }
            }
        }

        public Sprite GetSprite(string key)
        {
            if (_index == null) RebuildIndex();
            if (!string.IsNullOrEmpty(key) && _index.TryGetValue(key, out Sprite sp) && sp != null)
            {
                return sp;
            }
            return fallbackSprite;
        }

        public bool ContainsKey(string key)
        {
            if (_index == null) RebuildIndex();
            return !string.IsNullOrEmpty(key) && _index.ContainsKey(key);
        }

        public FxClipEntry GetFxClip(string key)
        {
            if (_fxIndex == null) RebuildIndex();
            if (!string.IsNullOrEmpty(key) && _fxIndex.TryGetValue(key, out FxClipEntry clip))
            {
                return clip;
            }
            return null;
        }

        public int FxClipCount
        {
            get
            {
                if (_fxIndex == null) RebuildIndex();
                return _fxIndex.Count;
            }
        }
    }
}
