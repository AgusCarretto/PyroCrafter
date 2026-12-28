namespace PyroCrafter.Core
{
    /// <summary>Something fixed in the world the player can use: a station, the bed, the stand.</summary>
    public interface IInteractable
    {
        /// <summary>Player-facing verb, for example "Dormir".</summary>
        string InteractionLabel { get; }

        /// <param name="heldItem">What the player is holding, or null.</param>
        bool CanInteract(ICarryable heldItem);

        /// <returns>True if this object took the held item, so the player must let go of it.</returns>
        bool Interact(ICarryable heldItem);
    }
}
