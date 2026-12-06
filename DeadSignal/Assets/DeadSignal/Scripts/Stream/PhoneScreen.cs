using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// Телефон стримера: Q — достать/убрать. Вкладки «Чат» и «Донаты» (1 / 2).
    /// Ходить с телефоном в руке можно. Батарея понемногу садится (быстрее, когда экран включён).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(FirstPersonController))]
    public sealed class PhoneScreen : MonoBehaviour
    {
        private const float Width = 390f, Height = 760f;
        private static readonly Color Cyan = new Color32(98, 196, 237, 255);

        [SerializeField] private Key toggleKey = Key.Q;
        [SerializeField, Range(0f, 1f)] private float startBattery = 0.64f;
        [Tooltip("Сколько секунд на 1% заряда с включённым / выключенным экраном. Сел — стрим оборвался — смерть.")]
        [SerializeField] private Vector2 secondsPerPercent = new Vector2(5f, 9f);

        private FirstPersonController player;
        private PlayerHealth health;
        private Canvas canvas;
        private RectTransform body;
        private TextMeshProUGUI clock, batteryLabel, header, content, footer, chatTab, donateTab;
        private Image batteryFill, chatUnderline, donateUnderline;
        private Image[] signalBars;
        private RectTransform deadScreen;
        private float slide, battery, shakeUntil;
        private bool open;
        private int tab;
        private readonly StringBuilder builder = new();

        public bool IsOpen => open;
        public float Battery => battery;

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            health = GetComponent<PlayerHealth>();
            battery = startBattery;
            BuildUi();
        }

        private void OnEnable() => StreamState.DonationReceived += OnDonation;
        private void OnDisable() => StreamState.DonationReceived -= OnDonation;

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void OnDonation(StreamState.Message message)
        {
            if (open) shakeUntil = Time.unscaledTime + 0.5f; // вибрация
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            bool blocked = player.IsInputBlocked || (health != null && health.IsDead);
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame && !blocked && player.HasGameplayFocus)
                open = !open;
            if (blocked && open && health != null && health.IsDead) open = false;

            if (open && keyboard != null && !blocked)
            {
                if (keyboard.digit1Key.wasPressedThisFrame) tab = 0;
                if (keyboard.digit2Key.wasPressedThisFrame) tab = 1;
            }

            float dt = Time.unscaledDeltaTime;
            DrainBattery();

            slide = Mathf.MoveTowards(slide, open && !blocked ? 1f : 0f, dt * 4.5f);
            canvas.enabled = slide > 0f;
            if (!canvas.enabled) return;

            float ease = slide * slide * (3f - 2f * slide);
            float shake = Time.unscaledTime < shakeUntil ? Mathf.Sin(Time.unscaledTime * 90f) * 4f : 0f;
            body.anchoredPosition = new Vector2(-70f + shake, Mathf.Lerp(-Height - 40f, 30f, ease));
            body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-8f, -2f, ease));
            Refresh();
        }

        /// <summary>Подзарядить телефон (0..1), например батарейками.</summary>
        public void Charge(float amount)
        {
            battery = Mathf.Clamp01(battery + amount);
            warned = WarnLevelFor(battery);
            shakeUntil = Time.unscaledTime + 0.3f;
        }

        private static readonly float[] WarnLevels = { 0.3f, 0.15f, 0.05f };
        private int warned;

        private static int WarnLevelFor(float value)
        {
            int level = 0;
            foreach (float threshold in WarnLevels) if (value <= threshold) level++;
            return level;
        }

        private void DrainBattery()
        {
            if (health != null && health.IsDead) return;
            // Игровое время: пока игра на паузе (инвентарь), телефон не садится.
            battery -= Time.deltaTime / (open ? secondsPerPercent.x : secondsPerPercent.y) * 0.01f;
            int level = WarnLevelFor(battery);
            if (level > warned)
            {
                warned = level;
                player.ShowThought(level switch
                {
                    1 => "Телефон на 30%. Надо искать батарейки.",
                    2 => "15%... Если он сядет — стрим оборвётся. Нельзя.",
                    _ => "5%! Батарейки, срочно!",
                }, 3f);
                StreamState.React(StreamState.Event.LowBattery, Mathf.CeilToInt(battery * 100f).ToString());
            }
            if (battery > 0f) return;
            battery = 0f;
            open = false;
            if (health != null)
                health.Kill("СТРИМ ОКОНЧЕН", "Телефон сел. Трансляция оборвалась — и лес больше не ждёт.");
        }

        private void Refresh()
        {
            clock.text = GameClock.TimeText;
            int percent = Mathf.CeilToInt(battery * 100f);
            batteryLabel.text = percent + "%";
            batteryFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(battery), 1f);
            batteryFill.color = battery < 0.2f ? new Color32(224, 56, 58, 255) : UiKit.Ivory;

            // Сигнал «плавает»; в доме — внезапно идеальный (как в концепте).
            int bars = 1 + Mathf.FloorToInt(Mathf.PerlinNoise(Time.unscaledTime * 0.15f, 3.3f) * 3.2f);
            for (int i = 0; i < signalBars.Length; i++)
                signalBars[i].color = i < bars ? UiKit.Ivory : new Color(1f, 1f, 1f, 0.2f);

            bool blink = Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.8f;
            header.text = $"<color=#E0383A>{(blink ? "●" : " ")}</color> <b>LIVE</b>  <color=#8A9094>{StreamState.LiveTimeText}</color>\n" +
                          $"<size=80%>{StreamState.ViewersText} <color=#8A9094>зрителей</color></size>";

            chatTab.color = tab == 0 ? UiKit.Ivory : UiKit.Muted;
            donateTab.color = tab == 1 ? UiKit.Ivory : UiKit.Muted;
            chatUnderline.enabled = tab == 0;
            donateUnderline.enabled = tab == 1;

            builder.Clear();
            if (tab == 0)
            {
                var chat = StreamState.Chat;
                for (int i = Mathf.Max(0, chat.Count - 16); i < chat.Count; i++)
                {
                    if (builder.Length > 0) builder.Append('\n');
                    builder.Append(StreamState.Render(chat[i]));
                }
                content.alignment = TextAlignmentOptions.BottomLeft;
            }
            else
            {
                var donations = StreamState.Donations;
                builder.Append("<color=#8A9094>Собрано за стрим:</color> <b><color=#E0C25A>")
                       .Append(StreamState.Format(StreamState.TotalDonated)).Append(" руб.</color></b>\n");
                if (donations.Count == 0) builder.Append("\n<color=#8A9094>Донатов пока нет.</color>");
                for (int i = donations.Count - 1; i >= 0 && i >= donations.Count - 9; i--)
                {
                    var d = donations[i];
                    string nick = d.Nick == "Anonymous" ? "Аноним" : d.Nick;
                    builder.Append("\n<color=").Append(d.Color).Append("><b>").Append(StreamState.Format(d.Amount)).Append(" руб.</b>  ")
                           .Append(nick).Append("</color>\n<size=88%>").Append(d.Text).Append("</size>\n");
                }
                content.alignment = TextAlignmentOptions.TopLeft;
            }
            content.text = builder.ToString();

            bool dead = battery <= 0.011f;
            deadScreen.gameObject.SetActive(dead);
        }

        private void BuildUi()
        {
            canvas = UiKit.Canvas("Phone", 115);
            canvas.enabled = false;

            body = UiKit.Rect(canvas.transform, "Phone", Vector2.zero, new Vector2(Width, Height), new Vector2(1f, 0f), new Vector2(1f, 0f));
            UiKit.RoundedImage(body, "Case", new Color32(34, 37, 41, 255), stretch: true);
            var bezel = UiKit.RoundedImage(body, "Bezel", new Color32(6, 7, 8, 255));
            UiKit.Stretch(bezel.rectTransform, 6f);
            var screen = UiKit.RoundedImage(body, "Screen", new Color32(14, 18, 23, 255));
            UiKit.Stretch(screen.rectTransform, 14f);
            RectTransform s = screen.rectTransform;
            s.gameObject.AddComponent<RectMask2D>();

            // Статус-бар.
            clock = Label(s, "Clock", "", 17f, new Vector2(22f, -12f), new Vector2(120f, 24f), TextAlignmentOptions.TopLeft);
            var notch = UiKit.RoundedImage(s, "Notch", Color.black);
            PlaceTop(notch.rectTransform, new Vector2(0f, -10f), new Vector2(90f, 22f), 0.5f);
            batteryLabel = Label(s, "Battery", "", 15f, new Vector2(-62f, -13f), new Vector2(60f, 22f), TextAlignmentOptions.TopRight, 1f);
            var batteryFrame = UiKit.RoundedImage(s, "BatteryFrame", new Color(1f, 1f, 1f, 0.5f));
            PlaceTop(batteryFrame.rectTransform, new Vector2(-22f, -16f), new Vector2(34f, 15f), 1f);
            var batteryBack = UiKit.Image(batteryFrame.transform, "Back", new Color32(14, 18, 23, 255));
            UiKit.Stretch(batteryBack.rectTransform, 2f);
            batteryFill = UiKit.Image(batteryBack.transform, "Fill", UiKit.Ivory);
            RectTransform fill = batteryFill.rectTransform;
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.pivot = new Vector2(0f, 0.5f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            signalBars = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                signalBars[i] = UiKit.Image(s, "Signal" + i, UiKit.Ivory);
                RectTransform bar = signalBars[i].rectTransform;
                bar.anchorMin = bar.anchorMax = new Vector2(1f, 1f);
                bar.pivot = new Vector2(0f, 0f);
                bar.anchoredPosition = new Vector2(-140f + i * 7f, -30f);
                bar.sizeDelta = new Vector2(4f, 5f + i * 3.5f);
            }

            // Шапка «приложения» трансляции.
            var appBar = UiKit.Image(s, "AppBar", new Color32(20, 26, 32, 255));
            PlaceTop(appBar.rectTransform, new Vector2(0f, -44f), new Vector2(Width - 28f, 74f), 0.5f);
            header = Label(appBar.rectTransform, "Header", "", 21f, new Vector2(18f, -10f), new Vector2(330f, 60f), TextAlignmentOptions.TopLeft, 0f);

            chatTab = Label(s, "ChatTab", "ЧАТ  <size=75%>[1]</size>", 18f, new Vector2(30f, -128f), new Vector2(150f, 28f), TextAlignmentOptions.Center, 0f);
            donateTab = Label(s, "DonateTab", "ДОНАТЫ  <size=75%>[2]</size>", 18f, new Vector2(190f, -128f), new Vector2(150f, 28f), TextAlignmentOptions.Center, 0f);
            chatUnderline = UiKit.Image(s, "ChatLine", Cyan);
            PlaceTop(chatUnderline.rectTransform, new Vector2(30f, -158f), new Vector2(150f, 3f), 0f);
            donateUnderline = UiKit.Image(s, "DonateLine", Cyan);
            PlaceTop(donateUnderline.rectTransform, new Vector2(190f, -158f), new Vector2(150f, 3f), 0f);
            var divider = UiKit.Image(s, "Divider", new Color32(40, 48, 56, 255));
            PlaceTop(divider.rectTransform, new Vector2(0f, -162f), new Vector2(Width - 28f, 1f), 0.5f);

            RectTransform viewport = UiKit.Rect(s, "Viewport", Vector2.zero, Vector2.zero);
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = new Vector2(16f, 54f);
            viewport.offsetMax = new Vector2(-16f, -172f);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = UiKit.Text(viewport, "Content", "", 18f, new Color32(222, 222, 214, 255), TextAlignmentOptions.BottomLeft);
            content.lineSpacing = 4f;
            content.overflowMode = TextOverflowModes.Overflow;
            UiKit.Stretch(content.rectTransform);

            footer = UiKit.Text(s, "Footer", "<color=#62C4ED>Q</color> убрать     <color=#62C4ED>1 / 2</color> вкладки", 15f, UiKit.Muted,
                TextAlignmentOptions.Center);
            footer.rectTransform.anchorMin = new Vector2(0f, 0f);
            footer.rectTransform.anchorMax = new Vector2(1f, 0f);
            footer.rectTransform.pivot = new Vector2(0.5f, 0f);
            footer.rectTransform.anchoredPosition = new Vector2(0f, 16f);
            footer.rectTransform.sizeDelta = new Vector2(0f, 26f);

            deadScreen = UiKit.Rect(s, "Dead", Vector2.zero, Vector2.zero);
            UiKit.Stretch(deadScreen);
            UiKit.Image(deadScreen, "Black", Color.black, stretch: true);
            var deadText = UiKit.Text(deadScreen, "Text", "Телефон почти сел...\n<size=70%>но эфир почему-то идёт</size>", 22f, UiKit.Muted,
                TextAlignmentOptions.Center);
            UiKit.Stretch(deadText.rectTransform);
            deadScreen.gameObject.SetActive(false);
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, string text, float size, Vector2 position, Vector2 dimensions,
            TextAlignmentOptions alignment, float anchorX = 0f)
        {
            var label = UiKit.Text(parent, name, text, size, UiKit.Ivory, alignment);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            PlaceTop(label.rectTransform, position, dimensions, anchorX);
            return label;
        }

        private static void PlaceTop(RectTransform rect, Vector2 position, Vector2 size, float anchorX)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(anchorX, 1f);
            rect.pivot = new Vector2(anchorX, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
