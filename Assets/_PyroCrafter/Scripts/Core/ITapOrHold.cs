namespace PyroCrafter.Core
{
    /// <summary>
    /// Something that does one thing when it is held and another when it is let go before that.
    /// It says so with <see cref="Interaction.OrTap"/>; holding it is the usual Interact.
    /// </summary>
    public interface ITapOrHold : IInteractable
    {
        void Tap();
    }
}
