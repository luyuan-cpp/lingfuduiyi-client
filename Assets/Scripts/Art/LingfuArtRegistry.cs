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

    [CreateAssetMenu(fileName = "LingfuArtRegistry", menuName = "Lingfu/Art Registry")]
    public sealed class LingfuArtRegistry : ScriptableObject
    {
        public List<ArtSpriteEntry> entries = new List<ArtSpriteEntry>();
        public Sprite fallbackSprite;

        private Dictionary<string, Sprite> _index;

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
    }
}
