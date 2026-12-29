using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Economy
{
    /// <summary>
    /// A shelf at the stand, with one firework per spot. Only approved ones are put on show.
    /// </summary>
    public sealed class StandShelf : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField] private GameSession session;
        [SerializeField, Tooltip("In the order they are filled.")] private Transform[] spots = { };

        private FireworkSpots _spots;

        private FireworkSpots Spots => _spots ??= new FireworkSpots(spots);

        public int SpotCount => spots.Length;

        /// <summary>The next one to fill, or -1 if there is no room.</summary>
        public int FreeSpot => Spots.FirstFree();

        /// <returns>What is on a spot, or null.</returns>
        public FireworkItem ItemAt(int spot) => Spots.ItemAt(spot);

        /// <returns>The spot it is on, or -1.</returns>
        public int SpotOf(FireworkItem item) => Spots.SpotOf(item);

        public Vector3 PositionOf(int spot) => Spots.PositionOf(spot);

        // With empty hands it says nothing about what is on it, which can then be picked up like anything else.
        public Interaction GetInteraction(ICarryable heldItem)
        {
            if (heldItem == null) return Interaction.None;
            if (heldItem is not FireworkItem { IsLit: false }) return Interaction.Blocked(texts.ShelfHint);
            return FreeSpot < 0 ? Interaction.Blocked(texts.ShelfFullHint) : Interaction.Tap(texts.DisplayLabel);
        }

        public bool Interact(ICarryable heldItem)
        {
            if (heldItem is not FireworkItem { IsLit: false } item) return false;
            var spot = FreeSpot;
            if (spot < 0) return false;
            if (TryPut(item, spot)) return true;
            // The same words as at the counter, so an empty tube does not give itself away here either.
            EventBus.Publish(new NoticeRaised(texts.NotApprovedNotice, true));
            return false;
        }

        /// <returns>False, leaving it where it was, if the spot does not exist or is taken, or it may not be sold.</returns>
        public bool TryPut(FireworkItem item, int spot) =>
            session.Products.StatusOf(item.Recipe) == ProductStatus.ApprovedForSale && Spots.TryPut(item, spot);
    }
}
