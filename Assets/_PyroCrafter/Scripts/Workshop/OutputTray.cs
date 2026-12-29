using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Pyrotechnics;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>Where the maker leaves what they finish. Anyone may take it from there; only they put anything on it.</summary>
    public sealed class OutputTray : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Optional. Without it, every spot is used.")] private MakerConfigSO config;
        [SerializeField, Tooltip("In the order they are filled.")] private Transform[] spots = { };

        private FireworkSpots _spots;

        private FireworkSpots Spots => _spots ??= new FireworkSpots(spots);

        public int SpotCount => spots.Length;
        public int FreeSpot => Spots.FirstFree(config != null ? config.TrayCapacity : int.MaxValue);

        /// <returns>What is on a spot, or null.</returns>
        public FireworkItem ItemAt(int spot) => Spots.ItemAt(spot);

        /// <returns>The spot it is on, or -1.</returns>
        public int SpotOf(FireworkItem item) => Spots.SpotOf(item);

        public Vector3 PositionOf(int spot) => Spots.PositionOf(spot);

        /// <returns>False, leaving it where it was, if there is no room.</returns>
        public bool TryPut(FireworkItem item) => TryPut(item, FreeSpot);

        /// <returns>False, leaving it where it was, if the tray is not there yet, or there is no such spot or it is taken.</returns>
        public bool TryPut(FireworkItem item, int spot) => gameObject.activeInHierarchy && Spots.TryPut(item, spot);

        // With empty hands it says nothing about what is on it, which can then be picked up like anything else.
        public Interaction GetInteraction(ICarryable heldItem) =>
            heldItem == null ? Interaction.None : Interaction.Blocked(texts.TrayHint);

        public bool Interact(ICarryable heldItem) => false;
    }
}
