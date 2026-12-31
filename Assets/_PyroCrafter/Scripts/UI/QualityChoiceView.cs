using System;
using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>The graphics quality in the pause menu, with one button per level. It changes at once, behind the menu.</summary>
    public sealed class QualityChoiceView : MonoBehaviour
    {
        [Serializable]
        private struct Choice
        {
            public GraphicsLevel level;
            public Button button;
            public Image back;
            public TMP_Text label;
        }

        [SerializeField] private GameTextSO texts;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private Choice[] choices = { };
        [SerializeField] private Color chosenBack, chosenText, otherBack, otherText;

        private void Awake()
        {
            nameLabel.text = texts.QualityLabel;
            foreach (var choice in choices)
            {
                var level = choice.level;
                choice.label.text = texts.QualityNameOf(level);
                choice.button.onClick.AddListener(() => Choose(level));
            }
        }

        private void OnEnable() => Show();

        // Closing the menu is the moment to write it down: Unity would only do it on quitting.
        private void OnDisable() => PlayerPrefs.Save();

        private void Choose(GraphicsLevel level)
        {
            GraphicsQuality.Choose(level);
            Show();
        }

        private void Show()
        {
            var chosen = GraphicsQuality.Chosen;
            foreach (var choice in choices)
            {
                choice.back.color = choice.level == chosen ? chosenBack : otherBack;
                choice.label.color = choice.level == chosen ? chosenText : otherText;
            }
        }
    }
}
