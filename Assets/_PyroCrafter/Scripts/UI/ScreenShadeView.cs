using DG.Tweening;
using PyroCrafter.Core;
using UnityEngine;
using UnityEngine.UI;

namespace PyroCrafter.UI
{
    /// <summary>Darkens the world while a screen that takes the mouse is open, so the eye goes to it.</summary>
    public sealed class ScreenShadeView : MonoBehaviour
    {
        private const float FadeSeconds = 0.18f;

        [SerializeField] private Image shade;
        [SerializeField, Range(0f, 1f)] private float opacity = 0.55f;

        private void Awake()
        {
            shade.color = Color.clear;
            shade.enabled = false;
        }

        private void OnEnable() => EventBus.Subscribe<ModalToggled>(OnModalToggled);

        private void OnDisable() => EventBus.Unsubscribe<ModalToggled>(OnModalToggled);

        // On its own time, because the pause menu stops the one of the game.
        private void OnModalToggled(ModalToggled modal)
        {
            shade.DOKill();
            shade.enabled = true;
            var fade = shade.DOFade(modal.IsOpen ? opacity : 0f, FadeSeconds).SetUpdate(true).SetLink(gameObject);
            if (!modal.IsOpen) fade.OnComplete(() => shade.enabled = false);
        }
    }
}
