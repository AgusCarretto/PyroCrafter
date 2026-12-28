using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>Something small enough to be thrown from the hand.</summary>
    public interface IThrowable
    {
        /// <summary>Asked every frame while held, so it must not allocate.</summary>
        bool CanThrow { get; }

        /// <summary>Lets go of it at <paramref name="position"/>, already flying.</summary>
        void Throw(Vector3 position, Quaternion rotation, Vector3 velocity);
    }
}
