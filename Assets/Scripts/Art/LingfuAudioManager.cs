using UnityEngine;

namespace Lingfu.Art
{
    /// <summary>
    /// Cross-platform BGM & SFX AudioManager wired to baked Daoist pentatonic clips in LingfuArtRegistry.
    /// Zero runtime filesystem IO — works across PC, Mobile/HarmonyOS, WebGL/Minigames & Console.
    /// </summary>
    public sealed class LingfuAudioManager : MonoBehaviour
    {
        public LingfuArtRegistry artRegistry;
        public AudioSource bgmSource;
        public AudioSource sfxSource;

        [Range(0f, 1f)] public float bgmVolume = 0.45f;
        [Range(0f, 1f)] public float sfxVolume = 0.85f;

        public bool IsMuted { get; private set; }
        public string CurrentBgmKey { get; private set; }

        private const int SfxPoolSize = 6;
        private readonly AudioSource[] _sfxPool = new AudioSource[SfxPoolSize];
        private int _poolCursor;
        private float _duckTimer;
        private float _duckGain = 1f;

        private void Awake()
        {
            EnsureSources();
        }

        private static float PerceptualGain(float linearSlider)
        {
            float c = Mathf.Clamp01(linearSlider);
            return c * c;
        }

        private void EnsureSources()
        {
            if (bgmSource == null)
            {
                bgmSource = gameObject.AddComponent<AudioSource>();
                bgmSource.loop = true;
                bgmSource.playOnAwake = false;
            }
            if (sfxSource == null)
            {
                sfxSource = gameObject.AddComponent<AudioSource>();
                sfxSource.loop = false;
                sfxSource.playOnAwake = false;
            }
            _sfxPool[0] = sfxSource;
            for (int i = 1; i < SfxPoolSize; i++)
            {
                if (_sfxPool[i] == null)
                {
                    var src = gameObject.AddComponent<AudioSource>();
                    src.loop = false;
                    src.playOnAwake = false;
                    _sfxPool[i] = src;
                }
            }
            bgmSource.volume = IsMuted ? 0f : PerceptualGain(bgmVolume) * _duckGain;
            float sfxGain = IsMuted ? 0f : PerceptualGain(sfxVolume);
            for (int i = 0; i < SfxPoolSize; i++)
            {
                if (_sfxPool[i] != null) _sfxPool[i].volume = sfxGain;
            }
        }

        private void Update()
        {
            if (bgmSource == null) return;
            float dt = Time.unscaledDeltaTime;
            if (_duckTimer > 0f)
            {
                _duckTimer = Mathf.Max(0f, _duckTimer - dt);
            }
            float targetDuck = _duckTimer > 0f ? 0.38f : 1f;
            _duckGain = Mathf.MoveTowards(_duckGain, targetDuck, dt * 3.5f);
            bgmSource.volume = IsMuted ? 0f : PerceptualGain(bgmVolume) * _duckGain;
        }

        public void PlayBgm(string key)
        {
            if (artRegistry == null || string.IsNullOrEmpty(key) || CurrentBgmKey == key) return;
            AudioClip clip = artRegistry.GetAudioClip(key);
            if (clip == null) return;
            EnsureSources();
            CurrentBgmKey = key;
            bgmSource.clip = clip;
            bgmSource.loop = true;
            bgmSource.volume = IsMuted ? 0f : PerceptualGain(bgmVolume) * _duckGain;
            bgmSource.Play();
        }

        public void PlaySfx(string key)
        {
            if (IsMuted || artRegistry == null || string.IsNullOrEmpty(key)) return;
            AudioClip clip = artRegistry.GetAudioClip(key);
            if (clip == null) return;
            EnsureSources();

            bool isStinger = key == "sfx_victory" || key == "sfx_defeat" || key == "sfx_pack_open" || key == "sfx_reward";
            if (isStinger)
            {
                _duckTimer = 1.15f;
            }

            AudioSource src = _sfxPool[_poolCursor % SfxPoolSize];
            _poolCursor = (_poolCursor + 1) % SfxPoolSize;
            bool randomize = !isStinger && key != "sfx_button";
            src.pitch = randomize ? UnityEngine.Random.Range(0.95f, 1.05f) : 1f;
            float volScale = randomize ? UnityEngine.Random.Range(0.92f, 1.02f) : 1f;
            src.volume = PerceptualGain(sfxVolume) * volScale;
            src.PlayOneShot(clip, 1f);
        }

        public void PlayForFxKey(string fxKey)
        {
            if (string.IsNullOrEmpty(fxKey)) return;
            string sfx = fxKey switch
            {
                "attack" => "sfx_attack",
                "spell_sword" or "spell_talisman" or "spell_alchemy" or "hero_power" or "debuff" => "sfx_spell",
                "shield" or "buff" => "sfx_shield",
                "heal" => "sfx_heal",
                "pack_open" => "sfx_pack_open",
                "reward" => "sfx_reward",
                "victory" => "sfx_victory",
                "defeat" => "sfx_defeat",
                "play_minion" or "summon" or "draw" or "resource" => "sfx_card_play",
                _ => "sfx_button"
            };
            PlaySfx(sfx);
        }

        public bool ToggleMute()
        {
            IsMuted = !IsMuted;
            EnsureSources();
            bgmSource.mute = IsMuted;
            sfxSource.mute = IsMuted;
            return IsMuted;
        }
    }
}
