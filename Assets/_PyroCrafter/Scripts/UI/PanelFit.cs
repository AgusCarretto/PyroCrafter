using TMPro;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>Makes a panel as wide as what it says, so short messages do not sit in a long empty box.</summary>
    internal static class PanelFit
    {
        /// <param name="padding">Everything in the panel that is not text, on both sides together.</param>
        public static float Fit(RectTransform panel, TMP_Text label, float padding, float minWidth = 0f)
        {
            var width = Mathf.Max(minWidth, Mathf.Ceil(label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity).x) + padding);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            return width;
        }
    }
}
