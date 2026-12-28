namespace PyroCrafter.Core
{
    /// <summary>What the player can do right now changed. An empty text means nothing to do.</summary>
    public readonly struct InteractionPromptChanged : IGameEvent
    {
        public readonly string Text;

        public InteractionPromptChanged(string text) => Text = text;
    }
}
