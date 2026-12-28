using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>One skill of the tree: what it does, what it costs, and a button that asks for it.</summary>
    public sealed class SkillNodeView : MonoBehaviour
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text descriptionLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Color unlockedColor = new(0.62f, 0.85f, 0.6f);
        [SerializeField] private Color availableColor = new(1f, 0.72f, 0.25f);
        [SerializeField] private Color lockedColor = new(0.88f, 0.85f, 0.79f);
        [SerializeField, Range(0f, 1f), Tooltip("Text opacity of what does not exist yet.")] private float comingSoonAlpha = 0.5f;

        private SkillNodeSO _node;
        private bool _wasUnlocked = true;

        private void Awake() => button.onClick.AddListener(() => EventBus.Publish(new SkillRequested(_node)));

        public void Show(SkillNodeSO node)
        {
            _node = node;
            nameLabel.text = node.DisplayName;
            descriptionLabel.text = node.Description;
        }

        public void ShowStatus(SkillStatus status)
        {
            var isUnlocked = status == SkillStatus.Unlocked;
            statusLabel.text = texts.FormatSkillStatus(_node, status);
            background.color = isUnlocked ? unlockedColor : status == SkillStatus.Available ? availableColor : lockedColor;
            // Too expensive can still be pressed: the answer says what is missing.
            button.interactable = status is SkillStatus.Available or SkillStatus.TooExpensive or SkillStatus.NeedsParent;
            nameLabel.alpha = descriptionLabel.alpha = statusLabel.alpha = status == SkillStatus.ComingSoon ? comingSoonAlpha : 1f;

            if (isUnlocked && !_wasUnlocked)
            {
                transform.DOKill(true);
                transform.DOPunchScale(Vector3.one * 0.12f, 0.35f, 6).SetUpdate(true).SetLink(gameObject);
            }

            _wasUnlocked = isUnlocked;
        }
    }
}
