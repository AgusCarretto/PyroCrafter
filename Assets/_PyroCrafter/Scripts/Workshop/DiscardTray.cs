using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>Empties the station so the player can start over. Whatever is in hand is kept.</summary>
    public sealed class DiscardTray : MonoBehaviour, IInteractable
    {
        [SerializeField] private AssemblyStation station;
        [SerializeField] private GameTextSO texts;

        public Interaction GetInteraction(ICarryable heldItem) =>
            station.Step == AssemblyStep.Empty ? Interaction.None : Interaction.Tap(texts.DiscardLabel);

        public bool Interact(ICarryable heldItem)
        {
            station.Discard();
            return false;
        }
    }
}
