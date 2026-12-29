using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>What each sale left, floating up beside the balance it was added to.</summary>
    public sealed class SaleToastView : MonoBehaviour
    {
        private const float ShowSeconds = 0.25f;
        private const float StaySeconds = 1.3f;
        private const float HideSeconds = 0.35f;
        private const float Rise = 26f;
        // The icon and the margins.
        private const float Padding = 74f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private TMP_Text label;

        private RectTransform _rect;
        private Vector2 _place;
        private Sequence _animation;

        private void Awake()
        {
            _rect = (RectTransform)panel.transform;
            _place = _rect.anchoredPosition;
            panel.gameObject.SetActive(false);
        }

        private void OnEnable() => EventBus.Subscribe<SaleCompleted>(OnSaleCompleted);

        private void OnDisable() => EventBus.Unsubscribe<SaleCompleted>(OnSaleCompleted);

        private void OnSaleCompleted(SaleCompleted sale)
        {
            // Two sales in a row: the last one matters, and the balance already has both.
            _animation?.Kill();
            label.text = texts.FormatSale(sale.Price);
            PanelFit.Fit(_rect, label, Padding);
            panel.gameObject.SetActive(true);
            panel.alpha = 0f;
            _rect.anchoredPosition = _place + Vector2.down * Rise;
            _animation = DOTween.Sequence()
                .Append(panel.DOFade(1f, ShowSeconds))
                .Join(_rect.DOAnchorPos(_place, ShowSeconds).SetEase(Ease.OutBack))
                .AppendInterval(StaySeconds)
                .Append(panel.DOFade(0f, HideSeconds))
                .Join(_rect.DOAnchorPos(_place + Vector2.up * Rise, HideSeconds).SetEase(Ease.InQuad))
                .OnComplete(() => panel.gameObject.SetActive(false))
                .SetLink(gameObject)
                // Killed sequences go away for good; keeping the reference must stay harmless.
                .SetRecyclable(false);
        }
    }
}
