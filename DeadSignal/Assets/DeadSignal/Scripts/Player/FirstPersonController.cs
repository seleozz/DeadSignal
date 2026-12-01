using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSignal
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private Camera viewCamera;
        [SerializeField, Min(0.1f)] private float walkSpeed = 2.8f;
        [SerializeField, Min(0.01f)] private float mouseSensitivity = 0.095f;
        [SerializeField, Min(1f)] private float stickLookSpeed = 140f;

        private CharacterController controller;
        private InputActionAsset runtimeActions;
        private InputActionMap playerActions;
        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction interactAction;
        private float pitch;
        private float verticalSpeed;
        private bool gameplayInputBlocked;

        public bool HasGameplayFocus => !gameplayInputBlocked && Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
        public bool InteractPressed => HasGameplayFocus && interactAction != null && interactAction.WasPressedThisFrame();

        public void SetGameplayInputBlocked(bool blocked)
        {
            if (gameplayInputBlocked == blocked) return;
            gameplayInputBlocked = blocked;
            if (blocked)
                ReleaseCursor();
            else if (isActiveAndEnabled && Application.isFocused)
                CaptureCursor();
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (inputActions == null || viewCamera == null)
            {
                Debug.LogError("Assign the input actions and view camera on FirstPersonController.", this);
                enabled = false;
                return;
            }

            runtimeActions = Instantiate(inputActions);
            playerActions = runtimeActions.FindActionMap("Player", throwIfNotFound: true);
            moveAction = playerActions.FindAction("Move", throwIfNotFound: true);
            lookAction = playerActions.FindAction("Look", throwIfNotFound: true);
            interactAction = playerActions.FindAction("Interact", throwIfNotFound: true);
            pitch = Mathf.DeltaAngle(0f, viewCamera.transform.localEulerAngles.x);
        }

        private void OnEnable() => playerActions?.Enable();

        private void Start()
        {
            if (!gameplayInputBlocked && Application.isFocused)
                CaptureCursor();
        }

        private void OnDisable()
        {
            playerActions?.Disable();
            ReleaseCursor();
        }

        private void OnDestroy()
        {
            if (runtimeActions != null)
                Destroy(runtimeActions);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && isActiveAndEnabled)
                ReleaseCursor();
        }

        private void Update()
        {
            bool capturedThisFrame = false;
            if (!gameplayInputBlocked && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                ReleaseCursor();
            else if (!gameplayInputBlocked && !HasGameplayFocus && Application.isFocused && Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                CaptureCursor();
                capturedThisFrame = true;
            }

            Vector2 movement = Vector2.zero;
            if (HasGameplayFocus)
            {
                if (!capturedThisFrame)
                    RotateView();
                movement = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
            }

            Vector3 planar = transform.right * movement.x + transform.forward * movement.y;
            if (controller.isGrounded && verticalSpeed < 0f)
                verticalSpeed = -2f;
            else
                verticalSpeed += Physics.gravity.y * Time.deltaTime;

            controller.Move((planar * walkSpeed + Vector3.up * verticalSpeed) * Time.deltaTime);
        }

        private void RotateView()
        {
            float scale = lookAction.activeControl?.device is Pointer
                ? mouseSensitivity
                : stickLookSpeed * Time.deltaTime;
            Vector2 delta = lookAction.ReadValue<Vector2>() * scale;
            transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -85f, 85f);
            viewCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private static void CaptureCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private static void ReleaseCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
