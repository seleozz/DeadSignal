using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// Список задач в левом верхнем углу. Новая задача выезжает с подсветкой и звуком,
    /// выполненная зачёркивается, отмечается галочкой и через пару секунд исчезает.
    /// За компьютером список перемещается вправо и остаётся видимым.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuestHud : MonoBehaviour
    {
        private const float RowHeight = 40f;
        private const float HideCompletedAfter = 3.5f;
        private static readonly Color Cyan = new Color32(98, 196, 237, 255);

        private sealed class Row
        {
            public QuestLog.Quest Quest;
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Box, Fill, Glow;
            public TextMeshProUGUI Label;
            public float Born, GlowAt, Y;
            public bool Removing;
            public float RemoveStart;
        }

        private FirstPersonController player;
        private PlayerHealth health;
        private Canvas canvas;
        private CanvasGroup panelGroup;
        private RectTransform panel;
        private RectTransform computerBackdrop;
        private bool atComputer;
        private RectTransform list;
        private CanvasGroup banner;
        private TextMeshProUGUI bannerText;
        private float bannerTime = -10f;
        private readonly List<Row> rows = new();
        private AudioSource audioSource;
        private AudioClip newClip, doneClip;

        private void Awake()
        {
            player = GetComponent<FirstPersonController>();
            health = GetComponent<PlayerHealth>();
            BuildUi();
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.ignoreListenerPause = true;
            newClip = Chime("QuestNew", new[] { 660f, 990f }, 0.11f);
            doneClip = Chime("QuestDone", new[] { 523f, 659f, 784f }, 0.09f);
        }

        private void OnEnable()
        {
            QuestLog.Added += OnAdded;
            QuestLog.Updated += OnUpdated;
            QuestLog.Completed += OnCompleted;
            QuestLog.Cleared += OnCleared;
            foreach (QuestLog.Quest quest in QuestLog.Quests) CreateRow(quest, animate: false);
        }

        private void OnDisable()
        {
            QuestLog.Added -= OnAdded;
            QuestLog.Updated -= OnUpdated;
            QuestLog.Completed -= OnCompleted;
            QuestLog.Cleared -= OnCleared;
            OnCleared();
            if (panelGroup != null) panelGroup.alpha = 0f;
            if (banner != null) banner.alpha = 0f;
        }

        private void OnDestroy()
        {
            if (panel != null) Destroy(panel.gameObject);
            if (canvas != null) Destroy(canvas.gameObject);
            if (newClip != null) Destroy(newClip);
            if (doneClip != null) Destroy(doneClip);
        }

        internal void SetComputerOverlay(RectTransform overlay)
        {
            if (panel == null) return;
            panel.SetParent(overlay != null ? overlay : canvas.transform, false);
        }

        private void OnAdded(QuestLog.Quest quest)
        {
            CreateRow(quest, animate: true);
            ShowBanner("НОВАЯ ЗАДАЧА", quest.Title);
            audioSource.PlayOneShot(newClip, 0.15f);
        }

        private void OnUpdated(QuestLog.Quest quest)
        {
            Row row = rows.Find(item => item.Quest == quest);
            if (row != null) Paint(row);
        }

        private void OnCompleted(QuestLog.Quest quest)
        {
            Row row = rows.Find(item => item.Quest == quest);
            if (row == null) return;
            Paint(row);
            row.GlowAt = Time.unscaledTime;
            audioSource.PlayOneShot(doneClip, 0.17f);
            ShowBanner("ЗАДАЧА ВЫПОЛНЕНА", quest.Title);
        }

        private void OnCleared()
        {
            foreach (Row row in rows)
                if (row.Rect != null) Destroy(row.Rect.gameObject);
            rows.Clear();
        }

        private void Update()
        {
            bool usingComputer = player.IsUsingComputer;
            if (atComputer != usingComputer)
            {
                atComputer = usingComputer;
                Vector2 corner = new Vector2(atComputer ? 1f : 0f, 1f);
                panel.anchorMin = panel.anchorMax = panel.pivot = corner;
                panel.anchoredPosition = atComputer ? new Vector2(-46f, -64f) : new Vector2(46f, -42f);
                computerBackdrop.gameObject.SetActive(atComputer);
            }

            bool visible = (!player.IsInputBlocked || atComputer) && (health == null || !health.IsDead) && rows.Count > 0;
            panelGroup.alpha = Mathf.MoveTowards(panelGroup.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 5f);

            float now = Time.unscaledTime;
            float y = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                Row row = rows[i];
                if (row.Quest.Done && !row.Removing && now - row.Quest.ChangedAt > HideCompletedAfter)
                {
                    row.Removing = true;
                    row.RemoveStart = now;
                }

                float appear = Mathf.Clamp01((now - row.Born) / 0.35f);
                float fade = row.Removing ? 1f - Mathf.Clamp01((now - row.RemoveStart) / 0.4f) : 1f;
                if (row.Removing && fade <= 0f)
                {
                    Destroy(row.Rect.gameObject);
                    rows.RemoveAt(i--);
                    continue;
                }

                row.Y = Mathf.Lerp(row.Y, y, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
                float ease = 1f - (1f - appear) * (1f - appear);
                row.Rect.anchoredPosition = new Vector2(-24f * (1f - ease), row.Y);
                row.Group.alpha = ease * fade;
                // Подсветка новой/выполненной задачи гаснет за ~1.6 с.
                float glow = Mathf.Clamp01(1f - (now - row.GlowAt) / 1.6f);
                row.Glow.color = new Color(Cyan.r, Cyan.g, Cyan.b, 0.22f * glow);
                y -= RowHeight * fade;
            }

            if (atComputer) computerBackdrop.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 48f - y);

            float bannerAge = now - bannerTime;
            banner.alpha = bannerAge < 0.3f ? bannerAge / 0.3f : bannerAge < 2.6f ? 1f : Mathf.Clamp01(1f - (bannerAge - 2.6f) / 0.5f);
            if (player.IsInputBlocked || !visible) banner.alpha = 0f;
        }

        private void ShowBanner(string caption, string title)
        {
            bannerText.text = $"<size=60%><color=#62C4ED>{caption}</color></size>\n{title}";
            bannerTime = Time.unscaledTime;
        }

        // ───────────────────────────── UI ─────────────────────────────

        private void BuildUi()
        {
            canvas = UiKit.Canvas("Quest HUD", 120);
            panel = UiKit.Rect(canvas.transform, "Quests", new Vector2(46f, -42f), new Vector2(520f, 400f),
                new Vector2(0f, 1f), new Vector2(0f, 1f));
            panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            panelGroup.alpha = 0f;
            panelGroup.interactable = false;
            panelGroup.blocksRaycasts = false;
            computerBackdrop = UiKit.RoundedImage(panel, "Computer Backdrop", UiKit.Panel).rectTransform;
            Place(computerBackdrop, new Vector2(-14f, 10f), new Vector2(534f, 48f));
            computerBackdrop.gameObject.SetActive(false);
            var accent = UiKit.Image(panel, "Accent", Cyan);
            Place(accent.rectTransform, new Vector2(0f, 0f), new Vector2(3f, 22f));
            var header = UiKit.Text(panel, "Header", "ЗАДАЧИ", 17f, UiKit.Muted);
            header.characterSpacing = 8f;
            Place(header.rectTransform, new Vector2(14f, 1f), new Vector2(300f, 24f));
            list = UiKit.Rect(panel, "List", new Vector2(0f, -38f), new Vector2(520f, 360f), new Vector2(0f, 1f), new Vector2(0f, 1f));

            RectTransform bannerRect = UiKit.Rect(canvas.transform, "Banner", new Vector2(0f, -110f), new Vector2(900f, 90f),
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            banner = bannerRect.gameObject.AddComponent<CanvasGroup>();
            banner.alpha = 0f;
            bannerText = UiKit.Text(bannerRect, "Text", "", 30f, UiKit.Ivory, TextAlignmentOptions.Top);
            bannerText.characterSpacing = 2f;
            UiKit.Stretch(bannerText.rectTransform);
        }

        private void CreateRow(QuestLog.Quest quest, bool animate)
        {
            if (rows.Exists(item => item.Quest == quest)) return;
            RectTransform rect = UiKit.Rect(list, quest.Id, Vector2.zero, new Vector2(520f, RowHeight - 4f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            var row = new Row
            {
                Quest = quest, Rect = rect, Group = rect.gameObject.AddComponent<CanvasGroup>(),
                Born = animate ? Time.unscaledTime : -10f, GlowAt = animate ? Time.unscaledTime : -10f, Y = rows.Count * -RowHeight
            };

            row.Glow = UiKit.RoundedImage(rect, "Glow", Color.clear);
            Place(row.Glow.rectTransform, new Vector2(-10f, 2f), new Vector2(500f, RowHeight - 2f));
            row.Box = UiKit.RoundedImage(rect, "Box", new Color(1f, 1f, 1f, 0.55f));
            Place(row.Box.rectTransform, new Vector2(2f, -8f), new Vector2(20f, 20f));
            var inner = UiKit.RoundedImage(row.Box.transform, "Inner", new Color32(10, 13, 16, 230));
            UiKit.Stretch(inner.rectTransform, 2f);
            row.Fill = UiKit.RoundedImage(row.Box.transform, "Fill", Cyan);
            UiKit.Stretch(row.Fill.rectTransform, 4f);
            row.Label = UiKit.Text(rect, "Label", "", 22f, UiKit.Ivory);
            row.Label.textWrappingMode = TextWrappingModes.NoWrap;
            row.Label.overflowMode = TextOverflowModes.Ellipsis;
            Place(row.Label.rectTransform, new Vector2(36f, -4f), new Vector2(470f, 32f));

            rows.Add(row);
            Paint(row);
        }

        private static void Paint(Row row)
        {
            QuestLog.Quest quest = row.Quest;
            string progress = string.IsNullOrEmpty(quest.Progress) ? "" : $"  <color=#62C4ED>{quest.Progress}</color>";
            row.Label.text = quest.Done ? $"<s>{quest.Title}</s>" : quest.Title + progress;
            row.Label.color = quest.Done ? new Color32(130, 138, 140, 255) : UiKit.Ivory;
            row.Fill.enabled = quest.Done;
            row.Box.color = quest.Done ? Cyan : new Color(1f, 1f, 1f, 0.55f);
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static AudioClip Chime(string name, float[] notes, float noteLength)
        {
            const int rate = 44100;
            int perNote = (int)(rate * noteLength);
            int tail = rate / 3;
            int samples = perNote * notes.Length + tail;
            var data = new float[samples];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = n * perNote;
                for (int i = 0; start + i < samples; i++)
                {
                    float t = i / (float)rate;
                    float envelope = Mathf.Min(1f, t * 200f) * Mathf.Exp(-t * 7f);
                    data[start + i] += (Mathf.Sin(2f * Mathf.PI * notes[n] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * notes[n] * t)) * envelope * 0.25f;
                }
            }
            var clip = AudioClip.Create(name, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
