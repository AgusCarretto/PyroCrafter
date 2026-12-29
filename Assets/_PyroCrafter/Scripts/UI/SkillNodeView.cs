using System;
using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>One skill of the tree: what it does, what it costs, and a button that asks for it.</summary>
    public sealed class SkillNodeView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        /// <summary>How a card looks in one of its states.</summary>
        [Serializable]
        private struct Look
        {
            public Color background;
            public Color accent;
            public Color text;
            public Sprite icon;
        }

        // Between the icon and the status, which are centred as one.
        private const float IconGap = 8f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text descriptionLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Image outline;
        [SerializeField] private Image icon;
        [SerializeField, Tooltip("In the order of SkillStatus: coming soon, needs another, too expensive, available, unlocked.")]
        private Look[] looks = Array.Empty<Look>();
        [SerializeField, Tooltip("Outline while the mouse is over it.")] private Color hoverColor = new(0.96f, 0.92f, 0.84f);

        private bool _isHovered;
        private bool _wasUnlocked = true;

        /// <summary>The mouse came over the card, or left it.</summary>
        public event Action<SkillNodeView, bool> HoverChanged;

        public SkillNodeSO Node { get; private set; }
        public SkillStatus Status { get; private set; }
        public Color Accent => looks[(int)Status].accent;

        private void Awake() => button.onClick.AddListener(() => EventBus.Publish(new SkillRequested(Node)));

        // Closing the tree with the mouse over a card never tells it that the mouse left.
        private void OnDisable() => SetHovered(false);

        public void OnPointerEnter(PointerEventData _) => SetHovered(true);

        public void OnPointerExit(PointerEventData _) => SetHovered(false);

        public void Show(SkillNodeSO node)
        {
            Node = node;
            nameLabel.text = node.DisplayName;
            descriptionLabel.text = node.Description;
        }

        public void ShowStatus(SkillStatus status)
        {
            Status = status;
            var isUnlocked = status == SkillStatus.Unlocked;
            var look = looks[(int)status];
            background.color = look.background;
            nameLabel.color = descriptionLabel.color = look.text;
            statusLabel.color = icon.color = look.accent;
            icon.sprite = look.icon;
            ShowOutline();
            statusLabel.text = texts.FormatSkillStatus(Node, status);
            var room = icon.rectTransform.rect.width + IconGap;
            var middle = statusLabel.rectTransform.anchoredPosition;
            statusLabel.rectTransform.anchoredPosition = new Vector2(room / 2f, middle.y);
            icon.rectTransform.anchoredPosition = new Vector2(-(statusLabel.preferredWidth + IconGap) / 2f, icon.rectTransform.anchoredPosition.y);
            // Too expensive can still be pressed: the answer says what is missing.
            button.interactable = status is SkillStatus.Available or SkillStatus.TooExpensive or SkillStatus.NeedsParent;

            if (isUnlocked && !_wasUnlocked)
            {
                transform.DOKill(true);
                transform.DOPunchScale(Vector3.one * 0.12f, 0.35f, 6).SetUpdate(true).SetLink(gameObject);
            }

            _wasUnlocked = isUnlocked;
        }

        private void SetHovered(bool isHovered)
        {
            if (_isHovered == isHovered) return;
            _isHovered = isHovered;
            ShowOutline();
            HoverChanged?.Invoke(this, isHovered);
        }

        private void ShowOutline() => outline.color = _isHovered ? hoverColor : looks[(int)Status].accent;
    }
}
