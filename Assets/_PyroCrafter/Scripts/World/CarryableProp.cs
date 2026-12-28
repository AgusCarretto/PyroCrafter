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
        public bool IsHeld { get; private set; }

        protected virtual void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
            _worldParent = transform.parent;
        }

        public void Grab(Transform holdAnchor)
        {
            IsHeld = true;
            _body.isKinematic = true;
            // Otherwise the held item sweeps everything off the desk as the player looks around.
            _body.detectCollisions = false;
            // Interpolation fights the parent transform and makes the item jitter in hand.
            _body.interpolation = RigidbodyInterpolation.None;
            gameObject.layer = GameLayers.HeldItem;

            transform.SetParent(holdAnchor, false);
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        public void PlaceOn(Vector3 surfacePoint, Quaternion rotation)
        {
            Drop(surfacePoint, rotation);
            RestOn(surfacePoint);
        }

        public void Drop(Vector3 position, Quaternion rotation)
        {
            IsHeld = false;
            transform.SetParent(_worldParent, true);
            transform.SetPositionAndRotation(position, rotation);
            // The body must know the new pose before interpolation is back on,
            // or it restores the old one and the item falls from the hand.
            Physics.SyncTransforms();
            gameObject.layer = GameLayers.Interactable;

            _body.detectCollisions = true;
            _body.isKinematic = false;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void RestOn(Vector3 surfacePoint)
        {
            // Bounds are only valid for the new pose after syncing; then lift so the base touches the surface.
            Physics.SyncTransforms();
            transform.position += Vector3.up * (surfacePoint.y - _collider.bounds.min.y);
        }
    }
}
