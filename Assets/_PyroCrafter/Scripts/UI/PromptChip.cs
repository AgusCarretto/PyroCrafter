using TMPro;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>One thing the player can do right now: a key cap and what it does.</summary>
    public sealed class PromptChip : MonoBehaviour
    {
        private const float Padding = 12f;
        private const float Gap = 12f;
        private const float KeyPadding = 22f;
        private const float MinKeyWidth = 40f;

        [SerializeField] private RectTransform keyCap;
        [SerializeField] private TMP_Text keyLabel;
        [SerializeField] private TMP_Text actionLabel;

        /// <param name="action">With its key between brackets, or without any when it is only a hint.</param>
        /// <returns>How wide it ended up.</returns>
        public float Show(string action)
        {
            var open = action.IndexOf('[');
            var close = action.IndexOf(']');
            var hasKey = open >= 0 && close > open;
            keyCap.gameObject.SetActive(hasKey);
            var left = Padding;
            if (hasKey)
            {
                keyLabel.text = action.Substring(open + 1, close - open - 1);
                action = action.Remove(open, close - open + 1).Trim();
                left += PanelFit.Fit(keyCap, keyLabel, KeyPadding, MinKeyWidth) + Gap;
            }

            actionLabel.text = action;
            // It stretches with the chip, from the key to the end.
            actionLabel.rectTransform.offsetMin = new Vector2(left, 0f);
            return PanelFit.Fit((RectTransform)transform, actionLabel, left + Padding);
        }
    }
}
