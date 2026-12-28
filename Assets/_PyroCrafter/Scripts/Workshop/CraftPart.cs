using PyroCrafter.Data;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>A loose piece on the desk: a casing, a powder or a fuse, depending on its component.</summary>
    public sealed class CraftPart : CarryableProp
    {
        [SerializeField] private CraftComponentSO component;

        private Vector3 _supplyPosition;
        private Quaternion _supplyRotation;

        public CraftComponentSO Component => component;
        public override string DisplayName => component.DisplayName;

        protected override void Awake()
        {
            base.Awake();
            _supplyPosition = transform.position;
            _supplyRotation = transform.rotation;
        }

        /// <summary>Materials are unlimited in Phase 1, so a used piece reappears where it started.</summary>
        public void ReturnToSupply() => Drop(_supplyPosition, _supplyRotation);
    }
}
