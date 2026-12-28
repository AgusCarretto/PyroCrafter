using System;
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

        /// <summary>Raised when the player takes the item, so whatever was holding it can let go.</summary>
        public event Action<CarryableProp> Grabbed;

        public abstract string DisplayName { get; }

        protected virtual void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _collider = GetComponent<Collider>();
            _worldParent = transform.parent;
        }

        public void Grab(Transform holdAnchor)
        {
            AttachTo(holdAnchor);
            SetGrabbable(false);
            // Otherwise the held item sweeps everything off the desk as the player looks around.
            _body.detectCollisions = false;
            Grabbed?.Invoke(this);
        }

        /// <summary>Fixes the item on a station slot. The player can still grab it back.</summary>
        public void MountOn(Transform slot)
        {
            AttachTo(slot);
            SetGrabbable(true);
            _body.detectCollisions = true;
            RestOn(slot.position);
        }

        public void PlaceOn(Vector3 surfacePoint, Quaternion rotation)
        {
            Drop(surfacePoint, rotation);
            RestOn(surfacePoint);
        }

        public void Drop(Vector3 position, Quaternion rotation)
        {
            transform.SetParent(_worldParent, true);
            transform.SetPositionAndRotation(position, rotation);
            SetGrabbable(true);

            _body.detectCollisions = true;
            _body.isKinematic = false;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        /// <summary>The HeldItem layer is invisible to the player's aim.</summary>
        public void SetGrabbable(bool grabbable) =>
            gameObject.layer = grabbable ? GameLayers.Interactable : GameLayers.HeldItem;

        private void AttachTo(Transform parent)
        {
            _body.isKinematic = true;
            // Interpolation fights the parent transform and makes the item jitter.
            _body.interpolation = RigidbodyInterpolation.None;
            transform.SetParent(parent, false);
            transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        private void RestOn(Vector3 surfacePoint)
        {
            // Bounds are only valid for the new pose after syncing; then lift so the base touches the surface.
            Physics.SyncTransforms();
            transform.position += Vector3.up * (surfacePoint.y - _collider.bounds.min.y);
        }
    }
}
