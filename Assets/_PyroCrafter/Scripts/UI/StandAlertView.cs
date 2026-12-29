using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>Tells the player there is a customer at the stand, for as long as they wait.</summary>
    public sealed class StandAlertView : MonoBehaviour
    {
        private const float HiddenScale = 0.9f;
        private const float Slide = 46f;
        private const float BellAngle = 16f;
        private const float BellSeconds = 0.22f;
        // The bell and the margins.
        private const float Padding = 96f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private TMP_Text label;
        [SerializeField, Tooltip("Swings for as long as somebody waits.")] private Transform bell;
        [SerializeField, Min(0.05f)] private float showSeconds = 0.35f;
        [SerializeField, Min(0.05f)] private float hideSeconds = 0.2f;

        private Sequence _animation;
        private RectTransform _rect;
        private Vector2 _place;

        private void Awake()
        {
            label.text = texts.CustomerAlert;
            _rect = (RectTransform)panel.transform;
            _place = _rect.anchoredPosition;
            PanelFit.Fit(_rect, label, Padding);
            _rect.anchoredPosition = _place + Vector2.up * Slide;
            panel.alpha = 0f;
            panel.transform.localScale = Vector3.one * HiddenScale;
            panel.gameObject.SetActive(false);
        }

        private void OnEnable() => EventBus.Subscribe<CustomerWaitingChanged>(OnCustomerWaitingChanged);

        private void OnDisable() => EventBus.Unsubscribe<CustomerWaitingChanged>(OnCustomerWaitingChanged);

        private void OnCustomerWaitingChanged(CustomerWaitingChanged change)
        {
            // Starts from wherever the previous animation was, so a quick sale never makes it jump.
            _animation?.Kill();
            if (change.IsWaiting)
            {
                panel.gameObject.SetActive(true);
                Ring();
            }

            _animation = change.IsWaiting
                ? Animate(1f, 1f, _place, showSeconds, Ease.OutBack)
                : Animate(0f, HiddenScale, _place + Vector2.up * Slide, hideSeconds, Ease.InQuad)
                    .OnComplete(() =>
                    {
                        bell.DOKill();
                        panel.gameObject.SetActive(false);
                    });
        }

        // Three swings and a rest, over and over: enough to be noticed without being a nuisance.
        private void Ring()
        {
            bell.DOKill();
            bell.localRotation = Quaternion.identity;
            var swing = DOTween.Sequence().SetTarget(bell).SetLink(gameObject);
            for (var i = 0; i < 6; i++)
                swing.Append(bell.DOLocalRotate(Vector3.forward * (i % 2 == 0 ? BellAngle : -BellAngle), BellSeconds).SetEase(Ease.InOutSine));
            swing.Append(bell.DOLocalRotate(Vector3.zero, BellSeconds).SetEase(Ease.OutSine)).AppendInterval(1.2f).SetLoops(-1);
        }

        private Sequence Animate(float alpha, float scale, Vector2 place, float seconds, Ease ease) => DOTween.Sequence()
            .Join(panel.DOFade(alpha, seconds))
            .Join(panel.transform.DOScale(scale, seconds).SetEase(ease))
            .Join(_rect.DOAnchorPos(place, seconds).SetEase(ease))
            .SetLink(gameObject)
            // Killed sequences go away for good; keeping the reference must stay harmless.
            .SetRecyclable(false);
    }
}
