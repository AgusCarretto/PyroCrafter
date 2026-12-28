using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>
    /// A shelf at the stand, with one firework per spot. Only approved ones are put on show.
    /// A spot is taken while a firework is its child, so one can never be in two places at once.
    /// </summary>
    public sealed class StandShelf : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private GameSession session;
        [SerializeField, Tooltip("In the order they are filled.")] private Transform[] spots = { };

        private FireworkItem[] _items;

        private FireworkItem[] Items => _items ??= new FireworkItem[spots.Length];

        public int SpotCount => spots.Length;

        /// <returns>What is on a spot, or null.</returns>
        public FireworkItem ItemAt(int spot)
        {
            var item = Items[spot];
            return item != null && item.isActiveAndEnabled && item.transform.parent == spots[spot] ? item : null;
        }

        /// <returns>The spot it is on, or -1.</returns>
        public int SpotOf(FireworkItem item)
        {
            for (var i = 0; i < spots.Length; i++)
                if (ReferenceEquals(ItemAt(i), item)) return i;
            return -1;
        }

        // With empty hands it says nothing about what is on it, which can then be picked up like anything else.
        public Interaction GetInteraction(ICarryable heldItem)
        {
            if (heldItem == null) return Interaction.None;
            if (heldItem is not FireworkItem { IsLit: false }) return Interaction.Blocked(texts.ShelfHint);
            return FreeSpot() < 0 ? Interaction.Blocked(texts.ShelfFullHint) : Interaction.Tap(texts.DisplayLabel);
        }

        public bool Interact(ICarryable heldItem)
        {
            if (heldItem is not FireworkItem { IsLit: false } item) return false;
            var spot = FreeSpot();
            if (spot < 0) return false;
            if (TryPut(item, spot)) return true;
            // The same words as at the counter, so an empty tube does not give itself away here either.
            EventBus.Publish(new NoticeRaised(texts.NotApprovedNotice));
            return false;
        }

        /// <returns>False, leaving it where it was, if the spot does not exist or is taken, or it may not be sold.</returns>
        public bool TryPut(FireworkItem item, int spot)
        {
            if (spot < 0 || spot >= spots.Length || ItemAt(spot) != null) return false;
            if (session.Products.StatusOf(item.Recipe) != ProductStatus.ApprovedForSale) return false;
            item.StoreAt(spots[spot]);
            Items[spot] = item;
            return true;
        }

        private int FreeSpot()
        {
            for (var i = 0; i < spots.Length; i++)
                if (ItemAt(i) == null) return i;
            return -1;
        }
    }
}
