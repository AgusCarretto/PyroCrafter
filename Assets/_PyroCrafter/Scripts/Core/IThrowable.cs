using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>Something held that may be small enough to be thrown.</summary>
    public interface IThrowable
    {
        /// <summary>Asked every frame while held, so it must not allocate.</summary>
        bool CanThrow { get; }

        /// <summary>What to do with it instead, for those that cannot be thrown.</summary>
        string RefusalToThrow { get; }

        /// <summary>Lets go of it at <paramref name="position"/>, already flying.</summary>
        void Throw(Vector3 position, Quaternion rotation, Vector3 velocity);
    }
}
