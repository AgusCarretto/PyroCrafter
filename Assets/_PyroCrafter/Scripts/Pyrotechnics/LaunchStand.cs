using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Pyrotechnics
{
    /// <summary>
    /// Holds one rocket upright in the yard until it is lit. It is only a place to put it: the rocket decides whether it
    /// can be lit, and it also flies from the bare ground.
    /// </summary>
    public sealed class LaunchStand : MonoBehaviour, IInteractable
    {
        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Where the foot of the stick goes.")] private Transform spot;

        private FireworkItem _rocket;

        /// <summary>The one on it, lit or not, or null. It is no longer on it once it takes off or someone takes it.</summary>
        public FireworkItem Rocket => _rocket != null && _rocket.transform.parent == spot ? _rocket : null;

        public Interaction GetInteraction(ICarryable heldItem)
        {
            if (!CanTake(heldItem)) return Interaction.None;
            return Rocket != null ? Interaction.Blocked(texts.StandTakenHint) : Interaction.Tap(texts.PlaceOnStandLabel);
        }

        public bool Interact(ICarryable heldItem) => heldItem is FireworkItem item && TryPut(item);

        /// <returns>False, leaving it where it was, if it is not a rocket or there is another one.</returns>
        public bool TryPut(FireworkItem item)
        {
            if (!CanTake(item) || Rocket != null) return false;
            item.StoreAt(spot);
            // It is the stick that goes in, and the tube stays next to it.
            item.transform.localPosition += Vector3.left * item.StickOffset;
            _rocket = item;
            return true;
        }

        private static bool CanTake(ICarryable item) => item is FireworkItem { IsLit: false, Recipe: { Shell: { Flies: true } } };
    }
}
