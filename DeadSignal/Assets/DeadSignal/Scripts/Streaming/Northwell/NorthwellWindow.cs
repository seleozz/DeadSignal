using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeadSignal.Streaming
{
    public sealed class NorthwellWindow : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler
    {
        public RectTransform titleBar, client, resizeHandle;
        public TMP_Text caption, maximizeLabel;
        public Button minimize, maximize, close;
        public Image titleTint;

        private RectTransform frame, workspace;
        private CanvasGroup group;
        private Vector2 savedPosition, savedSize, dragOrigin, pointerOrigin;
        private Vector2 animationFrom, animationTo;
        private float transition;
        private int animation;
        private bool resizing, dragging, maximized;
        private Action<NorthwellWindow> focused;
        internal bool Running { get; private set; }
        internal bool Minimized { get; private set; }
        internal RectTransform Frame => frame;
        internal TMP_Text Title => caption;

        internal void Configure(RectTransform parent, Vector2 position, string title,
            Action<NorthwellWindow> focus, Action changed, Func<Vector2> taskPosition)
        {
            frame = (RectTransform)transform;
            group = GetComponent<CanvasGroup>();
            workspace = parent;
            frame.anchoredPosition = position;
            caption.text = title;
            focused = focus;
            minimize.onClick.AddListener(() => { Hide(true, taskPosition()); changed(); });
            maximize.onClick.AddListener(ToggleMaximizeFromTitle);
            close.onClick.AddListener(() => { Hide(false, frame.anchoredPosition); changed(); });
            gameObject.SetActive(false);
        }

        internal void Show(Vector2 taskPosition)
        {
            if (Running && !Minimized) { focused(this); return; }
            animationFrom = Minimized ? taskPosition : frame.anchoredPosition;
            animationTo = animation == 2 ? savedPosition : frame.anchoredPosition;
            Running = true;
            Minimized = false;
            gameObject.SetActive(true);
            Begin(1);
            focused(this);
        }

        internal void Hide(bool minimizeWindow, Vector2 destination)
        {
            if (!Running || Minimized) return;
            savedPosition = animation == 1 ? animationTo : frame.anchoredPosition;
            animationFrom = frame.anchoredPosition;
            animationTo = destination;
            Running = minimizeWindow;
            Minimized = minimizeWindow;
            Begin(2);
        }

        private void Begin(int mode)
        {
            animation = mode;
            transition = 0;
            NorthwellLayout.Hit(group, mode == 1);
            group.alpha = mode == 1 ? 0 : 1;
        }

        internal void Advance(float dt)
        {
            if (animation == 0) return;
            transition = Mathf.Min(1, transition + dt / .16f);
            float eased = 1 - Mathf.Pow(1 - transition, 3);
            float visibility = animation == 1 ? eased : 1 - eased;
            frame.anchoredPosition = Vector2.Lerp(animationFrom, animationTo, eased);
            group.alpha = visibility;
            frame.localScale = Vector3.one * Mathf.Lerp(.96f, 1, visibility);
            if (transition < 1) return;
            if (animation == 2)
            {
                frame.anchoredPosition = savedPosition;
                gameObject.SetActive(false);
            }
            animation = 0;
        }

        private void ToggleMaximize()
        {
            if (animation != 0) return;
            if (!maximized)
            {
                savedSize = frame.sizeDelta;
                frame.anchoredPosition = Vector2.zero;
                frame.sizeDelta = workspace.rect.size;
            }
            else
            {
                frame.sizeDelta = savedSize;
                frame.anchoredPosition = dragOrigin;
                Clamp();
            }
            maximized = !maximized;
            maximizeLabel.text = maximized ? "▣" : "□";
        }

        internal void ToggleMaximizeFromTitle()
        {
            if (!maximized) dragOrigin = frame.anchoredPosition;
            ToggleMaximize();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            focused(this);
            if (eventData.clickCount == 2 && Hit(titleBar, eventData))
                ToggleMaximizeFromTitle();
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => eventData.useDragThreshold = true;

        public void OnBeginDrag(PointerEventData eventData)
        {
            resizing = Hit(resizeHandle, eventData);
            dragging = !maximized && animation == 0 && (resizing || Hit(titleBar, eventData));
            if (!dragging) return;
            focused(this);
            dragOrigin = resizing ? frame.sizeDelta : frame.anchoredPosition;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(workspace, eventData.position, eventData.pressEventCamera, out pointerOrigin);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(workspace, eventData.position, eventData.pressEventCamera, out var point);
            var delta = point - pointerOrigin;
            if (resizing)
            {
                var bounds = workspace.rect.size;
                frame.sizeDelta = new Vector2(Mathf.Clamp(dragOrigin.x + delta.x, 1000, Mathf.Max(1000, bounds.x - frame.anchoredPosition.x)),
                    Mathf.Clamp(dragOrigin.y - delta.y, 710, Mathf.Max(710, bounds.y + frame.anchoredPosition.y)));
            }
            else frame.anchoredPosition = dragOrigin + delta;
            Clamp();
        }

        private void Clamp()
        {
            Vector2 bounds = workspace.rect.size;
            frame.anchoredPosition = new Vector2(Mathf.Clamp(frame.anchoredPosition.x, 0, Mathf.Max(0, bounds.x - frame.rect.width)),
                Mathf.Clamp(frame.anchoredPosition.y, -Mathf.Max(0, bounds.y - frame.rect.height), 0));
        }

        private static bool Hit(RectTransform rect, PointerEventData pointer) =>
            RectTransformUtility.RectangleContainsScreenPoint(rect, pointer.position, pointer.pressEventCamera);

        public static NorthwellWindow CreateTemplate(NorthwellSkin skin)
        {
            var ui = new NorthwellLayout(skin);
            var frame = NorthwellLayout.Box(null, "NorthwellWindow", 0, 0, 1130, 750);
            var window = frame.gameObject.AddComponent<NorthwellWindow>();
            frame.gameObject.AddComponent<CanvasGroup>();
            NorthwellLayout.Paint(NorthwellLayout.Fill(frame, "Shadow", 9, 9, -9, -9), new Color(0, 0, 0, .35f));
            NorthwellLayout.Paint(frame, skin.edge, true);
            NorthwellLayout.Paint(NorthwellLayout.Fill(frame, "Surface", 1, 1, 1, 1), skin.graphite, true);
            window.titleBar = NorthwellLayout.Fill(frame, "TitleBar", 1, 1, 1);
            window.titleBar.anchorMin = Vector2.up;
            window.titleBar.pivot = new Vector2(.5f, 1);
            window.titleBar.sizeDelta = new Vector2(-2, 55);
            window.titleTint = NorthwellLayout.Paint(window.titleBar, skin.surface, true);
            window.caption = ui.Label(NorthwellLayout.Fill(window.titleBar, "Caption", 20, 0, 174), "Application", 23);
            window.caption.fontStyle = FontStyles.Bold;
            window.close = Control(ui, window.titleBar, "Close", "×", 49);
            window.maximize = Control(ui, window.titleBar, "Maximize", "□", 98);
            window.maximizeLabel = window.maximize.GetComponentInChildren<TMP_Text>();
            window.minimize = Control(ui, window.titleBar, "Minimize", "–", 147);
            window.client = NorthwellLayout.Fill(frame, "Client", 1, 57, 1, 1);
            window.client.gameObject.AddComponent<RectMask2D>();
            window.resizeHandle = NorthwellLayout.Rect(frame, "Resize");
            window.resizeHandle.anchorMin = window.resizeHandle.anchorMax = window.resizeHandle.pivot = Vector2.right;
            window.resizeHandle.sizeDelta = Vector2.one * 22;
            NorthwellLayout.Paint(window.resizeHandle, Color.clear, true);
            ui.Label(NorthwellLayout.Fill(window.resizeHandle, "Grip"), "//", 14, TextAlignmentOptions.Center, skin.muted);
            return window;
        }

        private static Button Control(NorthwellLayout ui, RectTransform parent, string name, string symbol, int x)
        {
            var rect = NorthwellLayout.Box(parent, name, -x, 6, 43, 42);
            rect.anchorMin = rect.anchorMax = Vector2.one;
            return ui.Button(rect, symbol, null, transparent: true);
        }
    }
}
