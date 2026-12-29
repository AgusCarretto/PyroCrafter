using System.Collections.Generic;
using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>
    /// Celebrates good news one at a time, so a new level never covers the approval that earned it.
    /// Milestones are big and golden; a repeated shot is only a small line.
    /// </summary>
    public sealed class RewardToastView : MonoBehaviour
    {
        private enum Style { Repeat, Approval, LevelUp }

        private const float ShowSeconds = 0.3f;
        private const float HideSeconds = 0.2f;
        private const float HiddenScale = 0.6f;
        private const float RaysSeconds = 0.7f;
        // The icon and the margins.
        private const float Padding = 104f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private Image outline;
        [SerializeField] private Image icon;
        [SerializeField, Tooltip("A ring that opens up from the message when it is a milestone.")] private Image wave;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Sprite approvalIcon;
        [SerializeField] private Sprite levelUpIcon;
        [SerializeField] private Sprite repeatIcon;
        [SerializeField] private Color approvalColor = new(0.42f, 0.84f, 0.56f);
        [SerializeField] private Color levelUpColor = new(1f, 0.71f, 0.22f);
        [SerializeField] private Color repeatColor = new(0.96f, 0.92f, 0.84f);
        [SerializeField, Min(0.1f)] private float milestoneSeconds = 2.4f;
        [SerializeField, Min(0.1f)] private float repeatSeconds = 1.6f;
        [SerializeField, Range(0.1f, 1f), Tooltip("Size of a repeated shot next to a milestone.")] private float repeatScale = 0.72f;

        private readonly Queue<(string Text, Style Style)> _pending = new();
        private bool _isShowing;

        private void Awake() => panel.gameObject.SetActive(false);

        private void OnEnable()
        {
            EventBus.Subscribe<FireworkRewarded>(OnRewarded);
            EventBus.Subscribe<LevelReached>(OnLevelReached);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FireworkRewarded>(OnRewarded);
            EventBus.Unsubscribe<LevelReached>(OnLevelReached);
        }

        private void OnRewarded(FireworkRewarded reward) => Enqueue(reward.IsFirstApproval
            ? (texts.FormatApprovalReward(reward.Xp, reward.Money), Style.Approval)
            : (texts.FormatRepeatReward(reward.Xp, reward.Money), Style.Repeat));

        private void OnLevelReached(LevelReached level) =>
            Enqueue((texts.FormatLevelUp(level.Level, level.SkillPoints), Style.LevelUp));

        private void Enqueue((string, Style) toast)
        {
            _pending.Enqueue(toast);
            if (!_isShowing) ShowNext();
        }

        private void ShowNext()
        {
            _isShowing = _pending.Count > 0;
            panel.gameObject.SetActive(_isShowing);
            if (!_isShowing) return;

            var (text, style) = _pending.Dequeue();
            var isMilestone = style != Style.Repeat;
            label.text = text;
            var (color, sprite) = style switch
            {
                Style.Approval => (approvalColor, approvalIcon),
                Style.LevelUp => (levelUpColor, levelUpIcon),
                _ => (repeatColor, repeatIcon)
            };
            label.color = icon.color = color;
            icon.sprite = sprite;
            outline.color = new Color(color.r, color.g, color.b, isMilestone ? 0.9f : 0.15f);
            PanelFit.Fit((RectTransform)panel.transform, label, Padding);

            panel.alpha = 0f;
            var scale = isMilestone ? 1f : repeatScale;
            panel.transform.localScale = Vector3.one * (scale * HiddenScale);
            var sequence = DOTween.Sequence()
                .Append(panel.DOFade(1f, ShowSeconds))
                .Join(panel.transform.DOScale(scale, ShowSeconds).SetEase(Ease.OutBack));
            wave.enabled = isMilestone;
            if (isMilestone)
            {
                sequence.Append(panel.transform.DOPunchScale(Vector3.one * 0.08f, ShowSeconds, 4))
                    .Join(icon.transform.DOPunchRotation(Vector3.forward * 40f, RaysSeconds, 6))
                    .Join(wave.transform.DOScale(new Vector3(1.18f, 1.9f, 1f), RaysSeconds).From(Vector3.one).SetEase(Ease.OutCubic))
                    .Join(wave.DOColor(new Color(color.r, color.g, color.b, 0f), RaysSeconds).From(color));
            }

            sequence.AppendInterval(isMilestone ? milestoneSeconds : repeatSeconds)
                .Append(panel.DOFade(0f, HideSeconds))
                .OnComplete(ShowNext)
                .SetLink(gameObject);
        }
    }
}
