using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// Главное меню: «канал офлайн». Фон — кадр с камеры телефона, оставшегося лежать в лесу:
    /// туман, снег, мигающая вспышка. Иногда сигнал сбоит — и между елями кто-то стоит.
    /// Справа — чат записи эфира: зрители гадают, куда пропал стример.
    /// Весь UI собирается из кода (как инвентарь и HUD игры); сцену собирает DeadSignal → Build Main Menu.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MainMenu : MonoBehaviour
    {
        [Header("Сцена (заполняет MainMenuBuilder)")]
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Light phoneLight;
        [SerializeField] private GameObject figure;

        [Header("Атмосфера")]
        [SerializeField, Range(0f, 1f)] private float windVolume = 0.3f;
        [SerializeField, Range(0f, 1f)] private float droneVolume = 0.14f;
        [Tooltip("Пауза между сбоями сигнала, секунды (мин/макс).")]
        [SerializeField] private Vector2 glitchInterval = new Vector2(8f, 18f);
        [Tooltip("Шанс, что при сбое между деревьями появится фигура.")]
        [SerializeField, Range(0f, 1f)] private float figureChance = 0.4f;

        private static readonly string[] Nicks =
        {
            "Max228", "Lera", "ghosthunter", "stalker_77", "Nika_R", "kotik_off", "dimon_rf", "Kira_Night", "Danya_404",
            "Sova_MSK", "velvet_fog", "CyberCot", "moth", "linza", "Rina_Moon", "phantom_echo", "Gleb_Z", "artem_k",
        };

        private static readonly string[] NickColors = { "#62C4ED", "#C9A46A", "#9FD37E", "#E08A5A", "#C38AE8", "#E0C25A", "#7FD1C1", "#E87F9E" };

        private static readonly string[] Lines =
        {
            "стрим ещё будет?", "он так и не вышел на связь", "эфир оборвался на самом интересном", "кто-нибудь сохранил запись?",
            "это тот самый лес из легенды", "чел, ты живой?", "зачем мы вообще задонатили за этот лес", "пересматриваю запись третий раз",
            "на 01:13 за ёлками кто-то стоит. зумните", "его телефон всё ещё в сети??", "писал ему в лс — тишина",
            "местные говорят, оттуда не возвращаются", "это постанова, 100%", "а если не постанова?", "F", "ждём",
            "камера до сих пор пишет", "фонарик мигает... батарея жива", "кто выиграл аукцион, признавайтесь",
            "я предлагал аквапарк, если что", "слышите? кто-то шагает", "ребят, это не смешно уже", "go в лес за ним",
            "модеры, где он?", "сигнал то есть, то нет",
        };

        private static readonly (string Nick, string Text)[] Creepy =
        {
            ("???", "он здесь"), ("MAMA", "не включай"), ("user_0", "мы досмотрели"), ("Зритель", "ты следующий"),
            ("ghost", "смотри внимательнее"), ("???", "оглянись"), ("MAMA", "иди домой"), ("???", "мы всё ещё смотрим"),
            ("Зритель", "начни стрим. мы ждём"), ("MODERATOR", "[сообщение удалено]"),
        };

        private static readonly string[] FigureLines =
        {
            "ЧТО ЭТО ЗА ДЕРЕВОМ", "вы тоже видите??", "кто там стоит", "оно смотрит в камеру", "ЗУМ ЗУМ ЗУМ", "только что не было же",
        };

        private const int ChatCapacity = 14;
        private const float RecordStart = 4387f; // 01:13:07 — на этом оборвался эфир

        private RectTransform canvasRoot;
        private CanvasGroup uiGroup, titleGroup;
        private Image blackout;
        private RawImage grain, scanlines;
        private readonly Image[] strips = new Image[7];
        private TextMeshProUGUI title, titleRed, titleCyan, recorder, network, statusLabel, viewersLabel, noSignal, description, chatText;
        private Image statusDot, statusBadge;
        private RectTransform chatBody;

        private MenuStack stack;
        private MenuPage mainPage;

        private AudioSource wind, drone;

        private readonly List<string> chat = new();
        private readonly StringBuilder builder = new();
        private float nextChat, chatSlide;
        private int lastLine = -1;
        private bool figurePosted = true;

        private float time, nextGlitch, glitchEnd, glitchPower, figureToggleAt = -1f, stripTimer, signalTimer;
        private int signal = 1;
        private bool leaving;
        private float leaveTime;

        private Vector3 cameraPosition;
        private Quaternion cameraRotation;
        private Vector2 look;
        private float phoneIntensity;

        private void Awake()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            ShowCursor();

            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera != null)
            {
                cameraPosition = viewCamera.transform.localPosition;
                cameraRotation = viewCamera.transform.localRotation;
            }
            if (phoneLight != null) phoneIntensity = phoneLight.intensity;
            if (figure != null) figure.SetActive(false);

            BuildUi();
            BuildAudio();
            SeedChat();
            nextGlitch = 4.5f;
            nextChat = 2.5f;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) ShowCursor();
        }

        private static void ShowCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            time += dt;
            if (Cursor.lockState != CursorLockMode.None) ShowCursor();

            bool input = !leaving && !GameFlow.IsLeaving && time > 1.1f;
            stack.Update(dt, input);

            UpdateIntro(dt);
            UpdateGlitch(dt);
            UpdateHud(dt);
            UpdateChat(dt);
            UpdateCamera(dt);
            UpdateAudio(dt);

            string text = stack.Description ?? string.Empty;
            if (description.text != text) description.text = text;
        }

        // ───────────────────────────── Действия ─────────────────────────────

        private void Continue()
        {
            if (leaving) return;
            Leave();
            GameFlow.Continue();
        }

        private void NewGame()
        {
            if (GameFlow.HasContinue)
                stack.Confirm("НАЧАТЬ ЗАНОВО?", $"Сохранённая локация «{GameFlow.CheckpointTitle}» будет сброшена.", "НАЧАТЬ", "ОТМЕНА", BeginNewGame);
            else
                BeginNewGame();
        }

        private void BeginNewGame()
        {
            if (leaving) return;
            Leave();
            GameFlow.NewGame();
        }

        private void Quit() =>
            stack.Confirm("ВЫЙТИ ИЗ ИГРЫ?", "Канал так и останется офлайн.", "ВЫЙТИ", "ОСТАТЬСЯ", GameFlow.Quit);

        private void Leave()
        {
            leaving = true;
            leaveTime = time;
            Glitch(0.45f, 1f);
        }

        // ───────────────────────────── UI ─────────────────────────────

        private void BuildUi()
        {
            Canvas canvas = UiKit.Canvas("Main Menu UI", 100, transform);
            canvasRoot = (RectTransform)canvas.transform;

            // Затемнение слева — чтобы текст читался на любом кадре.
            Image shade = UiKit.Image(canvasRoot, "Left Shade", new Color(0f, 0f, 0f, 0.62f));
            shade.sprite = MenuKit.FadeRight;
            shade.rectTransform.anchorMin = Vector2.zero;
            shade.rectTransform.anchorMax = new Vector2(0f, 1f);
            shade.rectTransform.pivot = new Vector2(0f, 0.5f);
            shade.rectTransform.anchoredPosition = Vector2.zero;
            shade.rectTransform.sizeDelta = new Vector2(1150f, 0f);
            Image vignette = UiKit.Image(canvasRoot, "Vignette", new Color(0f, 0f, 0f, 0.75f), stretch: true);
            vignette.sprite = UiKit.RadialVignette;

            RectTransform ui = MenuKit.Fill(canvasRoot, "UI");
            uiGroup = ui.gameObject.AddComponent<CanvasGroup>();
            uiGroup.alpha = 0f;

            BuildStatus(ui);
            BuildRecorder(ui);
            BuildTitle(ui);
            BuildChat(ui);
            BuildPages(ui);
            BuildFooter(ui);

            // Плёночные слои поверх всего.
            grain = MenuKit.Raw(canvasRoot, "Grain", MenuKit.Noise, new Color(1f, 1f, 1f, 0.025f));
            scanlines = MenuKit.Raw(canvasRoot, "Scanlines", MenuKit.Scanlines, new Color(1f, 1f, 1f, 0.32f));
            scanlines.uvRect = new Rect(0f, 0f, 1f, 1080f / 4f);
            for (int i = 0; i < strips.Length; i++)
            {
                strips[i] = UiKit.Image(canvasRoot, "Glitch Strip " + i, Color.clear);
                strips[i].rectTransform.anchorMin = new Vector2(0f, 0.5f);
                strips[i].rectTransform.anchorMax = new Vector2(1f, 0.5f);
                strips[i].enabled = false;
            }
            noSignal = MenuKit.Text(canvasRoot, "No Signal", "НЕТ СИГНАЛА", 34f, MenuKit.Ivory, TextAlignmentOptions.Center, mono: true, spacing: 16f);
            MenuKit.Place(noSignal.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(160f, 0f), new Vector2(700f, 60f));
            noSignal.alpha = 0f;

            blackout = UiKit.Image(canvasRoot, "Blackout", Color.black, stretch: true);
        }

        private void BuildStatus(RectTransform ui)
        {
            RectTransform status = MenuKit.Node(ui, "Status", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -54f), new Vector2(620f, 40f));
            RectTransform badge = MenuKit.Node(status, "Badge", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(164f, 38f));
            statusBadge = UiKit.Image(badge, "Fill", MenuKit.Ink, stretch: true);
            UiKit.Frame(badge, MenuKit.Line);
            statusDot = UiKit.Image(badge, "Dot", MenuKit.Muted);
            statusDot.sprite = MenuKit.Circle;
            MenuKit.Place(statusDot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(12f, 12f));
            statusLabel = MenuKit.Text(badge, "Label", "ОФЛАЙН", 19f, MenuKit.Ivory, TextAlignmentOptions.Left, mono: true, spacing: 4f);
            UiKit.Stretch(statusLabel.rectTransform);
            statusLabel.rectTransform.offsetMin = new Vector2(38f, 0f);
            viewersLabel = MenuKit.Text(status, "Viewers", "0 зрителей", 19f, MenuKit.Muted, TextAlignmentOptions.Left, mono: true, spacing: 2f);
            MenuKit.Place(viewersLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(184f, 0f), new Vector2(420f, 38f));
        }

        private void BuildRecorder(RectTransform ui)
        {
            RectTransform box = MenuKit.Node(ui, "Recorder", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-90f, -50f), new Vector2(600f, 70f));
            recorder = MenuKit.Text(box, "Timecode", string.Empty, 22f, MenuKit.Ivory, TextAlignmentOptions.TopRight, mono: true, spacing: 3f);
            UiKit.Stretch(recorder.rectTransform);
            network = MenuKit.Text(box, "Network", string.Empty, 17f, MenuKit.Muted, TextAlignmentOptions.BottomRight, mono: true, spacing: 3f);
            UiKit.Stretch(network.rectTransform);
        }

        private void BuildTitle(RectTransform ui)
        {
            RectTransform block = MenuKit.Node(ui, "Title", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(150f, -150f), new Vector2(1100f, 300f));
            titleGroup = block.gameObject.AddComponent<CanvasGroup>();

            TextMeshProUGUI record = MenuKit.Text(block, "Record", "ПОСЛЕДНЯЯ ТРАНСЛЯЦИЯ  ·  ПРЕРВАНА НА 01:13:07", 19f, MenuKit.Muted, TextAlignmentOptions.Left, mono: true, spacing: 5f);
            MenuKit.Place(record.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, 0f), new Vector2(1000f, 28f));

            titleCyan = TitleLayer(block, "Title Cyan", new Color(MenuKit.Cyan.r, MenuKit.Cyan.g, MenuKit.Cyan.b, 0.12f));
            titleRed = TitleLayer(block, "Title Red", new Color(MenuKit.Red.r, MenuKit.Red.g, MenuKit.Red.b, 0.16f));
            title = TitleLayer(block, "Title Main", MenuKit.Ivory);

            Image rule = UiKit.Image(block, "Rule", MenuKit.Line);
            MenuKit.Place(rule.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -200f), new Vector2(560f, 1f));
            Image mark = UiKit.Image(block, "Mark", MenuKit.Red);
            MenuKit.Place(mark.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -199.5f), new Vector2(64f, 2f));

            TextMeshProUGUI tagline = MenuKit.Text(block, "Tagline", "Зрители выбрали место. Лес выбрал тебя.", 27f, MenuKit.Muted, TextAlignmentOptions.Left, spacing: 2f);
            MenuKit.Place(tagline.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -218f), new Vector2(1000f, 40f));
        }

        private static TextMeshProUGUI TitleLayer(RectTransform parent, string name, Color color)
        {
            TextMeshProUGUI layer = MenuKit.Text(parent, name, "DEAD SIGNAL", 128f, color, TextAlignmentOptions.Left, spacing: 22f);
            MenuKit.Place(layer.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -34f), new Vector2(1100f, 150f));
            return layer;
        }

        private void BuildChat(RectTransform ui)
        {
            RectTransform panel = MenuKit.Node(ui, "Chat", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-90f, -150f), new Vector2(440f, 690f));
            UiKit.Image(panel, "Fill", new Color(0.04f, 0.05f, 0.06f, 0.55f), stretch: true);
            UiKit.Frame(panel, new Color(MenuKit.Line.r, MenuKit.Line.g, MenuKit.Line.b, 0.8f));

            TextMeshProUGUI header = MenuKit.Text(panel, "Header", "ЧАТ", 22f, MenuKit.Ivory, TextAlignmentOptions.Left, spacing: 8f);
            MenuKit.Place(header.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -12f), new Vector2(200f, 32f));
            TextMeshProUGUI tag = MenuKit.Text(panel, "Tag", "ЗАПИСЬ ЭФИРА", 15f, MenuKit.Muted, TextAlignmentOptions.Right, mono: true, spacing: 3f);
            MenuKit.Place(tag.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -14f), new Vector2(240f, 30f));
            Image rule = UiKit.Image(panel, "Rule", MenuKit.Line);
            MenuKit.Place(rule.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(400f, 1f));

            RectTransform body = MenuKit.Node(panel, "Body", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            body.offsetMin = new Vector2(20f, 76f);
            body.offsetMax = new Vector2(-16f, -64f);
            body.gameObject.AddComponent<RectMask2D>();
            chatText = MenuKit.Text(body, "Messages", string.Empty, 20f, MenuKit.Ivory, TextAlignmentOptions.BottomLeft);
            chatText.textWrappingMode = TextWrappingModes.Normal;
            chatText.lineSpacing = 10f;
            chatBody = chatText.rectTransform;
            UiKit.Stretch(chatBody);

            RectTransform input = MenuKit.Node(panel, "Input", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(400f, 44f));
            UiKit.Image(input, "Fill", new Color(0f, 0f, 0f, 0.45f), stretch: true);
            UiKit.Frame(input, MenuKit.Line);
            TextMeshProUGUI hint = MenuKit.Text(input, "Hint", "чат доступен только во время эфира", 17f, MenuKit.Line, TextAlignmentOptions.Left);
            UiKit.Stretch(hint.rectTransform);
            hint.rectTransform.offsetMin = new Vector2(14f, 0f);
        }

        private void BuildPages(RectTransform ui)
        {
            stack = new MenuStack(canvasRoot);
            stack.RootBack = Quit;

            mainPage = stack.Add(new MenuPage(ui, "Main", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -480f), new Vector2(660f, 360f)));
            MenuList list = mainPage.List;
            if (GameFlow.HasContinue)
            {
                string location = GameFlow.CheckpointTitle;
                list.Add(new MenuButton(mainPage.Root, $"ПРОДОЛЖИТЬ  <size=50%><color=#8A9094>· {location.ToUpperInvariant()}</color></size>", Continue, 62f, 38f))
                    .Description = $"Вернуться в начало локации «{location}».";
            }
            list.Add(new MenuButton(mainPage.Root, "НАЧАТЬ СТРИМ", NewGame, 62f, 38f)).Description = "Новая игра. Зрители уже выбирают, куда ты поедешь.";
            MenuPage settings = MenuScreens.Settings(stack, ui, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -120f));
            MenuPage controls = MenuScreens.Controls(stack, ui, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -120f));
            list.Add(new MenuButton(mainPage.Root, "НАСТРОЙКИ", () => stack.Push(settings), 62f, 38f)).Description = "Звук, мышь, яркость и экран.";
            list.Add(new MenuButton(mainPage.Root, "УПРАВЛЕНИЕ", () => stack.Push(controls), 62f, 38f)).Description = "Какие кнопки жать, когда станет страшно.";
            list.Add(new MenuButton(mainPage.Root, "ВЫЙТИ", Quit, 62f, 38f)).Description = "Закрыть игру. Лес подождёт.";
            list.Layout(64f);
            stack.SetRoot(mainPage);
        }

        private void BuildFooter(RectTransform ui)
        {
            description = MenuKit.Text(ui, "Description", string.Empty, 22f, MenuKit.Muted, TextAlignmentOptions.Left, spacing: 1f);
            description.fontStyle = FontStyles.Italic;
            MenuKit.Place(description.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(150f, 118f), new Vector2(1000f, 34f));
            MenuKit.HintRow(ui, new Vector2(0f, 0f), new Vector2(150f, 72f),
                (new[] { "↑", "↓" }, "ВЫБОР"), (new[] { "ENTER" }, "ОК"), (new[] { "ESC" }, "НАЗАД"));
            TextMeshProUGUI version = MenuKit.Text(ui, "Version", $"DEAD SIGNAL  ·  v{Application.version}", 16f, MenuKit.Line, TextAlignmentOptions.Right, mono: true, spacing: 3f);
            MenuKit.Place(version.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0.5f), new Vector2(-90f, 72f), new Vector2(500f, 30f));
        }

        // ───────────────────────────── Анимация ─────────────────────────────

        private void UpdateIntro(float dt)
        {
            float fadeIn = MenuKit.Ease((time - 0.25f) / 2.4f);
            float leave = leaving ? MenuKit.Ease((time - leaveTime) / 0.8f) : 0f;
            blackout.color = new Color(0f, 0f, 0f, 1f - fadeIn);
            uiGroup.alpha = MenuKit.Ease((time - 0.9f) / 1.6f) * (1f - leave);
            bool home = stack.Current == mainPage;
            titleGroup.alpha = Mathf.MoveTowards(titleGroup.alpha, home ? 1f : 0f, dt * 5f);
        }

        private void Glitch(float duration, float power)
        {
            glitchEnd = time + duration;
            glitchPower = power;
            MenuAudio.Play(MenuAudio.Glitch, 0.22f + 0.25f * power);
        }

        private void UpdateGlitch(float dt)
        {
            if (time >= nextGlitch && !leaving)
            {
                float duration = Random.Range(0.18f, 0.65f);
                Glitch(duration, Random.Range(0.45f, 1f));
                nextGlitch = time + Random.Range(glitchInterval.x, Mathf.Max(glitchInterval.x, glitchInterval.y));
                if (figure != null && (figure.activeSelf || Random.value < figureChance))
                    figureToggleAt = time + duration * 0.5f;
            }

            if (figureToggleAt >= 0f && time >= figureToggleAt)
            {
                figureToggleAt = -1f;
                bool show = !figure.activeSelf;
                figure.SetActive(show);
                if (show)
                {
                    figurePosted = false;
                    nextChat = Mathf.Min(nextChat, time + Random.Range(1.2f, 2.4f));
                }
            }

            float g = time < glitchEnd ? glitchPower : 0f;

            grain.color = new Color(1f, 1f, 1f, 0.025f + 0.3f * g);
            grain.uvRect = new Rect(Random.value, Random.value, 7.5f, 4.2f);
            scanlines.uvRect = new Rect(0f, time * 0.35f % 1f, 1f, 1080f / 4f);

            stripTimer -= dt;
            if (stripTimer <= 0f)
            {
                stripTimer = 0.045f;
                foreach (Image strip in strips)
                {
                    strip.enabled = g > 0f && Random.value < 0.75f;
                    if (!strip.enabled) continue;
                    float roll = Random.value;
                    Color tint = roll < 0.5f ? MenuKit.Ivory : roll < 0.75f ? MenuKit.Red : MenuKit.Cyan;
                    strip.color = new Color(tint.r, tint.g, tint.b, Random.Range(0.05f, 0.22f) * g);
                    strip.rectTransform.sizeDelta = new Vector2(0f, Random.Range(2f, 46f));
                    strip.rectTransform.anchoredPosition = new Vector2(Random.Range(-80f, 80f), Random.Range(-540f, 540f));
                }
            }

            // Хроматический «сдвиг» заголовка: еле заметный всегда, сильный во время сбоя.
            float jitter = g > 0f ? 16f * g : 0f;
            title.rectTransform.anchoredPosition = new Vector2(g > 0f ? Random.Range(-4f, 4f) * g : 0f, -34f);
            titleRed.rectTransform.anchoredPosition = new Vector2(2.5f + Random.Range(-jitter, jitter), -34f + Random.Range(-jitter, jitter) * 0.3f);
            titleCyan.rectTransform.anchoredPosition = new Vector2(-2.5f + Random.Range(-jitter, jitter), -34f);
            titleRed.alpha = 0.16f + 0.45f * g;
            titleCyan.alpha = 0.12f + 0.4f * g;

            noSignal.alpha = g > 0f && glitchEnd - time > 0.12f && glitchPower > 0.75f ? g * (0.6f + 0.4f * Random.value) : 0f;

            if (phoneLight != null)
            {
                float breathe = 0.93f + 0.07f * Mathf.PerlinNoise(time * 1.7f, 3.1f);
                float flicker = g > 0f ? (Random.value < 0.5f ? 0.08f : 1.25f) : 1f;
                phoneLight.intensity = phoneIntensity * breathe * flicker;
            }
        }

        private void UpdateHud(float dt)
        {
            bool watched = figure != null && figure.activeSelf;
            bool glitching = time < glitchEnd;
            bool live = watched && glitching && Random.value < 0.6f;

            statusLabel.text = live ? "В ЭФИРЕ" : "ОФЛАЙН";
            statusDot.color = live ? MenuKit.Red : MenuKit.Muted;
            statusBadge.color = live ? new Color(0.35f, 0.04f, 0.05f, 0.9f) : MenuKit.Ink;
            viewersLabel.text = watched ? "1 зритель" : "0 зрителей";
            viewersLabel.color = watched ? new Color(0.85f, 0.75f, 0.75f, 1f) : MenuKit.Muted;

            signalTimer -= dt;
            if (signalTimer <= 0f)
            {
                signalTimer = Random.Range(0.6f, 2.2f);
                signal = Random.value < 0.7f ? 1 : Random.value < 0.6f ? 0 : 2;
            }
            if (glitching) signal = 0;

            float seconds = RecordStart + time;
            int total = Mathf.FloorToInt(seconds);
            int frames = Mathf.FloorToInt((seconds - total) * 25f);
            bool dot = Mathf.Repeat(time, 1.2f) < 0.7f;
            builder.Clear();
            builder.Append(dot ? "<color=#E0383A>●</color>" : "<color=#E0383A00>●</color>");
            builder.Append(" REC  ");
            builder.Append((total / 3600).ToString("00")).Append(':').Append((total / 60 % 60).ToString("00")).Append(':')
                .Append((total % 60).ToString("00")).Append(':').Append(frames.ToString("00"));
            recorder.SetText(builder);

            builder.Clear();
            builder.Append("CAM 01  ·  СЕТЬ  ");
            for (int i = 0; i < 4; i++)
                builder.Append(i < signal ? "<color=#E8E4D8>" : "<color=#3A4347>").Append("▌").Append("</color>");
            builder.Append(signal == 0 ? "  НЕТ СЕТИ" : "  СЛАБЫЙ");
            network.SetText(builder);
        }

        // ───────────────────────────── Чат ─────────────────────────────

        private void SeedChat()
        {
            Push(new StreamState.Message { Nick = "SYSTEM", Text = "Трансляция прервана: потеряно соединение.", Kind = StreamState.Kind.System, Color = "#8A9094" }, false);
            for (int i = 0; i < 6; i++) Push(NormalMessage(NextLine()), false);
            chatSlide = 0f;
        }

        private void UpdateChat(float dt)
        {
            chatSlide = Mathf.MoveTowards(chatSlide, 0f, dt * 90f);
            chatBody.anchoredPosition = new Vector2(0f, -chatSlide);

            if (time < nextChat || leaving) return;
            nextChat = time + Random.Range(2.2f, 5.5f);

            bool watched = figure != null && figure.activeSelf;
            if (watched && !figurePosted)
            {
                figurePosted = true;
                Push(NormalMessage(FigureLines[Random.Range(0, FigureLines.Length)]), true);
                return;
            }
            if (Random.value < (watched ? 0.3f : 0.12f))
            {
                (string nick, string text) = Creepy[Random.Range(0, Creepy.Length)];
                Push(new StreamState.Message { Nick = nick, Text = text, Kind = StreamState.Kind.Creepy, Color = "#E0383A" }, true);
                return;
            }
            Push(NormalMessage(NextLine()), true);
        }

        private string NextLine()
        {
            int index = Random.Range(0, Lines.Length);
            if (index == lastLine) index = (index + 1) % Lines.Length;
            lastLine = index;
            return Lines[index];
        }

        private static StreamState.Message NormalMessage(string text)
        {
            string nick = Nicks[Random.Range(0, Nicks.Length)];
            string color = NickColors[Mathf.Abs(nick.GetHashCode()) % NickColors.Length];
            return new StreamState.Message { Nick = nick, Text = text, Kind = StreamState.Kind.Normal, Color = color };
        }

        private void Push(StreamState.Message message, bool animate)
        {
            chat.Add(StreamState.Render(message));
            if (chat.Count > ChatCapacity) chat.RemoveAt(0);
            chatText.text = string.Join("\n", chat);
            if (animate)
            {
                chatSlide = 30f;
                MenuAudio.Play(MenuAudio.Tick, message.Kind == StreamState.Kind.Creepy ? 0.25f : 0.12f);
            }
        }

        // ───────────────────────────── Камера и звук ─────────────────────────────

        private void UpdateCamera(float dt)
        {
            if (viewCamera == null) return;
            Vector2 target = Vector2.zero;
            if (Mouse.current != null && Application.isFocused && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 pointer = Mouse.current.position.ReadValue();
                target = new Vector2(Mathf.Clamp(pointer.x / Screen.width * 2f - 1f, -1f, 1f), Mathf.Clamp(pointer.y / Screen.height * 2f - 1f, -1f, 1f));
            }
            look = Vector2.Lerp(look, target, 1f - Mathf.Exp(-dt * 1.4f));

            float nx = Mathf.PerlinNoise(time * 0.11f, 1.7f) - 0.5f;
            float ny = Mathf.PerlinNoise(4.2f, time * 0.09f) - 0.5f;
            float g = time < glitchEnd ? glitchPower : 0f;
            float shake = g > 0f ? Random.Range(-1f, 1f) * g : 0f;

            viewCamera.transform.localRotation = cameraRotation *
                Quaternion.Euler(-look.y * 1.6f + ny * 1.4f + shake * 0.4f, look.x * 2.6f + nx * 1.8f, nx * 0.7f + shake * 0.9f);
            viewCamera.transform.localPosition = cameraPosition + new Vector3(nx, ny, 0f) * 0.02f;
        }

        private void BuildAudio()
        {
            wind = Loop(MenuAudio.Wind);
            drone = Loop(MenuAudio.Drone);
        }

        private AudioSource Loop(AudioClip clip)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.ignoreListenerPause = true;
            source.Play();
            return source;
        }

        private void UpdateAudio(float dt)
        {
            float fade = MenuKit.Ease(time / 3f) * (leaving ? 1f - MenuKit.Ease((time - leaveTime) / 1.2f) : 1f);
            float g = time < glitchEnd ? glitchPower : 0f;
            wind.volume = windVolume * fade;
            drone.volume = droneVolume * fade * (1f + 0.6f * g);
            drone.pitch = 1f - 0.05f * g;
        }
    }
}
