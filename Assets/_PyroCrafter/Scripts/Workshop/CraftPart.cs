using DG.Tweening;
using PyroCrafter.Data;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>A material on the desk: a cardboard, a jar of powder or a fuse, depending on its component.</summary>
    public sealed class CraftPart : CarryableProp
    {
        private const float PourTilt = 115f;
        private const float PourSeconds = 0.13f;

        [SerializeField] private CraftComponentSO component;
        [SerializeField] private GameTextSO texts;
        [SerializeField, Tooltip("Child with the mesh. Only this moves when pouring, so physics is never involved.")]
        private Transform visual;

        private string _displayName;
        private Vector3 _supplyPosition;
        private Quaternion _supplyRotation;
        private Quaternion _visualRotation;

        public CraftComponentSO Component => component;
        public override string DisplayName => _displayName;

        protected override void Awake()
        {
            base.Awake();
            _displayName = component is ChemicalSO ? texts.FormatJar(component.DisplayName) : component.DisplayName;
            _supplyPosition = transform.position;
            _supplyRotation = transform.rotation;
            _visualRotation = visual.localRotation;
        }

        /// <summary>Materials are unlimited in Phase 1, so a used one reappears where it started.</summary>
        public void ReturnToSupply() => Drop(_supplyPosition, _supplyRotation);

        /// <summary>Tips the jar over a point and brings it back to the hand. Purely visual.</summary>
        public void Pour(Vector3 over)
        {
            // A quick second tap restarts from wherever the jar is; the rest pose never drifts.
            visual.DOKill();
            DOTween.Sequence()
                .Append(visual.DOMove(over, PourSeconds))
                .Join(visual.DOLocalRotateQuaternion(_visualRotation * Quaternion.Euler(0f, 0f, PourTilt), PourSeconds))
                .Append(visual.DOLocalMove(Vector3.zero, PourSeconds))
                .Join(visual.DOLocalRotateQuaternion(_visualRotation, PourSeconds))
                .SetTarget(visual)
                .SetLink(gameObject);
        }
    }
}
