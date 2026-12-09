using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace DeadSignal.Streaming
{
    [DisallowMultipleComponent]
    public sealed class NorthwellComputer : MonoBehaviour
    {
        [SerializeField] private NorthwellSkin skin;
        [SerializeField] private NorthwellDesktop desktopPrefab;
        [SerializeField] private ToggleObjectInteractable power;
        [SerializeField] private StreamingComputer existingComputer;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Renderer monitor, portraitMonitor;
        [SerializeField] private Transform monitorView;
        [SerializeField, Min(.15f)] private float cameraSeconds = .58f;
        [SerializeField, Min(.2f)] private float bootSeconds = 3.5f;
        [SerializeField] private bool useGameClock;
        [SerializeField] private string gameClockStart = "2026-03-18 14:27";
        [SerializeField] private NorthwellContent content;

        private enum Mode { Room, Entering, Desktop, Leaving }
        private Mode mode;
        private NorthwellDesktop desktop;
        private FirstPersonController player;
        private QuestHud questHud;
        private Camera displayCamera;
        private RenderTexture displayTexture, screenFeed, frameCapture;
        private Camera portraitCamera;
        private RenderTexture portraitTexture;
        private NorthwellPortraitDisplay portrait;
        private Coroutine screenCapture;
        private Material originalMonitorMaterial, originalPortraitMaterial, monitorOutput, portraitOutput;
        private Vector3 originalPosition, fromPosition, toPosition;
        private Quaternion originalRotation, fromRotation, toRotation;
        private float transition;
        private int entryFrame;
        private bool powered;
        private bool hasCachedLockScreen, refreshPortrait;
        private string cachedLockTime, cachedLockDate;
        private Color cachedLockButtonTint;
        private AudioSource speaker;
        internal StreamSession Session => existingComputer.Session;
        internal NorthwellSkin Skin => skin;
        internal NorthwellContent Content => content;
        internal bool HasFocus => mode == Mode.Desktop;
        public bool IsInteracting => mode != Mode.Room;
        // Для задач в комнате.
        internal bool Powered => powered;
        internal int AnsweredChats => desktop != null ? desktop.AnsweredChats : 0;
        internal bool AuctionDecided => desktop != null && desktop.AuctionDecided;

        private void Awake()
        {
            if (existingComputer != null) Session.UseManualAuction();
        }

        private void OnEnable()
        {
            if (power != null) power.PowerChanged += ApplyPower;
        }

        public void Enter(FirstPersonController operatorPlayer)
        {
            if (IsInteracting || operatorPlayer == null || power == null || !power.IsPowered ||
                playerCamera == null || monitorView == null || skin == null || existingComputer == null) return;
            EnsureDisplay();
            if (!powered) PowerOn();
            player = operatorPlayer;
            questHud = QuestBootstrap.EnsureRoomQuests(player);
            originalPosition = playerCamera.transform.localPosition;
            originalRotation = playerCamera.transform.localRotation;
            player.SetComputerInputMode(true);
            entryFrame = Time.frameCount;
            Cursor.visible = false;
            MoveCamera(Mode.Entering, monitorView.position, monitorView.rotation);
        }

        public void Exit()
        {
            if (mode == Mode.Room || mode == Mode.Leaving) return;
            if (questHud != null) questHud.SetComputerOverlay(null);
            desktop?.SetPresentation(displayCamera, false);
            if (playerCamera != null)
            {
                Transform parent = playerCamera.transform.parent;
                MoveCamera(Mode.Leaving, parent == null ? originalPosition : parent.TransformPoint(originalPosition),
                    parent == null ? originalRotation : parent.rotation * originalRotation);
            }
            else RestorePlayer();
            Cursor.visible = false;
        }

        private void MoveCamera(Mode next, Vector3 position, Quaternion rotation)
        {
            mode = next;
            transition = 0;
            fromPosition = playerCamera.transform.position;
            fromRotation = playerCamera.transform.rotation;
            toPosition = position;
            toRotation = rotation;
        }

        private void Update()
        {
            if (power == null || skin == null || existingComputer == null) return;
            ApplyPower(power.IsPowered);
            float dt = Time.unscaledDeltaTime;
            if (mode == Mode.Entering || mode == Mode.Leaving)
            {
                transition += dt / Mathf.Max(.15f, cameraSeconds);
                float easing = Mathf.SmoothStep(0, 1, transition);
                playerCamera.transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, toPosition, easing),
                    Quaternion.Slerp(fromRotation, toRotation, easing));
                if (transition >= 1)
                {
                    if (mode == Mode.Leaving) RestorePlayer();
                    else
                    {
                        mode = Mode.Desktop;
                        entryFrame = Time.frameCount;
                        desktop.SetPresentation(displayCamera, true);
                        if (questHud != null) questHud.SetComputerOverlay(desktop.QuestOverlay);
                        Cursor.visible = true;
                    }
                }
            }

            desktop?.Advance(dt);
        }

        private void LateUpdate()
        {
            UpdateMonitorCameras();
            if (!IsInteracting || Time.frameCount == entryFrame) return;
            desktop.FocusUnderPointer();
            var keyboard = Keyboard.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                if (mode == Mode.Desktop && desktop.HandleEscape()) return;
                Exit();
            }
            else if (HasFocus && (keyboard?.anyKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonSouth.wasPressedThisFrame == true))
                desktop.Unlock();
        }

        private void UpdateMonitorCameras()
        {
            if (!OnDemandRendering.willCurrentFrameRender) return;
            if (powered && portraitCamera != null)
            {
                portraitCamera.enabled = portrait.Refresh(desktop) || refreshPortrait || !portraitTexture.IsCreated();
                refreshPortrait = false;
            }
            if (displayCamera == null) return;

            bool showMonitor = powered && !HasFocus;
            bool stableLock = showMonitor && desktop.IsStaticLockScreen;
            string time = stableLock ? desktop.DisplayTime : null;
            string date = stableLock ? desktop.DisplayDate : null;
            Color buttonTint = stableLock ? desktop.LockButtonTint : default;
            displayCamera.enabled = showMonitor && (!stableLock || !hasCachedLockScreen ||
                cachedLockTime != time || cachedLockDate != date || !cachedLockButtonTint.Equals(buttonTint) || !displayTexture.IsCreated());
            hasCachedLockScreen = stableLock;
            cachedLockTime = time;
            cachedLockDate = date;
            cachedLockButtonTint = buttonTint;
        }

        private void EnsureDisplay()
        {
            if (desktop != null) return;
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0;
            displayTexture = new RenderTexture(1920, 1080, 16, RenderTextureFormat.ARGB32) { name = "Northwell Main Display" };
            displayCamera = CreateDisplayCamera("Northwell Monitor Camera", displayTexture);
            var displayShader = Resources.Load<Shader>("Computer/MonitorDisplay");
            if (displayShader != null)
            {
                monitorOutput = BindDisplay(monitor, displayShader, displayTexture, 16f / 9, out originalMonitorMaterial);
                if (portraitMonitor != null)
                {
                    portraitTexture = new RenderTexture(540, 960, 16, RenderTextureFormat.ARGB32) { name = "Northwell Portrait Display" };
                    portraitCamera = CreateDisplayCamera("Northwell Portrait Camera", portraitTexture);
                    portrait = new NorthwellPortraitDisplay(transform, portraitCamera, skin);
                    portraitOutput = BindDisplay(portraitMonitor, displayShader, portraitTexture, 9f / 16, out originalPortraitMaterial);
                }
            }
            desktop = desktopPrefab != null ? Instantiate(desktopPrefab, transform) : NorthwellDesktop.CreateTemplate(skin, transform);
            desktop.Initialize(this, displayCamera, useGameClock, gameClockStart);
        }

        private Camera CreateDisplayCamera(string name, RenderTexture texture)
        {
            var cameraObject = new GameObject(name, typeof(Camera));
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.position = new Vector3(texture.width, -4000, 0);
            var camera = cameraObject.GetComponent<Camera>();
            camera.targetTexture = texture;
            camera.orthographic = true;
            camera.orthographicSize = 5.4f;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 5;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.depth = -10;
            camera.enabled = false;
            return camera;
        }

        private static Material BindDisplay(Renderer panel, Shader shader, RenderTexture texture, float aspect, out Material original)
        {
            original = null;
            if (panel == null) return null;
            original = panel.sharedMaterial;
            var material = new Material(shader) { name = "Northwell Monitor Output" };
            material.SetTexture("_DisplayTexture", texture);
            material.SetFloat("_PanelAspect", aspect);
            panel.sharedMaterial = material;
            return material;
        }

        private void PowerOn()
        {
            EnsureDisplay();
            powered = true;
            hasCachedLockScreen = false;
            ClearDisplay(displayTexture);
            ClearDisplay(portraitTexture);
            desktop.Boot(bootSeconds);
            portrait?.Refresh(desktop);
            if (portraitCamera != null) portraitCamera.enabled = true;
            displayCamera.enabled = !HasFocus;
        }

        private void ApplyPower(bool on)
        {
            if (on == powered || skin == null || existingComputer == null) return;
            if (on) { PowerOn(); return; }
            Sound(skin.shutdown);
            powered = false;
            if (portraitCamera != null) portraitCamera.enabled = false;
            StopScreenCapture();
            if (Session.IsLive) Session.StopStream();
            desktop?.PowerOff();
            Exit();
        }

        private static void ClearDisplay(RenderTexture output)
        {
            if (output == null) return;
            var previous = RenderTexture.active;
            RenderTexture.active = output;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = previous;
        }

        internal void Restart() => PowerOn();

        internal RenderTexture CaptureScreen(bool enabled)
        {
            if (!enabled || !powered)
            {
                StopScreenCapture();
                return null;
            }
            if (screenFeed == null)
                screenFeed = new RenderTexture(640, 360, 0, RenderTextureFormat.ARGB32) { name = "Northwell Screen Feed" };
            screenCapture ??= StartCoroutine(CaptureScreenFrames());
            return screenFeed;
        }

        private IEnumerator CaptureScreenFrames()
        {
            var endOfFrame = new WaitForEndOfFrame();
            float nextCapture = 0;
            while (true)
            {
                yield return endOfFrame;
                if (Time.unscaledTime < nextCapture) continue;
                nextCapture = Time.unscaledTime + 1f / 15;
                var previousTarget = RenderTexture.active;
                if (!HasFocus)
                {
                    Graphics.Blit(displayTexture, screenFeed);
                    RenderTexture.active = previousTarget;
                    continue;
                }

                int width = Screen.width, height = Screen.height;
                if (frameCapture == null || frameCapture.width != width || frameCapture.height != height)
                {
                    if (frameCapture != null) Destroy(frameCapture);
                    frameCapture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = "Northwell Overlay Frame" };
                    frameCapture.Create();
                }
                ScreenCapture.CaptureScreenshotIntoRenderTexture(frameCapture);
                Rect area = desktop.OverlayCaptureArea(width, height);
                bool flipY = SystemInfo.graphicsUVStartsAtTop;
                Vector2 scale = new(area.width, flipY ? -area.height : area.height);
                Vector2 offset = new(area.xMin, flipY ? 1f - area.yMin : area.yMin);
                Graphics.Blit(frameCapture, screenFeed, scale, offset);
                RenderTexture.active = previousTarget;
            }
        }

        private void StopScreenCapture()
        {
            if (screenCapture != null) StopCoroutine(screenCapture);
            screenCapture = null;
            if (frameCapture != null) Destroy(frameCapture);
            frameCapture = null;
        }

        internal void Sound(AudioClip clip, float gain = 1)
        {
            if (clip != null && speaker != null && powered)
                speaker.PlayOneShot(clip, gain * desktop.Volume);
        }

        private void RestorePlayer()
        {
            if (questHud != null) questHud.SetComputerOverlay(null);
            questHud = null;
            if (playerCamera != null && mode != Mode.Room)
                playerCamera.transform.SetLocalPositionAndRotation(originalPosition, originalRotation);
            if (player != null) player.SetComputerInputMode(false);
            if (player != null && !Application.isFocused) Cursor.visible = true;
            player = null;
            mode = Mode.Room;
        }

        private void OnDisable()
        {
            if (power != null) power.PowerChanged -= ApplyPower;
            RestorePlayer();
            if (displayCamera != null) displayCamera.enabled = false;
            if (portraitCamera != null) portraitCamera.enabled = false;
            StopScreenCapture();
            if (desktop != null) desktop.gameObject.SetActive(false);
            powered = false;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) return;
            hasCachedLockScreen = false;
            refreshPortrait = true;
        }

        private void OnDestroy()
        {
            if (monitorOutput != null)
            {
                if (monitor != null && monitor.sharedMaterial == monitorOutput) monitor.sharedMaterial = originalMonitorMaterial;
                Destroy(monitorOutput);
            }
            if (portraitOutput != null)
            {
                if (portraitMonitor != null && portraitMonitor.sharedMaterial == portraitOutput) portraitMonitor.sharedMaterial = originalPortraitMaterial;
                Destroy(portraitOutput);
            }
            if (screenFeed != null) Destroy(screenFeed);
            if (displayTexture != null) Destroy(displayTexture);
            if (portraitTexture != null) Destroy(portraitTexture);
        }

        public void TriggerAnonymousDonation()
        {
            if (existingComputer != null) Session.TriggerAnonymousDonation();
        }

        public void ReceiveAnonymousMessage(string message) => WithDesktop()?.Deliver("Anonymous", message);
        public void OpenStoryApplication(string application) => WithDesktop()?.OpenByName(application);
        public void SetStoryWallpaper(Texture2D wallpaper) => WithDesktop()?.SetStoryWallpaper(wallpaper);
        public void SetStoryClock(string time) => WithDesktop()?.SetStoryClock(time);
        public void FreezeClock(bool frozen) => WithDesktop()?.FreezeClock(frozen);
        public void ShiftClockMinutes(float minutes) => WithDesktop()?.ShiftClock(minutes);
        public void SetClockRate(float rate) => WithDesktop()?.SetClockRate(rate);
        public void SetConnectionFault(bool offline) => WithDesktop()?.SetConnectionFault(offline);
        public void SetTemporaryInputLoss(float seconds) => WithDesktop()?.InputLoss(seconds);
        public void DistortScreen(float seconds) => WithDesktop()?.Distort(seconds);
        public void CorruptFile(string path) => WithDesktop()?.CorruptFile(path);
        public void AddVirtualFile(string pathAndBody)
        {
            if (string.IsNullOrWhiteSpace(pathAndBody)) return;
            int delimiter = pathAndBody.IndexOf('|');
            if (delimiter < 0) WithDesktop()?.AddVirtualFile(pathAndBody, "");
            else WithDesktop()?.AddVirtualFile(pathAndBody.Substring(0, delimiter), pathAndBody.Substring(delimiter + 1));
        }
        public void SetShortcutHidden(string application) => WithDesktop()?.HideShortcut(application);
        public void ShowStoryNotification(string message) => WithDesktop()?.Notify("Northwell OS", message);
        public void AppendTerminalOutput(string text) => WithDesktop()?.AppendTerminal(text);

        private NorthwellDesktop WithDesktop()
        {
            if (skin == null || existingComputer == null) return null;
            EnsureDisplay();
            return desktop;
        }
    }
}
