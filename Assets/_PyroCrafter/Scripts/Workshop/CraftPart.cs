using DG.Tweening;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.World;
using UnityEngine;

namespace PyroCrafter.Workshop
{
    /// <summary>
    /// A material on the desk: a cardboard, a jar of powder, a separator or a fuse, depending on its component.
    /// It stands for the whole supply, so it cannot be picked up once that runs out, and boxes refill it.
    /// Some need a skill first; until then they are just on show.
    /// </summary>
    public sealed class CraftPart : CarryableProp, IInteractable
    {
        private const float PourTilt = 115f;
        private const float PourSeconds = 0.13f;
        private const float FeelSeconds = 0.3f;
        private static readonly Vector3 GrabTilt = new(6f, 0f, -14f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Color EmptyColor = new(0.45f, 0.45f, 0.45f);

        [SerializeField] private CraftComponentSO component;
        [SerializeField] private GameTextSO texts;
        [SerializeField] private GameSession session;
        [SerializeField] private AudioService sounds;
        [SerializeField, Tooltip("Child with the mesh. Only this moves when pouring, so physics is never involved.")]
        private Transform visual;

        private string _name;
        private string _displayName;
        private string _emptyHint;
        private string _lockedHint;
        private bool _isLocked;
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _emptyLook;
        private Vector3 _supplyPosition;
        private Quaternion _supplyRotation;
        private Quaternion _visualRotation;
        private Vector3 _visualScale;

        public CraftComponentSO Component => component;

        /// <summary>Where it stands on the desk, even while someone is using it.</summary>
        public Vector3 SupplyPosition => _supplyPosition;

        /// <summary>None left, or not unlocked yet.</summary>
        public bool IsUnavailable { get; private set; }

        /// <summary>What to tell the player when it cannot be used.</summary>
        public string UnavailableHint => _isLocked ? _lockedHint : _emptyHint;
        public override string DisplayName => _displayName;

        protected override void Awake()
        {
            base.Awake();
            _name = component is ChemicalSO ? texts.FormatJar(component.DisplayName) : component.DisplayName;
            _emptyHint = texts.FormatOutOfStock(component.DisplayName);
            if (component.RequiredSkill != null) _lockedHint = texts.FormatLockedSupply(component.RequiredSkill);
            _renderer = visual.GetComponent<MeshRenderer>();
            _emptyLook = new MaterialPropertyBlock();
            _emptyLook.SetColor(BaseColor, EmptyColor);
            _supplyPosition = transform.position;
            _supplyRotation = transform.rotation;
            _visualRotation = visual.localRotation;
            _visualScale = visual.localScale;
        }

        private void OnEnable()
        {
            session.Stock.Changed += Refresh;
            session.Skills.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            session.Stock.Changed -= Refresh;
            session.Skills.Changed -= Refresh;
        }

        /// <summary>Only speaks up for boxes and when empty. Otherwise it is just something to pick up.</summary>
        public Interaction GetInteraction(ICarryable heldItem)
        {
            if (heldItem is SupplyBox box)
                return box.Component == component && session.Stock.UnitsOf(component) == component.StockCapacity
                    ? Interaction.Blocked(texts.AlreadyFullHint)
                    : Interaction.Tap(texts.RefillLabel);
            return heldItem == null && IsUnavailable ? Interaction.Blocked(UnavailableHint) : Interaction.None;
        }

        public bool Interact(ICarryable heldItem)
        {
            if (heldItem is not SupplyBox box) return false;
            switch (box.RefillInto(session.Stock, component))
            {
                case RefillResult.WrongSupply:
                    EventBus.Publish(new NoticeRaised(texts.FormatWrongSupply(box.Component.DisplayName), true));
                    break;
                case RefillResult.Refilled:
                    sounds.PlayOnce(SoundId.Refill, transform.position, 0.5f);
                    Settle();
                    visual.DOPunchScale(_visualScale * 0.22f, FeelSeconds, 6).SetLink(gameObject);
                    break;
            }

            return box.Units == 0;
        }

        // Rebuilt only when the stock changes, because the prompt reads the name every frame.
        private void Refresh()
        {
            var units = session.Stock.UnitsOf(component);
            _isLocked = !session.Skills.IsAvailable(component);
            IsUnavailable = units == 0 || _isLocked;
            _displayName = texts.FormatSupply(_name, units, component.StockCapacity);
            _renderer.SetPropertyBlock(IsUnavailable ? _emptyLook : null);
        }

        /// <summary>The next piece takes the place of the one just used.</summary>
        public void ReturnToSupply() => Drop(_supplyPosition, _supplyRotation);

        protected override void OnGrabbed()
        {
            Settle();
            visual.DOPunchRotation(GrabTilt, FeelSeconds, 5).SetLink(gameObject);
        }

        // A new animation always starts from the rest pose, whatever the last one was up to.
        private void Settle()
        {
            visual.DOKill();
            visual.localPosition = Vector3.zero;
            visual.localRotation = _visualRotation;
            visual.localScale = _visualScale;
        }

        /// <summary>Tips the jar over a point and brings it back to the hand. Purely visual.</summary>
        public void Pour(Vector3 over)
        {
            // A quick second tap restarts from wherever the jar is; the rest pose never drifts.
            visual.DOKill();
            visual.localScale = _visualScale;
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
