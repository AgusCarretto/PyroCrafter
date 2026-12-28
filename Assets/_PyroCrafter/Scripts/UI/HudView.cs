using System.Collections;
using PyroCrafter.Core;
using TMPro;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>Always-visible overlay: crosshair, interaction prompt, hold progress and crafting readout.</summary>
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] private TMP_Text promptLabel;
        [SerializeField] private TMP_Text readoutLabel;
        [SerializeField] private GameObject holdBar;
        [SerializeField, Tooltip("Pivot on its left edge; scaled on X from 0 to 1.")] private RectTransform holdFill;
        [SerializeField, Min(0.5f)] private float readoutSeconds = 3f;

        private Coroutine _hideReadout;

        private void Awake()
        {
            promptLabel.text = string.Empty;
            readoutLabel.text = string.Empty;
            holdBar.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<InteractionPromptChanged>(OnPromptChanged);
            EventBus.Subscribe<HoldProgressChanged>(OnHoldProgressChanged);
            EventBus.Subscribe<CraftReadoutChanged>(OnReadoutChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InteractionPromptChanged>(OnPromptChanged);
            EventBus.Unsubscribe<HoldProgressChanged>(OnHoldProgressChanged);
            EventBus.Unsubscribe<CraftReadoutChanged>(OnReadoutChanged);
        }

        private void OnPromptChanged(InteractionPromptChanged change) => promptLabel.text = change.Text;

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
    }
}
