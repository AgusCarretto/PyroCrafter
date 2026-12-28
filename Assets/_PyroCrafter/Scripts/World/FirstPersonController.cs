using PyroCrafter.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PyroCrafter.World
{
    /// <summary>First-person walking, sprinting, jumping and looking.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        // Keeps the controller pressed to the floor so isGrounded stays stable on steps and slopes.
        private const float GroundedVelocity = -2f;

        [Header("Input")]
        [SerializeField] private InputActionReference moveAction;
        [SerializeField] private InputActionReference lookAction;
        [SerializeField] private InputActionReference jumpAction;
        [SerializeField] private InputActionReference sprintAction;

        [Header("Look")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField, Tooltip("Degrees per pixel of mouse movement.")] private float mouseSensitivity = 0.1f;
        [SerializeField, Tooltip("Degrees per second at full stick tilt.")] private float stickSpeed = 180f;
        [SerializeField] private float maxPitch = 85f;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 3.5f;
        [SerializeField] private float sprintSpeed = 5.5f;
        [SerializeField] private float jumpHeight = 0.9f;
        [SerializeField] private float gravity = -20f;

        private CharacterController _controller;
        private float _pitch;
        private float _verticalVelocity;
        private bool _isModalOpen;

        private void Awake() => _controller = GetComponent<CharacterController>();

        private void OnEnable()
        {
            moveAction.action.Enable();
            lookAction.action.Enable();
            jumpAction.action.Enable();
            sprintAction.action.Enable();
            EventBus.Subscribe<ModalToggled>(OnModalToggled);
            SetCursorLocked(true);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ModalToggled>(OnModalToggled);
            SetCursorLocked(false);
        }

        private void OnModalToggled(ModalToggled modal)
        {
            _isModalOpen = modal.IsOpen;
            SetCursorLocked(!modal.IsOpen);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && isActiveAndEnabled && !_isModalOpen) SetCursorLocked(true);
        }

        private void Update()
        {
            if (!_isModalOpen) Look();
            Move();
        }

        private void Look()
        {
            var input = lookAction.action.ReadValue<Vector2>();
            if (input == Vector2.zero) return;

            // Mouse delta is already per frame; a stick reports a rate and needs deltaTime.
            var isMouse = lookAction.action.activeControl?.device is Pointer;
            if (isMouse && Cursor.lockState != CursorLockMode.Locked) return;

            var degrees = input * (isMouse ? mouseSensitivity : stickSpeed * Time.deltaTime);
            transform.Rotate(0f, degrees.x, 0f);
            _pitch = Mathf.Clamp(_pitch - degrees.y, -maxPitch, maxPitch);
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }

        private void Move()
        {
            // Gravity goes on with a screen open, so nobody is left hanging in mid-jump.
            var input = _isModalOpen ? Vector2.zero : Vector2.ClampMagnitude(moveAction.action.ReadValue<Vector2>(), 1f);
            var speed = sprintAction.action.IsPressed() ? sprintSpeed : walkSpeed;
            var velocity = (transform.right * input.x + transform.forward * input.y) * speed;

            if (_controller.isGrounded)
            {
                _verticalVelocity = !_isModalOpen && jumpAction.action.WasPressedThisFrame()
                    ? Mathf.Sqrt(-2f * gravity * jumpHeight)
                    : GroundedVelocity;
            }
            else
            {
                _verticalVelocity += gravity * Time.deltaTime;
            }

            velocity.y = _verticalVelocity;
            var collisions = _controller.Move(velocity * Time.deltaTime);

            // Without this the player hangs against the ceiling until gravity cancels the jump.
            if ((collisions & CollisionFlags.Above) != 0 && _verticalVelocity > 0f) _verticalVelocity = 0f;
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
