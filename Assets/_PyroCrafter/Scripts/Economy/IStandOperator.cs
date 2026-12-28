using PyroCrafter.Core;

namespace PyroCrafter.Economy
{
    /// <summary>
    /// Whoever serves at the stand: the player today, an employee later. It decides when to serve and what to offer;
    /// the stand itself decides whether the sale is allowed.
    /// </summary>
    public interface IStandOperator
    {
        /// <summary>Called every frame while a customer waits, for operators that serve on their own.</summary>
        void Attend(StandController stand, float deltaTime);

        /// <summary>What the player can do at the stand. Asked every frame, so it must not allocate.</summary>
        Interaction GetInteraction(StandController stand, ICarryable heldItem);

        /// <returns>True if the held item was handed over, so the player must let go of it.</returns>
        bool Interact(StandController stand, ICarryable heldItem);
    }
}
