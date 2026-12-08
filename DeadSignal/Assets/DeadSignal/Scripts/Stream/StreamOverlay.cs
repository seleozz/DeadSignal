using System.Text;
using DeadSignal.Streaming;
using TMPro;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Интерфейс трансляции поверх игры: плашка LIVE (время эфира, онлайн и его изменение),
    /// лента чата справа и всплывающие донаты. Продвигает <see cref="StreamState"/> и
    /// сообщает чату о действиях героя (подобрал, выкинул, выключил фонарь, ранен...).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StreamOverlay : MonoBehaviour
    {
        private const int ChatLines = 7;
        private const float ChatLifetime = 22f;

        [SerializeField, Min(1f)] private float cabinRadius = 4.5f;

        /// <summary>Эфир идёт из машины (другие реплики чата).</summary>
        public bool Driving { get; set; }
        /// <summary>Спрятать интерфейс (катсцены).</summary>
        public bool ForceHidden { get; set; }

        private FirstPersonController player;
        private Flashlight flashlight;
        private PlayerHealth health;
        private PlayerInventory inventory;
        private PhoneScreen phone;
        private Transform cabin;

        private Canvas canvas;
        private CanvasGroup group, chatGroup, alertGroup;
        private TextMeshProUGUI liveLabel, chatLabel, alertTitle, alertText;
        private RectTransform livePill, alertRect;
        private float drivingLiveWidth;
        private float alertAt = -10f;
        private bool alertCreepy;
        private AudioSource audioSource;
        private AudioClip coinClip, bigClip, buzzClip;
        private DonationAlertOverlay drivingDonations;

        private bool lastFlashlight;
        private float lastHealth;
        private int lastDay, lastItemCount;
        private bool wasInCabin, usedThisFrame;
        private readonly StringBuilder builder = new();

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            flashlight = GetComponent<Flashlight>();
            health = GetComponent<PlayerHealth>();
            inventory = GetComponent<PlayerInventory>();
            GameObject cabinObject = GameObject.Find("Forester Cabin");
            cabin = cabinObject != null ? cabinObject.transform : null;
            StreamState.Begin(player == null);
            BuildUi();

            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            coinClip = Tones("Donate", new[] { 880f, 1320f }, 0.08f);
            bigClip = Tones("DonateBig", new[] { 220f, 207f, 196f }, 0.22f);
            buzzClip = Buzz();

            lastFlashlight = flashlight != null && flashlight.IsOn;
            lastHealth = health != null ? health.Current : 0f;
            lastDay = GameClock.Day;
            lastItemCount = TotalItems();
        }

        private void OnEnable()
        {
            StreamState.MessageAdded += OnMessage;
            StreamState.DonationReceived += OnDonation;
            if (inventory != null)
            {
                inventory.Changed += OnInventoryChanged;
                inventory.Used += OnItemUsed;
            }
        }

        private void OnDisable()
        {
            StreamState.MessageAdded -= OnMessage;
            StreamState.DonationReceived -= OnDonation;
            if (inventory != null)
            {
                inventory.Changed -= OnInventoryChanged;
                inventory.Used -= OnItemUsed;
            }
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            if (coinClip != null) Destroy(coinClip);
            if (bigClip != null) Destroy(bigClip);
            if (buzzClip != null) Destroy(buzzClip);
        }

        private void Start() => phone = GetComponent<PhoneScreen>();

        internal void UseDonationAnimation(NorthwellSkin skin)
        {
            AudioClip chime = skin != null ? skin.donation : null;
            drivingDonations = new DonationAlertOverlay((RectTransform)canvas.transform,
                skin != null && skin.font != null ? skin.font : UiKit.Font,
                donation => $"{(donation.Donor == "Anonymous" ? "Аноним" : donation.Donor)} — {DonationAlertOverlay.FormatAmount(donation.Amount)}",
                story => audioSource.PlayOneShot(chime != null ? chime : story ? bigClip : coinClip, story ? .46f : .28f));
        }

        private void Update()
        {
            bool inCabin = InCabin();
            var context = new StreamState.Context
            {
                Dark = !inCabin,
                FlashlightOn = flashlight != null && flashlight.IsOn,
                Sprinting = player != null && player.IsSprinting,
                Exhausted = player != null && player.IsExhausted,
                Driving = Driving,
                InCabin = inCabin,
                LowHealth = health != null && health.Status != PlayerHealth.HealthStatus.Fine,
                PhoneOpen = phone != null && phone.IsOpen,
                Day = GameClock.Day,
            };
            // Эфир идёт и пока открыт инвентарь (игра на паузе) — поэтому unscaled.
            StreamState.Tick(Time.unscaledDeltaTime, context);
            DetectEvents(inCabin);

            bool hidden = ForceHidden || (player != null && player.IsInputBlocked) || (health != null && health.IsDead);
            group.alpha = Mathf.MoveTowards(group.alpha, hidden ? 0f : 1f, Time.unscaledDeltaTime * 5f);
            chatGroup.alpha = Mathf.MoveTowards(chatGroup.alpha, context.PhoneOpen ? 0f : 1f, Time.unscaledDeltaTime * 6f);

            RefreshLive();
            RefreshChat();
            if (drivingDonations == null)
            {
                AnimateAlert();
                AnimatePushes();
            }
            else if (!hidden)
            {
                drivingDonations.Advance(Time.unscaledDeltaTime);
            }
        }

        // ───────────────────────────── События ─────────────────────────────

        private void DetectEvents(bool inCabin)
        {
            if (flashlight != null && flashlight.IsOn != lastFlashlight)
            {
                lastFlashlight = flashlight.IsOn;
                StreamState.React(lastFlashlight ? StreamState.Event.FlashlightOn : StreamState.Event.FlashlightOff);
            }
            if (health != null)
            {
                if (health.Current < lastHealth - 0.5f) StreamState.React(StreamState.Event.Hurt);
                lastHealth = health.Current;
            }
            if (GameClock.Day != lastDay)
            {
                lastDay = GameClock.Day;
                StreamState.React(StreamState.Event.Slept);
            }
            if (inCabin && !wasInCabin) StreamState.React(StreamState.Event.EnteredCabin);
            wasInCabin = inCabin;
            usedThisFrame = false;
        }

        private void OnItemUsed(InventoryItem item)
        {
            usedThisFrame = true;
            StreamState.React(StreamState.Event.ItemUsed, item.DisplayName);
        }

        private void OnInventoryChanged()
        {
            int count = TotalItems();
            if (count > lastItemCount)
            {
                var slots = inventory.Slots;
                string name = slots.Count > 0 ? slots[slots.Count - 1].Item.DisplayName : null;
                StreamState.React(StreamState.Event.ItemPicked, name);
            }
            else if (count < lastItemCount && !usedThisFrame)
                StreamState.React(StreamState.Event.ItemDropped);
            lastItemCount = count;
        }

        private int TotalItems()
        {
            if (inventory == null) return 0;
            int total = 0;
            foreach (var slot in inventory.Slots) total += slot.Count;
            return total;
        }

        private bool InCabin()
        {
            if (cabin == null) return false;
            Vector3 offset = transform.position - cabin.position;
            offset.y = 0f;
            return offset.magnitude < cabinRadius;
        }

        // ───────────────────────────── Отрисовка ─────────────────────────────

        private void RefreshLive()
        {
            int delta = StreamState.ViewerDelta;
            string trend = delta > 0 ? $"<color=#9FD37E>+{delta}</color>" : delta < 0 ? $"<color=#E08A5A>{delta}</color>" : "";
            bool blink = Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.8f;
            string text = $"<color=#E0383A>{(blink ? "●" : " ")}</color> LIVE   <color=#8A9094>{StreamState.LiveTimeText}</color>" +
                             $"      <color=#8A9094>ЗРИТЕЛЕЙ</color> <b>{StreamState.ViewersText}</b> <size=80%>{trend}</size>" + BatteryText();
            if (liveLabel.text == text) return;
            liveLabel.text = text;
            if (Driving)
            {
                // Reserve a small amount of space and grow only when needed so the pill stays steady.
                const float padding = 18f, widthStep = 12f;
                float required = Mathf.Ceil((liveLabel.preferredWidth + 2f * padding) / widthStep) * widthStep;
                if (required > drivingLiveWidth)
                {
                    drivingLiveWidth = required;
                    livePill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, drivingLiveWidth);
                }
            }
        }

        private void OnMessage(StreamState.Message message) { }

        private string BatteryText()
        {
            if (phone == null) return "";
            int percent = Mathf.CeilToInt(phone.Battery * 100f);
            bool low = phone.Battery < 0.2f;
            bool hide = phone.Battery < 0.1f && Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.3f;
            string color = low ? "#E0383A" : "#E8E4D8";
            return $"      <color=#8A9094>ТЕЛЕФОН</color> <color={color}>{(hide ? "   " : percent + "%")}</color>";
        }

        private void RefreshChat()
        {
            var chat = StreamState.Chat;
            builder.Clear();
            float now = Time.unscaledTime;
            int start = Mathf.Max(0, chat.Count - ChatLines);
            for (int i = start; i < chat.Count; i++)
            {
                float age = now - chat[i].Time;
                if (age > ChatLifetime) continue;
                float alpha = Mathf.Clamp01((ChatLifetime - age) / 4f) * Mathf.Clamp01(age / 0.25f);
                int a = Mathf.RoundToInt(alpha * 255f);
                if (builder.Length > 0) builder.Append('\n');
                builder.Append("<alpha=#").Append(a.ToString("X2")).Append('>').Append(StreamState.Render(chat[i]));
            }
            string text = builder.ToString();
            if (chatLabel.text != text) chatLabel.text = text;
        }

        // ───────────────────────────── Уведомления о донатах ─────────────────────────────

        private const float PushLifetime = 5.5f, PushHeight = 96f;

        private sealed class Push
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public float Born, Y;
        }

        private readonly System.Collections.Generic.List<Push> pushes = new();
        private RectTransform pushRoot;

        /// <summary>Уведомление в стиле телефона: карточка выезжает сверху и уходит через ~5 с.</summary>
        private void ShowPush(StreamState.Message donation)
        {
            bool creepy = donation.Nick == "Anonymous";
            Color accent = creepy ? new Color32(224, 56, 58, 255) : new Color32(224, 194, 90, 255);
            RectTransform rect = UiKit.Rect(pushRoot, "Push", new Vector2(0f, 40f), new Vector2(580f, PushHeight - 10f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            var push = new Push { Rect = rect, Group = rect.gameObject.AddComponent<CanvasGroup>(), Born = Time.unscaledTime, Y = 60f };
            push.Group.alpha = 0f;

            UiKit.RoundedImage(rect, "Card", new Color32(16, 20, 25, 235), stretch: true);
            var stripe = UiKit.RoundedImage(rect, "Accent", accent);
            Anchor(stripe.rectTransform, new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(6f, PushHeight - 34f));
            var icon = UiKit.RoundedImage(rect, "Icon", accent * new Color(1f, 1f, 1f, 0.9f));
            Anchor(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(50f, 50f));
            var glyph = UiKit.Text(icon.rectTransform, "Glyph", creepy ? "?" : "+", 32f, new Color32(16, 20, 25, 255), TextAlignmentOptions.Center);
            glyph.fontStyle = FontStyles.Bold;
            UiKit.Stretch(glyph.rectTransform);

            string nick = creepy ? "Аноним" : donation.Nick;
            var title = UiKit.Text(rect, "Title", $"<b>Донат · {StreamState.Format(donation.Amount)} руб.</b>  <color=#8A9094><size=80%>от {nick}</size></color>",
                20f, accent);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(94f, -12f), new Vector2(400f, 28f));
            var when = UiKit.Text(rect, "When", "сейчас", 15f, UiKit.Muted, TextAlignmentOptions.TopRight);
            Anchor(when.rectTransform, new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(90f, 22f));
            var body = UiKit.Text(rect, "Body", donation.Text, 19f, UiKit.Ivory);
            body.overflowMode = TextOverflowModes.Ellipsis;
            body.textWrappingMode = TextWrappingModes.NoWrap;
            Anchor(body.rectTransform, new Vector2(0f, 1f), new Vector2(94f, -44f), new Vector2(460f, 28f));

            pushes.Insert(0, push);
            while (pushes.Count > 3)
            {
                Destroy(pushes[pushes.Count - 1].Rect.gameObject);
                pushes.RemoveAt(pushes.Count - 1);
            }
            audioSource.PlayOneShot(buzzClip, 0.25f);
        }

        private void AnimatePushes()
        {
            float now = Time.unscaledTime;
            for (int i = 0; i < pushes.Count; i++)
            {
                Push push = pushes[i];
                float age = now - push.Born;
                if (age > PushLifetime + 0.4f)
                {
                    Destroy(push.Rect.gameObject);
                    pushes.RemoveAt(i--);
                    continue;
                }
                float target = -i * PushHeight;
                push.Y = Mathf.Lerp(push.Y, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
                push.Rect.anchoredPosition = new Vector2(0f, push.Y);
                push.Group.alpha = Mathf.Min(Mathf.Clamp01(age / 0.25f), Mathf.Clamp01((PushLifetime + 0.4f - age) / 0.4f));
            }
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(anchor.x, anchor.y == 0.5f ? 0.5f : 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private void OnDonation(StreamState.Message donation)
        {
            if (drivingDonations != null)
            {
                drivingDonations.Enqueue(new StreamSession.Donation(donation.Nick, donation.Amount, donation.Text),
                    donation.Nick == "Anonymous");
                return;
            }
            ShowPush(donation);
            audioSource.PlayOneShot(donation.Nick == "Anonymous" ? bigClip : coinClip, donation.Nick == "Anonymous" ? 0.35f : 0.18f);
            // Большая надпись по центру — только для крупных донатов (Аноним и т.п.).
            if (donation.Amount < 10_000) return;
            alertCreepy = donation.Nick == "Anonymous";
            alertTitle.text = $"DONATE  {StreamState.Format(donation.Amount)} руб.";
            alertTitle.color = alertCreepy ? new Color32(224, 56, 58, 255) : new Color32(224, 194, 90, 255);
            string nick = alertCreepy ? "Аноним" : donation.Nick;
            alertText.text = $"{nick}: «{donation.Text}»";
            alertAt = Time.unscaledTime;
        }

        private void AnimateAlert()
        {
            float age = Time.unscaledTime - alertAt;
            const float hold = 4.5f;
            alertGroup.alpha = age < 0.25f ? age / 0.25f : age < hold ? 1f : Mathf.Clamp01(1f - (age - hold) / 0.6f);
            float pop = age < 0.25f ? Mathf.Lerp(1.15f, 1f, age / 0.25f) : 1f;
            alertRect.localScale = Vector3.one * pop;
            alertRect.anchoredPosition = new Vector2(alertCreepy && age < hold ? Random.Range(-3f, 3f) : 0f, -240f);
        }

        private void BuildUi()
        {
            canvas = UiKit.Canvas("Stream Overlay", 110);
            group = canvas.GetComponent<CanvasGroup>();

            livePill = UiKit.Rect(canvas.transform, "Live", new Vector2(-40f, -36f), new Vector2(640f, 50f),
                new Vector2(1f, 1f), new Vector2(1f, 1f));
            UiKit.RoundedImage(livePill, "Background", new Color32(12, 15, 19, 200), stretch: true);
            liveLabel = UiKit.Text(livePill, "Label", "", 20f, UiKit.Ivory, TextAlignmentOptions.Center);
            liveLabel.textWrappingMode = TextWrappingModes.NoWrap;
            UiKit.Stretch(liveLabel.rectTransform);

            RectTransform chat = UiKit.Rect(canvas.transform, "Chat", new Vector2(-40f, -100f), new Vector2(500f, 330f),
                new Vector2(1f, 1f), new Vector2(1f, 1f));
            chatGroup = chat.gameObject.AddComponent<CanvasGroup>();
            var shade = UiKit.RoundedImage(chat, "Shade", new Color(0f, 0f, 0f, 0.28f), stretch: true);
            shade.raycastTarget = false;
            chatLabel = UiKit.Text(chat, "Lines", "", 19f, new Color32(222, 222, 214, 255), TextAlignmentOptions.BottomLeft);
            chatLabel.lineSpacing = 6f;
            chatLabel.overflowMode = TextOverflowModes.Truncate;
            UiKit.Stretch(chatLabel.rectTransform, 14f);

            alertRect = UiKit.Rect(canvas.transform, "Donation", new Vector2(0f, -240f), new Vector2(900f, 110f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            pushRoot = UiKit.Rect(canvas.transform, "Pushes", new Vector2(0f, -18f), new Vector2(600f, 300f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            alertGroup = alertRect.gameObject.AddComponent<CanvasGroup>();
            alertGroup.alpha = 0f;
            alertTitle = UiKit.Text(alertRect, "Amount", "", 40f, UiKit.Accent, TextAlignmentOptions.Top);
            alertTitle.characterSpacing = 4f;
            alertTitle.fontStyle = FontStyles.Bold;
            Place(alertTitle.rectTransform, new Vector2(0f, 0f), new Vector2(900f, 52f));
            alertText = UiKit.Text(alertRect, "Message", "", 24f, UiKit.Ivory, TextAlignmentOptions.Top);
            Place(alertText.rectTransform, new Vector2(0f, -54f), new Vector2(900f, 56f));
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        /// <summary>Вибрация телефона: два коротких гудка ~150 Гц.</summary>
        private static AudioClip Buzz()
        {
            const int rate = 44100;
            int samples = (int)(rate * 0.42f);
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                bool on = t < 0.16f || (t > 0.24f && t < 0.4f);
                float rattle = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 150f * t)) * 0.5f + Mathf.Sin(2f * Mathf.PI * 300f * t) * 0.3f;
                data[i] = on ? rattle * 0.35f : 0f;
            }
            var clip = AudioClip.Create("Buzz", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Tones(string name, float[] notes, float noteLength)
        {
            const int rate = 44100;
            int perNote = (int)(rate * noteLength);
            int samples = perNote * notes.Length + rate / 4;
            var data = new float[samples];
            for (int n = 0; n < notes.Length; n++)
                for (int i = n * perNote; i < samples; i++)
                {
                    float t = (i - n * perNote) / (float)rate;
                    data[i] += Mathf.Sin(2f * Mathf.PI * notes[n] * t) * Mathf.Min(1f, t * 300f) * Mathf.Exp(-t * 9f) * 0.3f;
                }
            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
