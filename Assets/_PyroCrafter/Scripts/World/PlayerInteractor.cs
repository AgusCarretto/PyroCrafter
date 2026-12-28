using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PyroCrafter.World
{
    /// <summary>Finds what the player is aiming at and grabs, places, drops, uses or lights it.</summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        private enum PlayerAction { None, Grab, Place, Drop, Tap, Hold, Blocked }

        // Gap left from a wall when dropping against it, so the item does not spawn inside.
        private const float WallClearance = 0.1f;

        [SerializeField] private InputActionReference interactAction;
        [SerializeField] private InputActionReference igniteAction;
        [SerializeField] private Transform viewOrigin;
        [SerializeField] private Transform holdAnchor;
        [SerializeField] private GameTextSO texts;
        [SerializeField, Min(0.5f), Tooltip("How far from the eyes things can be used or put down, in metres.")]
        private float reach = 3.2f;
        [SerializeField, Tooltip("Forgiveness when aiming at tiny pieces, in metres.")]
        private float aimAssistRadius = 0.05f;
        [SerializeField, Range(0f, 1f), Tooltip("How horizontal a surface must be to place items on it.")]
        private float minSurfaceUp = 0.7f;

        private Collider _aimedCollider;
        private IInteractable _aimedInteractable;
        private ICarryable _aimedCarryable;
        private IIgnitable _aimedIgnitable;
        private ICarryable _heldItem;
        private IInteractable _holdTarget;
        private float _holdElapsed;
        private RaycastHit _surface;
        private bool _hasSurface;
        private PlayerAction _shownAction;
        private string _shownSubject;
        private bool _shownIgnite;
        private bool _isModalOpen;
        private int _modalClosedFrame = -1;

        private void OnEnable()
        {
            interactAction.action.Enable();
            igniteAction.action.Enable();
            EventBus.Subscribe<ModalToggled>(OnModalToggled);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ModalToggled>(OnModalToggled);
            StopActing();
        }

        private void OnModalToggled(ModalToggled modal)
        {
            _isModalOpen = modal.IsOpen;
            if (modal.IsOpen) StopActing();
            else _modalClosedFrame = Time.frameCount;
        }

        private void StopActing()
        {
            EndHold();
            ForgetAim();
            ShowPrompt(PlayerAction.None, null, false);
        }

        private void Update()
        {
            // The press that closes a screen must not also act on whatever is behind it.
            if (_isModalOpen || _modalClosedFrame == Time.frameCount) return;
            UpdateAim();

            var interaction = _aimedInteractable?.GetInteraction(_heldItem) ?? Interaction.None;
            var action = ResolveAction(interaction);
            ShowPrompt(action, SubjectOf(action, interaction), _aimedIgnitable is { CanIgnite: true });

            if (_holdTarget != null) UpdateHold(interaction);
            else if (interactAction.action.WasPressedThisFrame()) Execute(action);
            else if (igniteAction.action.WasPressedThisFrame()) UseLighter();
        }

        // Falls back to the item in hand so trying to light it there explains what to do instead.
        private void UseLighter()
        {
            (_aimedIgnitable ?? _heldItem as IIgnitable)?.Ignite();
            ForgetAim();
        }

        private void BeginHold()
        {
            _holdTarget = _aimedInteractable;
            _holdElapsed = 0f;
        }

        // Only a new press starts a hold, so finishing one step never rolls straight into the next.
        private void UpdateHold(in Interaction interaction)
        {
            var isHolding = interactAction.action.IsPressed()
                            && ReferenceEquals(_aimedInteractable, _holdTarget)
                            && interaction.Kind == InteractionKind.Hold;
            if (!isHolding)
            {
                EndHold();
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
            if (_aimedInteractable.Interact(_heldItem)) _heldItem = null;
            ForgetAim();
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
        }

        // Acting can move or reparent what we aim at without changing its collider, so look it up again.
        private void ForgetAim()
        {
            _aimedCollider = null;
            _aimedInteractable = null;
            _aimedCarryable = null;
            _aimedIgnitable = null;
        }

        private PlayerAction ResolveAction(in Interaction interaction)
        {
            switch (interaction.Kind)
            {
                case InteractionKind.Tap: return PlayerAction.Tap;
                case InteractionKind.Hold: return PlayerAction.Hold;
                case InteractionKind.Blocked: return PlayerAction.Blocked;
            }

            if (_heldItem == null) return _aimedCarryable != null ? PlayerAction.Grab : PlayerAction.None;
            return _hasSurface && _surface.normal.y >= minSurfaceUp ? PlayerAction.Place : PlayerAction.Drop;
        }

        private string SubjectOf(PlayerAction action, in Interaction interaction) => action switch
        {
            PlayerAction.Grab => _aimedCarryable.DisplayName,
            PlayerAction.Place or PlayerAction.Drop => _heldItem.DisplayName,
            PlayerAction.None => null,
            _ => interaction.Label
        };

        private void Execute(PlayerAction action)
        {
            switch (action)
            {
                case PlayerAction.Grab:
                    _heldItem = _aimedCarryable;
                    _heldItem.Grab(holdAnchor);
                    ForgetAim();
                    break;
                case PlayerAction.Place:
                    _heldItem.PlaceOn(_surface.point, FacingRotation());
                    _heldItem = null;
                    break;
                case PlayerAction.Drop:
                    _heldItem.Drop(FindDropPosition(), FacingRotation());
                    _heldItem = null;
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
            return Physics.Linecast(viewOrigin.position, holdAnchor.position, out var hit,
                GameLayers.AimMask, QueryTriggerInteraction.Ignore)
                ? hit.point + hit.normal * WallClearance
                : holdAnchor.position;
        }

        private void ShowPrompt(PlayerAction action, string subject, bool canIgnite)
        {
            // Formats and publishes only on change to avoid per-frame string allocations.
            if (action == _shownAction && subject == _shownSubject && canIgnite == _shownIgnite) return;
            _shownAction = action;
            _shownSubject = subject;
            _shownIgnite = canIgnite;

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
            if (canIgnite) prompt = $"{prompt}    {texts.IgnitePrompt}";
            EventBus.Publish(new InteractionPromptChanged(prompt));
        }
    }
}
