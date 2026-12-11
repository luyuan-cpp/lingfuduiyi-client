using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lingfu.Gameplay
{
    /// <summary>
    /// Lightweight unscaled-time game feel controller (screen trauma^2 shake, Bezier card launch,
    /// shader impact flash, and accessibility reduce-motion toggle).
    /// </summary>
    public sealed class LingfuGameFeelController : MonoBehaviour
    {
        public RectTransform shakeTarget;
        public Transform fxParent;
        public Image heroPortraitImage;
        public Image bossPortraitImage;
        public bool reduceMotion;

        private float _trauma;
        private float _heroFlash;
        private float _bossFlash;
        private Material _heroMat;
        private Material _bossMat;
        private Color _heroFlashColor = new Color(0.95f, 0.35f, 0.28f, 1f);
        private Color _bossFlashColor = new Color(1f, 0.90f, 0.62f, 1f);
        private Vector2 _baseAnchoredPos;
        private bool _basePosCaptured;

        private sealed class ActiveFlight
        {
            public Image img;
            public RectTransform rt;
            public Vector2 start;
            public Vector2 ctrl;
            public Vector2 end;
            public float elapsed;
            public float duration;
            public bool active;
        }

        private readonly List<ActiveFlight> _flightPool = new List<ActiveFlight>(6);
        private static readonly int FlashAmountProp = Shader.PropertyToID("_FlashAmount");
        private static readonly int FlashColorProp = Shader.PropertyToID("_FlashColor");

        private void Start()
        {
            if (shakeTarget != null)
            {
                _baseAnchoredPos = shakeTarget.anchoredPosition;
                _basePosCaptured = true;
            }
            Shader daoistShader = Shader.Find("Lingfu/DaoistSprite");
            if (daoistShader != null)
            {
                if (heroPortraitImage != null)
                {
                    _heroMat = new Material(daoistShader);
                    heroPortraitImage.material = _heroMat;
                }
                if (bossPortraitImage != null)
                {
                    _bossMat = new Material(daoistShader);
                    bossPortraitImage.material = _bossMat;
                }
            }
        }

        public void AddTrauma(float amount)
        {
            if (reduceMotion) return;
            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        public void FlashHero(Color color, float strength = 0.85f)
        {
            _heroFlashColor = color;
            _heroFlash = Mathf.Clamp01(strength);
        }

        public void FlashBoss(Color color, float strength = 0.85f)
        {
            _bossFlashColor = color;
            _bossFlash = Mathf.Clamp01(strength);
        }

        public void PlayCardFly(Sprite art, Vector3 worldStart, Vector3 worldEnd, float duration = 0.24f)
        {
            if (art == null || fxParent == null) return;
            ActiveFlight f = AcquireFlight();
            if (f == null || f.rt == null) return;

            f.img.sprite = art;
            f.img.color = Color.white;
            f.img.enabled = true;
            f.rt.SetAsLastSibling();

            RectTransform parentRt = fxParent as RectTransform;
            Vector2 startLocal = parentRt != null ? (Vector2)parentRt.InverseTransformPoint(worldStart) : Vector2.zero;
            Vector2 endLocal = parentRt != null ? (Vector2)parentRt.InverseTransformPoint(worldEnd) : new Vector2(0f, 180f);
            f.start = startLocal;
            f.end = endLocal;
            f.ctrl = (startLocal + endLocal) * 0.5f + new Vector2(0f, reduceMotion ? 0f : 120f);
            f.elapsed = 0f;
            f.duration = Mathf.Max(0.08f, reduceMotion ? 0.10f : duration);
            f.rt.anchoredPosition = startLocal;
            f.rt.localScale = Vector3.one * 1.12f;
            f.active = true;
        }

        private ActiveFlight AcquireFlight()
        {
            for (int i = 0; i < _flightPool.Count; i++)
            {
                if (!_flightPool[i].active) return _flightPool[i];
            }
            if (_flightPool.Count >= 6) return _flightPool[0];
            var go = new GameObject($"CardFlyFx_{_flightPool.Count}");
            go.transform.SetParent(fxParent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(130f, 175f);
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            var slot = new ActiveFlight { img = img, rt = rt };
            _flightPool.Add(slot);
            return slot;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (shakeTarget != null)
            {
                if (!_basePosCaptured)
                {
                    _baseAnchoredPos = shakeTarget.anchoredPosition;
                    _basePosCaptured = true;
                }
                if (_trauma > 0.001f && !reduceMotion)
                {
                    _trauma = Mathf.Max(0f, _trauma - dt * 2.1f);
                    float shake = _trauma * _trauma;
                    float t = Time.unscaledTime * 28f;
                    float ox = (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 24f * shake;
                    float oy = (Mathf.PerlinNoise(0.73f, t) - 0.5f) * 24f * shake;
                    shakeTarget.anchoredPosition = _baseAnchoredPos + new Vector2(ox, oy);
                }
                else
                {
                    _trauma = 0f;
                    shakeTarget.anchoredPosition = _baseAnchoredPos;
                }
            }

            if (_heroMat != null)
            {
                _heroFlash = Mathf.Max(0f, _heroFlash - dt * 3.8f);
                _heroMat.SetColor(FlashColorProp, _heroFlashColor);
                _heroMat.SetFloat(FlashAmountProp, _heroFlash);
            }
            if (_bossMat != null)
            {
                _bossFlash = Mathf.Max(0f, _bossFlash - dt * 3.8f);
                _bossMat.SetColor(FlashColorProp, _bossFlashColor);
                _bossMat.SetFloat(FlashAmountProp, _bossFlash);
            }

            for (int i = 0; i < _flightPool.Count; i++)
            {
                var f = _flightPool[i];
                if (!f.active) continue;
                f.elapsed += dt;
                float u = Mathf.Clamp01(f.elapsed / f.duration);
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                float inv = 1f - eased;
                Vector2 pos = inv * inv * f.start + 2f * inv * eased * f.ctrl + eased * eased * f.end;
                f.rt.anchoredPosition = pos;
                float sc = Mathf.Lerp(1.12f, 0.42f, eased);
                f.rt.localScale = new Vector3(sc, sc, 1f);
                f.img.color = new Color(1f, 1f, 1f, 1f - Mathf.Pow(u, 2f));
                if (u >= 1f)
                {
                    f.active = false;
                    f.img.enabled = false;
                }
            }
        }

        private void OnDestroy()
        {
            if (_heroMat != null) Destroy(_heroMat);
            if (_bossMat != null) Destroy(_bossMat);
        }
    }
}
