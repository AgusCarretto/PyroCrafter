using UnityEngine;

namespace PyroCrafter.Core
{
    /// <summary>Something the player can hold in one hand.</summary>
    public interface ICarryable
    {
        string DisplayName { get; }

        /// <summary>Small enough to be held together with others like it. Asked every frame, so it must not allocate.</summary>
        bool IsStackable { get; }

        /// <summary>Also moves it from one spot of the hand to another.</summary>
        void Grab(Transform holdAnchor);

        /// <summary>Rests the item on a surface, with its lowest point touching <paramref name="surfacePoint"/>.</summary>
        void PlaceOn(Vector3 surfacePoint, Quaternion rotation);

        /// <summary>Lets the item fall from <paramref name="position"/>.</summary>
        void Drop(Vector3 position, Quaternion rotation);
    }
}
