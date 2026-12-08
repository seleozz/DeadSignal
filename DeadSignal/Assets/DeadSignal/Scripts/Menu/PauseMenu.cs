using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// Пауза в игре (Esc / Start): продолжить, настройки, управление, выход в меню и из игры.
    /// Вешается сама на каждую игровую сцену (комната, дорога, лес) — пересобирать сцены не нужно.
    /// Не мешает другим окнам: пока открыт инвентарь, компьютер, карта или идёт переход между сценами,
    /// Esc обрабатывают они, а пауза не открывается.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class PauseMenu : MonoBehaviour
    {
        public static bool IsPaused { get; private set; }

        private FirstPersonController player;
        private PlayerHealth health;
        private CarController car;

        private Canvas canvas;
        private CanvasGroup group, headerGroup;
        private RawImage grain;
        private TextMeshProUGUI location, liveLine, description;
        private MenuStack stack;
        private MenuPage rootPage;

        private bool open, leaving, pendingResume, carWasLocked;
        private float visible, previousTimeScale = 1f, headerTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => IsPaused = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            if (FindAnyObjectByType<MainMenu>() != null || FindAnyObjectByType<PauseMenu>() != null) return;
            if (FindAnyObjectByType<FirstPersonController>() == null && FindAnyObjectByType<CarController>() == null) return;
            var go = new GameObject("Pause Menu");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<PauseMenu>();
        }

        private void Awake()
        {
            player = FindAnyObjectByType<FirstPersonController>();
            if (player != null) health = player.GetComponent<PlayerHealth>();
            car = FindAnyObjectByType<CarController>();
            BuildUi();
        }

        private void OnDestroy()
        {
            if (!open) return;
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            AudioListener.pause = false;
            IsPaused = false;
        }

        private void OnApplicationFocus(bool focused)
        {
            // В билде свернул игру — она встаёт на паузу. В редакторе не мешаем кликать по окнам.
            if (!focused && !open && !Application.isEditor && CanPause(ignoreFocus: true)) Open();
        }

        // ───────────────────────────── Логика ─────────────────────────────

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (!open)
            {
                if (PausePressed() && CanPause(ignoreFocus: false)) Open();
                Animate(dt);
                return;
            }

            if (!leaving && !stack.ConfirmOpen && Gamepad.current?.startButton.wasPressedThisFrame == true)
            {
                Resume();
                Animate(dt);
                return;
            }

            stack.Update(dt, !leaving);
            if (!leaving && Cursor.lockState != CursorLockMode.None)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }

            headerTimer -= dt;
            if (headerTimer <= 0f)
            {
                headerTimer = 0.5f;
                RefreshHeader();
            }
            headerGroup.alpha = Mathf.MoveTowards(headerGroup.alpha, stack.Current == rootPage ? 1f : 0f, dt * 5f);
            string text = stack.Description ?? string.Empty;
            if (description.text != text) description.text = text;
            Animate(dt);
        }

        private void LateUpdate()
        {
            // Управление возвращаем после Update остальных скриптов: иначе тот же Esc
            // FirstPersonController воспримет как «отпустить курсор».
            if (!pendingResume) return;
            pendingResume = false;
            if (player != null && (health == null || !health.IsDead)) player.SetGameplayInputBlocked(false);
            if (car != null)
            {
                car.InputLocked = carWasLocked;
                if (player == null)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        private static bool PausePressed() =>
            Keyboard.current?.escapeKey.wasPressedThisFrame == true || Gamepad.current?.startButton.wasPressedThisFrame == true;

        private bool CanPause(bool ignoreFocus)
        {
            if (GameFlow.IsLeaving || pendingResume) return false;
            if (FindAnyObjectByType<SceneFader>() != null || FindAnyObjectByType<ForestTripTransition>() != null) return false;
            if (health != null && health.IsDead) return false;
            if (!ignoreFocus && !Application.isFocused) return false;
            // Инвентарь, компьютер, карта, экран пробуждения блокируют управление — Esc сейчас их.
            if (player != null && player.IsInputBlocked) return false;
            return player != null || car != null;
        }

        private void Open()
        {
            open = true;
            IsPaused = true;
            leaving = false;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (player != null) player.SetGameplayInputBlocked(true);
            if (car != null)
            {
                carWasLocked = car.InputLocked;
                car.InputLocked = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            canvas.enabled = true;
            RefreshHeader();
            headerGroup.alpha = 1f;
            stack.SetRoot(rootPage);
            MenuAudio.Play(MenuAudio.Pause, 0.7f);
        }

        private void Resume()
        {
            if (!open || leaving) return;
            open = false;
            IsPaused = false;
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            AudioListener.pause = false;
            GameSettings.Save();
            pendingResume = true;
            MenuAudio.Play(MenuAudio.Back, 0.6f);
        }

        private void ToMainMenu()
        {
            leaving = true;
            GameSettings.Save();
            GameFlow.ToMainMenu();
        }

        private void Animate(float dt)
        {
            visible = Mathf.MoveTowards(visible, open ? 1f : 0f, dt * (open ? 6f : 8f));
            group.alpha = MenuKit.Ease(visible);
            if (!open && visible <= 0f && canvas.enabled) canvas.enabled = false;
            if (visible > 0f) grain.uvRect = new Rect(Random.value, Random.value, 7.5f, 4.2f);
        }

        private void RefreshHeader()
        {
            string scene = SceneManager.GetActiveScene().name;
            string place = GameFlow.LocationTitle(scene).ToUpperInvariant();
            if (scene == GameFlow.ForestScene) place += "  ·  ДЕНЬ " + GameClock.Day;
            location.text = place;

            bool streaming = FindAnyObjectByType<StreamOverlay>() != null;
            liveLine.text = streaming
                ? $"<color=#E0383A>●</color> LIVE  {StreamState.LiveTimeText}  ·  {StreamState.ViewersText} зрителей  ·  <color=#8A9094>эфир идёт, чат ждёт</color>"
                : "<color=#8A9094>● ОФЛАЙН  ·  до эфира ещё есть время</color>";
        }

        // ───────────────────────────── UI ─────────────────────────────

        private void BuildUi()
        {
            canvas = UiKit.Canvas("Pause Menu UI", short.MaxValue - 5, transform);
            var root = (RectTransform)canvas.transform;
            group = canvas.GetComponent<CanvasGroup>();
            group.alpha = 0f;

            UiKit.Image(root, "Dim", new Color(0.01f, 0.012f, 0.016f, 0.62f), stretch: true);
            Image vignette = UiKit.Image(root, "Vignette", new Color(0f, 0f, 0f, 0.85f), stretch: true);
            vignette.sprite = UiKit.RadialVignette;
            Image shade = UiKit.Image(root, "Left Shade", new Color(0f, 0f, 0f, 0.78f));
            shade.sprite = MenuKit.FadeRight;
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = new Vector2(0f, 1f);
            shade.rectTransform.pivot = new Vector2(0f, 0.5f);
            shade.rectTransform.anchoredPosition = Vector2.zero;
            shade.rectTransform.sizeDelta = new Vector2(1200f, 0f);

            RectTransform ui = MenuKit.Fill(root, "UI");

            // Шапка: где мы и что с эфиром.
            RectTransform header = MenuKit.Node(ui, "Header", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -150f), new Vector2(1100f, 260f));
            headerGroup = header.gameObject.AddComponent<CanvasGroup>();
            location = MenuKit.Text(header, "Location", string.Empty, 19f, MenuKit.Muted, TextAlignmentOptions.Left, mono: true, spacing: 5f);
            MenuKit.Place(location.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, 0f), new Vector2(1000f, 28f));
            TextMeshProUGUI heading = MenuKit.Text(header, "Heading", "ПАУЗА", 104f, MenuKit.Ivory, TextAlignmentOptions.Left, spacing: 26f);
            MenuKit.Place(heading.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -30f), new Vector2(1000f, 130f));
            Image rule = UiKit.Image(header, "Rule", MenuKit.Line);
            MenuKit.Place(rule.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -170f), new Vector2(560f, 1f));
            Image mark = UiKit.Image(header, "Mark", MenuKit.Red);
            MenuKit.Place(mark.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -169.5f), new Vector2(64f, 2f));
            liveLine = MenuKit.Text(header, "Live", string.Empty, 19f, MenuKit.Ivory, TextAlignmentOptions.Left, mono: true, spacing: 2f);
            MenuKit.Place(liveLine.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -186f), new Vector2(1100f, 30f));

            stack = new MenuStack(root);
            stack.RootBack = Resume;
            rootPage = stack.Add(new MenuPage(ui, "Pause", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -440f), new Vector2(660f, 360f)));
            MenuPage settings = MenuScreens.Settings(stack, ui, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -120f));
            MenuPage controls = MenuScreens.Controls(stack, ui, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -120f));

            MenuList list = rootPage.List;
            list.Add(new MenuButton(rootPage.Root, "ПРОДОЛЖИТЬ", Resume, 62f, 38f)).Description = "Вернуться в игру.";
            list.Add(new MenuButton(rootPage.Root, "НАСТРОЙКИ", () => stack.Push(settings), 62f, 38f)).Description = "Звук, мышь, яркость и экран.";
            list.Add(new MenuButton(rootPage.Root, "УПРАВЛЕНИЕ", () => stack.Push(controls), 62f, 38f)).Description = "Напомнить, какие кнопки за что отвечают.";
            list.Add(new MenuButton(rootPage.Root, "ГЛАВНОЕ МЕНЮ", () => stack.Confirm("ВЫЙТИ В ГЛАВНОЕ МЕНЮ?",
                "Прогресс этой локации не сохранится — продолжить можно будет с её начала.", "ВЫЙТИ", "ОСТАТЬСЯ", ToMainMenu), 62f, 38f))
                .Description = "Прервать эфир и вернуться в меню.";
            list.Add(new MenuButton(rootPage.Root, "ВЫЙТИ ИЗ ИГРЫ", () => stack.Confirm("ВЫЙТИ ИЗ ИГРЫ?",
                "Прогресс этой локации не сохранится — продолжить можно будет с её начала.", "ВЫЙТИ", "ОСТАТЬСЯ", GameFlow.Quit), 62f, 38f))
                .Description = "Закрыть игру.";
            list.Layout(64f);

            description = MenuKit.Text(ui, "Description", string.Empty, 22f, MenuKit.Muted, TextAlignmentOptions.Left, spacing: 1f);
            description.fontStyle = FontStyles.Italic;
            MenuKit.Place(description.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(150f, 118f), new Vector2(1000f, 34f));
            MenuKit.HintRow(ui, new Vector2(0f, 0f), new Vector2(150f, 72f),
                (new[] { "↑", "↓" }, "ВЫБОР"), (new[] { "ENTER" }, "ОК"), (new[] { "ESC" }, "НАЗАД"));

            grain = MenuKit.Raw(root, "Grain", MenuKit.Noise, new Color(1f, 1f, 1f, 0.035f));
            RawImage lines = MenuKit.Raw(root, "Scanlines", MenuKit.Scanlines, new Color(1f, 1f, 1f, 0.22f));
            lines.uvRect = new Rect(0f, 0f, 1f, 1080f / 4f);

            canvas.enabled = false;
        }
    }
}
