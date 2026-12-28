namespace PyroCrafter.Core
{
    /// <summary>Single source of truth for layer indices. Must match Project Settings > Tags and Layers.</summary>
    public static class GameLayers
    {
        public const int Default = 0;
        public const int Interactable = 8;
        public const int HeldItem = 9;
        public const int Player = 10;
        public const int Npc = 11;

        public const int InteractableMask = 1 << Interactable;

        // Includes Default so walls block the aim instead of letting the player grab through them.
        public const int AimMask = (1 << Default) | InteractableMask;
    }
}
