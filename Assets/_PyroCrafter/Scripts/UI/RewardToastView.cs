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

        [SerializeField] private GameTextSO texts;
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text label;
        [SerializeField] private Color approvalColor = new(1f, 0.72f, 0.25f, 0.97f);
        [SerializeField] private Color levelUpColor = new(0.42f, 0.8f, 0.55f, 0.97f);
        [SerializeField] private Color milestoneTextColor = new(0.17f, 0.19f, 0.28f);
        [SerializeField] private Color repeatColor = new(0f, 0f, 0f, 0.55f);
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
            label.color = isMilestone ? milestoneTextColor : Color.white;
            background.color = style switch
            {
                Style.Approval => approvalColor,
                Style.LevelUp => levelUpColor,
                _ => repeatColor
            };

            panel.alpha = 0f;
            var scale = isMilestone ? 1f : repeatScale;
            panel.transform.localScale = Vector3.one * (scale * HiddenScale);
            var sequence = DOTween.Sequence()
                .Append(panel.DOFade(1f, ShowSeconds))
                .Join(panel.transform.DOScale(scale, ShowSeconds).SetEase(Ease.OutBack));
            if (isMilestone) sequence.Append(panel.transform.DOPunchScale(Vector3.one * 0.08f, ShowSeconds, 4));
            sequence.AppendInterval(isMilestone ? milestoneSeconds : repeatSeconds)
                .Append(panel.DOFade(0f, HideSeconds))
                .OnComplete(ShowNext)
                .SetLink(gameObject);
        }
    }
}
