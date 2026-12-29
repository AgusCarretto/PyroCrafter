using System.Collections.Generic;
using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>The online shop on screen. It only asks for things; the shop decides, and time keeps going meanwhile.</summary>
    public sealed class RestockShopView : MonoBehaviour
    {
        private const float PopSeconds = 0.2f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private ShopConfigSO config;
        [SerializeField, Tooltip("Child toggled on and off; this component must stay enabled to hear events.")]
        private GameObject panel;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text balanceLabel;
        [SerializeField, Tooltip("Copied once per pack, in columns.")] private SupplyPackRow rowTemplate;
        [SerializeField, Min(0f)] private float rowSpacing = 90f;
        [SerializeField, Min(1)] private int rowsPerColumn = 6;
        [SerializeField, Min(0f)] private float columnSpacing = 790f;
        [SerializeField] private Button emergencyButton;
        [SerializeField] private TMP_Text emergencyLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text closeLabel;

        private readonly List<SupplyPackRow> _rows = new();

        private void Awake()
        {
            titleLabel.text = texts.ShopTitle;
            emergencyLabel.text = texts.EmergencyLabel;
            closeLabel.text = texts.CloseLabel;
            closeButton.onClick.AddListener(() => EventBus.Publish(new ShopToggled(false)));
            emergencyButton.onClick.AddListener(() => EventBus.Publish(new EmergencyPackRequested()));
            emergencyButton.gameObject.SetActive(false);
            BuildRows();
            panel.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ShopToggled>(OnShopToggled);
            EventBus.Subscribe<WalletChanged>(OnWalletChanged);
            EventBus.Subscribe<EmergencyPackOffered>(OnEmergencyPackOffered);
            EventBus.Subscribe<SkillStatusChanged>(OnSkillStatusChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ShopToggled>(OnShopToggled);
            EventBus.Unsubscribe<WalletChanged>(OnWalletChanged);
            EventBus.Unsubscribe<EmergencyPackOffered>(OnEmergencyPackOffered);
            EventBus.Unsubscribe<SkillStatusChanged>(OnSkillStatusChanged);
        }

        private void BuildRows()
        {
            for (var i = 0; i < config.Packs.Count; i++)
            {
                var row = Instantiate(rowTemplate, rowTemplate.transform.parent);
                row.name = config.Packs[i].name;
                ((RectTransform)row.transform).anchoredPosition +=
                    new Vector2(columnSpacing * (i / rowsPerColumn), -rowSpacing * (i % rowsPerColumn));
                row.gameObject.SetActive(true);
                row.Show(config.Packs[i]);
                _rows.Add(row);
            }
        }

        private void OnShopToggled(ShopToggled shop)
        {
            if (panel.activeSelf == shop.IsOpen) return;
            panel.SetActive(shop.IsOpen);
            EventBus.Publish(new ModalToggled(shop.IsOpen));
            if (!shop.IsOpen) return;

            panel.transform.DOKill(true);
            panel.transform.DOScale(1f, PopSeconds).From(0.9f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(panel);
        }

        private void OnWalletChanged(WalletChanged balance)
        {
            balanceLabel.text = texts.FormatShopBalance(balance.Money);
            foreach (var row in _rows) row.ShowBalance(balance.Money);
        }

        private void OnSkillStatusChanged(SkillStatusChanged change)
        {
            foreach (var row in _rows) row.ShowSkill(change.Node, change.Status == SkillStatus.Unlocked);
        }

        private void OnEmergencyPackOffered(EmergencyPackOffered offer) =>
            emergencyButton.gameObject.SetActive(offer.IsAvailable);
    }
}
