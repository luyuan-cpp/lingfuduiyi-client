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
    public struct AudioClipEntry
    {
        public string key;
        public AudioClip clip;
    }

    [Serializable]
    public struct FxFrameSpec
    {
        public float x;
        public float y;
        public float w;
        public float h;
        public float pivotX;
        public float pivotY;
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
        public List<AudioClipEntry> audioClips = new List<AudioClipEntry>();
        public Sprite fallbackSprite;

        private Dictionary<string, Sprite> _index;
        private Dictionary<string, FxClipEntry> _fxIndex;
        private Dictionary<string, AudioClip> _audioIndex;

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
            _audioIndex = new Dictionary<string, AudioClip>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in audioClips)
            {
                if (!string.IsNullOrEmpty(a.key) && a.clip != null)
                {
                    _audioIndex[a.key] = a.clip;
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

        public AudioClip GetAudioClip(string key)
        {
            if (_audioIndex == null) RebuildIndex();
            if (!string.IsNullOrEmpty(key) && _audioIndex.TryGetValue(key, out AudioClip clip))
            {
                return clip;
            }
            return null;
        }

        public static bool IsCharacterAnimKey(string key) =>
            !string.IsNullOrEmpty(key) && key.IndexOf('/') >= 0;

        public int FxClipCount
        {
            get
            {
                if (_fxIndex == null) RebuildIndex();
                int n = 0;
                foreach (var kv in _fxIndex)
                {
                    if (!IsCharacterAnimKey(kv.Key)) n++;
                }
                return n;
            }
        }

        public int HeroAnimClipCount
        {
            get
            {
                if (_fxIndex == null) RebuildIndex();
                int n = 0;
                foreach (var kv in _fxIndex)
                {
                    if (kv.Key.StartsWith("hero-", StringComparison.OrdinalIgnoreCase)) n++;
                }
                return n;
            }
        }

        public int BossAnimClipCount
        {
            get
            {
                if (_fxIndex == null) RebuildIndex();
                int n = 0;
                foreach (var kv in _fxIndex)
                {
                    if (kv.Key.StartsWith("enemy-", StringComparison.OrdinalIgnoreCase)) n++;
                }
                return n;
            }
        }

        public int CharacterAnimClipCount
        {
            get
            {
                if (_fxIndex == null) RebuildIndex();
                int n = 0;
                foreach (var kv in _fxIndex)
                {
                    if (IsCharacterAnimKey(kv.Key)) n++;
                }
                return n;
            }
        }

        public int AudioClipCount
        {
            get
            {
                if (_audioIndex == null) RebuildIndex();
                return _audioIndex.Count;
            }
        }
    }
}
