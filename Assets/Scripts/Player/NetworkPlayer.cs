using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GameMP.Player
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(PlayerInput))]
    public class NetworkPlayer : NetworkBehaviour
    {
        [Header("Hareket Hızları")]
        [SerializeField] private float walkSpeed = 5f;
        [SerializeField] private float sprintSpeed = 8.5f;
        [SerializeField] private float mouseSensitivity = 0.1f;

        [Header("Fizik Ayarları")]
        [SerializeField] private float jumpHeight = 2f;
        [SerializeField] private float gravity = -15f;

        [Header("Kamera Limitleri")]
        [SerializeField] private float upperLookLimit = 80f;
        [SerializeField] private float lowerLookLimit = -80f;

        private CharacterController _controller;
        private Transform _cameraTransform;
        private PlayerInput _playerInput;

        private Vector3 _velocity;
        private Vector2 _moveInput;
        private Vector2 _lookInput;
        private float _xRotation = 0f;
        private float _yRotation = 0f;

        private bool _isSprintPressed = false;
        private bool _isJumpPressed = false;

        public GameMP.Inventory.PlayerInventory Inventory { get; private set; }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _playerInput = GetComponent<PlayerInput>();
            Inventory = GetComponent<GameMP.Inventory.PlayerInventory>();

            Camera cam = GetComponentInChildren<Camera>(true);
            if (cam != null) _cameraTransform = cam.transform;
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                if (_cameraTransform != null) _cameraTransform.gameObject.SetActive(true);

                // Set the initial cursor state
                if (GameMP.UI.UIManager.Instance != null)
                {
                    GameMP.UI.UIManager.Instance.UpdateCursorState();
                }

                if (_playerInput != null)
                {
                    _playerInput.enabled = true;
                    _playerInput.ActivateInput();
                }

                _yRotation = transform.eulerAngles.y;

                var hud = GameMP.UI.UIManager.Instance != null
                    ? GameMP.UI.UIManager.Instance.GetComponentInChildren<GameMP.UI.PlayerHUD>(true)
                    : null;
                if (hud != null)
                {
                    var health = GetComponent<GameMP.Player.PlayerHealth>();
                    var weapon = GetComponent<GameMP.Player.PlayerWeapon>();
                    var inventory = GetComponent<GameMP.Inventory.PlayerInventory>();
                    hud.BindToLocalPlayer(health, weapon, inventory);
                }
            }
            else
            {
                if (_cameraTransform != null) _cameraTransform.gameObject.SetActive(false);

                if (_playerInput != null)
                {
                    _playerInput.DeactivateInput();
                    _playerInput.enabled = false;
                }
            }
        }

        private void OnMove(InputValue value)
        {
            if (!IsOwner) return;

            // Reset the input and bail out while the UI is open
            if (GameMP.UI.UIManager.Instance != null && GameMP.UI.UIManager.Instance.IsAnyPanelActive)
            {
                _moveInput = Vector2.zero;
                return;
            }
            _moveInput = value.Get<Vector2>();
        }

        private void OnLook(InputValue value)
        {
            if (!IsOwner) return;

            if (GameMP.UI.UIManager.Instance != null && GameMP.UI.UIManager.Instance.IsAnyPanelActive)
            {
                _lookInput = Vector2.zero;
                return;
            }
            _lookInput = value.Get<Vector2>();
        }

        private void OnSprint(InputValue value)
        {
            if (!IsOwner) return;

            if (GameMP.UI.UIManager.Instance != null && GameMP.UI.UIManager.Instance.IsAnyPanelActive)
            {
                _isSprintPressed = false;
                return;
            }
            _isSprintPressed = value.isPressed;
        }

        private void OnJump(InputValue value)
        {
            if (!IsOwner) return;

            if (GameMP.UI.UIManager.Instance != null && GameMP.UI.UIManager.Instance.IsAnyPanelActive)
            {
                _isJumpPressed = false;
                return;
            }
            _isJumpPressed = value.isPressed;
        }

        // --- UI input methods (OnInventory and OnPause) ---
        private void OnInventory(InputValue value)
        {
            if (!IsOwner) return;
            if (value.isPressed && GameMP.UI.UIManager.Instance != null)
            {
                GameMP.UI.UIManager.Instance.ToggleInventory();
            }
        }

        private void OnPause(InputValue value)
        {
            if (!IsOwner) return;
            if (value.isPressed && GameMP.UI.UIManager.Instance != null)
            {
                GameMP.UI.UIManager.Instance.TogglePauseMenu();
            }
        }

        private void Update()
        {
            if (!IsOwner) return;

            // Reset and halt all physical movement state if any UI panel is open
            if (GameMP.UI.UIManager.Instance != null && GameMP.UI.UIManager.Instance.IsAnyPanelActive)
            {
                _moveInput = Vector2.zero;
                _lookInput = Vector2.zero;
                _isSprintPressed = false;
                _isJumpPressed = false;
                if (_controller != null && _controller.enabled && _controller.isGrounded)
                {
                    _velocity.y = -2f; // Prevents gravity from accumulating
                }
                return;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            HandleMouseLook();

            if (_controller == null || !_controller.enabled) return;

            Vector3 camForward = _cameraTransform != null ? _cameraTransform.forward : transform.forward;
            Vector3 camRight = _cameraTransform != null ? _cameraTransform.right : transform.right;
            camForward.y = 0; camRight.y = 0;
            camForward.Normalize(); camRight.Normalize();

            Vector3 moveDir = (camForward * _moveInput.y + camRight * _moveInput.x);
            if (moveDir.sqrMagnitude > 1f) moveDir.Normalize();

            float currentSpeed = _isSprintPressed ? sprintSpeed : walkSpeed;

            ApplyMovementLocally(moveDir, currentSpeed);

            SubmitMovementServerRpc(moveDir, currentSpeed, _isJumpPressed, _yRotation, Time.deltaTime);

            _isJumpPressed = false;
        }

        private void HandleMouseLook()
        {
            _yRotation += (_lookInput.x * mouseSensitivity);

            if (_controller != null && _controller.enabled)
            {
                transform.rotation = Quaternion.Euler(0f, _yRotation, 0f);

                if (_cameraTransform != null)
                {
                    _xRotation -= (_lookInput.y * mouseSensitivity);
                    _xRotation = Mathf.Clamp(_xRotation, lowerLookLimit, upperLookLimit);
                    _cameraTransform.localRotation = Quaternion.Euler(_xRotation, 0f, 0f);
                }
            }
            else
            {
                transform.localRotation = Quaternion.Euler(0f, _yRotation, 0f);

                if (_cameraTransform != null)
                {
                    _xRotation -= (_lookInput.y * mouseSensitivity);
                    _xRotation = Mathf.Clamp(_xRotation, lowerLookLimit, upperLookLimit);
                    _cameraTransform.localRotation = Quaternion.Euler(_xRotation, 0f, 0f);
                }
            }
        }

        private void ApplyMovementLocally(Vector3 moveDir, float speed)
        {
            if (_controller.isGrounded && _velocity.y < 0) _velocity.y = -2f;

            if (_isJumpPressed && _controller.isGrounded)
            {
                _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            _velocity.y += gravity * Time.deltaTime;
            Vector3 motion = (moveDir * speed) + (Vector3.up * _velocity.y);
            _controller.Move(motion * Time.deltaTime);
        }

        [Rpc(SendTo.Server)]
        private void SubmitMovementServerRpc(Vector3 moveDir, float speed, bool serverJumpPressed, float targetYRotation, float deltaTime, RpcParams rpcParams = default)
        {
            if (_controller == null || !_controller.enabled) return;

            deltaTime = Mathf.Clamp(deltaTime, 0f, 0.1f);
            if (moveDir.sqrMagnitude > 1.05f) moveDir.Normalize();

            transform.rotation = Quaternion.Euler(0f, targetYRotation, 0f);

            if (_controller.isGrounded && _velocity.y < 0) _velocity.y = -2f;

            if (serverJumpPressed && _controller.isGrounded)
            {
                _velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }

            _velocity.y += gravity * deltaTime;
            Vector3 motion = (moveDir * speed) + (Vector3.up * _velocity.y);
            _controller.Move(motion * deltaTime);
        }
    }
}