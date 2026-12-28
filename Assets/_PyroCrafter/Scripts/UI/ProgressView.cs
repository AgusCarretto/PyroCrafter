using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>Level, XP and unspent skill points, always on screen.</summary>
    public sealed class ProgressView : MonoBehaviour
    {
        private const float FillSeconds = 0.35f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private TMP_Text levelLabel;
        [SerializeField] private TMP_Text xpLabel;
        [SerializeField, Tooltip("Pivot on its left edge; scaled on X from 0 to 1.")] private RectTransform fill;
        [SerializeField, Tooltip("Only shown while there is something to spend.")] private TMP_Text pointsLabel;

        private void Awake()
        {
            fill.localScale = new Vector3(0f, 1f, 1f);
            pointsLabel.gameObject.SetActive(false);
        }

        private void OnEnable() => EventBus.Subscribe<ProgressChanged>(OnProgressChanged);

        private void OnDisable() => EventBus.Unsubscribe<ProgressChanged>(OnProgressChanged);

        private void OnProgressChanged(ProgressChanged progress)
        {
            levelLabel.text = texts.FormatLevel(progress.Level);
            xpLabel.text = texts.FormatXp(progress.Xp, progress.XpForNextLevel);
            pointsLabel.text = texts.FormatSkillPoints(progress.SkillPoints);
            pointsLabel.gameObject.SetActive(progress.SkillPoints > 0);
            fill.DOKill();
            fill.DOScaleX(progress.Xp / (float)progress.XpForNextLevel, FillSeconds).SetUpdate(true).SetLink(fill.gameObject);
        }
    }
}
