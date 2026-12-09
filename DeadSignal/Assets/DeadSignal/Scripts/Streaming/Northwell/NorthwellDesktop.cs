using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    public sealed partial class NorthwellDesktop : MonoBehaviour
    {
        public enum App { Explorer, Broadcast, Orbit, Vault, Direct, Settings, Terminal }

        private enum Screen { Off, Boot, Lock, Unlocking, Desktop }
        private static readonly string[] AppNames =
            { "This PC", "Broadcast Studio", "Orbit", "GameVault", "Direct", "Settings", "Terminal" };
        private static readonly App[] Pinned = { App.Explorer, App.Orbit, App.Direct };
        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
        private const string DateFormat = "dddd, d MMMM";
        private const float Bar = 62;
        private const string Prefs = "DeadSignal.Northwell.";

        [SerializeField] private Canvas canvas;
        [SerializeField] private GraphicRaycaster raycaster;
        [SerializeField] private RectTransform root, boot, desktop, lockScreen, windowLayer, taskbar, launcher, outside, notices, modal;
        [SerializeField] private RectTransform bootMark, bootSlashA, bootSlashB, bootProgress;
        [SerializeField] private RawImage wallpaper, lockWallpaper;
        [SerializeField] private CanvasGroup bootGroup, bootText, lockGroup, lockDetails, launcherGroup, distortion;
        [SerializeField] private TMP_Text lockTime, lockDate, trayTime, trayNetwork, trayVolume, modalTitle, modalBody;
        [SerializeField] private TMP_InputField search;
        [SerializeField] private Button unlock, startMenu, outsideButton, lockButton, restartButton, shutdownButton;
        [SerializeField] private Button modalAccept, modalCancel, networkButton, volumeButton, clockButton;
        [SerializeField] private Button[] shortcuts, launchers, tasks, extraShortcuts;
        [SerializeField] private Image[] taskLights;

        private readonly Dictionary<App, NorthwellWindow> windows = new();
        private readonly List<Toast> toasts = new();
        private readonly List<RaycastResult> pointerHits = new();
        private PointerEventData pointer;
        private NorthwellComputer computer;
        private NorthwellLayout ui;
        private DonationAlertOverlay donationAlerts;
        private Screen screen;
        private NorthwellWindow active;
        private Action modalAction;
        private Texture2D storyWallpaper;
        private DateTime clockBase;
        private double clockAnchor;
        private float clockRate = 1;
        private bool customClock, frozen, online = true, networkFault, notifications = true, useLockWallpaper, focused;
        private float volume, bootElapsed, bootDuration, unlockTime, launcherTime, inputLoss, glitchTime;
        private long displayedMinute = -1;
        private bool launcherOpen, isInitialized;

        private NorthwellSkin Skin => ui.Skin;
        internal float Volume => volume;
        internal RectTransform QuestOverlay { get; private set; }

        internal void Initialize(NorthwellComputer owner, Camera renderCamera, bool useGameClock, string start)
        {
            computer = owner;
            ui = new NorthwellLayout(owner.Skin) { Clicked = () => owner.Sound(owner.Skin.click) };
            isInitialized = true;
            volume = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefs + "Volume", .6f));
            notifications = PlayerPrefs.GetInt(Prefs + "Notifications", 1) != 0;
            useLockWallpaper = PlayerPrefs.GetInt(Prefs + "Wallpaper", 0) != 0;
            online = PlayerPrefs.GetInt(Prefs + "Network", 1) != 0;
            if (useGameClock) SetStoryClock(start);
            BindShell();
            QuestOverlay = Fill(root, "QuestOverlay");
            donationAlerts = new DonationAlertOverlay(desktop, Skin.font,
                donation => $"{StreamDisplayName(donation.Donor)} — {DonationAlertOverlay.FormatAmount(donation.Amount)}",
                story => computer.Sound(GameplayAudio.Donation(story, Skin.donation), story ? .46f : .28f));
            RepaintWallpaper();
            SetPresentation(renderCamera, false);
            SetScreen(Screen.Off);
            canvas.enabled = false;
            computer.Session.DonationReceived += OnDonation;
            computer.Session.Changed += OnStreamChanged;
        }

        private void BindShell()
        {
            ArrangeDesktopShortcuts();
            ui.Bind(unlock, Unlock);
            ui.Bind(startMenu, () => SetLauncher(!launcherOpen));
            outsideButton.onClick.AddListener(() => SetLauncher(false));
            ui.Bind(lockButton, () => { SetLauncher(false); SetScreen(Screen.Lock); });
            ui.Bind(restartButton, () => ShowModal("Перезагрузить компьютер?", "Текущая трансляция продолжится.",
                computer.Restart, "Перезагрузить"));
            if (shutdownButton != null) shutdownButton.gameObject.SetActive(false);
            ui.Bind(modalAccept, () => { Action action = modalAction; CloseModal(); action?.Invoke(); });
            ui.Bind(modalCancel, CloseModal);
            ui.Bind(networkButton, () => OpenSettings(3));
            ui.Bind(volumeButton, () => OpenSettings(2));
            ui.Bind(clockButton, () => OpenSettings(6));
            search.onValueChanged.AddListener(FilterApps);
            search.onSubmit.AddListener(query =>
            {
                int match = Array.FindIndex(AppNames, name => name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                if (match >= 0 && !string.IsNullOrWhiteSpace(query)) OpenApp((App)match);
            });
            for (int i = 0; i < AppNames.Length; i++)
            {
                App app = (App)i;
                ui.Bind(shortcuts[i], () => OpenApp(app));
                ui.Bind(launchers[i], () => OpenApp(app));
                ui.Bind(tasks[i], () => OpenApp(app));
            }
            ui.Bind(extraShortcuts[0], () => OpenExplorer("/Streams"));
            ui.Bind(extraShortcuts[1], () => OpenExplorer("/Projects"));
            ui.Bind(extraShortcuts[2], () => OpenGame(0));
            ui.Bind(extraShortcuts[3], () => OpenGame(1));
            ui.Bind(extraShortcuts[4], () => OpenExplorer("/Recycle Bin"));
            RefreshTasks();
            RefreshStatus();
        }

        internal void SetPresentation(Camera display, bool useOverlay)
        {
            focused = useOverlay;
            canvas.renderMode = useOverlay ? RenderMode.ScreenSpaceOverlay : RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = useOverlay ? null : display;
            canvas.planeDistance = 1;
            raycaster.enabled = focused && inputLoss <= 0;
            if (!focused)
            {
                ClearSelection();
                SetLauncher(false);
                CloseModal();
            }
        }

        internal Rect OverlayCaptureArea(int width, int height)
        {
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, root.TransformPoint(root.rect.min));
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, root.TransformPoint(root.rect.max));
            return UnityEngine.Rect.MinMaxRect(Mathf.Clamp01(min.x / width), Mathf.Clamp01(min.y / height),
                Mathf.Clamp01(max.x / width), Mathf.Clamp01(max.y / height));
        }

        internal void Boot(float duration)
        {
            gameObject.SetActive(true);
            canvas.enabled = true;
            bootElapsed = 0;
            bootDuration = Mathf.Max(.2f, duration);
            SetLauncher(false);
            CloseModal();
            SetScreen(Screen.Boot);
            computer.Sound(Skin.startup);
            UpdateBoot();
        }

        internal bool IsBooting => screen == Screen.Boot;
        internal bool IsStaticLockScreen => screen == Screen.Lock && glitchTime <= 0f && distortion.alpha == 0f;
        internal Color LockButtonTint => unlock.targetGraphic.canvasRenderer.GetColor();
        internal float BootFraction => Mathf.Clamp01(bootElapsed / bootDuration);
        internal string DisplayTime => lockTime.text;
        internal string DisplayDate => lockDate.text;

        internal void PowerOff()
        {
            SetLauncher(false);
            CloseModal();
            donationAlerts.Clear();
            SetScreen(Screen.Off);
            canvas.enabled = false;
        }

        internal void Unlock()
        {
            if (screen != Screen.Lock || !focused || inputLoss > 0) return;
            unlockTime = 0;
            SetScreen(Screen.Unlocking);
            computer.Sound(Skin.unlock);
        }

        private void SetScreen(Screen next)
        {
            screen = next;
            boot.gameObject.SetActive(next == Screen.Boot);
            bool showLock = next is Screen.Lock or Screen.Unlocking;
            lockScreen.gameObject.SetActive(showLock);
            desktop.gameObject.SetActive(next is Screen.Desktop or Screen.Unlocking);
            lockGroup.alpha = 1;
            lockDetails.alpha = 1;
            ((RectTransform)lockDetails.transform).anchoredPosition = Vector2.zero;
            if (showLock) lockScreen.SetAsLastSibling();
            QuestOverlay.SetAsLastSibling();
            Hit(lockGroup, next == Screen.Lock);
            UpdatePreview();
            ClearSelection();
            UpdateClock();
            if (next == Screen.Desktop) ScheduleOpeningChats();
        }

        internal void Advance(float dt)
        {
            if (!isInitialized) return;
            if (screen == Screen.Boot)
            {
                bootElapsed += dt;
                UpdateBoot();
                if (bootElapsed >= bootDuration + .25f) SetScreen(Screen.Lock);
            }
            else if (screen == Screen.Unlocking)
            {
                unlockTime += dt;
                float t = Mathf.SmoothStep(0, 1, unlockTime / .38f);
                lockGroup.alpha = 1 - t;
                lockDetails.alpha = 1 - Mathf.Clamp01(t * 1.5f);
                ((RectTransform)lockDetails.transform).anchoredPosition = Vector2.up * 38 * t;
                if (unlockTime >= .38f) SetScreen(Screen.Desktop);
            }
            launcherTime = Mathf.MoveTowards(launcherTime, launcherOpen ? 1 : 0, dt / .16f);
            if (launcher.gameObject.activeSelf)
            {
                launcherGroup.alpha = Mathf.SmoothStep(0, 1, launcherTime);
                launcher.anchoredPosition = new Vector2(12, 72 - 11 * (1 - launcherGroup.alpha));
                if (launcherTime == 0 && !launcherOpen) launcher.gameObject.SetActive(false);
            }

            foreach (var window in windows.Values) window.Advance(dt);
            AdvanceToasts(dt);
            AdvanceApps(dt);
            HandleChoiceKeys();
            if (screen == Screen.Desktop) donationAlerts.Advance(dt);
            if (inputLoss > 0)
            {
                inputLoss -= dt;
                if (inputLoss <= 0) raycaster.enabled = focused;
            }
            if (glitchTime > 0)
            {
                glitchTime -= dt;
                distortion.alpha = glitchTime > 0 ? .15f + .12f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 73)) : 0;
            }
            if (screen != Screen.Off) UpdateClock();
        }

        internal void FocusUnderPointer()
        {
            var mouse = Mouse.current;
            var events = EventSystem.current;
            if (screen != Screen.Desktop || !focused || inputLoss > 0 || mouse == null || events == null ||
                !mouse.leftButton.wasPressedThisFrame) return;
            pointer ??= new PointerEventData(events);
            pointer.Reset();
            pointer.position = mouse.position.ReadValue();
            events.RaycastAll(pointer, pointerHits);
            if (pointerHits.Count > 0)
            {
                var window = pointerHits[0].gameObject.GetComponentInParent<NorthwellWindow>();
                if (window != null) FocusWindow(window);
            }
            pointerHits.Clear();
        }

        private void UpdateBoot()
        {
            float t = Mathf.Clamp01(bootElapsed / bootDuration);
            float mark = Mathf.SmoothStep(0, 1, t / .22f);
            boot.GetComponent<Image>().color = Color.Lerp(Color.black, Skin.deep, mark);
            bootMark.GetComponent<CanvasGroup>().alpha = mark;
            bootSlashA.anchoredPosition = new Vector2(5 - 30 * (1 - mark), -3);
            bootSlashB.anchoredPosition = new Vector2(47 + 28 * (1 - mark), -3);
            bootText.alpha = Mathf.SmoothStep(0, 1, (t - .12f) / .20f);
            bootProgress.localScale = new Vector3(Mathf.SmoothStep(0, 1, (t - .16f) / .84f), 1, 1);
            bootGroup.alpha = 1 - Mathf.Clamp01((bootElapsed - bootDuration) / .25f);
            if (bootElapsed >= bootDuration && !lockScreen.gameObject.activeSelf)
            {
                lockScreen.SetSiblingIndex(boot.GetSiblingIndex());
                lockScreen.gameObject.SetActive(true);
                Hit(lockGroup, false);
            }
            boot.SetSiblingIndex(root.childCount - 2);
        }

        internal bool HandleEscape()
        {
            if (modal.gameObject.activeSelf) { CloseModal(); return true; }
            if (launcherOpen) { SetLauncher(false); return true; }
            return false;
        }

        private void SetLauncher(bool visible)
        {
            if (visible && screen != Screen.Desktop) return;
            launcherOpen = visible;
            outside.gameObject.SetActive(visible);
            Hit(launcherGroup, visible);
            if (visible)
            {
                launcher.gameObject.SetActive(true);
                search.SetTextWithoutNotify("");
                FilterApps("");
                search.ActivateInputField();
            }
            else
            {
                search.DeactivateInputField();
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == search.gameObject)
                    ClearSelection();
            }
        }

        private void FilterApps(string query)
        {
            for (int i = 0; i < launchers.Length; i++)
                launchers[i].gameObject.SetActive(AppNames[i].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void ShowModal(string title, string body, Action accept, string acceptText)
        {
            SetLauncher(false);
            modalTitle.text = title;
            modalBody.text = body;
            modalAccept.GetComponentInChildren<TMP_Text>().text = acceptText;
            modalAction = accept;
            modal.gameObject.SetActive(true);
            modal.SetAsLastSibling();
            modalCancel.Select();
        }

        private void CloseModal()
        {
            if (!modal.gameObject.activeSelf) return;
            modalAction = null;
            modal.gameObject.SetActive(false);
            ClearSelection();
        }

        internal void OpenByName(string name)
        {
            if (Enum.TryParse(name, true, out App app) && Enum.IsDefined(typeof(App), app)) OpenApp(app);
            else
            {
                int index = Array.FindIndex(AppNames, value => string.Equals(value, name?.Trim(), StringComparison.OrdinalIgnoreCase));
                if (index >= 0) OpenApp((App)index);
            }
        }

        private void OpenApp(App app)
        {
            SetLauncher(false);
            if (!windows.TryGetValue(app, out var window))
            {
                window = Skin.windowPrefab != null
                    ? Instantiate(Skin.windowPrefab, windowLayer)
                    : NorthwellWindow.CreateTemplate(Skin);
                window.transform.SetParent(windowLayer, false);
                window.name = AppNames[(int)app];
                Vector2 position = new(304 + ((int)app % 4) * 55, -104 - ((int)app % 3) * 35);
                window.Configure(windowLayer, position, AppNames[(int)app], FocusWindow, () =>
                {
                    computer.Sound(Skin.close);
                    if (active == window)
                        FocusWindow(windows.Values.Where(item => item.Running && !item.Minimized)
                            .OrderBy(item => item.transform.GetSiblingIndex()).LastOrDefault());
                    RefreshTasks();
                    UpdatePreview();
                }, () => TaskPosition(app));
                windows.Add(app, window);
                if (app == App.Direct) StyleDirectWindow(window);
                BuildApp(app, window.client);
            }

            if (!window.Running || window.Minimized) computer.Sound(Skin.open);
            window.Show(TaskPosition(app));
            RefreshTasks();
            UpdatePreview();
        }

        private void FocusWindow(NorthwellWindow window)
        {
            if (active == window) return;
            windows.TryGetValue(App.Direct, out NorthwellWindow direct);
            if (active != null) active.titleTint.color = active == direct ? DirectColor.Header : Skin.graphite;
            active = window;
            if (window != null)
            {
                window.transform.SetAsLastSibling();
                window.titleTint.color = window == direct ? DirectColor.Header : Skin.surface;
                if (window == direct) MarkRead();
            }
            RefreshTasks();
        }

        private Vector2 TaskPosition(App app) => new(82 + TaskRank(app) * 65, -1029);

        private int TaskRank(App app)
        {
            int rank = Array.IndexOf(Pinned, app);
            if (rank != -1) return rank;
            rank = Pinned.Length;
            for (int i = 0; i < (int)app; i++)
                if (Array.IndexOf(Pinned, (App)i) == -1 && windows.TryGetValue((App)i, out var window) && window.Running) rank++;
            return rank;
        }

        private void RefreshTasks()
        {
            for (int i = 0; i < tasks.Length; i++)
            {
                bool running = windows.TryGetValue((App)i, out var window) && window.Running;
                tasks[i].gameObject.SetActive(running || Array.IndexOf(Pinned, (App)i) >= 0);
                ((RectTransform)tasks[i].transform).anchoredPosition = new Vector2(82 + TaskRank((App)i) * 65, -5);
                taskLights[i].color = !running ? Color.clear : window == active ? Skin.accent : Skin.muted;
            }
        }

        private DateTime Clock
        {
            get
            {
                if (!customClock) return DateTime.Now;
                double seconds = frozen ? 0 : (Time.unscaledTimeAsDouble - clockAnchor) * clockRate;
                double limit = Math.Abs(seconds) < 3153600000d ? seconds : 0;
                DateTime basis = clockBase;
                if (basis.Year < 101 || basis.Year > 9899) return basis;
                return basis.AddSeconds(limit);
            }
        }

        private void UpdateClock()
        {
            DateTime now = Clock;
            long minute = now.Ticks / TimeSpan.TicksPerMinute;
            if (minute == displayedMinute) return;
            displayedMinute = minute;
            trayTime.text = lockTime.text = now.ToString("HH:mm", CultureInfo.InvariantCulture);
            lockDate.text = now.ToString(DateFormat, Russian);
            UpdateSettingsClock();
        }

        internal void SetStoryClock(string value)
        {
            if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var time))
            {
                customClock = true;
                clockBase = time;
                clockAnchor = Time.unscaledTimeAsDouble;
                UpdateClock();
            }
        }

        internal void FreezeClock(bool freeze)
        {
            clockBase = Clock;
            customClock = true;
            frozen = freeze;
            clockAnchor = Time.unscaledTimeAsDouble;
        }

        internal void ShiftClock(float minutes)
        {
            if (float.IsNaN(minutes)) return;
            SetStoryClock(Clock.AddMinutes(Mathf.Clamp(minutes, -1440, 1440)).ToString("s"));
        }

        internal void SetClockRate(float rate)
        {
            FreezeClock(false);
            clockRate = Mathf.Clamp(rate, -120, 120);
        }

        internal void SetStoryWallpaper(Texture2D texture) { storyWallpaper = texture; RepaintWallpaper(); }
        internal void HideShortcut(string name)
        {
            int index = Array.FindIndex(AppNames, value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
            if (index >= 0) shortcuts[index].gameObject.SetActive(false);
        }

        private void RepaintWallpaper()
        {
            Cover(lockWallpaper, Skin.lockWallpaper);
            Cover(wallpaper, storyWallpaper != null ? storyWallpaper : useLockWallpaper ? Skin.lockWallpaper : Skin.desktopWallpaper);
        }

        internal void SetConnectionFault(bool offline)
        {
            networkFault = offline;
            RefreshStatus();
            if (orbitAddress != null) RenderOrbit();
            if (offline) Notify("Сеть", "Подключение к сети потеряно.", App.Settings, 6, 2);
            OnStreamChanged();
        }

        private void RefreshStatus()
        {
            trayNetwork.text = online && !networkFault ? "В сети" : "Нет сети";
            trayNetwork.color = online && !networkFault ? Skin.text : Skin.accent;
            trayVolume.text = $"{Mathf.RoundToInt(volume * 100)}%";
        }

        internal void InputLoss(float duration)
        {
            inputLoss = Mathf.Max(0, duration);
            raycaster.enabled = focused && inputLoss <= 0;
            ClearSelection();
        }

        internal void Distort(float duration) => glitchTime = Mathf.Max(0, duration);
        private static void ClearSelection() => EventSystem.current?.SetSelectedGameObject(null);

        private void OnDestroy()
        {
            if (directCorners != null)
            {
                Destroy(directCorners.texture);
                Destroy(directCorners);
            }
            if (!isInitialized || computer == null) return;
            computer.Session.DonationReceived -= OnDonation;
            computer.Session.Changed -= OnStreamChanged;
        }
    }
}
