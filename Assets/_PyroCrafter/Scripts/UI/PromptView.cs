using System.Collections.Generic;
using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>What the player can do with what they aim at and hold, one chip per key, centred under the crosshair.
    /// The main action goes first and alone, so it stays in the same place whatever else can be done.</summary>
    public sealed class PromptView : MonoBehaviour
    {
        private const float Gap = 14f;
        private const float RowHeight = 62f;

        [SerializeField, Tooltip("Copied once per action, as many as were ever needed at once.")] private PromptChip template;

        private readonly List<PromptChip> _chips = new();
        private readonly List<float> _widths = new();

        private void Awake() => template.gameObject.SetActive(false);

        private void OnEnable() => EventBus.Subscribe<InteractionPromptChanged>(OnPromptChanged);

        private void OnDisable() => EventBus.Unsubscribe<InteractionPromptChanged>(OnPromptChanged);

        private void OnPromptChanged(InteractionPromptChanged prompt)
        {
            foreach (var chip in _chips) chip.gameObject.SetActive(false);
            if (prompt.Text.Length == 0) return;

            _widths.Clear();
            var others = -Gap;
            foreach (var action in prompt.Text.Split(InteractionPromptChanged.Separator))
            {
                if (_widths.Count == _chips.Count) _chips.Add(Instantiate(template, template.transform.parent));
                var chip = _chips[_widths.Count];
                chip.gameObject.SetActive(true);
                _widths.Add(chip.Show(action));
                if (_widths.Count > 1) others += _widths[^1] + Gap;
            }

            ((RectTransform)_chips[0].transform).anchoredPosition = Vector2.zero;
            var left = -others / 2f;
            for (var i = 1; i < _widths.Count; i++)
            {
                ((RectTransform)_chips[i].transform).anchoredPosition = new Vector2(left + _widths[i] / 2f, -RowHeight);
                left += _widths[i] + Gap;
            }
        }
    }
}
