namespace PyroCrafter.Core
{
    /// <summary>Something with a fuse. The lighter is the only way to set off any product.</summary>
    public interface IIgnitable
    {
        /// <summary>Asked every frame while aimed at, so it must not allocate.</summary>
        bool CanIgnite { get; }

        /// <summary>Lights the fuse, or tells the player why it cannot be lit here.</summary>
        void Ignite();
    }
}
