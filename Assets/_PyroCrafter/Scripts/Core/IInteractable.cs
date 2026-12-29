namespace PyroCrafter.Core
{
    public enum InteractionKind { None, Blocked, Tap, Hold }

    /// <summary>What an object offers the player right now, given what they are holding.</summary>
    public readonly struct Interaction
    {
        public readonly InteractionKind Kind;
        public readonly string Label;
        public readonly float HoldSeconds;

        /// <summary>What a quick press does instead of holding. Null if it does nothing.</summary>
        public readonly string TapLabel;

        /// <summary>How it is going, shown before what can be done. Null if there is nothing to tell.</summary>
        public readonly string Status;

        private Interaction(InteractionKind kind, string label, float holdSeconds = 0f, string tapLabel = null, string status = null) =>
            (Kind, Label, HoldSeconds, TapLabel, Status) = (kind, label, holdSeconds, tapLabel, status);

        public static Interaction None => default;

        /// <summary>Nothing happens, but the player is told what is missing.</summary>
        public static Interaction Blocked(string hint) => new(InteractionKind.Blocked, hint);
        public static Interaction Tap(string label) => new(InteractionKind.Tap, label);
        public static Interaction Hold(string label, float seconds) => new(InteractionKind.Hold, label, seconds);

        /// <summary>For an <see cref="ITapOrHold"/>: the same, but a quick press does something else.</summary>
        public Interaction OrTap(string label) => new(Kind, Label, HoldSeconds, label, Status);
        public Interaction WithStatus(string status) => new(Kind, Label, HoldSeconds, TapLabel, status);
    }

    /// <summary>Something fixed in the world the player can use: a station, the bed, the stand.</summary>
    public interface IInteractable
    {
        /// <summary>Asked every frame while aimed at, so it must not allocate.</summary>
        /// <param name="heldItem">What the player is holding, or null.</param>
        Interaction GetInteraction(ICarryable heldItem);

        /// <returns>True if this object took the held item, so the player must let go of it.</returns>
        bool Interact(ICarryable heldItem);
    }
}
