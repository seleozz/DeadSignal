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
        [SerializeField] private string wakeThoughtText = "Проснулся... пора бы и стрим подрубить.";
        [SerializeField, Min(0.5f)] private float wakeThoughtDuration = 4.5f;
        [SerializeField, Min(0f)] private float thoughtSubtitleBottomOffset = PlayerThoughtHud.DefaultBottomOffset;
        [Tooltip("Чёрный экран «ПРОСНУТЬСЯ [E]» при старте. В лесу выключен.")]
        [SerializeField] private bool showWakeScreen = true;

        [Header("Бег и стамина")]
        [SerializeField] private bool allowSprint = true;
        [SerializeField, Min(0.1f)] private float sprintSpeed = 5.4f;
        [Tooltip("Сколько секунд можно бежать с полной стаминой.")]
        [SerializeField, Min(0.5f)] private float staminaDuration = 6f;
        [Tooltip("За сколько секунд стамина восстанавливается с нуля до полной.")]
        [SerializeField, Min(0.5f)] private float staminaRecoveryTime = 5f;
        [Tooltip("Пауза после бега, прежде чем стамина начнёт восстанавливаться.")]
        [SerializeField, Min(0f)] private float staminaRecoveryDelay = 1.1f;
        [Tooltip("Если стамина кончилась — бежать снова можно только после восстановления до этой доли.")]
        [SerializeField, Range(0.05f, 1f)] private float exhaustedRecoverThreshold = 0.35f;
        [Tooltip("Множитель скорости шага, пока герой выдохся.")]
        [SerializeField, Range(0.3f, 1f)] private float exhaustedWalkMultiplier = 0.75f;
        [SerializeField, Min(0f)] private float sprintFovBoost = 6f;

        private CharacterController controller;
        private InputActionAsset runtimeActions;
        private InputActionMap playerActions;
        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction interactAction;
        private float pitch;
        private float verticalSpeed;
        private bool gameplayInputBlocked;
        private CanvasGroup wakeScreen;
        private CanvasGroup wakePrompt;
        private TMPro.TMP_FontAsset wakeFont;
        private bool ownsWakeFont;
        private float wakeIdleTime;
        private bool wakingUp;
        private float wakeElapsed;
        private WakeUpAnimation wakeAnimation;
        private PlayerThoughtHud thoughtHud;
        private bool thoughtShown;
        private const float WakeFadeDuration = 1.2f;

        private InputAction sprintAction;
        private float stamina = 1f;
        private float staminaRecoveryTimer;
        private bool exhausted;
        private bool sprinting;
        private float baseFov;
        private PlayerStaminaHud staminaHud;

        /// <summary>Стамина 0..1.</summary>
        public float Stamina => stamina;
        public bool IsSprinting => sprinting;
        /// <summary>Управление заблокировано (компьютер, инвентарь, сон и т.п.).</summary>
        public bool IsInputBlocked => gameplayInputBlocked || wakeScreen != null;
        internal bool IsUsingComputer { get; private set; }
        public bool IsExhausted => exhausted;

        public bool HasGameplayFocus => !gameplayInputBlocked && Application.isFocused && Cursor.lockState == CursorLockMode.Locked;
        public bool InteractPressed => HasGameplayFocus && interactAction != null && interactAction.WasPressedThisFrame();

        public void ShowThought(string text, float? duration = null)
        {
            EnsureThoughtHud();
            thoughtHud.Show(text, duration);
        }

        public void ShowThoughtSequence(string[] lines, float? durationPerLine = null)
        {
            EnsureThoughtHud();
            thoughtHud.ShowSequence(lines, durationPerLine);
        }

        public void SetGameplayInputBlocked(bool blocked)
        {
            if (gameplayInputBlocked == blocked) return;
            gameplayInputBlocked = blocked;
            if (blocked)
                ReleaseCursor();
            else if (isActiveAndEnabled && Application.isFocused)
                CaptureCursor();
        }

        internal void SetComputerInputMode(bool enabled)
        {
            IsUsingComputer = enabled;
            SetGameplayInputBlocked(enabled);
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
            sprintAction = playerActions.FindAction("Sprint", throwIfNotFound: false);
            pitch = Mathf.DeltaAngle(0f, viewCamera.transform.localEulerAngles.x);
            baseFov = viewCamera.fieldOfView;
            ResolveWakeFont();
            EnsureThoughtHud();
            if (allowSprint)
                staminaHud = new PlayerStaminaHud();
            if (GetComponent<Footsteps>() == null)
                gameObject.AddComponent<Footsteps>();
            if (!showWakeScreen) return;
            CreateWakeScreen();
            wakeAnimation = WakeUpAnimation.TryCreate(transform, viewCamera, controller);
        }

        private void ResolveWakeFont()
        {
            if (wakeFont != null) return;
            var tmpFont = Resources.Load<TMPro.TMP_FontAsset>("WakeFont");
            if (tmpFont != null)
            {
                wakeFont = tmpFont;
                ownsWakeFont = false;
                return;
            }

            var trueTypeFont = Resources.Load<Font>("WakeFont");
            if (trueTypeFont != null)
            {
                wakeFont = TMPro.TMP_FontAsset.CreateFontAsset(trueTypeFont);
                ownsWakeFont = true;
            }
        }

        private void EnsureThoughtHud()
        {
            if (thoughtHud != null) return;
            thoughtHud = new PlayerThoughtHud("PlayerThoughtHud", short.MaxValue - 10, thoughtSubtitleBottomOffset);
        }

        private void CreateWakeScreen()
        {
            SetGameplayInputBlocked(true);
            var root = new GameObject("WakeScreen", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(CanvasGroup));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            wakeScreen = root.GetComponent<CanvasGroup>();

            var background = new GameObject("BlackBackground", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            background.transform.SetParent(root.transform, false);
            var rect = (RectTransform)background.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            background.GetComponent<UnityEngine.UI.Image>().color = Color.black;

            var content = new GameObject("WakePrompt", typeof(RectTransform), typeof(CanvasGroup));
            content.transform.SetParent(root.transform, false);
            rect = (RectTransform)content.transform;
            rect.sizeDelta = new Vector2(900f, 260f);
            wakePrompt = content.GetComponent<CanvasGroup>();
            wakePrompt.blocksRaycasts = false;

            var ivory = new Color32(235, 233, 222, 255);
            var accent = new Color32(135, 157, 151, 255);
            CreateWakeText(content.transform, "Title", "ПРОСНУТЬСЯ", new Vector2(0f, 44f),
                new Vector2(880f, 110f), 64f, 14f, ivory);
            CreateWakeRule(content.transform, "LeftRule", new Vector2(-125f, -72f), new Vector2(112f, 1f), accent);
            CreateWakeRule(content.transform, "RightRule", new Vector2(125f, -72f), new Vector2(112f, 1f), accent);
            var key = new GameObject("Key", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            key.transform.SetParent(content.transform, false);
            rect = (RectTransform)key.transform;
            rect.anchoredPosition = new Vector2(0f, -72f);
            rect.sizeDelta = new Vector2(64f, 64f);
            key.GetComponent<UnityEngine.UI.Image>().color = new Color32(12, 16, 15, 255);
            key.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            CreateWakeRule(key.transform, "Top", new Vector2(0f, 32f), new Vector2(64f, 1f), accent);
            CreateWakeRule(key.transform, "Bottom", new Vector2(0f, -32f), new Vector2(64f, 1f), accent);
            CreateWakeRule(key.transform, "Left", new Vector2(-32f, 0f), new Vector2(1f, 64f), accent);
            CreateWakeRule(key.transform, "Right", new Vector2(32f, 0f), new Vector2(1f, 64f), accent);
            CreateWakeText(key.transform, "KeyLabel", "E", Vector2.zero, new Vector2(64f, 64f), 32f, 0f, ivory);
        }

        private void StartWakeThought()
        {
            if (thoughtHud == null || thoughtShown || string.IsNullOrWhiteSpace(wakeThoughtText)) return;
            thoughtShown = true;
            thoughtHud.Show(wakeThoughtText, wakeThoughtDuration);
        }

        private void CreateWakeText(Transform parent, string name, string text, Vector2 position,
            Vector2 size, float fontSize, float spacing, Color color)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            label.transform.SetParent(parent, false);
            var rect = (RectTransform)label.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var caption = label.GetComponent<TMPro.TextMeshProUGUI>();
            if (wakeFont != null)
                caption.font = wakeFont;
            caption.text = text;
            caption.fontSize = fontSize;
            caption.characterSpacing = spacing;
            caption.alignment = TMPro.TextAlignmentOptions.Center;
            caption.color = color;
            caption.raycastTarget = false;
        }

        private static void CreateWakeRule(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            var rule = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            rule.transform.SetParent(parent, false);
            var rect = (RectTransform)rule.transform;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = rule.GetComponent<UnityEngine.UI.Image>();
            image.color = new Color(color.r, color.g, color.b, 0.45f);
            image.raycastTarget = false;
        }

        private void UpdateWakeScreen()
        {
            if (!wakingUp)
            {
                wakeIdleTime += Time.unscaledDeltaTime;
                wakePrompt.alpha = 0.8f + 0.2f * Mathf.Cos(wakeIdleTime * 1.5f);
                if (!Application.isFocused || Keyboard.current?.eKey.wasPressedThisFrame != true)
                    return;
                wakingUp = true;
                wakePrompt.alpha = 0f;
                StartWakeThought();
            }

            wakeElapsed += Time.unscaledDeltaTime;
            wakeAnimation?.Evaluate(wakeElapsed);
            wakeScreen.alpha = 1f - Mathf.SmoothStep(0f, 1f, wakeElapsed / WakeFadeDuration);
            float duration = wakeAnimation != null ? WakeUpAnimation.Duration : WakeFadeDuration;
            if (wakeElapsed < duration) return;

            if (wakeAnimation != null)
            {
                wakeAnimation.Complete();
                wakeAnimation = null;
                pitch = 0f;
                verticalSpeed = 0f;
            }

            Destroy(wakeScreen.gameObject);
            wakeScreen = null;
            SetGameplayInputBlocked(false);
        }

        private void OnEnable() => playerActions?.Enable();

        private void Start()
        {
            if (!gameplayInputBlocked && Application.isFocused)
                CaptureCursor();
            if (!showWakeScreen)
                StartWakeThought();
        }

        private void OnDisable()
        {
            playerActions?.Disable();
            ReleaseCursor();
        }

        private void OnDestroy()
        {
            if (wakeScreen != null)
                Destroy(wakeScreen.gameObject);
            thoughtHud?.Dispose();
            thoughtHud = null;
            staminaHud?.Dispose();
            staminaHud = null;
            if (ownsWakeFont && wakeFont != null)
                Destroy(wakeFont);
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
            thoughtHud?.Update(Time.unscaledDeltaTime);

            if (wakeScreen != null)
            {
                UpdateWakeScreen();
                return;
            }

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

            bool wantsSprint = allowSprint && HasGameplayFocus && movement.y > 0.1f && IsSprintHeld();
            sprinting = wantsSprint && !exhausted && stamina > 0f;
            UpdateStamina(Time.deltaTime);
            float speed = sprinting ? sprintSpeed : exhausted ? walkSpeed * exhaustedWalkMultiplier : walkSpeed;

            Vector3 planar = transform.right * movement.x + transform.forward * movement.y;
            if (controller.isGrounded && verticalSpeed < 0f)
                verticalSpeed = -2f;
            else
                verticalSpeed += Physics.gravity.y * Time.deltaTime;

            controller.Move((planar * speed + Vector3.up * verticalSpeed) * Time.deltaTime);

            float targetFov = baseFov + (sprinting ? sprintFovBoost : 0f);
            viewCamera.fieldOfView = Mathf.MoveTowards(viewCamera.fieldOfView, targetFov, 30f * Time.deltaTime);
        }

        /// <summary>Восстановить выносливость (0..1), например едой или сном.</summary>
        public void RestoreStamina(float amount)
        {
            stamina = Mathf.Clamp01(stamina + amount);
            if (exhausted && stamina >= exhaustedRecoverThreshold) exhausted = false;
            staminaHud?.Update(stamina, exhausted, 0f);
        }

        private bool IsSprintHeld() => sprintAction != null
            ? sprintAction.IsPressed()
            : Keyboard.current?.leftShiftKey.isPressed == true;

        private void UpdateStamina(float deltaTime)
        {
            if (!allowSprint) return;
            if (sprinting)
            {
                stamina -= deltaTime / staminaDuration;
                staminaRecoveryTimer = staminaRecoveryDelay;
                if (stamina <= 0f)
                {
                    stamina = 0f;
                    exhausted = true;
                    sprinting = false;
                    staminaRecoveryTimer = staminaRecoveryDelay * 1.5f;
                }
            }
            else if (staminaRecoveryTimer > 0f)
            {
                staminaRecoveryTimer -= deltaTime;
            }
            else
            {
                stamina = Mathf.Min(1f, stamina + deltaTime / staminaRecoveryTime);
                if (exhausted && stamina >= exhaustedRecoverThreshold)
                    exhausted = false;
            }

            staminaHud?.Update(stamina, exhausted, Time.unscaledDeltaTime);
        }

        private void RotateView()
        {
            float scale = lookAction.activeControl?.device is Pointer
                ? mouseSensitivity
                : stickLookSpeed * Time.deltaTime;
            // Чувствительность и инверсия — из настроек игрока (меню → Настройки).
            Vector2 delta = lookAction.ReadValue<Vector2>() * (scale * GameSettings.MouseSensitivity);
            if (GameSettings.InvertY) delta.y = -delta.y;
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
