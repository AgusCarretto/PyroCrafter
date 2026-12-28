using System.Collections;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>Always-visible overlay: crosshair, prompts, crafting readout, notices and balance.</summary>
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private TMP_Text promptLabel;
        [SerializeField] private TMP_Text readoutLabel;
        [SerializeField] private GameObject holdBar;
        [SerializeField, Tooltip("Pivot on its left edge; scaled on X from 0 to 1.")] private RectTransform holdFill;
        [SerializeField, Min(0.5f)] private float readoutSeconds = 3f;
        [SerializeField] private GameObject noticePanel;
        [SerializeField] private TMP_Text noticeLabel;
        [SerializeField, Min(0.5f)] private float noticeSeconds = 4f;
        [SerializeField] private TMP_Text walletLabel;
        [SerializeField] private TMP_Text clockLabel;
        [SerializeField, Tooltip("Only shown while there are fireworks in the hand.")] private GameObject handPanel;
        [SerializeField] private TMP_Text handLabel;

        private Coroutine _hideReadout;
        private Coroutine _hideNotice;

        private void Awake()
        {
            promptLabel.text = string.Empty;
            readoutLabel.text = string.Empty;
            walletLabel.text = string.Empty;
            clockLabel.text = string.Empty;
            holdBar.SetActive(false);
            noticePanel.SetActive(false);
            handPanel.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<HandChanged>(OnHandChanged);
            EventBus.Subscribe<InteractionPromptChanged>(OnPromptChanged);
            EventBus.Subscribe<HoldProgressChanged>(OnHoldProgressChanged);
            EventBus.Subscribe<CraftReadoutChanged>(OnReadoutChanged);
            EventBus.Subscribe<NoticeRaised>(OnNoticeRaised);
            EventBus.Subscribe<WalletChanged>(OnWalletChanged);
            EventBus.Subscribe<TimeChanged>(OnTimeChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<HandChanged>(OnHandChanged);
            EventBus.Unsubscribe<InteractionPromptChanged>(OnPromptChanged);
            EventBus.Unsubscribe<HoldProgressChanged>(OnHoldProgressChanged);
            EventBus.Unsubscribe<CraftReadoutChanged>(OnReadoutChanged);
            EventBus.Unsubscribe<NoticeRaised>(OnNoticeRaised);
            EventBus.Unsubscribe<WalletChanged>(OnWalletChanged);
            EventBus.Unsubscribe<TimeChanged>(OnTimeChanged);
        }

        private void OnPromptChanged(InteractionPromptChanged change) => promptLabel.text = change.Text;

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
            _hideReadout = StartCoroutine(HideReadout());
        }

        private IEnumerator HideReadout()
        {
            yield return new WaitForSeconds(readoutSeconds);
            readoutLabel.text = string.Empty;
        }

        private void OnNoticeRaised(NoticeRaised notice)
        {
            if (_hideNotice != null) StopCoroutine(_hideNotice);
            noticeLabel.text = notice.Text;
            noticePanel.SetActive(true);
            _hideNotice = StartCoroutine(HideNotice());
        }

        private IEnumerator HideNotice()
        {
            yield return new WaitForSeconds(noticeSeconds);
            noticePanel.SetActive(false);
        }

        private void OnWalletChanged(WalletChanged balance) =>
            walletLabel.text = GameTextSO.FormatMoney(balance.Money);

        // Twice per second at the default speed, so it avoids building a new string each time.
        private void OnTimeChanged(TimeChanged now) =>
            clockLabel.SetText(texts.ClockFormat(now.IsDay), now.Day, now.Hour, now.Minute);
    }
}
