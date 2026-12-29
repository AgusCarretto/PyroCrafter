using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>The computer in the bedroom. Using it opens the online shop.</summary>
    public sealed class ShopComputer : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private AudioService sounds;

        private void OnEnable() => EventBus.Subscribe<OrderPlaced>(OnOrderPlaced);

        private void OnDisable() => EventBus.Unsubscribe<OrderPlaced>(OnOrderPlaced);

        public Interaction GetInteraction(ICarryable heldItem) => Interaction.Tap(texts.OpenShopLabel);

        public bool Interact(ICarryable heldItem)
        {
            EventBus.Publish(new ShopToggled(true));
            return false;
        }

        private void OnOrderPlaced(OrderPlaced order) => sounds.PlayOnce(SoundId.Purchase, transform.position, 0.5f);
    }
}
