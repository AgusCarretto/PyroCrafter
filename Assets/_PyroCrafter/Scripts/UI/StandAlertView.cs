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
        private const float HiddenScale = 0.7f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private CanvasGroup panel;
        [SerializeField] private TMP_Text label;
        [SerializeField, Min(0.05f)] private float showSeconds = 0.35f;
        [SerializeField, Min(0.05f)] private float hideSeconds = 0.2f;

        private Sequence _animation;

        private void Awake()
        {
            label.text = texts.CustomerAlert;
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
            if (change.IsWaiting) panel.gameObject.SetActive(true);

            _animation = change.IsWaiting
                ? Animate(1f, 1f, showSeconds, Ease.OutBack)
                : Animate(0f, HiddenScale, hideSeconds, Ease.InQuad)
                    .OnComplete(() => panel.gameObject.SetActive(false));
        }

        private Sequence Animate(float alpha, float scale, float seconds, Ease ease) => DOTween.Sequence()
            .Join(panel.DOFade(alpha, seconds))
            .Join(panel.transform.DOScale(scale, seconds).SetEase(ease))
            .SetLink(gameObject)
            // Killed sequences go away for good; keeping the reference must stay harmless.
            .SetRecyclable(false);
    }
}
