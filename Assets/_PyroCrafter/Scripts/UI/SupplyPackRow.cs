using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>One pack in the online shop: what it brings, what it costs and its buy button.</summary>
    public sealed class SupplyPackRow : MonoBehaviour
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private Button buyButton;
        [SerializeField] private TMP_Text buyLabel;
        [SerializeField, Tooltip("Colour of the price when it cannot be paid.")] private Color tooExpensive = new(0.75f, 0.2f, 0.15f);

        private SupplyPackSO _pack;
        private Color _affordable;

        private void Awake()
        {
            _affordable = buyLabel.color;
            // Still works without enough money: the shop then says what is missing.
            buyButton.onClick.AddListener(() => EventBus.Publish(new PackRequested(_pack)));
        }

        public void Show(SupplyPackSO pack)
        {
            _pack = pack;
            nameLabel.text = texts.FormatPack(pack.DisplayName, pack.Contents.Units);
            buyLabel.text = texts.FormatBuy(pack.Price);
        }

        public void ShowBalance(decimal money) => buyLabel.color = money < _pack.Price ? tooExpensive : _affordable;

        /// <summary>Packs of something that needs a skill are on show, but cannot be bought before it.</summary>
        public void ShowSkill(SkillNodeSO skill, bool isUnlocked)
        {
            if (skill != _pack.Contents.Component.RequiredSkill) return;
            buyButton.interactable = isUnlocked;
            var pack = texts.FormatPack(_pack.DisplayName, _pack.Contents.Units);
            nameLabel.text = isUnlocked ? pack : texts.FormatLockedPack(pack);
        }
    }
}
