using PyroCrafter.Core;
using PyroCrafter.Data;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PyroCrafter.World
{
    /// <summary>Finds what the player is aiming at and grabs, places, drops or uses it.</summary>
    public sealed class PlayerInteractor : MonoBehaviour
    {
        private enum PlayerAction { None, Grab, Place, Drop, Interact }

        // Gap left from a wall when dropping against it, so the item does not spawn inside.
        private const float WallClearance = 0.1f;

        [SerializeField] private InputActionReference interactAction;
        [SerializeField] private Transform viewOrigin;
        [SerializeField] private Transform holdAnchor;
        [SerializeField] private GameTextSO texts;
        [SerializeField] private float reach = 2.2f;
        [SerializeField, Tooltip("Forgiveness when aiming at tiny pieces, in metres.")]
        private float aimAssistRadius = 0.05f;
        [SerializeField, Range(0f, 1f), Tooltip("How horizontal a surface must be to place items on it.")]
        private float minSurfaceUp = 0.7f;

        private Collider _aimedCollider;
        private IInteractable _aimedInteractable;
        private ICarryable _aimedCarryable;
        private ICarryable _heldItem;
        private RaycastHit _surface;
        private bool _hasSurface;
        private PlayerAction _shownAction;
        private string _shownSubject;

        private void OnEnable() => interactAction.action.Enable();

        private void OnDisable() => ShowPrompt(PlayerAction.None, null);

        private void Update()
        {
            UpdateAim();

            var action = ResolveAction();
            ShowPrompt(action, SubjectOf(action));

            if (!interactAction.action.WasPressedThisFrame()) return;
            Execute(action);
            // Acting can move or reparent what we aim at without changing its collider, so look it up again.
            ForgetAim();
        }

        private void UpdateAim()
        {
            var ray = new Ray(viewOrigin.position, viewOrigin.forward);
            _hasSurface = Physics.Raycast(ray, out _surface, reach, GameLayers.AimMask, QueryTriggerInteraction.Ignore);

            var target = _hasSurface ? _surface.collider : null;
            if (target == null || target.gameObject.layer != GameLayers.Interactable)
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
        }

        private void ForgetAim()
        {
            _aimedCollider = null;
            _aimedInteractable = null;
            _aimedCarryable = null;
        }

        private PlayerAction ResolveAction()
        {
            if (_aimedInteractable != null && _aimedInteractable.CanInteract(_heldItem)) return PlayerAction.Interact;
            if (_heldItem == null) return _aimedCarryable != null ? PlayerAction.Grab : PlayerAction.None;
            return _hasSurface && _surface.normal.y >= minSurfaceUp ? PlayerAction.Place : PlayerAction.Drop;
        }

        private string SubjectOf(PlayerAction action) => action switch
        {
            PlayerAction.Grab => _aimedCarryable.DisplayName,
            PlayerAction.Place or PlayerAction.Drop => _heldItem.DisplayName,
            PlayerAction.Interact => _aimedInteractable.InteractionLabel,
            _ => null
        };

        private void Execute(PlayerAction action)
        {
            switch (action)
            {
                case PlayerAction.Grab:
                    _heldItem = _aimedCarryable;
                    _heldItem.Grab(holdAnchor);
                    break;
                case PlayerAction.Place:
                    _heldItem.PlaceOn(_surface.point, FacingRotation());
                    _heldItem = null;
                    break;
                case PlayerAction.Drop:
                    _heldItem.Drop(FindDropPosition(), FacingRotation());
                    _heldItem = null;
                    break;
                case PlayerAction.Interact:
                    if (_aimedInteractable.Interact(_heldItem)) _heldItem = null;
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

        private void ShowPrompt(PlayerAction action, string subject)
        {
            // Formats and publishes only on change to avoid per-frame string allocations.
            if (action == _shownAction && subject == _shownSubject) return;
            _shownAction = action;
            _shownSubject = subject;

            EventBus.Publish(new InteractionPromptChanged(action switch
            {
                PlayerAction.Grab => texts.FormatGrab(subject),
                PlayerAction.Place => texts.FormatPlace(subject),
                PlayerAction.Drop => texts.FormatDrop(subject),
                PlayerAction.Interact => texts.FormatInteract(subject),
                _ => string.Empty
            }));
        }
    }
}
