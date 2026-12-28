using PyroCrafter.Data;

namespace PyroCrafter.Core
{
    /// <summary>What the player can do right now changed. An empty text means nothing to do.</summary>
    public readonly struct InteractionPromptChanged : IGameEvent
    {
        public readonly string Text;

        public InteractionPromptChanged(string text) => Text = text;
    }

    /// <summary>A hold interaction advanced, from 0 to 1. Zero also means it ended or was cancelled.</summary>
    public readonly struct HoldProgressChanged : IGameEvent
    {
        public readonly float Progress;

        public HoldProgressChanged(float progress) => Progress = progress;
    }

    /// <summary>Short-lived note about the firework being built. An empty text hides it.</summary>
    public readonly struct CraftReadoutChanged : IGameEvent
    {
        public readonly string Text;

        public CraftReadoutChanged(string text) => Text = text;
    }

    /// <summary>The player asked to open or close the recipe book.</summary>
    public readonly struct RecipeBookToggled : IGameEvent { }

    /// <summary>A recipe may now be sold. Block 1C publishes it from the test yard.</summary>
    public readonly struct RecipeApproved : IGameEvent
    {
        public readonly FireworkRecipe Recipe;

        public RecipeApproved(FireworkRecipe recipe) => Recipe = recipe;
    }
}
