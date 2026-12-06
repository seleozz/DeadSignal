using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// «Рюкзак» стримера. Оформлен как часть трансляции: плашка LIVE со зрителями,
    /// предмет снимается «на камеру» (видоискатель с REC), чат комментирует выбранный предмет,
    /// самочувствие — пульс и реплика героя.
    /// Tab / I — открыть/закрыть. Пока открыт — игра на паузе.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerInventory))]
    public sealed class InventoryScreen : MonoBehaviour
    {
        private const int Columns = 5;
        private const float CardWidth = 124f, CardHeight = 142f, CardGap = 12f;
        private const int ChatLines = 9;

        private static readonly Color Cyan = new Color32(98, 196, 237, 255);
        private static readonly Color LiveRed = new Color32(224, 56, 58, 255);
        private static readonly Color CardEmpty = new Color32(15, 19, 23, 235);
        private static readonly Color CardFilled = new Color32(23, 30, 37, 245);
        private static readonly Color CardBack = new Color32(12, 15, 19, 245);

        [SerializeField] private Key toggleKey = Key.Tab;
        [SerializeField] private Key alternateKey = Key.I;
        [SerializeField] private bool pauseGame = true;

        private PlayerInventory inventory;
        private FirstPersonController player;
        private PlayerHealth health;
        private ItemPreviewStage stage;

        private Canvas canvas;
        private CanvasGroup group;
        private RectTransform content;
        private SlotView[] slotViews;
        private TextMeshProUGUI capacityLabel, liveLabel, nameLabel, categoryLabel, descriptionLabel, moodLabel, pulseLabel, healthValue, timecode;
        private RectTransform healthFill, staminaFill;
        private Image healthFillImage, heartDot, recDot;
        private RawImage previewImage;
        private RectTransform previewRect;
        private ActionButton useButton, dropButton;
        private readonly TextMeshProUGUI[] chatLabels = new TextMeshProUGUI[ChatLines];
        private readonly List<string> chatQueue = new();
        private float chatTimer;
        private int chatShown;

        private bool open;
        private int selected;
        private float previousTimeScale = 1f;
        private float openedAt;
        private float recTime;
        private float beatPhase;
        private float lastClickTime = -1f;
        private int lastClickIndex = -1;
        private bool draggingPreview;
        private int confirmDrop = -1;
        private RectTransform confirmPanel;
        private TextMeshProUGUI confirmText;
        private ActionButton confirmYes, confirmNo;

        public bool IsOpen => open;

        private sealed class SlotView
        {
            public RectTransform Rect;
            public Image Card, Border;
            public RawImage Icon;
            public TextMeshProUGUI Count, Name;
        }

        private sealed class ActionButton
        {
            public RectTransform Rect;
            public Image Background;
            public TextMeshProUGUI Label;
            public bool Enabled;
        }

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            player = GetComponent<FirstPersonController>();
            health = GetComponent<PlayerHealth>();
            stage = ItemPreviewStage.Create();
            stage.SetActive(false);
            BuildUi();
            canvas.gameObject.SetActive(false);
            inventory.Changed += OnInventoryChanged;
        }

        private void OnDestroy()
        {
            if (inventory != null) inventory.Changed -= OnInventoryChanged;
            if (open) Time.timeScale = previousTimeScale;
            if (stage != null) Destroy(stage.gameObject);
            if (canvas != null) Destroy(canvas.gameObject);
        }

        private void OnInventoryChanged()
        {
            if (open) Refresh(rebuildChat: true);
        }

        private void LateUpdate()
        {
            var keyboard = Keyboard.current;
            bool toggle = keyboard != null && (keyboard[toggleKey].wasPressedThisFrame || keyboard[alternateKey].wasPressedThisFrame);

            if (!open)
            {
                if (toggle && player.HasGameplayFocus && (health == null || !health.IsDead))
                    Open();
                return;
            }

            float dt = Time.unscaledDeltaTime;
            if (health != null && health.IsDead)
            {
                Close();
                return;
            }

            if (confirmDrop >= 0)
            {
                // Открыто предупреждение «выкинуть навсегда?» — остальное управление ждёт ответа.
                AnimateOpen();
                HandleConfirm(keyboard, toggle);
                UpdateStatus(dt);
                UpdateCamera(dt);
                UpdateChat(dt);
                return;
            }

            if (toggle || keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                Close();
                return;
            }

            AnimateOpen();
            HandleKeyboard(keyboard);
            HandleMouse();
            UpdateStatus(dt);
            UpdateCamera(dt);
            UpdateChat(dt);
        }

        public void Open()
        {
            if (open) return;
            open = true;
            player.SetGameplayInputBlocked(true);
            if (pauseGame)
            {
                previousTimeScale = Time.timeScale;
                Time.timeScale = 0f;
            }
            canvas.gameObject.SetActive(true);
            openedAt = Time.unscaledTime;
            group.alpha = 0f;
            stage.SetActive(true);
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, inventory.Capacity - 1));
            Refresh(rebuildChat: true);
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            draggingPreview = false;
            SetConfirm(-1);
            if (pauseGame) Time.timeScale = previousTimeScale;
            canvas.gameObject.SetActive(false);
            stage.SetActive(false);
            if (health == null || !health.IsDead)
                player.SetGameplayInputBlocked(false);
        }

        // ───────────────────────────── Input ─────────────────────────────

        private void HandleKeyboard(Keyboard keyboard)
        {
            if (keyboard == null) return;
            int move = 0;
            if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) move = 1;
            else if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) move = -1;
            else if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) move = Columns;
            else if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) move = -Columns;
            if (move != 0)
                Select(Mathf.Clamp(selected + move, 0, inventory.Capacity - 1));

            if (keyboard.eKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)
                UseSelected();
            else if (keyboard.xKey.wasPressedThisFrame || keyboard.deleteKey.wasPressedThisFrame)
                DropSelected();
        }

        private void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 position = mouse.position.ReadValue();
            bool click = mouse.leftButton.wasPressedThisFrame;

            if (draggingPreview)
            {
                if (mouse.leftButton.isPressed) stage.Rotate(mouse.delta.ReadValue() * 0.4f);
                else draggingPreview = false;
                return;
            }

            for (int i = 0; i < slotViews.Length; i++)
            {
                if (!UiKit.Contains(slotViews[i].Rect, position)) continue;
                if (mouse.delta.ReadValue().sqrMagnitude > 0.01f || click) Select(i);
                if (click)
                {
                    if (lastClickIndex == i && Time.unscaledTime - lastClickTime < 0.35f) UseSelected();
                    lastClickIndex = i;
                    lastClickTime = Time.unscaledTime;
                }
                return;
            }

            if (!click) return;
            if (UiKit.Contains(previewRect, position)) draggingPreview = true;
            else if (useButton.Enabled && UiKit.Contains(useButton.Rect, position)) UseSelected();
            else if (dropButton.Enabled && UiKit.Contains(dropButton.Rect, position)) DropSelected();
        }

        private void Select(int index)
        {
            if (index == selected) return;
            selected = index;
            RefreshSelection(rebuildChat: true);
        }

        private void UseSelected()
        {
            if (selected >= inventory.Slots.Count) return;
            string reaction = inventory.Use(selected);
            if (!string.IsNullOrWhiteSpace(reaction)) player.ShowThought(reaction, 2.6f);
        }

        /// <summary>Сначала предупреждение: выкинутый предмет удаляется навсегда.</summary>
        private void DropSelected()
        {
            if (selected >= inventory.Slots.Count) return;
            var slot = inventory.Slots[selected];
            if (slot.Item.Category == ItemCategory.KeyItem)
            {
                player.ShowThought("Нет. Это может пригодиться.", 2.4f);
                return;
            }
            SetConfirm(selected);
        }

        private void ConfirmDrop()
        {
            int index = confirmDrop;
            SetConfirm(-1);
            if (index < 0 || index >= inventory.Slots.Count) return;
            string name = inventory.Slots[index].Item.DisplayName;
            if (inventory.Drop(index)) player.ShowThought($"Выкинул: {name}. Назад уже не вернуть.", 2.4f);
        }

        private void SetConfirm(int index)
        {
            confirmDrop = index;
            if (confirmPanel == null) return;
            confirmPanel.gameObject.SetActive(index >= 0);
            if (index < 0 || index >= inventory.Slots.Count) return;
            var slot = inventory.Slots[index];
            string amount = slot.Count > 1 ? $" (все {slot.Count} шт.)" : "";
            confirmText.text = $"Выкинуть «{slot.Item.DisplayName}»{amount}?\n" +
                               "<size=75%><color=#E0383A>Предмет исчезнет навсегда — подобрать его обратно не получится.</color></size>";
        }

        private void HandleConfirm(Keyboard keyboard, bool toggle)
        {
            if (keyboard != null)
            {
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame || keyboard.yKey.wasPressedThisFrame)
                {
                    ConfirmDrop();
                    return;
                }
                if (toggle || keyboard.escapeKey.wasPressedThisFrame || keyboard.xKey.wasPressedThisFrame ||
                    keyboard.nKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame)
                {
                    SetConfirm(-1);
                    return;
                }
            }
            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            Vector2 position = mouse.position.ReadValue();
            if (UiKit.Contains(confirmYes.Rect, position)) ConfirmDrop();
            else if (UiKit.Contains(confirmNo.Rect, position) || !UiKit.Contains(confirmPanel, position)) SetConfirm(-1);
        }

        // ───────────────────────────── Refresh ─────────────────────────────

        private void Refresh(bool rebuildChat)
        {
            for (int i = 0; i < slotViews.Length; i++)
            {
                SlotView view = slotViews[i];
                bool filled = i < inventory.Slots.Count;
                view.Icon.enabled = filled;
                view.Count.text = string.Empty;
                view.Name.text = string.Empty;
                view.Card.color = filled ? CardFilled : CardEmpty;
                if (!filled) continue;
                var slot = inventory.Slots[i];
                view.Icon.texture = stage.GetIcon(slot.Template);
                view.Icon.color = slot.Template != null ? Color.white : new Color(1f, 1f, 1f, 0f);
                view.Name.text = slot.Item.DisplayName;
                if (slot.Count > 1) view.Count.text = "×" + slot.Count;
            }
            capacityLabel.text = $"место в рюкзаке: {inventory.Slots.Count} / {inventory.Capacity}";
            liveLabel.text = $"<color=#E0383A>●</color> LIVE     <color=#8A9094>ЗРИТЕЛЕЙ</color> {StreamState.ViewersText}     " +
                             $"<color=#8A9094>ДЕНЬ</color> {GameClock.Day}  ·  {GameClock.TimeText}";
            RefreshSelection(rebuildChat);
            UpdateStatus(0f);
        }

        private void RefreshSelection(bool rebuildChat)
        {
            for (int i = 0; i < slotViews.Length; i++)
            {
                bool isSelected = i == selected;
                slotViews[i].Border.enabled = isSelected;
                slotViews[i].Rect.localScale = Vector3.one * (isSelected ? 1.05f : 1f);
            }

            bool filled = selected < inventory.Slots.Count;
            var slot = filled ? inventory.Slots[selected] : null;
            nameLabel.text = filled ? slot.Item.DisplayName : "";
            categoryLabel.text = filled ? slot.Item.CategoryName.ToUpperInvariant() + (slot.Count > 1 ? $"   ·   ×{slot.Count}" : "") : "";
            descriptionLabel.text = filled ? slot.Item.Description : "<color=#5E666A>Пусто. Тут может лежать что-нибудь полезное.</color>";
            stage.SetPreview(filled ? slot.Template : null, filled ? slot.Item.PreviewRotation : Vector3.zero);
            previewImage.enabled = filled && slot.Template != null;
            recTime = 0f;

            SetButton(useButton, filled && slot.Item.IsUsable);
            SetButton(dropButton, filled && slot.Item.Category != ItemCategory.KeyItem);
            if (rebuildChat) BuildChat(slot?.Item);
        }

        private static void SetButton(ActionButton button, bool enabled)
        {
            button.Enabled = enabled;
            button.Label.color = enabled ? UiKit.Ivory : new Color32(80, 86, 90, 255);
            button.Background.color = enabled ? new Color32(30, 40, 48, 245) : new Color32(16, 20, 24, 210);
        }

        private void AnimateOpen()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.18f);
            float k = t * t * (3f - 2f * t);
            group.alpha = k;
            content.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, k);
        }

        private void UpdateStatus(float deltaTime)
        {
            float hp = health != null ? health.Normalized : 1f;
            PlayerHealth.HealthStatus status = health != null ? health.Status : PlayerHealth.HealthStatus.Fine;
            Color color = PlayerHealth.StatusColor(status);

            moodLabel.text = status switch
            {
                PlayerHealth.HealthStatus.Fine => "«Жить можно.»",
                PlayerHealth.HealthStatus.Caution => "«Мне нехорошо...»",
                _ => "«Я сейчас отключусь.»",
            };
            moodLabel.color = color;
            healthValue.text = health != null ? $"{Mathf.CeilToInt(health.Current)} / {Mathf.CeilToInt(health.Max)}" : "";
            SetFill(healthFill, hp);
            healthFillImage.color = color;
            SetFill(staminaFill, player.Stamina);

            float bpm = (status == PlayerHealth.HealthStatus.Fine ? 72f : status == PlayerHealth.HealthStatus.Caution ? 98f : 126f)
                        + (1f - player.Stamina) * 30f;
            pulseLabel.text = $"{Mathf.RoundToInt(bpm)}";
            beatPhase += deltaTime * bpm / 60f;
            float beat = Mathf.Pow(1f - (beatPhase - Mathf.Floor(beatPhase)), 5f);
            heartDot.color = Color.Lerp(color * 0.5f, color, beat);
            heartDot.rectTransform.localScale = Vector3.one * (1f + beat * 0.35f);
        }

        private static void SetFill(RectTransform fill, float value)
        {
            fill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
            fill.offsetMax = Vector2.zero;
        }

        private void UpdateCamera(float deltaTime)
        {
            recTime += deltaTime;
            int seconds = Mathf.FloorToInt(recTime);
            timecode.text = $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";
            recDot.enabled = Mathf.Repeat(Time.unscaledTime, 1f) < 0.6f;
        }

        // ───────────────────────────── Chat ─────────────────────────────

        private static readonly string[] Nicks = { "Max228", "Lera", "ghosthunter", "stalker_77", "Nika_R", "kotik_off", "dimon_rf", "xX_Sanya_Xx" };
        private static readonly string[] NickColors = { "#62C4ED", "#C9A46A", "#9FD37E", "#E08A5A", "#C38AE8", "#E0C25A" };
        private static readonly string[] GeneralLines = { "лут!", "бери, пригодится", "ну хоть что-то", "покажи поближе", "ахаха ну и рюкзак", "собирай всё подряд" };
        private static readonly string[] MedicineLines = { "не трать сразу!!", "лечись только когда совсем плохо", "береги это", "о, медицина подъехала", "это на чёрный день" };
        private static readonly string[] SupplyLines = { "покушай хоть", "срок годности чекни", "это точно можно есть?", "вода норм тема", "попей, ты бледный" };
        private static readonly string[] ToolLines = { "батарейки — топ", "фонарик не забывай", "ночью пригодится", "запасливый" };
        private static readonly string[] KeyLines = { "прочитай ещё раз", "это реально важно", "чел, это не шутки", "кто это вообще писал", "НЕ ОТВЕЧАЙ если позовут" };
        private static readonly string[] EmptyLines = { "место ещё есть", "пустовато", "надо больше лута", "а где всё?" };
        private static readonly (string nick, string text)[] CreepyLines =
        {
            ("MAMA", "возвращайся домой"),
            ("???", "мы видим тебя с этой стороны"),
            ("MODERATOR", "[сообщение удалено]"),
            ("ghost", "оно в рюкзаке не поместится"),
        };

        private string[] chatPool = EmptyLines;
        private readonly System.Random chatRandom = new();
        private bool chatPrimed;

        /// <summary>Тема чата зависит от выбранного предмета, но сам чат не сбрасывается — просто идёт дальше.</summary>
        private void BuildChat(InventoryItem item)
        {
            string[] pool = item == null ? EmptyLines : item.Category switch
            {
                ItemCategory.Medicine => MedicineLines,
                ItemCategory.Supplies => SupplyLines,
                ItemCategory.Tools => ToolLines,
                ItemCategory.KeyItem => KeyLines,
                _ => GeneralLines,
            };
            bool changed = pool != chatPool;
            chatPool = pool;
            if (!chatPrimed)
            {
                chatPrimed = true;
                for (int i = 0; i < ChatLines; i++) PushChat(NextChatLine());
                chatTimer = 0.6f;
            }
            else if (changed && chatTimer > 0.35f)
                chatTimer = 0.35f; // быстрее отреагировать на новый предмет
        }

        private string NextChatLine()
        {
            var random = chatRandom;
            double roll = random.NextDouble();
            if (roll < 0.06)
            {
                var (creepyNick, text) = CreepyLines[random.Next(CreepyLines.Length)];
                return $"<color=#E0383A>{creepyNick}</color>  <color=#C9B8B8>{text}</color>";
            }
            // Иногда пробрасываем живой чат стрима.
            if (roll < 0.3 && StreamState.Chat.Count > 0)
                return StreamState.Render(StreamState.Chat[random.Next(StreamState.Chat.Count)]);
            string[] source = roll < 0.55 ? GeneralLines : chatPool;
            string nick = Nicks[random.Next(Nicks.Length)];
            string color = NickColors[random.Next(NickColors.Length)];
            return $"<color={color}>{nick}</color>  {source[random.Next(source.Length)]}";
        }

        private void PushChat(string line)
        {
            // Новые сообщения снизу, старые поднимаются.
            for (int i = 0; i < ChatLines - 1; i++) chatLabels[i].text = chatLabels[i + 1].text;
            chatLabels[ChatLines - 1].text = line;
        }

        private void UpdateChat(float deltaTime)
        {
            chatTimer -= deltaTime;
            if (chatTimer > 0f) return;
            chatTimer = 0.45f + (float)chatRandom.NextDouble() * 0.9f;
            PushChat(NextChatLine());
        }

        // ───────────────────────────── Build UI ─────────────────────────────

        private void BuildUi()
        {
            canvas = UiKit.Canvas("Backpack Screen", short.MaxValue - 30);
            group = canvas.GetComponent<CanvasGroup>();
            UiKit.Image(canvas.transform, "Dim", new Color(0.01f, 0.014f, 0.02f, 0.9f), stretch: true);
            var vignette = UiKit.Image(canvas.transform, "Vignette", new Color(0f, 0f, 0f, 0.7f), stretch: true);
            vignette.sprite = UiKit.RadialVignette;
            // Тонкие горизонтальные «сканлайны» как у записи с камеры.
            for (int i = 0; i < 54; i++)
            {
                var line = UiKit.Image(canvas.transform, "Scanline", new Color(1f, 1f, 1f, 0.012f));
                Place(line.rectTransform, new Vector2(0f, 540f - i * 20f), new Vector2(1920f, 2f), new Vector2(0.5f, 0.5f));
            }

            content = UiKit.Rect(canvas.transform, "Content", Vector2.zero, new Vector2(1920f, 1080f));
            Transform root = content;

            var title = UiKit.Text(root, "Title", "РЮКЗАК", 46f, UiKit.Ivory);
            title.characterSpacing = 10f;
            Place(title.rectTransform, new Vector2(-840f, 478f), new Vector2(700f, 64f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f));
            var subtitle = UiKit.Text(root, "Subtitle", "всё, что я взял с собой", 21f, UiKit.Muted);
            subtitle.fontStyle = FontStyles.Italic;
            Place(subtitle.rectTransform, new Vector2(-838f, 420f), new Vector2(700f, 34f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f));

            RectTransform livePill = UiKit.Rect(root, "Live", new Vector2(840f, 466f), new Vector2(560f, 52f), new Vector2(0.5f, 0.5f), new Vector2(1f, 1f));
            UiKit.RoundedImage(livePill, "Background", new Color32(20, 26, 32, 240), stretch: true);
            liveLabel = UiKit.Text(livePill, "Label", "", 20f, UiKit.Ivory, TextAlignmentOptions.Center);
            liveLabel.characterSpacing = 3f;
            UiKit.Stretch(liveLabel.rectTransform);

            var rule = UiKit.Image(root, "Rule", new Color32(40, 50, 58, 255));
            Place(rule.rectTransform, new Vector2(0f, 384f), new Vector2(1680f, 1f), new Vector2(0.5f, 0.5f));

            BuildStatusCard(root);
            BuildChatCard(root);
            BuildGrid(root);
            BuildCamera(root);

            var hints = UiKit.Text(root, "Hints",
                "<color=#62C4ED>E</color>  использовать        <color=#62C4ED>X</color>  выкинуть навсегда        <color=#62C4ED>WASD / стрелки</color>  выбор        " +
                "<color=#62C4ED>тяни ЛКМ</color>  повернуть в камере        <color=#62C4ED>Tab</color>  закрыть",
                19f, UiKit.Muted, TextAlignmentOptions.Center);
            Place(hints.rectTransform, new Vector2(0f, -478f), new Vector2(1680f, 36f), new Vector2(0.5f, 0.5f));

            BuildConfirm(root);
        }

        /// <summary>Предупреждение перед удалением предмета.</summary>
        private void BuildConfirm(Transform root)
        {
            confirmPanel = UiKit.Rect(root, "Confirm Drop", Vector2.zero, new Vector2(1920f, 1080f));
            UiKit.Image(confirmPanel, "Shade", new Color(0f, 0f, 0f, 0.72f), stretch: true);
            RectTransform card = UiKit.Rect(confirmPanel, "Card", Vector2.zero, new Vector2(760f, 280f));
            UiKit.RoundedImage(card, "Border", LiveRed, stretch: true);
            var inner = UiKit.RoundedImage(card, "Background", CardBack);
            UiKit.Stretch(inner.rectTransform, 2f);
            var caption = UiKit.Text(card, "Caption", "ВНИМАНИЕ", 17f, LiveRed, TextAlignmentOptions.Center);
            caption.characterSpacing = 8f;
            Place(caption.rectTransform, new Vector2(0f, -26f), new Vector2(700f, 26f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            confirmText = UiKit.Text(card, "Text", "", 28f, UiKit.Ivory, TextAlignmentOptions.Center);
            Place(confirmText.rectTransform, new Vector2(0f, -62f), new Vector2(700f, 110f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            confirmYes = Button(card, "ВЫКИНУТЬ", "E", new Vector2(-244f, -60f));
            confirmYes.Background.color = new Color32(92, 28, 30, 245);
            confirmNo = Button(card, "ОСТАВИТЬ", "ESC", new Vector2(12f, -60f));
            confirmPanel.gameObject.SetActive(false);
        }

        private void BuildStatusCard(Transform root)
        {
            RectTransform card = UiKit.Rect(root, "Status", new Vector2(-640f, 205f), new Vector2(400f, 300f));
            UiKit.RoundedImage(card, "Background", CardBack, stretch: true);

            var caption = UiKit.Text(card, "Caption", "САМОЧУВСТВИЕ", 17f, UiKit.Muted);
            caption.characterSpacing = 7f;
            Place(caption.rectTransform, new Vector2(26f, -22f), new Vector2(300f, 26f), new Vector2(0f, 1f), new Vector2(0f, 1f));

            heartDot = UiKit.RoundedImage(card, "Heart", UiKit.Fine);
            Place(heartDot.rectTransform, new Vector2(34f, -84f), new Vector2(18f, 18f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f));
            pulseLabel = UiKit.Text(card, "Pulse", "72", 58f, UiKit.Ivory, TextAlignmentOptions.Left);
            Place(pulseLabel.rectTransform, new Vector2(54f, -52f), new Vector2(140f, 66f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            var unit = UiKit.Text(card, "Unit", "уд/мин", 18f, UiKit.Muted, TextAlignmentOptions.Left);
            Place(unit.rectTransform, new Vector2(150f, -82f), new Vector2(120f, 30f), new Vector2(0f, 1f), new Vector2(0f, 1f));

            moodLabel = UiKit.Text(card, "Mood", "", 24f, UiKit.Fine);
            moodLabel.fontStyle = FontStyles.Italic;
            Place(moodLabel.rectTransform, new Vector2(26f, -128f), new Vector2(350f, 36f), new Vector2(0f, 1f), new Vector2(0f, 1f));

            (healthFill, healthFillImage) = Bar(card, "Health", "ЗДОРОВЬЕ", -180f, out healthValue);
            (staminaFill, _) = Bar(card, "Stamina", "ДЫХАЛКА", -232f, out _);
        }

        private (RectTransform fill, Image fillImage) Bar(Transform card, string name, string caption, float y, out TextMeshProUGUI value)
        {
            var label = UiKit.Text(card, name + "Caption", caption, 15f, UiKit.Muted);
            label.characterSpacing = 5f;
            Place(label.rectTransform, new Vector2(26f, y), new Vector2(240f, 22f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            value = UiKit.Text(card, name + "Value", "", 15f, UiKit.Muted, TextAlignmentOptions.TopRight);
            Place(value.rectTransform, new Vector2(-26f, y), new Vector2(140f, 22f), new Vector2(1f, 1f), new Vector2(1f, 1f));

            var back = UiKit.RoundedImage(card, name + "Back", new Color32(6, 8, 10, 255));
            Place(back.rectTransform, new Vector2(26f, y - 26f), new Vector2(348f, 10f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            var fill = UiKit.RoundedImage(back.transform, name + "Fill", Cyan);
            RectTransform rect = fill.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return (rect, fill);
        }

        private void BuildChatCard(Transform root)
        {
            RectTransform card = UiKit.Rect(root, "Chat", new Vector2(-640f, -195f), new Vector2(400f, 380f));
            UiKit.RoundedImage(card, "Background", CardBack, stretch: true);
            var caption = UiKit.Text(card, "Caption", "ЧАТ ТРАНСЛЯЦИИ", 17f, UiKit.Muted);
            caption.characterSpacing = 7f;
            Place(caption.rectTransform, new Vector2(26f, -22f), new Vector2(300f, 26f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            var live = UiKit.Text(card, "Live", "<color=#E0383A>●</color> live", 15f, UiKit.Muted, TextAlignmentOptions.TopRight);
            Place(live.rectTransform, new Vector2(-26f, -24f), new Vector2(120f, 24f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            var divider = UiKit.Image(card, "Divider", new Color32(36, 44, 52, 255));
            Place(divider.rectTransform, new Vector2(26f, -60f), new Vector2(348f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));

            for (int i = 0; i < ChatLines; i++)
            {
                chatLabels[i] = UiKit.Text(card, "Line " + i, "", 15f, new Color32(206, 206, 198, 255));
                chatLabels[i].textWrappingMode = TextWrappingModes.Normal;
                chatLabels[i].overflowMode = TextOverflowModes.Ellipsis;
                Place(chatLabels[i].rectTransform, new Vector2(26f, -72f - i * 33f), new Vector2(348f, 32f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            }
        }

        private void BuildGrid(Transform root)
        {
            int rows = Mathf.CeilToInt(inventory.Capacity / (float)Columns);
            float width = Columns * CardWidth + (Columns - 1) * CardGap;
            float height = rows * CardHeight + (rows - 1) * CardGap;
            RectTransform grid = UiKit.Rect(root, "Grid", new Vector2(-60f, 18f), new Vector2(width, height));

            slotViews = new SlotView[inventory.Capacity];
            for (int i = 0; i < slotViews.Length; i++)
            {
                int column = i % Columns, row = i / Columns;
                RectTransform rect = UiKit.Rect(grid, "Slot " + i,
                    new Vector2(column * (CardWidth + CardGap) + CardWidth * 0.5f, -row * (CardHeight + CardGap) - CardHeight * 0.5f),
                    new Vector2(CardWidth, CardHeight), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f));
                var border = UiKit.RoundedImage(rect, "Border", Cyan);
                UiKit.Stretch(border.rectTransform, -3f);
                var card = UiKit.RoundedImage(rect, "Card", CardEmpty, stretch: true);
                var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                icon.transform.SetParent(rect, false);
                Place(icon.rectTransform, new Vector2(0f, -6f), new Vector2(CardWidth - 16f, CardWidth - 16f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
                icon.raycastTarget = false;
                var name = UiKit.Text(rect, "Name", "", 14f, new Color32(176, 182, 184, 255), TextAlignmentOptions.Center);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                Place(name.rectTransform, new Vector2(0f, 6f), new Vector2(CardWidth - 12f, 22f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
                var count = UiKit.Text(rect, "Count", "", 18f, Cyan, TextAlignmentOptions.TopRight);
                Place(count.rectTransform, new Vector2(-8f, -6f), new Vector2(60f, 26f), new Vector2(1f, 1f), new Vector2(1f, 1f));
                slotViews[i] = new SlotView { Rect = rect, Card = card, Border = border, Icon = icon, Count = count, Name = name };
            }

            capacityLabel = UiKit.Text(root, "Capacity", "", 17f, UiKit.Muted, TextAlignmentOptions.TopRight);
            Place(capacityLabel.rectTransform, new Vector2(-60f + width * 0.5f, 18f - height * 0.5f - 14f), new Vector2(400f, 28f),
                new Vector2(0.5f, 0.5f), new Vector2(1f, 1f));
        }

        /// <summary>Превью предмета как кадр с камеры телефона: уголки видоискателя, REC, таймкод.</summary>
        private void BuildCamera(Transform root)
        {
            const float x = 600f, width = 480f;
            previewRect = UiKit.Rect(root, "Camera", new Vector2(x, 160f), new Vector2(width, 420f));
            UiKit.RoundedImage(previewRect, "Background", new Color32(8, 10, 12, 255), stretch: true);
            var glow = UiKit.Image(previewRect, "Vignette", new Color(0f, 0f, 0f, 0.75f), stretch: true);
            glow.sprite = UiKit.RadialVignette;
            previewImage = new GameObject("Model", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            previewImage.transform.SetParent(previewRect, false);
            previewImage.rectTransform.sizeDelta = new Vector2(420f, 420f);
            previewImage.texture = stage.PreviewTexture;
            previewImage.raycastTarget = false;

            // Уголки видоискателя.
            const float inset = 18f, arm = 34f, thick = 3f;
            foreach (Vector2 corner in new[] { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f) })
            {
                float sx = corner.x < 0.5f ? 1f : -1f, sy = corner.y < 0.5f ? 1f : -1f;
                var h = UiKit.Image(previewRect, "Corner H", UiKit.Ivory);
                Place(h.rectTransform, new Vector2(sx * inset, sy * inset), new Vector2(arm, thick), corner, new Vector2(corner.x, corner.y));
                var v = UiKit.Image(previewRect, "Corner V", UiKit.Ivory);
                Place(v.rectTransform, new Vector2(sx * inset, sy * inset), new Vector2(thick, arm), corner, new Vector2(corner.x, corner.y));
            }
            var crossH = UiKit.Image(previewRect, "Focus H", new Color(1f, 1f, 1f, 0.25f));
            Place(crossH.rectTransform, Vector2.zero, new Vector2(22f, 1f), new Vector2(0.5f, 0.5f));
            var crossV = UiKit.Image(previewRect, "Focus V", new Color(1f, 1f, 1f, 0.25f));
            Place(crossV.rectTransform, Vector2.zero, new Vector2(1f, 22f), new Vector2(0.5f, 0.5f));

            recDot = UiKit.RoundedImage(previewRect, "Rec Dot", LiveRed);
            Place(recDot.rectTransform, new Vector2(44f, -46f), new Vector2(14f, 14f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f));
            var rec = UiKit.Text(previewRect, "Rec", "REC", 18f, UiKit.Ivory);
            rec.characterSpacing = 4f;
            Place(rec.rectTransform, new Vector2(58f, -34f), new Vector2(80f, 26f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            timecode = UiKit.Text(previewRect, "Timecode", "00:00:00", 18f, UiKit.Ivory, TextAlignmentOptions.TopRight);
            Place(timecode.rectTransform, new Vector2(-40f, -34f), new Vector2(160f, 26f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            var format = UiKit.Text(previewRect, "Format", "1080p · 30 fps", 15f, UiKit.Muted);
            Place(format.rectTransform, new Vector2(40f, 30f), new Vector2(200f, 24f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            var battery = UiKit.Text(previewRect, "Battery", "БАТ 64%", 15f, UiKit.Muted, TextAlignmentOptions.BottomRight);
            Place(battery.rectTransform, new Vector2(-40f, 30f), new Vector2(160f, 24f), new Vector2(1f, 0f), new Vector2(1f, 0f));

            nameLabel = UiKit.Text(root, "Name", "", 34f, UiKit.Ivory);
            Place(nameLabel.rectTransform, new Vector2(x - width * 0.5f, -72f), new Vector2(width, 48f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f));
            categoryLabel = UiKit.Text(root, "Category", "", 16f, Cyan);
            categoryLabel.characterSpacing = 6f;
            Place(categoryLabel.rectTransform, new Vector2(x - width * 0.5f, -122f), new Vector2(width, 26f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f));
            descriptionLabel = UiKit.Text(root, "Description", "", 21f, new Color32(186, 188, 182, 255));
            descriptionLabel.lineSpacing = 4f;
            Place(descriptionLabel.rectTransform, new Vector2(x - width * 0.5f, -158f), new Vector2(width, 190f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f));

            useButton = Button(root, "ИСПОЛЬЗОВАТЬ", "E", new Vector2(x - width * 0.5f, -370f));
            dropButton = Button(root, "ВЫКИНУТЬ", "X", new Vector2(x + 8f, -370f));
        }

        private static ActionButton Button(Transform root, string text, string key, Vector2 topLeft)
        {
            RectTransform rect = UiKit.Rect(root, text, topLeft, new Vector2(232f, 54f), new Vector2(0.5f, 0.5f), new Vector2(0f, 1f));
            var background = UiKit.RoundedImage(rect, "Background", CardFilled, stretch: true);
            var label = UiKit.Text(rect, "Label", $"<color=#62C4ED>{key}</color>   {text}", 18f, UiKit.Ivory, TextAlignmentOptions.Center);
            label.characterSpacing = 3f;
            UiKit.Stretch(label.rectTransform);
            return new ActionButton { Rect = rect, Background = background, Label = label, Enabled = true };
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size, Vector2 anchor, Vector2? pivot = null)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot ?? anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
