using PyroCrafter.Core;
using TMPro;
using UnityEngine;

namespace PyroCrafter.UI
{
    /// <summary>Always-visible overlay: crosshair and interaction prompt.</summary>
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] private TMP_Text promptLabel;

        private void Awake() => promptLabel.text = string.Empty;

        private void OnEnable() => EventBus.Subscribe<InteractionPromptChanged>(OnPromptChanged);

        private void OnDisable() => EventBus.Unsubscribe<InteractionPromptChanged>(OnPromptChanged);

        private void OnPromptChanged(InteractionPromptChanged change) => promptLabel.text = change.Text;
    }
}
