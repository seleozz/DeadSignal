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

        [SerializeField, Min(1f)] private float cabinRadius = 4.5f;

        /// <summary>Эфир идёт из машины (другие реплики чата).</summary>
        public bool Driving { get; set; }
        /// <summary>Спрятать плашку LIVE и донаты во время катсцены, оставив чат.</summary>
        public bool HideLiveStatus { get; set; }

        private FirstPersonController player;
        private Flashlight flashlight;
        private PlayerHealth health;
        private PlayerInventory inventory;
        private PhoneScreen phone;
        private Transform cabin;

        private Canvas canvas;
        private CanvasGroup group, liveGroup, chatGroup;
        private TextMeshProUGUI liveLabel, chatLabel;
        private RectTransform livePill;
        private float drivingLiveWidth;
        private DonationAlertOverlay donationAlerts;
        private NorthwellSkin donationSkin;
        private AudioSource audioSource;
        private AudioClip donationChime;

        private bool lastFlashlight;
        private float lastHealth;
        private int lastDay, lastItemCount;
        private bool wasInCabin, usedThisFrame;
        private StreamState.Message lastChatMessage;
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
            donationChime = Resources.Load<AudioClip>("Computer/PCDonationAlert");

            lastFlashlight = flashlight != null && flashlight.IsOn;
            lastHealth = health != null ? health.Current : 0f;
            lastDay = GameClock.Day;
            lastItemCount = TotalItems();
        }

        private void OnEnable()
        {
            StreamState.DonationReceived += OnDonation;
            if (inventory != null)
            {
                inventory.Changed += OnInventoryChanged;
                inventory.Used += OnItemUsed;
            }
        }

        private void OnDisable()
        {
            StreamState.DonationReceived -= OnDonation;
            donationAlerts?.Clear();
            if (inventory != null)
            {
                inventory.Changed -= OnInventoryChanged;
                inventory.Used -= OnItemUsed;
            }
        }

        private void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void Start() => phone = GetComponent<PhoneScreen>();

        internal void UseDonationAnimation(NorthwellSkin skin) => donationSkin = skin;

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

            bool hidden = (player != null && player.IsInputBlocked) || (health != null && health.IsDead);
            group.alpha = Mathf.MoveTowards(group.alpha, hidden ? 0f : 1f, Time.unscaledDeltaTime * 5f);
            liveGroup.alpha = Mathf.MoveTowards(liveGroup.alpha, HideLiveStatus ? 0f : 1f, Time.unscaledDeltaTime * 5f);
            chatGroup.alpha = Mathf.MoveTowards(chatGroup.alpha, context.PhoneOpen ? 0f : 1f, Time.unscaledDeltaTime * 6f);

            RefreshLive();
            RefreshChat();
            if (!Driving || (!hidden && !HideLiveStatus)) donationAlerts?.Advance(Time.unscaledDeltaTime);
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
            var latest = chat.Count == 0 ? null : chat[chat.Count - 1];
            if (latest == lastChatMessage) return;
            lastChatMessage = latest;

            // При переносах убираем старые реплики целиком, чтобы TMP не обрезал новые.
            Rect bounds = chatLabel.rectTransform.rect;
            int start = Mathf.Max(0, chat.Count - ChatLines);
            string text;
            do
            {
                builder.Clear();
                for (int i = start; i < chat.Count; i++)
                {
                    if (builder.Length > 0) builder.Append('\n');
                    builder.Append(StreamState.Render(chat[i]));
                }
                text = builder.ToString();
                start++;
            } while (start < chat.Count && chatLabel.GetPreferredValues(text, bounds.width, Mathf.Infinity).y > bounds.height);
            chatLabel.text = text;
        }

        // ───────────────────────────── Уведомления о донатах ─────────────────────────────

        private void OnDonation(StreamState.Message donation)
        {
            bool anonymous = donation.Nick == "Anonymous";
            string donor = anonymous ? "Аноним" : donation.Nick;
            donationAlerts ??= CreateDonationAlerts();
            donationAlerts.Enqueue(new StreamSession.Donation(donor, donation.Amount, donation.Text), anonymous);
        }

        private void BuildUi()
        {
            canvas = UiKit.Canvas("Stream Overlay", 110);
            group = canvas.GetComponent<CanvasGroup>();

            RectTransform liveUi = UiKit.Rect(canvas.transform, "Live Status", Vector2.zero, Vector2.zero);
            UiKit.Stretch(liveUi);
            liveGroup = liveUi.gameObject.AddComponent<CanvasGroup>();
            livePill = UiKit.Rect(liveUi, "Live", new Vector2(-40f, -36f), new Vector2(640f, 50f),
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
        }

        private DonationAlertOverlay CreateDonationAlerts()
        {
            TMP_FontAsset font = donationSkin != null && donationSkin.font != null ? donationSkin.font : UiKit.Font;
            AudioClip chime = donationSkin != null && donationSkin.donation != null ? donationSkin.donation : donationChime;
            return new DonationAlertOverlay((RectTransform)liveGroup.transform, font,
                donation => $"{donation.Donor} — {DonationAlertOverlay.FormatAmount(donation.Amount)}",
                story =>
                {
                    var clip = GameplayAudio.Donation(story, chime);
                    if (clip != null)
                        audioSource.PlayOneShot(clip, story ? .46f : .28f);
                });
        }
    }
}
