using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    public sealed partial class NorthwellDesktop
    {
        private static class DirectColor
        {
            internal static readonly Color32 Background = new(24, 26, 29, 255);
            internal static readonly Color32 Sidebar = new(32, 34, 38, 255);
            internal static readonly Color32 Header = new(36, 39, 43, 255);
            internal static readonly Color32 Incoming = new(43, 46, 51, 255);
            internal static readonly Color32 Outgoing = new(100, 68, 45, 255);
            internal static readonly Color32 Accent = new(216, 129, 58, 255);
            internal static readonly Color32 Text = new(229, 229, 229, 255);
            internal static readonly Color32 Muted = new(146, 149, 154, 255);
            internal static readonly Color32 Online = new(131, 185, 151, 255);
            internal static readonly Color32 Avatar = new(48, 50, 54, 255);
            internal static readonly Color32 Divider = new(54, 57, 61, 255);
            internal static readonly Color32 Selected = new(57, 49, 44, 255);
            internal static readonly Color32 Receipt = new(225, 184, 155, 255);
        }

        private const float DirectTransition = .16f;
        private const float DirectInset = 20;
        private static readonly string[] contactNames = { "Mira", "Management", "Studio crew", "Anonymous" };
        private static readonly string[] contactLabels = { "Мира", "Гена", "Санёк", "Аноним" };
        private readonly int[] unread = new int[contactNames.Length];
        private readonly List<DirectMessage>[] messages = { new(), new(), new(), new() };
        private readonly List<PendingMessage> pendingMessages = new();
        private readonly DirectContactRow[] directRows = new DirectContactRow[contactNames.Length];
        private readonly List<(DirectMessage Message, NorthwellIcon Icon)> directReceipts = new();
        private readonly NorthwellIcon[] directTypingDots = new NorthwellIcon[3];
        private RectTransform directBody, directTyping, choicePane;
        private TMP_InputField directSearch;
        private TMP_Text directTitle, directPresence, directTypingLabel, directSearchEmpty;
        private CanvasGroup directConversationGroup;
        private ScrollRect directHistory;
        private Sprite directCorners;
        private DialogueChoice[] displayedChoices;
        private float directWidth, directChoiceWidth, directHistoryHeight, directChoiceHeight;
        private int directIndex, displayedContact = -1, displayedMessages;
        private DateTime directDate;

        private sealed class DirectMessage
        {
            internal readonly string Body;
            internal readonly DateTime Sent;
            internal readonly bool Own;
            internal bool Read;

            internal DirectMessage(string body, DateTime sent, bool own = false)
            {
                Body = body;
                Sent = sent;
                Own = own;
            }
        }

        private struct PendingMessage
        {
            internal string Contact, Body;
            internal float At;
            internal bool System;
            internal Action After;
        }

        private sealed class DirectContactRow
        {
            internal Button Button;
            internal GameObject Indicator;
            internal TMP_Text Name, Preview, Time, Badge;
            internal CanvasGroup BadgeGroup;
            internal int Unread;
        }

        private void StyleDirectWindow(NorthwellWindow window)
        {
            window.Frame.sizeDelta *= 1.18f;
            window.Frame.anchoredPosition = new Vector2(4, -66);
            window.titleTint.color = DirectColor.Header;
            window.caption.color = DirectColor.Text;
            var caption = window.caption.rectTransform;
            caption.offsetMin = new Vector2(54, caption.offsetMin.y);
            AddIcon(Box(window.titleBar, "MessengerIcon", 19, 15, 25, 25),
                NorthwellIcon.Glyph.ChatOutline, DirectColor.Accent);
        }

        private void BuildDirect(RectTransform parent)
        {
            Paint(parent, DirectColor.Background, true);
            var sidebar = Fill(parent, "Contacts");
            sidebar.anchorMax = new Vector2(.3f, 1);
            sidebar.offsetMax = Vector2.zero;
            Paint(sidebar, DirectColor.Sidebar);
            directBody = Fill(parent, "Conversation");
            directBody.anchorMin = new Vector2(.3f, 0);
            directBody.offsetMin = Vector2.zero;
            directConversationGroup = directBody.gameObject.AddComponent<CanvasGroup>();

            var searchBox = DirectTop(sidebar, "ContactSearch", 12, 12, 12, 42);
            directSearch = ui.Input(searchBox, "Поиск по контактам");
            RoundDirect(searchBox.GetComponent<Image>(), DirectColor.Background);
            directSearch.textViewport.offsetMin = new Vector2(39, 3);
            directSearch.textComponent.color = DirectColor.Text;
            directSearch.textComponent.fontSize = 19;
            var placeholder = (TMP_Text)directSearch.placeholder;
            placeholder.color = DirectColor.Muted;
            placeholder.fontSize = 18;
            directSearch.caretColor = DirectColor.Accent;
            directSearch.characterLimit = 64;
            AddIcon(Box(searchBox, "SearchIcon", 12, 12, 18, 18), NorthwellIcon.Glyph.Search, DirectColor.Muted);
            directSearch.onValueChanged.AddListener(_ => RenderDirectContacts());

            for (int i = 0; i < directRows.Length; i++)
                directRows[i] = BuildDirectContact(sidebar, i);
            directSearchEmpty = DirectLabel(DirectTop(sidebar, "NoSearchResults", 18, 68, 18, 32),
                "Контакты не найдены", 18, DirectColor.Muted);
            var divider = Fill(sidebar, "SidebarDivider");
            divider.anchorMin = Vector2.right;
            divider.offsetMin = new Vector2(-1, 0);
            Paint(divider, DirectColor.Divider);

            var header = DirectTop(directBody, "ContactHeader", 0, 0, 0, 66);
            Paint(header, DirectColor.Header);
            Paint(DirectBottom(header, "BottomDivider", 0, 0, 0, 1), DirectColor.Divider);
            AddDirectAvatar(Box(header, "Avatar", DirectInset, 13, 40, 40));
            directTitle = DirectLabel(DirectTop(header, "ContactName", 72, 10, 20, 26), "", 23, bold: true);
            directPresence = DirectLabel(DirectTop(header, "ContactStatus", 72, 36, 20, 21), "", 16, DirectColor.Muted);

            directHistory = ui.Scroll(Fill(directBody, "Messages", 0, 66, 0, 0));
            directHistory.GetComponent<Image>().color = DirectColor.Background;
            AddDirectScrollbar(directHistory);

            directTyping = DirectBottom(directBody, "Typing", 0, 0, 0, 34);
            Paint(directTyping, DirectColor.Background);
            for (int i = 0; i < directTypingDots.Length; i++)
            {
                var dot = Box(directTyping, "Dot", DirectInset + i * 8, 15, 4, 4);
                AddIcon(dot, NorthwellIcon.Glyph.Disc, DirectColor.Muted);
                directTypingDots[i] = dot.GetComponent<NorthwellIcon>();
            }
            directTypingLabel = DirectLabel(DirectTop(directTyping, "TypingLabel", 48, 0, 16, 34), "", 17, DirectColor.Muted);
            directTyping.gameObject.SetActive(false);
            choicePane = DirectBottom(directBody, "Choices", 0, 0, 0, 0);
            Paint(choicePane, DirectColor.Header);
            choicePane.gameObject.SetActive(false);
            RenderDirect();
        }

        private DirectContactRow BuildDirectContact(RectTransform sidebar, int index)
        {
            int contact = index;
            var rect = DirectTop(sidebar, contactNames[index], 8, 64 + index * 64, 8, 60);
            var button = DirectButton(rect, Color.clear, () =>
            {
                directIndex = contact;
                MarkRead();
            });
            var indicator = Box(rect, "SelectionIndicator", 0, 5, 3, 50);
            RoundDirect(Paint(indicator, DirectColor.Accent), DirectColor.Accent);
            AddDirectAvatar(Box(rect, "Avatar", 10, 11, 38, 38));

            var name = DirectLabel(DirectTop(rect, "Name", 60, 7, 61, 24), contactLabels[index], 21, bold: true);
            var preview = DirectLabel(DirectTop(rect, "Preview", 60, 32, 48, 20), "", 17, DirectColor.Muted);
            preview.overflowMode = TextOverflowModes.Ellipsis;
            var time = DirectLabel(DirectTrailing(rect, "LastMessageTime", 10, 8, 53, 20), "", 15, DirectColor.Muted);
            time.alignment = TextAlignmentOptions.MidlineRight;

            var badge = DirectTrailing(rect, "Unread", 10, 32, 36, 21);
            RoundDirect(Paint(badge, DirectColor.Accent), DirectColor.Accent);
            var count = DirectLabel(Fill(badge, "Count"), "", 15, DirectColor.Background, true);
            count.alignment = TextAlignmentOptions.Center;
            return new DirectContactRow
            {
                Button = button, Indicator = indicator.gameObject, Name = name, Preview = preview, Time = time,
                Badge = count, BadgeGroup = badge.gameObject.AddComponent<CanvasGroup>()
            };
        }

        private void RenderDirectContacts()
        {
            string query = directSearch.text.Trim();
            int visible = 0;
            for (int i = 0; i < directRows.Length; i++)
            {
                var row = directRows[i];
                var history = messages[i];
                bool show = (i != 3 || history.Count > 0) &&
                    contactLabels[i].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                row.Button.gameObject.SetActive(show);
                if (!show) continue;

                var rect = (RectTransform)row.Button.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -64 - visible++ * 64);
                row.Indicator.SetActive(i == directIndex);
                Color normal = i == directIndex ? DirectColor.Selected : Color.clear;
                var colors = DirectButtonColors(normal);
                if (!colors.Equals(row.Button.colors)) row.Button.colors = colors;

                DirectMessage last = history.Count > 0 ? history[history.Count - 1] : null;
                row.Preview.text = last == null ? "Сообщений пока нет" :
                    (last.Own ? "Вы: " : "") + last.Body.Replace('\r', ' ').Replace('\n', ' ');
                row.Time.text = last == null ? "" : last.Sent.ToString("HH:mm");
                row.Name.color = FindDialogue(i)?.Awaiting == true && i != directIndex ? DirectColor.Accent : DirectColor.Text;
                row.BadgeGroup.gameObject.SetActive(unread[i] > 0);
                if (row.Unread == unread[i]) continue;
                row.Unread = unread[i];
                row.Badge.text = unread[i] > 99 ? "99+" : unread[i].ToString();
                if (unread[i] > 0) FadeDirect(row.BadgeGroup, .55f);
            }
            directSearchEmpty.gameObject.SetActive(visible == 0);
        }

        internal void Deliver(string sender, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            int index = Array.FindIndex(contactNames, name => string.Equals(name, sender, StringComparison.OrdinalIgnoreCase));
            string displaySender = index < 0 ? sender : contactLabels[index];
            if (index < 0) index = 3;
            MarkDirectRepliesRead(index);
            messages[index].Add(new DirectMessage(text, Clock));
            bool reading = IsReading(index);
            if (!reading) unread[index]++;
            RenderDirect();
            computer.Sound(Skin.message, .45f);
            if (!reading)
                Notify(displaySender, text, App.Direct, 6, 1, () =>
                {
                    directIndex = index;
                    OpenApp(App.Direct);
                    MarkRead();
                }, false);
        }

        private bool IsReading(int index) =>
            screen == Screen.Desktop && active != null && windows.TryGetValue(App.Direct, out var direct) &&
            direct == active && !direct.Minimized && directIndex == index;

        private void MarkRead()
        {
            unread[directIndex] = 0;
            RenderDirect();
        }

        private void MarkDirectRepliesRead(int index)
        {
            foreach (DirectMessage message in messages[index])
                if (message.Own) message.Read = true;
        }

        private void RenderDirect()
        {
            if (directHistory == null || !directHistory.isActiveAndEnabled) return;
            RenderDirectContacts();
            directTitle.text = contactLabels[directIndex];
            RenderDirectPresence();
            bool switched = displayedContact != directIndex;
            float width = directHistory.viewport.rect.width;
            if (width <= 0f) return;
            bool rebuilt = switched || Mathf.Abs(width - directWidth) > .5f || directDate != Clock.Date;
            var history = messages[directIndex];
            bool appended = displayedMessages != history.Count;
            if (rebuilt)
            {
                ClearRows(directHistory.content);
                directReceipts.Clear();
                displayedMessages = 0;
                displayedContact = directIndex;
                directDate = Clock.Date;
                directWidth = width;
                directHistoryHeight = 12;
            }
            if (displayedMessages == 0 && history.Count > 0 && !rebuilt)
                ClearRows(directHistory.content);
            if (history.Count == 0 && rebuilt)
                DirectLabel(DirectTop(directHistory.content, "EmptyHistory", DirectInset, 24, DirectInset, 24),
                    "Сообщений пока нет", 18, DirectColor.Muted).alignment = TextAlignmentOptions.Center;

            for (int i = displayedMessages; i < history.Count; i++)
            {
                DirectMessage message = history[i];
                DirectMessage previous = i > 0 ? history[i - 1] : null;
                if (previous == null || previous.Sent.Date != message.Sent.Date)
                    AddDirectDate(message.Sent.Date);
                else
                    directHistoryHeight += previous.Own == message.Own ? 4 : 12;
                AddDirectMessage(message, !rebuilt);
            }
            displayedMessages = history.Count;
            directHistory.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                history.Count == 0 ? 56 : directHistoryHeight + 14);
            foreach (var receipt in directReceipts)
            {
                receipt.Icon.Shape = receipt.Message.Read ? NorthwellIcon.Glyph.DoubleCheck : NorthwellIcon.Glyph.Check;
                receipt.Icon.color = receipt.Message.Read ? DirectColor.Accent : DirectColor.Receipt;
            }
            float previousChoiceHeight = directChoiceHeight;
            RenderDirectChoices();
            bool typingChanged = UpdateDirectTyping();
            if (rebuilt || appended || typingChanged || previousChoiceHeight != directChoiceHeight)
                FollowDirectHistory();
            if (switched && directBody.gameObject.activeInHierarchy)
                FadeDirect(directConversationGroup, .18f);
        }

        private void RenderDirectPresence()
        {
            bool online = directIndex < RequiredChats;
            var history = messages[directIndex];
            bool recent = false;
            if (!online)
            {
                DirectMessage incoming = history.FindLast(message => !message.Own);
                if (incoming != null)
                {
                    TimeSpan elapsed = Clock - incoming.Sent;
                    recent = elapsed >= TimeSpan.Zero && elapsed.TotalMinutes < 5;
                }
            }
            directPresence.text = online ? "В сети" : recent ? "Был(а) в сети недавно" : "Не в сети";
            directPresence.color = online ? DirectColor.Online : DirectColor.Muted;
        }

        private void AddDirectDate(DateTime date)
        {
            if (directHistoryHeight > 12) directHistoryHeight += 12;
            var row = DirectTop(directHistory.content, "DateSeparator", DirectInset, directHistoryHeight, DirectInset, 30);
            var caption = DirectLabel(Fill(row, "Date"), date == directDate ? "Сегодня" :
                date == directDate.AddDays(-1) ? "Вчера" : date.ToString("d MMMM", Russian), 16, DirectColor.Muted);
            caption.alignment = TextAlignmentOptions.Center;
            float gap = Mathf.Ceil(caption.preferredWidth / 2) + 12;
            var left = Fill(row, "LeftRule");
            left.anchorMin = new Vector2(0, .5f);
            left.anchorMax = new Vector2(.5f, .5f);
            left.offsetMin = Vector2.zero;
            left.offsetMax = new Vector2(-gap, 1);
            Paint(left, DirectColor.Divider);
            var right = Fill(row, "RightRule");
            right.anchorMin = new Vector2(.5f, .5f);
            right.anchorMax = new Vector2(1, .5f);
            right.offsetMin = new Vector2(gap, 0);
            right.offsetMax = Vector2.up;
            Paint(right, DirectColor.Divider);
            directHistoryHeight += 36;
        }

        private void AddDirectMessage(DirectMessage message, bool animate)
        {
            const float horizontalPadding = 13f, topPadding = 9f, timestampSpace = 25f, linePadding = 4f;
            const float fontSize = 21f;
            float maxWidth = Mathf.Max(138, directWidth * .78f);
            var bubble = Box(directHistory.content, message.Own ? "OutgoingMessage" : "IncomingMessage",
                DirectInset, directHistoryHeight, maxWidth, fontSize + topPadding + timestampSpace + linePadding);
            if (message.Own)
            {
                bubble.anchorMin = bubble.anchorMax = bubble.pivot = Vector2.one;
                bubble.anchoredPosition = new Vector2(-DirectInset, -directHistoryHeight);
            }
            Color color = message.Own ? DirectColor.Outgoing : DirectColor.Incoming;
            RoundDirect(Paint(bubble, color), color);
            var text = DirectLabel(Fill(bubble, "MessageText",
                horizontalPadding, topPadding, horizontalPadding, timestampSpace), message.Body, fontSize, wrap: true);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.overflowMode = TextOverflowModes.Overflow;
            float naturalWidth = text.GetPreferredValues(float.PositiveInfinity, float.PositiveInfinity).x;
            float width = Mathf.Clamp(Mathf.Ceil(naturalWidth) + horizontalPadding * 2f + 2f,
                message.Own ? 100 : 76, maxWidth);
            bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            float textHeight = text.GetPreferredValues(text.rectTransform.rect.width, float.PositiveInfinity).y;
            float height = Mathf.Ceil(Mathf.Max(fontSize, textHeight)) + topPadding + timestampSpace + linePadding;
            bubble.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);

            var time = DirectLabel(DirectBottom(bubble, "Timestamp", 10, message.Own ? 35 : 11, 5, 18),
                message.Sent.ToString("HH:mm"), 15, message.Own ? DirectColor.Receipt : DirectColor.Muted);
            time.alignment = TextAlignmentOptions.MidlineRight;
            if (message.Own)
            {
                var icon = Box(bubble, "Receipt", -29, -23, 18, 18);
                icon.anchorMin = icon.anchorMax = Vector2.right;
                AddIcon(icon, NorthwellIcon.Glyph.Check, DirectColor.Receipt);
                directReceipts.Add((message, icon.GetComponent<NorthwellIcon>()));
            }
            directHistoryHeight += height;
            if (animate) FadeDirect(bubble.gameObject.AddComponent<CanvasGroup>(), 0);
        }

        private void RenderDirectChoices()
        {
            Dialogue current = FindDialogue(directIndex);
            DialogueChoice[] choices = current != null && current.Awaiting ? current.Steps[current.Step].Choices : null;
            float width = choicePane.rect.width;
            if (choices == displayedChoices && (choices == null || Mathf.Abs(width - directChoiceWidth) < .5f)) return;
            displayedChoices = choices;
            directChoiceWidth = width;
            ClearRows(choicePane);
            choicePane.gameObject.SetActive(choices != null);
            directChoiceHeight = 0;
            if (choices == null) return;

            Paint(DirectTop(choicePane, "TopDivider", 0, 0, 0, 1), DirectColor.Divider);
            DirectLabel(DirectTop(choicePane, "Prompt", DirectInset, 8, DirectInset, 24), "Выберите ответ", 17,
                DirectColor.Muted, bold: true);
            float y = 38;
            for (int i = 0; i < choices.Length; i++)
            {
                DialogueChoice choice = choices[i];
                var rect = DirectTop(choicePane, "Choice " + (i + 1), DirectInset, y, DirectInset, 40);
                DirectButton(rect, DirectColor.Incoming, () => Choose(current, choice), clickSound: false);
                DirectLabel(Box(rect, "ChoiceNumber", 13, 0, 22, 40), (i + 1).ToString(), 17, DirectColor.Accent, true);
                var label = DirectLabel(Fill(rect, "Response", 40, 6, 43, 6), choice.Text, 20, wrap: true);
                float textWidth = Mathf.Max(1, width - DirectInset * 2 - 83);
                float height = Mathf.Max(40, Mathf.Ceil(label.GetPreferredValues(choice.Text, textWidth, 0).y) + 14);
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
                var chevron = Box(rect, "Chevron", -31, -9 - height * .5f, 18, 18);
                chevron.anchorMin = chevron.anchorMax = Vector2.right;
                AddIcon(chevron, NorthwellIcon.Glyph.Chevron, DirectColor.Muted);
                y += height + 5;
            }
            directChoiceHeight = y + 7;
            choicePane.sizeDelta = new Vector2(choicePane.sizeDelta.x, directChoiceHeight);
        }

        private bool UpdateDirectTyping()
        {
            float now = Time.unscaledTime;
            bool typing = pendingMessages.Exists(message => !message.System &&
                message.Contact == contactNames[directIndex] &&
                message.At - now <= Mathf.Clamp(.8f + message.Body.Length * .025f, 1.1f, 3.2f));
            bool changed = directTyping.gameObject.activeSelf != typing;
            directTyping.gameObject.SetActive(typing);
            if (typing)
            {
                directTypingLabel.text = contactLabels[directIndex] + " печатает…";
                for (int i = 0; i < directTypingDots.Length; i++)
                {
                    Color color = DirectColor.Muted;
                    color.a = .45f + .55f * Mathf.Max(0, Mathf.Cos((now - i * .15f) * 6));
                    directTypingDots[i].color = color;
                }
            }
            directTyping.anchoredPosition = new Vector2(directTyping.anchoredPosition.x, directChoiceHeight);
            var viewport = (RectTransform)directHistory.transform;
            viewport.offsetMin = new Vector2(0, directChoiceHeight + (typing ? 34 : 0));
            return changed;
        }

        private void AdvanceDirect()
        {
            while (pendingMessages.Count > 0)
            {
                int index = pendingMessages.FindIndex(message => message.At <= Time.unscaledTime);
                if (index < 0) break;
                var pending = pendingMessages[index];
                pendingMessages.RemoveAt(index);
                if (!pending.System) Deliver(pending.Contact, pending.Body);
                else if (!string.IsNullOrEmpty(pending.Body))
                {
                    int contact = Array.IndexOf(contactNames, pending.Contact);
                    if (contact >= 0) MarkDirectRepliesRead(contact);
                    RenderDirect();
                }
                pending.After?.Invoke();
            }

            if (directHistory == null || !directHistory.isActiveAndEnabled) return;
            if (displayedContact != directIndex || displayedMessages != messages[directIndex].Count ||
                Mathf.Abs(directHistory.viewport.rect.width - directWidth) > .5f || Clock.Date != directDate)
                RenderDirect();
            else if (UpdateDirectTyping())
                FollowDirectHistory();
        }

        private void FollowDirectHistory()
        {
            directHistory.StopMovement();
            directHistory.verticalNormalizedPosition = 0;
        }

        private void AddDirectScrollbar(ScrollRect history)
        {
            var rail = Fill(history.transform, "ScrollBar", 0, 10, 5, 10);
            rail.anchorMin = Vector2.right;
            rail.offsetMin = new Vector2(-9, 10);
            Paint(rail, DirectColor.Header, true);
            var scrollbar = rail.gameObject.AddComponent<Scrollbar>();
            var handle = Fill(Fill(rail, "SlidingArea"), "Handle");
            RoundDirect(Paint(handle, DirectColor.Divider, true), DirectColor.Divider);
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = handle.GetComponent<Image>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            history.verticalScrollbar = scrollbar;
            history.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        }

        private void AddDirectAvatar(RectTransform rect)
        {
            AddIcon(rect, NorthwellIcon.Glyph.Disc, DirectColor.Avatar);
            AddIcon(Fill(rect, "ProfileOutline", 8, 8, 8, 8), NorthwellIcon.Glyph.Profile, DirectColor.Muted);
        }

        private TMP_Text DirectLabel(RectTransform rect, string value, float size, Color? color = null,
            bool bold = false, bool wrap = false)
        {
            var label = ui.Label(rect, value, size, color: color ?? DirectColor.Text, wrap: wrap);
            if (bold) label.fontStyle = FontStyles.Bold;
            return label;
        }

        private Button DirectButton(RectTransform rect, Color normal, Action action, bool clickSound = true)
        {
            var button = ui.Button(rect, "", null);
            RoundDirect((Image)button.targetGraphic, Color.white);
            button.colors = DirectButtonColors(normal);
            if (clickSound) ui.Bind(button, action);
            else button.onClick.AddListener(() => action());
            return button;
        }

        private static ColorBlock DirectButtonColors(Color normal)
        {
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = normal;
            colors.highlightedColor = normal.a == 0 ? DirectColor.Incoming : Color.Lerp(normal, Color.white, .07f);
            colors.pressedColor = DirectColor.Selected;
            colors.selectedColor = Color.Lerp(DirectColor.Selected, DirectColor.Accent, .17f);
            colors.fadeDuration = DirectTransition;
            return colors;
        }

        private void RoundDirect(Image image, Color color)
        {
            if (directCorners == null)
            {
                const int size = 32, radius = 8;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var corner = new Vector2(Mathf.Max(0, Mathf.Abs(x + .5f - size * .5f) - (size * .5f - radius)),
                        Mathf.Max(0, Mathf.Abs(y + .5f - size * .5f) - (size * .5f - radius)));
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(radius + .5f - corner.magnitude) * 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                directCorners = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100,
                    0, SpriteMeshType.FullRect, Vector4.one * radius);
            }
            image.sprite = directCorners;
            image.type = Image.Type.Sliced;
            image.color = color;
        }

        private void FadeDirect(CanvasGroup group, float from)
        {
            if (isActiveAndEnabled) StartCoroutine(FadeDirectGroup(group, from));
        }

        private static IEnumerator FadeDirectGroup(CanvasGroup group, float from)
        {
            float started = Time.unscaledTime;
            while (group != null)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - started) / DirectTransition);
                group.alpha = Mathf.SmoothStep(from, 1, progress);
                if (progress >= 1) yield break;
                yield return null;
            }
        }

        private static RectTransform DirectTop(Transform parent, string name, float left, float top, float right, float height)
        {
            var rect = Rect(parent, name);
            rect.anchorMin = Vector2.up;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(-left - right, height);
            return rect;
        }

        private static RectTransform DirectBottom(Transform parent, string name, float left, float right, float bottom, float height)
        {
            var rect = DirectTop(parent, name, left, 0, right, height);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(left, bottom);
            return rect;
        }

        private static RectTransform DirectTrailing(Transform parent, string name, float right, float top, float width, float height)
        {
            var rect = Box(parent, name, -right - width, top, width, height);
            rect.anchorMin = rect.anchorMax = Vector2.one;
            return rect;
        }

    }
}
