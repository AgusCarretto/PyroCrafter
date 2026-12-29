using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>Level, XP and unspent skill points, always on screen.</summary>
    public sealed class ProgressView : MonoBehaviour
    {
        private const float FillSeconds = 0.35f;
        private const float LevelUpSeconds = 0.5f;
        private const float PointsPadding = 64f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private TMP_Text levelLabel;
        [SerializeField] private TMP_Text xpLabel;
        [SerializeField, Tooltip("Pivot on its left edge; scaled on X from 0 to 1.")] private RectTransform fill;
        [SerializeField, Tooltip("Only shown while there is something to spend.")] private RectTransform pointsPanel;
        [SerializeField] private TMP_Text pointsLabel;
        [SerializeField, Tooltip("Lights up with each new level.")] private Graphic outline;
        [SerializeField] private Color levelUpColor = new(1f, 0.71f, 0.22f);

        private Color _restColor;
        private int _level;

        private void Awake()
        {
            fill.localScale = new Vector3(0f, 1f, 1f);
            pointsPanel.gameObject.SetActive(false);
            _restColor = outline.color;
        }

        private void OnEnable() => EventBus.Subscribe<ProgressChanged>(OnProgressChanged);

        private void OnDisable() => EventBus.Unsubscribe<ProgressChanged>(OnProgressChanged);

        private void OnProgressChanged(ProgressChanged progress)
        {
            levelLabel.text = texts.FormatLevel(progress.Level);
            xpLabel.text = texts.FormatXp(progress.Xp, progress.XpForNextLevel);
            pointsLabel.text = texts.FormatSkillPoints(progress.SkillPoints);
            PanelFit.Fit(pointsPanel, pointsLabel, PointsPadding);
            pointsPanel.gameObject.SetActive(progress.SkillPoints > 0);
            // The first one only tells where the game was left.
            if (_level > 0 && progress.Level > _level) Celebrate();
            _level = progress.Level;
            fill.DOKill();
            fill.DOScaleX(progress.Xp / (float)progress.XpForNextLevel, FillSeconds).SetUpdate(true).SetLink(fill.gameObject);
        }

        private void Celebrate()
        {
            var badge = levelLabel.transform;
            badge.DOKill(true);
            badge.DOPunchScale(Vector3.one * 0.35f, LevelUpSeconds, 5).SetUpdate(true).SetLink(badge.gameObject);
            outline.DOKill();
            outline.DOColor(_restColor, LevelUpSeconds * 3f).From(levelUpColor).SetEase(Ease.InQuad).SetUpdate(true).SetLink(outline.gameObject);
        }
    }
}
