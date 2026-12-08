using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace DeadSignal
{
    // Лёгкая система меню без EventSystem — как остальной UI игры (инвентарь, компьютер):
    // ввод читается напрямую из Input System, мышь проверяется попаданием в RectTransform.
    // Клавиатура (стрелки/WASD, Enter/Space/E, Esc/Backspace), мышь и геймпад работают одновременно.

    // ───────────────────────────── Базовый элемент ─────────────────────────────

    internal abstract class MenuWidget
    {
        public readonly RectTransform Root;
        public string Description;
        public bool Enabled = true;
        public bool Selected { get; private set; }
        /// <summary>Элемент меняет значение стрелками влево/вправо.</summary>
        public virtual bool Horizontal => false;

        protected readonly Image Glow, Bar;
        protected readonly TextMeshProUGUI Label;
        protected readonly float Inset;
        protected float Focus;
        private float selectedAt = -10f;

        protected MenuWidget(RectTransform parent, string label, float height, float fontSize, float inset)
        {
            Root = MenuKit.Node(parent, label, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, height));
            Glow = UiKit.Image(Root, "Glow", Color.clear, stretch: true);
            Glow.sprite = MenuKit.FadeRight;
            Bar = UiKit.Image(Root, "Bar", MenuKit.Accent);
            MenuKit.Place(Bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(3f, 0f));
            Inset = inset;
            Label = MenuKit.Text(Root, "Label", label, fontSize, MenuKit.Muted, TextAlignmentOptions.Left, spacing: 5f);
            RectTransform rect = Label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = new Vector2(inset, 0f);
            rect.offsetMax = Vector2.zero;
        }

        public void SetSelected(bool selected)
        {
            if (selected && !Selected) selectedAt = Time.unscaledTime;
            Selected = selected;
        }

        public void SetText(string text) => Label.text = text;

        public virtual void Animate(float dt)
        {
            Focus = Mathf.MoveTowards(Focus, Selected ? 1f : 0f, dt * 7f);
            float e = MenuKit.Ease(Focus);
            Color ivory = MenuKit.Ivory;
            Glow.color = new Color(ivory.r, ivory.g, ivory.b, 0.075f * e);
            Bar.rectTransform.sizeDelta = new Vector2(3f, Root.rect.height * 0.6f * e);
            // Короткая «помеха» в момент выбора — подпись дёргается, как картинка с плохим сигналом.
            float jitter = Time.unscaledTime - selectedAt < 0.14f ? UnityEngine.Random.Range(-5f, 5f) : 0f;
            Label.rectTransform.offsetMin = new Vector2(Inset + 16f * e + jitter, 0f);
            Color color = Color.Lerp(MenuKit.Muted, MenuKit.Ivory, e);
            if (!Enabled) color.a = 0.3f;
            Label.color = color;
        }

        public virtual void Submit() { }

        /// <returns>true — значение изменилось.</returns>
        public virtual bool Adjust(int direction) => false;

        /// <returns>true — элемент сработал от клика (нужен звук).</returns>
        public virtual bool PointerDown(Vector2 screen)
        {
            Submit();
            return true;
        }

        public virtual void PointerDrag(Vector2 screen) { }

        protected RectTransform ValueArea(float width)
        {
            Label.rectTransform.offsetMax = new Vector2(-(width + 24f), 0f);
            return MenuKit.Node(Root, "Value", new Vector2(1f, 0f), Vector2.one, new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(width, 0f));
        }
    }

    // ───────────────────────────── Кнопка ─────────────────────────────

    internal sealed class MenuButton : MenuWidget
    {
        private readonly Action action;
        private readonly bool centered;
        private readonly Image[] frame;

        public MenuButton(RectTransform parent, string label, Action action, float height = 62f, float fontSize = 38f, bool centered = false)
            : base(parent, label, height, fontSize, centered ? 0f : 28f)
        {
            this.action = action;
            this.centered = centered;
            if (!centered) return;
            Label.alignment = TextAlignmentOptions.Center;
            Glow.sprite = null;
            Bar.enabled = false;
            frame = UiKit.Frame(Root, MenuKit.Line);
        }

        public override void Submit()
        {
            if (Enabled) action?.Invoke();
        }

        public override void Animate(float dt)
        {
            base.Animate(dt);
            if (!centered) return;
            float e = MenuKit.Ease(Focus);
            Label.rectTransform.offsetMin = Vector2.zero;
            Color ivory = MenuKit.Ivory;
            Glow.color = new Color(ivory.r, ivory.g, ivory.b, 0.1f * e);
            Color edge = Color.Lerp(MenuKit.Line, MenuKit.Accent, e);
            foreach (Image side in frame) side.color = edge;
        }
    }

    // ───────────────────────────── Переключатель «‹ значение ›» ─────────────────────────────

    internal sealed class MenuSelector : MenuWidget
    {
        private readonly Func<string[]> options;
        private readonly Func<int> get;
        private readonly Action<int> set;
        private readonly RectTransform area;
        private readonly TextMeshProUGUI value, left, right;
        private float kick;
        private int kickDirection;

        public override bool Horizontal => true;

        public MenuSelector(RectTransform parent, string label, Func<string[]> options, Func<int> get, Action<int> set,
            float height = 54f, float fontSize = 26f)
            : base(parent, label, height, fontSize, 28f)
        {
            this.options = options;
            this.get = get;
            this.set = set;
            area = ValueArea(360f);
            left = MenuKit.Text(area, "Left", "‹", 36f, MenuKit.Line, TextAlignmentOptions.Left);
            UiKit.Stretch(left.rectTransform);
            right = MenuKit.Text(area, "Right", "›", 36f, MenuKit.Line, TextAlignmentOptions.Right);
            UiKit.Stretch(right.rectTransform);
            value = MenuKit.Text(area, "Value", string.Empty, 22f, MenuKit.Muted, TextAlignmentOptions.Center, mono: true, spacing: 2f);
            UiKit.Stretch(value.rectTransform);
        }

        private int Current(string[] list) => list == null || list.Length == 0 ? -1 : Mathf.Clamp(get(), 0, list.Length - 1);

        public override bool Adjust(int direction)
        {
            string[] list = options();
            if (list == null || list.Length < 2 || direction == 0) return false;
            int current = Current(list);
            set((current + direction + list.Length) % list.Length);
            kick = 1f;
            kickDirection = direction;
            return true;
        }

        public override void Submit() => Adjust(1);

        public override bool PointerDown(Vector2 screen)
        {
            int direction = 1;
            if (UiKit.Contains(area, screen) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(area, screen, null, out Vector2 local))
                direction = local.x < area.rect.center.x ? -1 : 1;
            return Adjust(direction);
        }

        public override void Animate(float dt)
        {
            base.Animate(dt);
            string[] list = options();
            int index = Current(list);
            string text = index < 0 ? "—" : list[index];
            if (value.text != text) value.text = text;

            kick = Mathf.MoveTowards(kick, 0f, dt * 6f);
            float e = MenuKit.Ease(Focus);
            Color arrow = Color.Lerp(MenuKit.Line, MenuKit.Accent, e);
            left.color = right.color = arrow;
            left.rectTransform.anchoredPosition = new Vector2(kickDirection < 0 ? -10f * kick : 0f, 0f);
            right.rectTransform.anchoredPosition = new Vector2(kickDirection > 0 ? 10f * kick : 0f, 0f);
            value.color = Color.Lerp(MenuKit.Muted, MenuKit.Ivory, e);
        }
    }

    // ───────────────────────────── Ползунок из сегментов ─────────────────────────────

    internal sealed class MenuSlider : MenuWidget
    {
        private const int Cells = 20;
        private const float BarWidth = 250f, Gap = 3f;

        private readonly float min, max, step;
        private readonly Func<float> get;
        private readonly Action<float> set;
        private readonly Func<float, string> format;
        private readonly RectTransform area, bar;
        private readonly Image[] cells = new Image[Cells];
        private readonly TextMeshProUGUI value;
        private float shownValue = float.NaN;

        public override bool Horizontal => true;

        public MenuSlider(RectTransform parent, string label, float min, float max, float step, Func<float> get, Action<float> set,
            Func<float, string> format, float height = 54f, float fontSize = 26f)
            : base(parent, label, height, fontSize, 28f)
        {
            this.min = min;
            this.max = max;
            this.step = step;
            this.get = get;
            this.set = set;
            this.format = format;
            area = ValueArea(360f);
            bar = MenuKit.Node(area, "Bar", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(BarWidth, 16f));
            float cellWidth = (BarWidth - Gap * (Cells - 1)) / Cells;
            for (int i = 0; i < Cells; i++)
            {
                cells[i] = UiKit.Image(bar, "Cell" + i, MenuKit.Line);
                MenuKit.Place(cells[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(i * (cellWidth + Gap), 0f), new Vector2(cellWidth, 16f));
            }
            value = MenuKit.Text(area, "Number", string.Empty, 21f, MenuKit.Muted, TextAlignmentOptions.Right, mono: true);
            UiKit.Stretch(value.rectTransform);
        }

        private bool SetValue(float target)
        {
            float snapped = Mathf.Clamp(min + Mathf.Round((target - min) / step) * step, min, max);
            if (Mathf.Abs(snapped - get()) < step * 0.25f) return false;
            set(snapped);
            return true;
        }

        public override bool Adjust(int direction) => direction != 0 && SetValue(get() + direction * step);

        public override void Submit() { }

        public override bool PointerDown(Vector2 screen) => UiKit.Contains(area, screen) && FromPointer(screen);

        public override void PointerDrag(Vector2 screen) => FromPointer(screen);

        private bool FromPointer(Vector2 screen)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(bar, screen, null, out Vector2 local)) return false;
            float t = Mathf.InverseLerp(bar.rect.xMin, bar.rect.xMax, local.x);
            return SetValue(Mathf.Lerp(min, max, t));
        }

        public override void Animate(float dt)
        {
            base.Animate(dt);
            float current = get();
            int filled = Mathf.RoundToInt(Mathf.InverseLerp(min, max, current) * Cells);
            float e = MenuKit.Ease(Focus);
            Color on = Color.Lerp(MenuKit.Muted, MenuKit.Ivory, e);
            Color off = new Color(MenuKit.Line.r, MenuKit.Line.g, MenuKit.Line.b, 0.75f);
            for (int i = 0; i < Cells; i++)
                cells[i].color = i < filled ? (i == filled - 1 ? Color.Lerp(on, MenuKit.Accent, e) : on) : off;
            if (!Mathf.Approximately(shownValue, current))
            {
                shownValue = current;
                value.text = format(current);
            }
            value.color = on;
        }
    }

    // ───────────────────────────── Список с навигацией ─────────────────────────────

    internal sealed class MenuList
    {
        public readonly List<MenuWidget> Items = new();
        /// <summary>Кнопки стоят в ряд (диалог «Да / Нет»): влево/вправо переключают выбор.</summary>
        public bool Horizontal;
        public Action Back;

        public int Index { get; private set; } = -1;
        public MenuWidget Selected => Index >= 0 && Index < Items.Count ? Items[Index] : null;

        private int verticalDirection, horizontalDirection;
        private float verticalTimer, horizontalTimer;
        private Vector2 lastPointer;
        private bool pointerKnown;
        private MenuWidget dragging;

        public T Add<T>(T widget) where T : MenuWidget
        {
            Items.Add(widget);
            return widget;
        }

        /// <summary>Расставить элементы сверху вниз.</summary>
        public void Layout(float spacing, float top = 0f)
        {
            for (int i = 0; i < Items.Count; i++)
                Items[i].Root.anchoredPosition = new Vector2(0f, top - i * spacing);
        }

        public void SelectFirst() => Select(Next(-1, 1), false);

        public void Select(int index, bool sound)
        {
            if (index < 0 || index >= Items.Count) return;
            if (sound && index != Index) MenuAudio.Play(MenuAudio.Tick, 0.5f);
            Index = index;
            for (int i = 0; i < Items.Count; i++) Items[i].SetSelected(i == Index);
        }

        /// <summary>Запомнить текущее положение мыши, чтобы неподвижный курсор не перехватил выбор.</summary>
        public void SyncPointer()
        {
            dragging = null;
            if (Mouse.current == null) return;
            lastPointer = Mouse.current.position.ReadValue();
            pointerKnown = true;
        }

        private int Next(int from, int direction)
        {
            int count = Items.Count;
            for (int step = 1; step <= count; step++)
            {
                int i = ((from + direction * step) % count + count) % count;
                if (Items[i].Enabled && Items[i].Root.gameObject.activeSelf) return i;
            }
            return -1;
        }

        private MenuWidget Hit(Vector2 screen)
        {
            foreach (MenuWidget item in Items)
                if (item.Enabled && UiKit.Contains(item.Root, screen)) return item;
            return null;
        }

        public void Update(float dt, bool input)
        {
            foreach (MenuWidget item in Items) item.Animate(dt);
            if (!input)
            {
                dragging = null;
                return;
            }

            Keyboard keyboard = Keyboard.current;
            Gamepad gamepad = Gamepad.current;
            Mouse mouse = Mouse.current;

            if (mouse != null && Application.isFocused)
            {
                Vector2 pointer = mouse.position.ReadValue();
                bool moved = !pointerKnown || (pointer - lastPointer).sqrMagnitude > 2f;
                pointerKnown = true;
                lastPointer = pointer;

                if (dragging != null)
                {
                    if (mouse.leftButton.isPressed)
                    {
                        dragging.PointerDrag(pointer);
                        return;
                    }
                    dragging = null;
                }

                MenuWidget hover = Hit(pointer);
                if (moved && hover != null && hover != Selected) Select(Items.IndexOf(hover), true);
                if (mouse.leftButton.wasPressedThisFrame && hover != null)
                {
                    Select(Items.IndexOf(hover), false);
                    dragging = hover;
                    bool sideways = hover.Horizontal;
                    if (hover.PointerDown(pointer))
                        MenuAudio.Play(sideways ? MenuAudio.Tick : MenuAudio.Submit, sideways ? 0.55f : 0.8f);
                    return;
                }
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    Back?.Invoke();
                    return;
                }
            }

            bool up = Down(keyboard?.upArrowKey) || Down(keyboard?.wKey) || Down(gamepad?.dpad.up) || Down(gamepad?.leftStick.up);
            bool down = Down(keyboard?.downArrowKey) || Down(keyboard?.sKey) || Down(gamepad?.dpad.down) || Down(gamepad?.leftStick.down);
            bool upHeld = Held(keyboard?.upArrowKey) || Held(keyboard?.wKey) || Held(gamepad?.dpad.up) || Held(gamepad?.leftStick.up);
            bool downHeld = Held(keyboard?.downArrowKey) || Held(keyboard?.sKey) || Held(gamepad?.dpad.down) || Held(gamepad?.leftStick.down);
            bool left = Down(keyboard?.leftArrowKey) || Down(keyboard?.aKey) || Down(gamepad?.dpad.left) || Down(gamepad?.leftStick.left);
            bool right = Down(keyboard?.rightArrowKey) || Down(keyboard?.dKey) || Down(gamepad?.dpad.right) || Down(gamepad?.leftStick.right);
            bool leftHeld = Held(keyboard?.leftArrowKey) || Held(keyboard?.aKey) || Held(gamepad?.dpad.left) || Held(gamepad?.leftStick.left);
            bool rightHeld = Held(keyboard?.rightArrowKey) || Held(keyboard?.dKey) || Held(gamepad?.dpad.right) || Held(gamepad?.leftStick.right);

            int vertical = Repeat(up, down, upHeld, downHeld, ref verticalDirection, ref verticalTimer, dt);
            int horizontal = Repeat(left, right, leftHeld, rightHeld, ref horizontalDirection, ref horizontalTimer, dt);
            if (Horizontal && horizontal != 0)
            {
                vertical = horizontal;
                horizontal = 0;
            }

            if (vertical != 0)
            {
                int next = Next(Index, vertical);
                if (next >= 0) Select(next, true);
                return;
            }

            if (horizontal != 0)
            {
                MenuWidget item = Selected;
                if (item != null && item.Horizontal && item.Adjust(horizontal)) MenuAudio.Play(MenuAudio.Tick, 0.6f);
                return;
            }

            if (Down(keyboard?.enterKey) || Down(keyboard?.numpadEnterKey) || Down(keyboard?.spaceKey) || Down(keyboard?.eKey) ||
                Down(gamepad?.buttonSouth))
            {
                MenuWidget item = Selected;
                if (item == null || !item.Enabled) return;
                MenuAudio.Play(item.Horizontal ? MenuAudio.Tick : MenuAudio.Submit, item.Horizontal ? 0.6f : 0.8f);
                item.Submit();
                return;
            }

            if (Down(keyboard?.escapeKey) || Down(keyboard?.backspaceKey) || Down(gamepad?.buttonEast))
                Back?.Invoke();
        }

        private static bool Down(ButtonControl button) => button != null && button.wasPressedThisFrame;
        private static bool Held(ButtonControl button) => button != null && button.isPressed;

        /// <summary>Нажатие + автоповтор при удержании (для ползунков и длинных списков).</summary>
        private static int Repeat(bool negativeDown, bool positiveDown, bool negativeHeld, bool positiveHeld,
            ref int direction, ref float timer, float dt)
        {
            if (negativeDown || positiveDown)
            {
                direction = negativeDown ? -1 : 1;
                timer = 0.42f;
                return direction;
            }
            int held = negativeHeld ? -1 : positiveHeld ? 1 : 0;
            if (held == 0 || held != direction)
            {
                if (held == 0) direction = 0;
                return 0;
            }
            timer -= dt;
            if (timer > 0f) return 0;
            timer = 0.07f;
            return direction;
        }
    }

    // ───────────────────────────── Страница ─────────────────────────────

    internal sealed class MenuPage
    {
        public readonly RectTransform Root;
        public readonly MenuList List = new();
        public event Action Shown, Hidden;

        private readonly CanvasGroup group;
        private readonly Vector2 home;
        private float visible;
        private bool active;

        public bool Active => active;

        public MenuPage(RectTransform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            Root = MenuKit.Node(parent, name, anchor, anchor, pivot, position, size);
            group = Root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            home = position;
            Root.gameObject.SetActive(false);
        }

        public void Show(bool resetSelection)
        {
            active = true;
            Root.gameObject.SetActive(true);
            if (resetSelection || List.Selected == null || !List.Selected.Enabled) List.SelectFirst();
            List.SyncPointer();
            Shown?.Invoke();
        }

        public void Hide()
        {
            if (!active) return;
            active = false;
            Hidden?.Invoke();
        }

        public void Update(float dt, bool input)
        {
            if (!active && visible <= 0f) return;
            visible = Mathf.MoveTowards(visible, active ? 1f : 0f, dt * (active ? 4.5f : 7f));
            float e = MenuKit.Ease(visible);
            group.alpha = e;
            Root.anchoredPosition = home + new Vector2((1f - e) * -28f, 0f);
            if (!active && visible <= 0f)
            {
                Root.gameObject.SetActive(false);
                return;
            }
            List.Update(dt, input && active && visible > 0.5f);
        }
    }

    // ───────────────────────────── Диалог «Да / Нет» ─────────────────────────────

    internal sealed class MenuConfirm
    {
        private readonly RectTransform root;
        private readonly CanvasGroup group;
        private readonly TextMeshProUGUI title, body;
        private readonly MenuList list = new();
        private readonly MenuButton yes, no;
        private readonly Action lockInput;
        private Action onYes;
        private bool open;
        private float visible;

        public bool IsOpen => open;

        public MenuConfirm(RectTransform parent, Action lockInput)
        {
            this.lockInput = lockInput;
            root = MenuKit.Fill(parent, "Confirm");
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
            UiKit.Image(root, "Dim", new Color(0f, 0f, 0f, 0.74f), stretch: true);

            RectTransform panel = MenuKit.Node(root, "Panel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(860f, 320f));
            UiKit.Image(panel, "Back", MenuKit.Ink, stretch: true);
            UiKit.Frame(panel, MenuKit.Line);
            Image stripe = UiKit.Image(panel, "Stripe", MenuKit.Red);
            MenuKit.Place(stripe.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(860f, 2f));

            title = MenuKit.Text(panel, "Title", string.Empty, 36f, MenuKit.Ivory, TextAlignmentOptions.Center, spacing: 10f);
            MenuKit.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(800f, 52f));
            body = MenuKit.Text(panel, "Body", string.Empty, 23f, MenuKit.Muted, TextAlignmentOptions.Center);
            body.textWrappingMode = TextWrappingModes.Normal;
            MenuKit.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(740f, 80f));

            RectTransform buttons = MenuKit.Node(panel, "Buttons", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 40f), new Vector2(560f, 60f));
            RectTransform yesHolder = MenuKit.Node(buttons, "Yes", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(260f, 58f));
            RectTransform noHolder = MenuKit.Node(buttons, "No", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(260f, 58f));
            yes = list.Add(new MenuButton(yesHolder, "ДА", () => Close(true), 58f, 26f, centered: true));
            no = list.Add(new MenuButton(noHolder, "НЕТ", () => Close(false), 58f, 26f, centered: true));
            list.Horizontal = true;
            list.Back = () =>
            {
                MenuAudio.Play(MenuAudio.Back, 0.7f);
                Close(false);
            };
            root.gameObject.SetActive(false);
        }

        public void Open(string titleText, string bodyText, string yesText, string noText, Action action)
        {
            title.text = titleText;
            body.text = bodyText;
            yes.SetText(yesText);
            no.SetText(noText);
            onYes = action;
            open = true;
            root.gameObject.SetActive(true);
            list.Select(1, false); // по умолчанию — безопасный вариант
            list.SyncPointer();
            MenuAudio.Play(MenuAudio.Glitch, 0.18f);
        }

        public void Close(bool accepted)
        {
            if (!open) return;
            open = false;
            lockInput?.Invoke();
            Action action = onYes;
            onYes = null;
            if (accepted) action?.Invoke();
        }

        public void Update(float dt, bool input)
        {
            if (!open && visible <= 0f) return;
            visible = Mathf.MoveTowards(visible, open ? 1f : 0f, dt * 6f);
            group.alpha = MenuKit.Ease(visible);
            if (!open && visible <= 0f)
            {
                root.gameObject.SetActive(false);
                return;
            }
            list.Update(dt, input && open);
        }
    }

    // ───────────────────────────── Стек страниц ─────────────────────────────

    internal sealed class MenuStack
    {
        private readonly List<MenuPage> pages = new();
        private readonly List<MenuPage> stack = new();
        private readonly MenuConfirm confirm;
        private int lockedFrame = -1;

        /// <summary>Esc на корневой странице.</summary>
        public Action RootBack;

        public MenuPage Current => stack.Count > 0 ? stack[stack.Count - 1] : null;
        public bool ConfirmOpen => confirm.IsOpen;
        public string Description => confirm.IsOpen ? null : Current?.List.Selected?.Description;

        /// <param name="overlay">Родитель диалога подтверждения — поверх всех страниц.</param>
        public MenuStack(RectTransform overlay) => confirm = new MenuConfirm(overlay, Lock);

        public MenuPage Add(MenuPage page)
        {
            pages.Add(page);
            page.List.Back = Back;
            return page;
        }

        public void SetRoot(MenuPage page)
        {
            foreach (MenuPage open in stack) open.Hide();
            stack.Clear();
            stack.Add(page);
            page.Show(true);
            Lock();
        }

        public void Push(MenuPage page)
        {
            Current?.Hide();
            stack.Add(page);
            page.Show(true);
            Lock();
        }

        public void Back()
        {
            if (confirm.IsOpen)
            {
                confirm.Close(false);
                return;
            }
            if (stack.Count > 1)
            {
                MenuPage top = stack[stack.Count - 1];
                stack.RemoveAt(stack.Count - 1);
                top.Hide();
                Current.Show(false);
                MenuAudio.Play(MenuAudio.Back, 0.7f);
                Lock();
                return;
            }
            RootBack?.Invoke();
        }

        public void Confirm(string title, string body, string yes, string no, Action onYes)
        {
            confirm.Open(title, body, yes, no, onYes);
            Lock();
        }

        /// <summary>Не принимать ввод до следующего кадра (чтобы одно нажатие не сработало дважды).</summary>
        public void Lock() => lockedFrame = Time.frameCount;

        public void Update(float dt, bool input)
        {
            foreach (MenuPage page in pages)
                page.Update(dt, input && !confirm.IsOpen && page == Current && Time.frameCount != lockedFrame);
            confirm.Update(dt, input && Time.frameCount != lockedFrame);
        }
    }
}
