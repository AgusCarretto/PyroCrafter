namespace PyroCrafter.Core
{
    /// <summary>Something with a fuse. The player only sets it off with the lighter;
    /// it does not know who lights it, so one burst may also set off another.</summary>
    public interface IIgnitable
    {
        /// <summary>Asked every frame while aimed at, so it must not allocate.</summary>
        bool CanIgnite { get; }

        /// <summary>Lights the fuse, or tells the player why it cannot be lit here.</summary>
        void Ignite();
    }
}
