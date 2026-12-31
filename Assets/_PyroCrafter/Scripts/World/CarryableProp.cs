using PyroCrafter.Core;
using UnityEngine;

namespace PyroCrafter.World
{
    /// <summary>Base for every physical object the player can pick up and put down.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(Collider))]
    public abstract class CarryableProp : MonoBehaviour, ICarryable
    {
        private Rigidbody _body;
        private Collider _collider;
        private Transform _worldParent;

        public abstract string DisplayName { get; }
        public virtual bool IsStackable => false;
        public bool IsHeld { get; private set; }

        // Looked up on demand, so that tests can use one without entering Play Mode.
        protected Rigidbody Body => _body != null ? _body : _body = GetComponent<Rigidbody>();
        private Collider Shape => _collider != null ? _collider : _collider = GetComponent<Collider>();

        /// <summary>The layer it has whenever nobody is holding it.</summary>
        protected virtual int RestingLayer => GameLayers.Interactable;

        protected virtual void Awake() => _worldParent = transform.parent;

        public void Grab(Transform holdAnchor)
        {
            IsHeld = true;
            Body.isKinematic = true;
            // Otherwise the held item sweeps everything off the desk as the player looks around.
            Body.detectCollisions = false;
            // Interpolation fights the parent transform and makes the item jitter in hand.
            Body.interpolation = RigidbodyInterpolation.None;
            gameObject.layer = GameLayers.HeldItem;

            transform.SetParent(holdAnchor, false);
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            OnGrabbed();
        }

        /// <summary>For the look of it: the item is already in the hand.</summary>
        protected virtual void OnGrabbed() { }

        public void PlaceOn(Vector3 surfacePoint, Quaternion rotation)
        {
            Drop(surfacePoint, rotation);
            RestOn(surfacePoint);
        }

        /// <summary>Stands still on a spot of its own, as its child, until someone grabs it.</summary>
        public void StoreAt(Transform spot)
        {
            IsHeld = false;
            Body.isKinematic = true;
            Body.interpolation = RigidbodyInterpolation.None;
            Body.detectCollisions = true;
            gameObject.layer = RestingLayer;
            transform.SetParent(spot, false);
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            RestOn(spot.position);
        }

        public void Drop(Vector3 position, Quaternion rotation)
        {
            IsHeld = false;
            transform.SetParent(_worldParent, true);
            transform.SetPositionAndRotation(position, rotation);
            // The body must know the new pose before interpolation is back on,
            // or it restores the old one and the item falls from the hand.
            Physics.SyncTransforms();
            gameObject.layer = RestingLayer;

            Body.detectCollisions = true;
            Body.isKinematic = false;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        /// <summary>From here on something else moves it, and nothing stands in its way.</summary>
        protected void Release()
        {
            transform.SetParent(_worldParent, true);
            Body.isKinematic = true;
            Body.detectCollisions = false;
            Body.interpolation = RigidbodyInterpolation.None;
        }

        private void RestOn(Vector3 surfacePoint)
        {
            // Bounds are only valid for the new pose after syncing; then lift so the base touches the surface.
            Physics.SyncTransforms();
            transform.position += Vector3.up * (surfacePoint.y - Shape.bounds.min.y);
            // Again, or interpolation brings back the pose before the lift, and a tall item sinks into the desk and falls through.
            Physics.SyncTransforms();
        }
    }
}
