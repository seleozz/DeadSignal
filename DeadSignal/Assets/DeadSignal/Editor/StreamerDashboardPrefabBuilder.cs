using System;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DeadSignal.Streaming.Editor
{
    internal sealed class StreamerDashboardPrefabBuilder
    {
        private static readonly Color Background = Hex("#0B1112");
        private static readonly Color Header = Hex("#111C1D");
        private static readonly Color Panel = Hex("#142021");
        private static readonly Color Row = Hex("#182627");
        private static readonly Color Stroke = Hex("#2B3E3E");
        private static readonly Color Ink = Hex("#EEF7F3");
        private static readonly Color Muted = Hex("#9DB1AE");
        private static readonly Color Mint = Hex("#74E6C0");
        private static readonly Color Deep = Hex("#091311");
        private static readonly Color Story = Hex("#F791A1");

        internal const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private readonly TMP_FontAsset font;
        private SerializedObject view;

        internal StreamerDashboardPrefabBuilder(TMP_FontAsset font) => this.font = font;

        internal GameObject Build(AudioClip donation, AudioClip anonymous)
        {
            var root = new GameObject("Streamer Computer Dashboard");
            var computer = root.AddComponent<StreamingComputer>();
            var screen = new GameObject("Streamer Dashboard Canvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(StreamDashboardView));
            screen.transform.SetParent(root.transform, false);
            var canvas = screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = screen.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var viewComponent = screen.GetComponent<StreamDashboardView>();
            view = new SerializedObject(viewComponent);
            Set(view, "screen", screen.GetComponent<CanvasGroup>());
            RectTransform app = Fill(screen.GetComponent<RectTransform>(), "Dashboard", Background, raycast: true);
            var controls = Fill(app, "Dashboard Controls");
            Set(view, "controls", controls.gameObject.AddComponent<CanvasGroup>());

            BuildHeader(controls);
            BuildSummary(controls);
            var workspace = Region(controls, "Dashboard Workspace", Vector2.zero, Vector2.one, 40, 40, 174, 28);
            var preview = Region(workspace, "Stream Preview", new Vector2(0, .445f), new Vector2(.64f, 1), 0, 10, 0, 10);
            var auction = Region(workspace, "Location Auction", Vector2.zero, new Vector2(.64f, .445f), 0, 10, 10, 0);
            var chat = Region(workspace, "Stream Chat", new Vector2(.64f, .285f), Vector2.one, 10, 0, 0, 10);
            var donations = Region(workspace, "Recent Donations", new Vector2(.64f, 0), new Vector2(1, .285f), 10, 0, 10, 0);
            BuildPreview(preview);
            BuildAuction(auction);
            BuildChat(chat);
            BuildDonations(donations);
            BuildSettings(app);
            BuildStory(app);
            view.ApplyModifiedPropertiesWithoutUndo();
            screen.SetActive(false);

            var cameraObject = new GameObject("Room Feed Camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.transform.localPosition = new Vector3(1.65f, 1.89f, -1.60f);
            cameraObject.transform.LookAt(new Vector3(-0.65f, 1.12f, 1.43f));
            var camera = cameraObject.GetComponent<Camera>();
            camera.enabled = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 35f;
            camera.fieldOfView = 58;
            camera.allowHDR = false;
            camera.allowMSAA = false;

            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            var driver = new SerializedObject(computer);
            Set(driver, "dashboard", viewComponent);
            Set(driver, "previewCamera", camera);
            Set(driver, "audioOutput", audio);
            Set(driver, "donationChime", donation);
            Set(driver, "anonymousAlert", anonymous);
            driver.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        private void BuildHeader(RectTransform app)
        {
            var bar = Top(app, "Control Bar", 0, 0, 0, 72);
            Surface(bar, Header);
            Surface(Region(bar, "Header Rule", Vector2.zero, Vector2.right, 0, 0, -1, 0), Stroke);
            var mark = Corner(bar, "Signal Mark", false, 40, 16, 40, 40);
            Surface(mark, Mint);
            Surface(Corner(mark, "Wave One", false, 9, 17, 4, 12), Deep);
            Surface(Corner(mark, "Wave Two", false, 17, 9, 4, 22), Deep);
            Surface(Corner(mark, "Wave Three", false, 25, 13, 4, 15), Deep);
            var brand = Text(Corner(bar, "Product Name", false, 94, 13, 380, 44), "DEAD SIGNAL", 25, Ink, bold: true);
            brand.characterSpacing = 4;
            var close = MakeButton(Corner(bar, "Close Dashboard", true, 40, 15, 140, 42), "ESC  /  CLOSE");
            Set(view, "closeButton", close);
            var settings = MakeButton(Corner(bar, "Stream Settings", true, 195, 15, 196, 42), "STREAM SETTINGS");
            Set(view, "settingsButton", settings);
            var profile = Corner(bar, "Streamer Profile", true, 418, 13, 186, 46);
            var monogram = Corner(profile, "Streamer Avatar", false, 0, 2, 42, 42);
            Surface(monogram, Stroke);
            Text(Fill(monogram, "Avatar Initial"), "NR", 19, Mint, true, TextAlignmentOptions.Center);
            Text(Top(profile, "Streamer Name", 52, 0, 0, 25), "Night Relay", 23, Ink, true);
            Text(Top(profile, "Username", 52, 0, 24, 21), "@NightRelay", 17, Muted);
        }

        private void BuildSummary(RectTransform app)
        {
            Text(Corner(app, "Dashboard Heading", false, 40, 92, 750, 64), "Stream dashboard", 47, Ink, true);
            Set(view, "clock", Metric(app, "UPTIME", 40, "00:00:00"));
            Set(view, "viewers", Metric(app, "VIEWERS", 219, "0"));
            Set(view, "status", Metric(app, "STATUS", 398, "OFFLINE", true));
        }

        private TMP_Text Metric(RectTransform app, string title, float right, string value, bool indicator = false)
        {
            var card = Corner(app, title + " Metric", true, right, 92, 164, 64);
            Surface(card, Panel);
            Text(Top(card, title + " Caption", 13, 10, 6, 21), title, 15, Muted, true).characterSpacing = 2;
            if (indicator)
                Set(view, "statusLight", Surface(Corner(card, "Live Status Light", false, 15, 35, 9, 9), Muted));
            return Text(Top(card, title + " Value", indicator ? 31 : 13, 10, 27, 31), value, 25, Ink, true);
        }

        private void BuildPreview(RectTransform panel)
        {
            Surface(panel, Panel);
            Text(Top(panel, "Preview Heading", 20, 225, 11, 34), "Stream preview", 28, Ink, true);
            Set(view, "title", Text(Top(panel, "Stream Title", 20, 226, 47, 28), StreamSession.DefaultTitle, 21, Muted));
            Button start = MakeButton(Corner(panel, "Start Stream", true, 20, 21, 182, 43), "START STREAM", true);
            Set(view, "startStream", start);
            Set(view, "startStreamLabel", start.GetComponentInChildren<TMP_Text>());

            var viewport = Region(panel, "Camera Viewport", Vector2.zero, Vector2.one, 15, 15, 84, 15);
            Surface(viewport, Deep);
            viewport.gameObject.AddComponent<RectMask2D>();
            var picture = Fill(viewport, "Room Camera Image").gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            var aspect = picture.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            aspect.aspectRatio = 16f / 9f;
            Set(view, "preview", picture);
            var badge = Corner(viewport, "Preview Badge", false, 16, 16, 130, 32);
            Surface(badge, Deep);
            Set(view, "previewBadge", Text(Fill(badge, "Preview Badge Text"), "PREVIEW", 16, Mint, true, TextAlignmentOptions.Center));
            var source = Bottom(viewport, "Room Feed Label", 16, 16, 9, 31);
            Text(source, "ROOM CAM 01", 16, Ink, true).characterSpacing = 2;
        }

        private void BuildAuction(RectTransform panel)
        {
            Surface(panel, Panel);
            Text(Top(panel, "Auction Heading", 20, 228, 10, 34), "Location auction", 28, Ink, true);
            Set(view, "auctionStatus", Text(Top(panel, "Auction Status", 20, 230, 46, 26), "Go live to open bidding.", 20, Muted));
            Button start = MakeButton(Corner(panel, "Start Auction", true, 20, 21, 194, 43), "START AUCTION", true);
            Set(view, "startAuction", start);
            Set(view, "startAuctionLabel", start.GetComponentInChildren<TMP_Text>());

            var bids = Region(panel, "Auction Bids", Vector2.zero, Vector2.one, 15, 15, 81, 15);
            var labels = new TMP_Text[StreamSession.Destinations.Count];
            var bidders = new TMP_Text[labels.Length];
            var bars = new Image[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                float upper = 1f - (float)i / labels.Length;
                float lower = 1f - (float)(i + 1) / labels.Length;
                var row = Region(bids, StreamSession.Destinations[i], new Vector2(0, lower), new Vector2(1, upper), 0, 0, 3, 3);
                Surface(row, Row);
                Text(Region(row, "Destination", new Vector2(0, .28f), new Vector2(.53f, 1), 13, 6, 0, 0),
                    StreamSession.Destinations[i], 22, Ink, true);
                bidders[i] = Text(Region(row, "Bidder", new Vector2(.54f, .28f), new Vector2(.80f, 1), 5, 6, 0, 0),
                    "No bids", 18, Muted);
                labels[i] = Text(Region(row, "Amount", new Vector2(.80f, .28f), Vector2.one, 0, 13, 0, 0),
                    "—", 21, Ink, true, TextAlignmentOptions.MidlineRight);
                var rail = Bottom(row, "Bid Bar", 13, 13, 7, 3);
                Surface(rail, Stroke);
                bars[i] = Surface(Fill(rail, "Bid Fill"), Mint);
                bars[i].sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                bars[i].type = Image.Type.Filled;
                bars[i].fillMethod = Image.FillMethod.Horizontal;
                bars[i].fillAmount = 0;
            }
            SetArray(view, "bidLabels", labels);
            SetArray(view, "bidderLabels", bidders);
            SetArray(view, "bidBars", bars);
        }

        private void BuildChat(RectTransform panel)
        {
            Surface(panel, Panel);
            Text(Top(panel, "Chat Heading", 20, 20, 14, 38), "Stream chat", 28, Ink, true);
            var shell = Region(panel, "Chat Scroll", Vector2.zero, Vector2.one, 15, 15, 65, 15);
            Surface(shell, Background, true);
            var scroll = shell.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 38;
            var viewport = Fill(shell, "Chat Viewport", Color.clear, raycast: true);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Top(viewport, "Chat Content", 0, 0, 0, 20);
            content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            var text = Text(Region(content, "Chat Messages", Vector2.zero, Vector2.one, 14, 14, 11, 0),
                "Chat connects when you go live.", 22, Ink, alignment: TextAlignmentOptions.TopLeft, wrap: true, rich: true);
            text.lineSpacing = 37;
            scroll.viewport = viewport;
            scroll.content = content;
            Set(view, "chatScroll", scroll);
            Set(view, "chatBody", text);
        }

        private void BuildDonations(RectTransform panel)
        {
            Surface(panel, Panel);
            Text(Top(panel, "Donations Heading", 20, 20, 12, 38), "Recent donations", 28, Ink, true);
            var body = Text(Region(panel, "Donation Feed", Vector2.zero, Vector2.one, 20, 20, 67, 16),
                "No donations yet.", 20, Ink, alignment: TextAlignmentOptions.TopLeft, wrap: true, rich: true);
            body.lineSpacing = 42;
            Set(view, "donationBody", body);
        }

        private void BuildSettings(RectTransform app)
        {
            var modal = Modal(app, "Settings Overlay", new Vector2(720, 374), out var card);
            Text(Top(card, "Settings Heading", 32, 32, 19, 51), "Stream settings", 35, Ink, true);
            Text(Top(card, "Stream Title Label", 32, 32, 89, 25), "STREAM TITLE", 17, Muted, true);
            var fieldRect = Top(card, "Stream Title Input", 32, 32, 122, 54);
            var fieldImage = Surface(fieldRect, Background, true);
            var textArea = Region(fieldRect, "Title Text Area", Vector2.zero, Vector2.one, 13, 13, 4, 4);
            textArea.gameObject.AddComponent<RectMask2D>();
            var entered = Text(Fill(textArea, "Entered Title"), "", 24, Ink);
            var placeholder = Text(Fill(textArea, "Title Placeholder"), "Enter a stream title", 24, Muted);
            var field = fieldRect.gameObject.AddComponent<TMP_InputField>();
            field.targetGraphic = fieldImage;
            field.textViewport = textArea;
            field.textComponent = entered;
            field.placeholder = placeholder;
            field.characterLimit = 58;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.customCaretColor = true;
            field.caretColor = Mint;
            Set(view, "titleInput", field);

            var alertRow = Top(card, "Donation Alert Setting", 32, 32, 203, 47);
            var clickArea = Surface(alertRow, Row, true);
            var box = Corner(alertRow, "Toggle Box", false, 11, 11, 24, 24);
            Surface(box, Stroke);
            var check = Surface(Region(box, "Toggle Check", Vector2.zero, Vector2.one, 5, 5, 5, 5), Mint);
            Text(Top(alertRow, "Toggle Label", 49, 12, 0, 47), "Donation alert audio", 22, Ink);
            var toggle = alertRow.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = clickArea;
            toggle.graphic = check;
            toggle.isOn = true;
            Set(view, "alertsToggle", toggle);

            Set(view, "cancelSettings", MakeButton(Corner(card, "Cancel Settings", true, 220, 288, 139, 48), "CANCEL"));
            Set(view, "saveSettings", MakeButton(Corner(card, "Save Settings", true, 32, 288, 171, 48), "SAVE SETTINGS", true));
            Set(view, "settingsModal", modal);
        }

        private void BuildStory(RectTransform app)
        {
            var modal = Modal(app, "Anonymous Donation Overlay", new Vector2(895, 436), out var card);
            Set(view, "storyAccent", Surface(Top(card, "Alert Accent", 0, 0, 0, 4), Story));
            var tag = Text(Top(card, "Donor", 36, 36, 25, 30), "ANONYMOUS DONATION", 19, Story, true);
            tag.characterSpacing = 3;
            Set(view, "storyAmount", Text(Top(card, "Story Donation Amount", 32, 32, 61, 100), "300,000 RUB", 83, Ink, true));
            Set(view, "storyMessage", Text(Top(card, "Donation Message", 36, 36, 179, 71),
                StreamSession.AnonymousMessage, 31, Ink, alignment: TextAlignmentOptions.TopLeft, wrap: true));
            var winner = Top(card, "Winning Destination", 36, 36, 264, 44);
            Surface(winner, Row);
            Text(Top(winner, "Winning Destination Text", 12, 12, 0, 44),
                "AUCTION WINNER   /   Mysterious Abandoned Forest", 23, Story, true);
            Set(view, "acknowledge", MakeButton(Corner(card, "Acknowledge Donation", true, 36, 349, 255, 54), "ACKNOWLEDGE", true));
            Set(view, "storyModal", modal);
        }

        private static CanvasGroup Modal(RectTransform parent, string name, Vector2 size, out RectTransform card)
        {
            var overlay = Fill(parent, name, new Color(.018f, .032f, .036f, .91f), raycast: true);
            var group = overlay.gameObject.AddComponent<CanvasGroup>();
            card = Region(overlay, "Dialog", Vector2.one * .5f, Vector2.one * .5f, -size.x / 2, -size.x / 2, -size.y / 2, -size.y / 2);
            Surface(card, Panel);
            overlay.gameObject.SetActive(false);
            return group;
        }

        private Button MakeButton(RectTransform box, string label, bool primary = false)
        {
            Image image = Surface(box, Color.white, true);
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.colors = new ColorBlock
            {
                normalColor = primary ? Mint : Row,
                highlightedColor = primary ? Hex("#A9F5D9") : Stroke,
                selectedColor = primary ? Hex("#A9F5D9") : Stroke,
                pressedColor = primary ? Hex("#4EB894") : Hex("#385352"),
                disabledColor = Stroke, colorMultiplier = 1, fadeDuration = .12f
            };
            Text(Fill(box, "Label"), label, 17, primary ? Deep : Ink, true, TextAlignmentOptions.Center).characterSpacing = 1;
            return button;
        }

        private TMP_Text Text(RectTransform rect, string value, float size, Color color, bool bold = false,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool wrap = false, bool rich = false)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.richText = rich;
            text.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            text.overflowMode = wrap ? TextOverflowModes.Overflow : TextOverflowModes.Ellipsis;
            return text;
        }

        private static Image Surface(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private static RectTransform Fill(RectTransform parent, string name, Color? color = null, bool raycast = false)
        {
            var rect = Region(parent, name, Vector2.zero, Vector2.one, 0, 0, 0, 0);
            if (color.HasValue) Surface(rect, color.Value, raycast);
            return rect;
        }

        private static RectTransform Top(RectTransform parent, string name, float left, float right, float top, float height)
            => Region(parent, name, Vector2.up, Vector2.one, left, right, top, -top - height);

        private static RectTransform Bottom(RectTransform parent, string name, float left, float right, float bottom, float height)
            => Region(parent, name, Vector2.zero, Vector2.right, left, right, -bottom - height, bottom);

        private static RectTransform Corner(RectTransform parent, string name, bool right, float x, float y, float width, float height)
            => right
                ? Region(parent, name, Vector2.one, Vector2.one, -x - width, x, y, -y - height)
                : Region(parent, name, Vector2.up, Vector2.up, x, -x - width, y, -y - height);

        private static RectTransform Region(RectTransform parent, string name, Vector2 min, Vector2 max,
            float left, float right, float top, float bottom)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        internal static void Set(SerializedObject target, string field, UnityEngine.Object value) =>
            target.FindProperty(field).objectReferenceValue = value;

        private static void SetArray<T>(SerializedObject target, string field, T[] values) where T : UnityEngine.Object
        {
            var property = target.FindProperty(field);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var color) ? color
            : throw new ArgumentException("Invalid UI color: " + hex, nameof(hex));
    }
}
