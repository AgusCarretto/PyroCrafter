using System.Collections;
using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>Always-visible overlay: crafting readout, notices, balance, clock and hand.</summary>
    public sealed class HudView : MonoBehaviour
    {
        private const float PopSeconds = 0.25f;
        private const float NoticePadding = 56f;
        private const float ReadoutPadding = 44f;

        [SerializeField] private GameTextSO texts;
        [SerializeField] private RectTransform readoutPanel;
        [SerializeField] private TMP_Text readoutLabel;
        [SerializeField] private GameObject holdBar;
        [SerializeField, Tooltip("Pivot on its left edge; scaled on X from 0 to 1.")] private RectTransform holdFill;
        [SerializeField, Min(0.5f)] private float readoutSeconds = 3f;
        [SerializeField] private RectTransform noticePanel;
        [SerializeField] private TMP_Text noticeLabel;
        [SerializeField, Min(0.5f)] private float noticeSeconds = 4f;
        [SerializeField] private TMP_Text walletLabel;
        [SerializeField] private Transform walletPanel;
        [SerializeField] private TMP_Text clockLabel;
        [SerializeField] private Image clockIcon;
        [SerializeField] private Sprite dayIcon;
        [SerializeField] private Sprite nightIcon;
        [SerializeField] private Color dayColor = new(1f, 0.71f, 0.22f);
        [SerializeField] private Color nightColor = new(0.66f, 0.76f, 1f);
        [SerializeField, Tooltip("Only shown while there are fireworks in the hand.")] private GameObject handPanel;
        [SerializeField] private TMP_Text handLabel;

        private Coroutine _hideReadout;
        private Coroutine _hideNotice;
        private decimal? _money;

        private void Awake()
        {
            walletLabel.text = string.Empty;
            clockLabel.text = string.Empty;
            holdBar.SetActive(false);
            readoutPanel.gameObject.SetActive(false);
            noticePanel.gameObject.SetActive(false);
            handPanel.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<HandChanged>(OnHandChanged);
            EventBus.Subscribe<HoldProgressChanged>(OnHoldProgressChanged);
            EventBus.Subscribe<CraftReadoutChanged>(OnReadoutChanged);
            EventBus.Subscribe<NoticeRaised>(OnNoticeRaised);
            EventBus.Subscribe<WalletChanged>(OnWalletChanged);
            EventBus.Subscribe<TimeChanged>(OnTimeChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<HandChanged>(OnHandChanged);
            EventBus.Unsubscribe<HoldProgressChanged>(OnHoldProgressChanged);
            EventBus.Unsubscribe<CraftReadoutChanged>(OnReadoutChanged);
            EventBus.Unsubscribe<NoticeRaised>(OnNoticeRaised);
            EventBus.Unsubscribe<WalletChanged>(OnWalletChanged);
            EventBus.Unsubscribe<TimeChanged>(OnTimeChanged);
        }

        private void OnHandChanged(HandChanged hand)
        {
            handPanel.SetActive(hand.Count > 0);
            handLabel.text = texts.FormatHand(hand.Count, hand.Capacity);
        }

        private void OnHoldProgressChanged(HoldProgressChanged change)
        {
            holdBar.SetActive(change.Progress > 0f);
            holdFill.localScale = new Vector3(change.Progress, 1f, 1f);
        }

        private void OnReadoutChanged(CraftReadoutChanged change)
        {
            if (_hideReadout != null) StopCoroutine(_hideReadout);
            readoutLabel.text = change.Text;
            PanelFit.Fit(readoutPanel, readoutLabel, ReadoutPadding);
            readoutPanel.gameObject.SetActive(change.Text.Length > 0);
            _hideReadout = StartCoroutine(HideReadout());
        }

        private IEnumerator HideReadout()
        {
            yield return new WaitForSeconds(readoutSeconds);
            readoutPanel.gameObject.SetActive(false);
        }

        private void OnNoticeRaised(NoticeRaised notice)
        {
            if (_hideNotice != null) StopCoroutine(_hideNotice);
            noticeLabel.text = notice.Text;
            PanelFit.Fit(noticePanel, noticeLabel, NoticePadding);
            noticePanel.gameObject.SetActive(true);
            // A repeated notice pops again, so it never looks like nothing answered.
            noticePanel.DOKill();
            noticePanel.DOScale(1f, PopSeconds).From(0.9f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(noticePanel.gameObject);
            _hideNotice = StartCoroutine(HideNotice());
        }

        private IEnumerator HideNotice()
        {
            yield return new WaitForSeconds(noticeSeconds);
            noticePanel.gameObject.SetActive(false);
        }

        private void OnWalletChanged(WalletChanged balance)
        {
            walletLabel.text = GameTextSO.FormatMoney(balance.Money);
            if (balance.Money > _money)
            {
                walletPanel.DOKill(true);
                walletPanel.DOPunchScale(Vector3.one * 0.1f, PopSeconds, 5).SetUpdate(true).SetLink(walletPanel.gameObject);
            }

            _money = balance.Money;
        }

        // Twice per second at the default speed, so it avoids building a new string each time.
        private void OnTimeChanged(TimeChanged now)
        {
            clockLabel.SetText(texts.ClockFormat(now.IsDay), now.Day, now.Hour, now.Minute);
            clockIcon.sprite = now.IsDay ? dayIcon : nightIcon;
            clockIcon.color = now.IsDay ? dayColor : nightColor;
        }
    }
}
