using PyroCrafter.Core;
using PyroCrafter.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>One of the volumes of the pause menu. It is heard while it moves.</summary>
    public sealed class VolumeSliderView : MonoBehaviour
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private VolumeChannel channel;
        [SerializeField] private Slider slider;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text valueLabel;

        private void Awake()
        {
            nameLabel.text = texts.VolumeLabelOf(channel);
            slider.onValueChanged.AddListener(OnMoved);
        }

        private void OnEnable()
        {
            var level = VolumeSettings.LevelOf(channel);
            slider.SetValueWithoutNotify(level);
            valueLabel.text = texts.FormatPercent(level);
        }

        // Closing the menu is the moment to write it down: Unity would only do it on quitting.
        private void OnDisable() => PlayerPrefs.Save();

        private void OnMoved(float level)
        {
            VolumeSettings.Set(channel, level);
            valueLabel.text = texts.FormatPercent(level);
        }
    }
}
