using System.Collections.Generic;
using PyroCrafter.Core;
using PyroCrafter.Data;
using PyroCrafter.Economy;
using PyroCrafter.Pyrotechnics;
using PyroCrafter.Workshop;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace PyroCrafter.World
{
    /// <summary>
    /// Finds what the player is aiming at and grabs, places, drops, throws, uses or lights it.
    /// Several small things fit in the hand, and everything is done with the one in front: the last one grabbed.
    /// </summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        // To the right and away, where each anchor is from the one before.
        private static readonly Vector3 Behind = new(0.6f, 0f, 0.8f);
        private const float AnchorGap = 0.05f;

        private enum PlayerAction { None, Grab, Place, Drop, Tap, Hold, Blocked }

        // Gap left from a wall when dropping against it, so the item does not spawn inside.
        private const float WallClearance = 0.1f;
        // Closer than this, a throw goes straight ahead instead of bending from the hand towards the aim.
        private const float MinThrowAim = 1.5f;
        // Everything above it is furniture, and furniture is made of wood.
        private const float FloorHeight = 0.25f;

        [SerializeField] private InputActionReference interactAction;
        [SerializeField] private InputActionReference igniteAction;
        [SerializeField] private InputActionReference throwAction;
        [SerializeField] private InputActionReference dropAction;
        [SerializeField] private GameSession session;
        [SerializeField] private Lighter lighter;
        [SerializeField] private AudioService sounds;
        [SerializeField] private Transform viewOrigin;
        [SerializeField, Tooltip("Where things are held, from the one in front to the one at the back.")] private Transform[] holdAnchors;
        [SerializeField] private GameTextSO texts;
        [SerializeField, Min(0.5f), Tooltip("How far from the eyes things can be used or put down, in metres.")]
        private float reach = 3.2f;
        [SerializeField, Tooltip("Forgiveness when aiming at tiny pieces, in metres.")]
        private float aimAssistRadius = 0.05f;
        [SerializeField, Range(0f, 1f), Tooltip("How horizontal a surface must be to place items on it.")]
        private float minSurfaceUp = 0.7f;
        [SerializeField, Min(0f), Tooltip("In m/s. Low enough not to clear the limits of the neighbourhood.")]
        private float throwSpeed = 8f;

        private Collider _aimedCollider;
        private IInteractable _aimedInteractable;
        private ICarryable _aimedCarryable;
        private IIgnitable _aimedIgnitable;
        private LaunchStand _aimedStand;
        // The one in front is the last.
        private readonly List<ICarryable> _held = new();
        private IInteractable _holdTarget;
        private float _holdElapsed;
        private RaycastHit _surface;
        private bool _hasSurface;
        private PlayerAction _shownAction;
        private string _shownSubject;
        private string _shownTap;
        private string _shownStatus;
        private bool _shownIgnite;
        private bool _shownThrow;
        private bool _shownDrop;
        private int _shownCount;
        private int _shownCapacity;
        private bool _isModalOpen;
        private int _modalClosedFrame = -1;

        /// <summary>From the back to the front.</summary>
        public IReadOnlyList<ICarryable> Held => _held;

        private ICarryable Front => _held.Count > 0 ? _held[^1] : null;
        private int Capacity => Mathf.Min(session.Skills.CarryCapacity, holdAnchors.Length);

        private void OnEnable()
        {
            session.Skills.Changed += PublishHand;
            dropAction.action.Enable();
            interactAction.action.Enable();
            igniteAction.action.Enable();
            throwAction.action.Enable();
            EventBus.Subscribe<ModalToggled>(OnModalToggled);
        }

        private void OnDisable()
        {
            session.Skills.Changed -= PublishHand;
            EventBus.Unsubscribe<ModalToggled>(OnModalToggled);
            StopActing();
        }

        private void OnModalToggled(ModalToggled modal)
        {
            _isModalOpen = modal.IsOpen;
            if (modal.IsOpen) StopActing();
            else _modalClosedFrame = Time.frameCount;
        }

        /// <summary>Puts one more thing in the hand, in front of the rest.</summary>
        /// <returns>False if it does not fit with what is already there.</returns>
        public bool TryHold(ICarryable item)
        {
            if (!CanHold(item)) return false;
            // The flame would reach what was in front, which no longer is.
            lighter.Cancel(Front as IIgnitable);
            _held.Add(item);
            Arrange();
            ForgetAim();
            return true;
        }

        private void StopActing()
        {
            EndHold();
            ForgetAim();
            ShowPrompt(PlayerAction.None, null, null, null, false, false, false);
        }

        private void Update()
        {
            // The press that closes a screen must not also act on whatever is behind it.
            if (_isModalOpen || _modalClosedFrame == Time.frameCount) return;
            ForgetDestroyed();
            UpdateAim();

            var front = Front;
            var interaction = _aimedInteractable?.GetInteraction(front) ?? Interaction.None;
            var action = ResolveAction(interaction);
            var isUsing = action is PlayerAction.Tap or PlayerAction.Hold;
            ShowPrompt(action, SubjectOf(action, interaction), isUsing ? interaction.TapLabel : null, isUsing ? interaction.Status : null,
                IgnitableInReach is { CanIgnite: true }, front is IThrowable { CanThrow: true },
                front != null && action is not (PlayerAction.Place or PlayerAction.Drop));

            if (_holdTarget != null) UpdateHold(interaction);
            else if (interactAction.action.WasPressedThisFrame()) Execute(action);
            else if (igniteAction.action.WasPressedThisFrame()) UseLighter();
            else if (throwAction.action.WasPressedThisFrame()) ThrowFront();
            else if (dropAction.action.WasPressedThisFrame()) DropFront();
        }

        // What the player aims at goes before what they hold.
        private IIgnitable IgnitableInReach => _aimedIgnitable ?? RocketOnStand ?? Front as IIgnitable;

        // The stand is much easier to aim at than the rocket on it.
        private IIgnitable RocketOnStand => _aimedStand != null ? _aimedStand.Rocket : null;

        private void UseLighter()
        {
            var target = IgnitableInReach;
            if (target == null) return;
            // When it cannot be lit there is no flame, only its own explanation.
            if (target.CanIgnite) lighter.Light(target);
            else target.Ignite();
            ForgetAim();
        }

        private void DropFront()
        {
            if (_held.Count == 0) return;
            Front.Drop(FindDropPosition(), FacingRotation());
            LetGo();
        }

        private void ThrowFront()
        {
            if (Front is not IThrowable item) return;
            if (!item.CanThrow)
            {
                EventBus.Publish(new NoticeRaised(item.RefusalToThrow, true));
                return;
            }

            var start = FindDropPosition();
            var aim = _hasSurface && _surface.distance > MinThrowAim
                ? (_surface.point - start).normalized
                : viewOrigin.forward;
            item.Throw(start, viewOrigin.rotation, aim * throwSpeed);
            LetGo();
        }

        private void LetGo()
        {
            // Otherwise it would catch fire from across the yard.
            lighter.Cancel(Front as IIgnitable);
            _held.RemoveAt(_held.Count - 1);
            Arrange();
            ForgetAim();
        }

        // Whatever was lit may have blown up in the hand.
        private void ForgetDestroyed()
        {
            var isMissing = false;
            for (var i = _held.Count - 1; i >= 0; i--)
            {
                if (_held[i] is not Object item || item != null) continue;
                _held.RemoveAt(i);
                isMissing = true;
            }

            if (isMissing) Arrange();
        }

        // Only small things that are alike share the hand; a box or a jar takes it whole.
        private bool CanHold(ICarryable item)
        {
            if (_held.Count == 0) return true;
            if (!item.IsStackable || _held.Count >= Capacity) return false;
            foreach (var held in _held)
                if (!held.IsStackable) return false;
            return true;
        }

        private void Arrange()
        {
            // The anchors are close together, which is enough for the small ones. Wider ones push back those behind them.
            var pushed = 0f;
            for (var i = _held.Count - 1; i >= 0; i--)
            {
                _held[i].Grab(holdAnchors[_held.Count - 1 - i]);
                if (_held[i] is not FireworkItem item) continue;
                item.transform.localPosition += Behind * pushed;
                pushed += Mathf.Max(0f, item.Width - AnchorGap);
            }

            PublishHand();
        }

        private void PublishHand()
        {
            var count = Front is IThrowable ? _held.Count : 0;
            if (count == _shownCount && Capacity == _shownCapacity) return;
            (_shownCount, _shownCapacity) = (count, Capacity);
            EventBus.Publish(new HandChanged(count, Capacity));
        }

        private void BeginHold()
        {
            _holdTarget = _aimedInteractable;
            _holdElapsed = 0f;
        }

        // Only a new press starts a hold, so finishing one step never rolls straight into the next.
        private void UpdateHold(in Interaction interaction)
        {
            var isPressed = interactAction.action.IsPressed();
            var isOnTarget = ReferenceEquals(_aimedInteractable, _holdTarget) && interaction.Kind == InteractionKind.Hold;
            if (!isPressed || !isOnTarget)
            {
                EndHold();
                // Not timed: a slow frame in the middle of a quick press must not swallow it.
                if (!isPressed && isOnTarget && interaction.TapLabel != null) ((ITapOrHold)_aimedInteractable).Tap();
                return;
            }

            _holdElapsed += Time.deltaTime;
            if (_holdElapsed < interaction.HoldSeconds)
            {
                EventBus.Publish(new HoldProgressChanged(_holdElapsed / interaction.HoldSeconds));
                return;
            }

            EndHold();
            UseAimed();
        }

        private void EndHold()
        {
            if (_holdTarget == null) return;
            _holdTarget = null;
            EventBus.Publish(new HoldProgressChanged(0f));
        }

        private void UseAimed()
        {
            if (_aimedInteractable.Interact(Front)) LetGo();
            else ForgetAim();
        }

        private void UpdateAim()
        {
            var ray = new Ray(viewOrigin.position, viewOrigin.forward);
            _hasSurface = Physics.Raycast(ray, out _surface, reach, GameLayers.AimMask, QueryTriggerInteraction.Ignore);

            // Anything off the Interactable layer is only an obstacle, even a firework that is already lit.
            var target = _hasSurface && _surface.collider.gameObject.layer == GameLayers.Interactable
                ? _surface.collider
                : null;
            if (target == null)
            {
                // Stops at the surface hit so the assist cannot reach through walls.
                var assistReach = _hasSurface ? _surface.distance : reach;
                if (Physics.SphereCast(ray, aimAssistRadius, out var assist, assistReach,
                        GameLayers.InteractableMask, QueryTriggerInteraction.Ignore))
                    target = assist.collider;
            }

            // ReferenceEquals: a destroyed collider equals null in Unity and would leave stale targets behind.
            if (ReferenceEquals(target, _aimedCollider)) return;

            _aimedCollider = target;
            _aimedInteractable = target != null ? target.GetComponentInParent<IInteractable>() : null;
            _aimedCarryable = target != null ? target.GetComponentInParent<ICarryable>() : null;
            _aimedIgnitable = target != null ? target.GetComponentInParent<IIgnitable>() : null;
            _aimedStand = _aimedInteractable as LaunchStand;
        }

        // Acting can move or reparent what we aim at without changing its collider, so look it up again.
        private void ForgetAim()
        {
            _aimedCollider = null;
            _aimedInteractable = null;
            _aimedCarryable = null;
            _aimedIgnitable = null;
            _aimedStand = null;
        }

        private PlayerAction ResolveAction(in Interaction interaction)
        {
            switch (interaction.Kind)
            {
                case InteractionKind.Tap: return PlayerAction.Tap;
                case InteractionKind.Hold: return PlayerAction.Hold;
                case InteractionKind.Blocked: return PlayerAction.Blocked;
            }

            if (_aimedCarryable != null && CanHold(_aimedCarryable)) return PlayerAction.Grab;
            if (_held.Count == 0) return PlayerAction.None;
            return _hasSurface && _surface.normal.y >= minSurfaceUp ? PlayerAction.Place : PlayerAction.Drop;
        }

        private string SubjectOf(PlayerAction action, in Interaction interaction) => action switch
        {
            PlayerAction.Grab => _aimedCarryable.DisplayName,
            PlayerAction.Place or PlayerAction.Drop => Front.DisplayName,
            PlayerAction.None => null,
            _ => interaction.Label
        };

        private void Execute(PlayerAction action)
        {
            switch (action)
            {
                case PlayerAction.Grab:
                    TryHold(_aimedCarryable);
                    break;
                case PlayerAction.Place:
                    Front.PlaceOn(_surface.point, FacingRotation());
                    var touch = Front is SupplyBox ? SoundId.BoxThud : _surface.point.y > FloorHeight ? SoundId.PutOnWood : SoundId.PutOnConcrete;
                    sounds.PlayOnce(touch, _surface.point, 0.5f);
                    LetGo();
                    break;
                case PlayerAction.Drop:
                    DropFront();
                    break;
                case PlayerAction.Tap:
                    UseAimed();
                    break;
                case PlayerAction.Hold:
                    BeginHold();
                    break;
            }
        }

        private Quaternion FacingRotation() => Quaternion.Euler(0f, viewOrigin.eulerAngles.y, 0f);

        private Vector3 FindDropPosition()
        {
            // The hand can poke through a wall, so the item must start on the player's side of it.
            var hand = holdAnchors[0].position;
            return Physics.Linecast(viewOrigin.position, hand, out var hit,
                GameLayers.AimMask, QueryTriggerInteraction.Ignore)
                ? hit.point + hit.normal * WallClearance
                : hand;
        }

        private void ShowPrompt(PlayerAction action, string subject, string tap, string status, bool canIgnite, bool canThrow, bool canDrop)
        {
            // Formats and publishes only on change to avoid per-frame string allocations.
            if (action == _shownAction && subject == _shownSubject && tap == _shownTap && status == _shownStatus && canIgnite == _shownIgnite && canThrow == _shownThrow
                && canDrop == _shownDrop) return;
            _shownAction = action;
            _shownSubject = subject;
            _shownTap = tap;
            _shownStatus = status;
            _shownIgnite = canIgnite;
            _shownThrow = canThrow;
            _shownDrop = canDrop;

            var prompt = action switch
            {
                PlayerAction.Grab => texts.FormatGrab(subject),
                PlayerAction.Place => texts.FormatPlace(subject),
                PlayerAction.Drop => texts.FormatDrop(subject),
                PlayerAction.Tap => texts.FormatInteract(subject),
                PlayerAction.Hold => texts.FormatHold(subject),
                PlayerAction.Blocked => subject,
                _ => string.Empty
            };
            if (tap != null) prompt = texts.FormatInteract(tap) + InteractionPromptChanged.Separator + prompt;
            if (status != null) prompt = status + InteractionPromptChanged.Separator + prompt;
            if (canIgnite) prompt = prompt + InteractionPromptChanged.Separator + texts.IgnitePrompt;
            if (canThrow) prompt = prompt + InteractionPromptChanged.Separator + texts.ThrowPrompt;
            if (canDrop) prompt = prompt + InteractionPromptChanged.Separator + texts.DropShortcutPrompt;
            EventBus.Publish(new InteractionPromptChanged(prompt));
        }
    }
}
