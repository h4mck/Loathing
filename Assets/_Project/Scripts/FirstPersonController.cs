using UnityEngine;
using UnityEngine.InputSystem;

namespace Loathing
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private Transform cameraPivot;
        [SerializeField, Min(0.1f)] private float moveSpeed = 5f;
        [SerializeField, Min(0.01f)] private float lookSensitivity = 0.12f;
        [SerializeField] private float gravity = -20f;
        [SerializeField, Min(0.1f)] private float jumpHeight = 1.5f;
        [SerializeField, Min(1f)] private float jumpForwardMultiplier = 1.2f;
        [SerializeField, Min(0f)] private float groundAcceleration = 30f;
        [SerializeField, Min(0f)] private float airAcceleration = 3f;

        private CharacterController characterController;
        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction jumpAction;
        private InputAction clickAction;
        private Vector3 horizontalVelocity;
        private float pitch;
        private float verticalVelocity;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            clickAction = new InputAction("Capture Cursor", InputActionType.Button, "<Mouse>/leftButton");
        }

        private void OnEnable()
        {
            moveAction?.Enable();
            lookAction?.Enable();
            jumpAction?.Enable();
            clickAction?.Enable();
        }

        private void OnDisable()
        {
            moveAction?.Disable();
            lookAction?.Disable();
            jumpAction?.Disable();
            clickAction?.Disable();
            ReleaseCursor();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseCursor();
        }

        private void OnDestroy()
        {
            moveAction?.Dispose();
            lookAction?.Dispose();
            jumpAction?.Dispose();
            clickAction?.Dispose();
        }

        private static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                ReleaseCursor();
            else if (clickAction.WasPressedThisFrame())
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            Vector2 input = moveAction.ReadValue<Vector2>();
            Vector3 desired = transform.right * input.x + transform.forward * input.y;
            desired = Vector3.ClampMagnitude(desired, 1f) * moveSpeed;

            bool grounded = characterController.isGrounded;
            if (grounded)
            {
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, desired, groundAcceleration * Time.deltaTime);
                if (verticalVelocity < 0f) verticalVelocity = -2f;
                if (jumpAction.WasPressedThisFrame())
                {
                    // Preserve the direction of travel at takeoff, including diagonal movement.
                    if (desired.sqrMagnitude > 0.01f)
                        horizontalVelocity = desired * jumpForwardMultiplier;
                    verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                }
            }
            else
            {
                // Light air steering cannot instantly cancel takeoff momentum.
                horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, desired, airAcceleration * Time.deltaTime);
            }

            verticalVelocity += gravity * Time.deltaTime;
            characterController.Move((horizontalVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);

            if (cameraPivot == null || Cursor.lockState != CursorLockMode.Locked) return;
            Vector2 look = lookAction.ReadValue<Vector2>() * lookSensitivity;
            transform.Rotate(Vector3.up, look.x);
            pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }
}
