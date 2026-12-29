using System;
using Lingfu.Art;
using UnityEngine;
using UnityEngine.UI;

namespace Lingfu.Gameplay
{
    /// <summary>
    /// 45-Second Zero-Lecture Non-Blocking Interactive New-Player Tutorial:
    /// - Zero grey-screen freeze or multi-page modal walls; player interacts directly with live battle controls.
    /// - Floating tooltip bubble + pulsing golden target highlight ring walks through 4 steps in <= 45s:
    ///   1) Play a card -> 2) Defend Guard (expose boss) -> 3) Wuxing Combo / Hero Power burst -> 4) End Turn & Variant Hub.
    /// - Permanent top-right "老玩家跳过引导" button; persisted in PlayerPrefs (never nags again, replayable anytime).
    /// </summary>
    public sealed class LingfuInteractiveTutorial : MonoBehaviour
    {
        public const string PrefKeyCompleted = "lf_interactive_tutorial_v1_done";

        [Header("Tutorial UI Elements")]
        public GameObject bubbleRoot;
        public Text stepTitleText;
        public Text stepBodyText;
        public Button btnNextStep;
        public Button btnSkipAll;
        public RectTransform highlightFrame;
        public Text highlightArrowText;

        [Header("Real Live Battle Targets (4 Steps)")]
        public RectTransform targetPlayCard;
        public RectTransform targetDefendGuard;
        public RectTransform targetWuxingCombo;
        public RectTransform targetEndTurn;

        private int _currentStep = -1;
        private bool _active;

        private static readonly string[] StepTitles =
        {
            "第 1/4 步 · 点击灵符出牌（约10秒）",
            "第 2/4 步 · 化劲守势识破破绽（约20秒）",
            "第 3/4 步 · 五行合体 / 招财金蟾爆发（约35秒）",
            "第 4/4 步 · 结束回合与六大休闲变体（约45秒）"
        };

        private static readonly string[] StepBodies =
        {
            "点击下方高亮灵符直接出牌（零体力限制 · 随时开打随时停）。",
            "首领蓄力重劈时点「化劲守势」，成功化解可触发 +25%~35% 破绽易伤！",
            "打牌或与队友/招财金蟾共鸣充能满后，一键引爆「五行合体绝招」或发动「英雄技」！",
            "点「结束回合」推进战局；返回云台「休闲变体」可玩现开、双排、极速立誓与6位码残局！"
        };

        public bool IsCompleted => PlayerPrefs.GetInt(PrefKeyCompleted, 0) == 1;
        public bool IsRunning => _active;

        private void Awake()
        {
            if (btnNextStep != null) btnNextStep.onClick.AddListener(AdvanceStep);
            if (btnSkipAll != null) btnSkipAll.onClick.AddListener(SkipAndPersist);
            HideVisuals();
        }

        public void BeginIfFirstMatch()
        {
            if (IsCompleted) return;
            StartTutorial(resetCompletion: false);
        }

        public void ReplayFromSettings()
        {
            StartTutorial(resetCompletion: true);
        }

        public void StartTutorial(bool resetCompletion)
        {
            if (resetCompletion)
            {
                PlayerPrefs.DeleteKey(PrefKeyCompleted);
                PlayerPrefs.Save();
            }
            _active = true;
            _currentStep = 0;
            ApplyStepVisuals(_currentStep);
        }

        public void NotifyAction(string actionKey)
        {
            if (!_active) return;
            if (_currentStep == 0 && actionKey == "play_card") AdvanceStep();
            else if (_currentStep == 1 && actionKey == "defend_guard") AdvanceStep();
            else if (_currentStep == 2 && (actionKey == "wuxing_combo" || actionKey == "hero_power")) AdvanceStep();
            else if (_currentStep == 3 && actionKey == "end_turn") CompleteAndPersist();
        }

        public void AdvanceStep()
        {
            if (!_active) return;
            _currentStep++;
            if (_currentStep >= StepTitles.Length)
            {
                CompleteAndPersist();
            }
            else
            {
                ApplyStepVisuals(_currentStep);
            }
        }

        public void SkipAndPersist()
        {
            CompleteAndPersist();
        }

        private void CompleteAndPersist()
        {
            _active = false;
            _currentStep = -1;
            PlayerPrefs.SetInt(PrefKeyCompleted, 1);
            PlayerPrefs.Save();
            HideVisuals();
        }

        public void ForceShowStepForCapture(int stepIndex)
        {
            _active = true;
            _currentStep = Mathf.Clamp(stepIndex, 0, StepTitles.Length - 1);
            ApplyStepVisuals(_currentStep);
        }

        public void HideVisuals()
        {
            if (bubbleRoot != null) bubbleRoot.SetActive(false);
            if (highlightFrame != null) highlightFrame.gameObject.SetActive(false);
        }

        private void ApplyStepVisuals(int idx)
        {
            if (bubbleRoot != null) bubbleRoot.SetActive(true);
            if (stepTitleText != null) stepTitleText.text = StepTitles[idx];
            if (stepBodyText != null) stepBodyText.text = StepBodies[idx];
            if (btnNextStep != null)
            {
                Text lbl = btnNextStep.GetComponentInChildren<Text>();
                if (lbl != null) lbl.text = idx == StepTitles.Length - 1 ? "完成引导" : $"下一步 ({idx + 1}/4)";
            }

            RectTransform target = idx switch
            {
                0 => targetPlayCard,
                1 => targetDefendGuard,
                2 => targetWuxingCombo,
                _ => targetEndTurn
            };
            if (highlightFrame != null)
            {
                highlightFrame.gameObject.SetActive(target != null);
                if (target != null)
                {
                    PositionHighlightOverTarget(target);
                }
            }
        }

        private void PositionHighlightOverTarget(RectTransform target)
        {
            if (highlightFrame == null || target == null) return;
            Transform parent = highlightFrame.parent;
            if (parent == null) return;
            Vector3[] corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector3 c0 = parent.InverseTransformPoint(corners[0]);
            Vector3 c2 = parent.InverseTransformPoint(corners[2]);
            Vector2 center = (c0 + c2) * 0.5f;
            Vector2 size = new Vector2(Mathf.Abs(c2.x - c0.x) + 18f, Mathf.Abs(c2.y - c0.y) + 18f);
            highlightFrame.anchorMin = new Vector2(0.5f, 0.5f);
            highlightFrame.anchorMax = new Vector2(0.5f, 0.5f);
            highlightFrame.pivot = new Vector2(0.5f, 0.5f);
            highlightFrame.anchoredPosition = center;
            highlightFrame.sizeDelta = size;
            if (highlightArrowText != null) highlightArrowText.text = "▼ 点这里";
        }

        private void Update()
        {
            if (!_active || highlightFrame == null || !highlightFrame.gameObject.activeSelf) return;
            float pulse = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.045f;
            highlightFrame.localScale = new Vector3(pulse, pulse, 1f);
        }
    }
}
