using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PyroCrafter.Workshop
{
    /// <summary>The notebook on the desk. Using it or pressing the shortcut toggles the same book.</summary>
    public sealed class RecipeNotebook : MonoBehaviour, IInteractable
    {
        [SerializeField] private InputActionReference toggleAction;
        [SerializeField] private GameTextSO texts;

        private void OnEnable()
        {
            toggleAction.action.Enable();
            toggleAction.action.performed += OnTogglePerformed;
        }

        private void OnDisable() => toggleAction.action.performed -= OnTogglePerformed;

        public Interaction GetInteraction(ICarryable heldItem) => Interaction.Tap(texts.RecipeBookLabel);

        public bool Interact(ICarryable heldItem)
        {
            EventBus.Publish(new RecipeBookToggled());
            return false;
        }

        private void OnTogglePerformed(InputAction.CallbackContext context) => EventBus.Publish(new RecipeBookToggled());
    }
}
