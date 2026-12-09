using System.Collections;
using DeadSignal.Streaming;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// Переход «комната стримера → лес». Запускается сам, когда на аукционе нажали «Подтвердить место»
    /// (StreamSession.AnyForestAccepted): затемнение, титры о дороге с шумом мотора и пролетающими фонарями,
    /// фоновая загрузка сцены Forest и плавное появление в лесу. Пропуск — Пробел / Enter / Esc.
    /// </summary>
    public sealed class ForestTripTransition : MonoBehaviour
    {
        public const string ForestSceneName = "Forest";
        private const string ForestScenePath = "Assets/DeadSignal/Scenes/Forest.unity";
        public const string DriveSceneName = "Drive";
        private const string DriveScenePath = "Assets/DeadSignal/Scenes/Drive.unity";

        /// <summary>Есть ли сцена поездки на машине (тогда сначала едем, а лес — после неё).</summary>
        private static bool HasDrive =>
            Application.CanStreamedLevelBeLoaded(DriveSceneName)
#if UNITY_EDITOR
            || System.IO.File.Exists(DriveScenePath)
#endif
            ;

        private static readonly string[] Lines =
        {
            "Сборы заняли двадцать минут.",
            "Телефон, пауэрбанк, фонарь, немного еды.",
            "Сосед одолжил свою старую машину.",
            "Даже не спросил, зачем мне ночью в заповедник.",
        };

        private static ForestTripTransition active;

        private CanvasGroup blackout;
        private CanvasGroup textGroup;
        private TextMeshProUGUI caption, titleText;
        private CanvasGroup titleGroup;
        private RectTransform sweep;
        private CanvasGroup sweepGroup;
        private AudioSource rumble;
        private AudioClip rumbleClip;
        private TMP_FontAsset ownedFont;
        private bool skipRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Register()
        {
            active = null;
            StreamSession.AnyForestAccepted -= Begin;
            StreamSession.AnyForestAccepted += Begin;
        }

        /// <summary>Запустить переход вручную (например, из другого скрипта или для отладки).</summary>
        public static void Begin()
        {
            if (active != null) return;
            var go = new GameObject("ForestTripTransition");
            DontDestroyOnLoad(go);
            active = go.AddComponent<ForestTripTransition>();
        }

        private void Awake()
        {
            BuildUi();
            BuildAudio();
            StartCoroutine(Run());
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
                skipRequested = true;
            if (Gamepad.current?.buttonSouth.wasPressedThisFrame == true)
                skipRequested = true;
        }

        private IEnumerator Run()
        {
            // Небольшая пауза, чтобы игрок увидел, что место подтверждено.
            yield return Wait(1.2f, skippable: false);
            yield return Fade(blackout, 0f, 1f, 1.6f);
            Cursor.visible = false;

            bool drive = HasDrive;
            if (drive) titleText.text = "ЛЕСОВОЗНАЯ ДОРОГА";
            AsyncOperation load = drive ? LoadDrive() : LoadForest();
            if (load == null)
            {
                Debug.LogError($"[ForestTripTransition] Сцена «{ForestSceneName}» не добавлена в Build Settings. Запусти DeadSignal → Add Scenes To Build.");
                yield return Fade(blackout, 1f, 0f, 1f);
                Finish();
                yield break;
            }
            load.allowSceneActivation = false;

            StartCoroutine(Fade(rumble, 0f, 0.28f, 2f));
            StartCoroutine(StreetLights());
            textGroup.alpha = 0f;
            foreach (string line in Lines)
            {
                if (skipRequested) break;
                caption.text = line;
                yield return Fade(textGroup, 0f, 1f, 0.7f);
                yield return Wait(2.6f, skippable: true);
                yield return Fade(textGroup, textGroup.alpha, 0f, 0.5f);
            }

            textGroup.alpha = 0f;
            yield return Fade(titleGroup, 0f, 1f, 1.2f);
            yield return Wait(skipRequested ? 0.8f : 2.4f, skippable: false);

            while (load.progress < 0.9f) yield return null;
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;
            yield return null;

            StartCoroutine(Fade(rumble, rumble.volume, 0f, 2.5f));
            StartCoroutine(Fade(sweepGroup, sweepGroup.alpha, 0f, 0.5f));
            yield return Fade(titleGroup, 1f, 0f, 0.9f);
            yield return Fade(blackout, 1f, 0f, 2.2f);
            Finish();
        }

        private static AsyncOperation LoadDrive()
        {
            if (Application.CanStreamedLevelBeLoaded(DriveSceneName))
                return SceneManager.LoadSceneAsync(DriveSceneName, LoadSceneMode.Single);
#if UNITY_EDITOR
            return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                DriveScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            return null;
#endif
        }

        private static AsyncOperation LoadForest()
        {
            if (Application.CanStreamedLevelBeLoaded(ForestSceneName))
                return SceneManager.LoadSceneAsync(ForestSceneName, LoadSceneMode.Single);
#if UNITY_EDITOR
            // В редакторе сцену можно загрузить и без Build Settings.
            return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ForestScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            return null;
#endif
        }

        private void Finish()
        {
            active = null;
            Destroy(gameObject);
        }

        private IEnumerator Wait(float seconds, bool skippable)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (skippable && skipRequested) yield break;
                yield return null;
            }
        }

        private static IEnumerator Fade(CanvasGroup group, float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                yield return null;
            }
            group.alpha = to;
        }

        private static IEnumerator Fade(AudioSource source, float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (source == null) yield break;
                source.volume = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            if (source != null) source.volume = to;
        }

        /// <summary>Пролетающие за окном фонари — тёплые полосы света через экран.</summary>
        private IEnumerator StreetLights()
        {
            sweepGroup.alpha = 1f;
            float width = ((RectTransform)sweep.parent).rect.width;
            while (true)
            {
                float duration = Random.Range(0.9f, 1.4f);
                for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
                {
                    float x = Mathf.Lerp(-width * 0.75f, width * 0.75f, t / duration);
                    sweep.anchoredPosition = new Vector2(x, 0f);
                    yield return null;
                }
                yield return new WaitForSecondsRealtime(Random.Range(0.6f, 2.4f));
            }
        }

        // ───────────────────────────── UI / Audio ─────────────────────────────

        private void BuildUi()
        {
            var canvasObject = new GameObject("TransitionCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            blackout = Group(canvasObject.transform, "Blackout");
            Stretch(MakeImage(blackout.transform, "Black", Color.black).rectTransform);
            blackout.alpha = 0f;
            blackout.blocksRaycasts = true;

            // Полоса света (фонари за окном машины).
            sweepGroup = Group(blackout.transform, "StreetLights");
            sweepGroup.alpha = 0f;
            var sweepImage = MakeImage(sweepGroup.transform, "Sweep", new Color(1f, 0.72f, 0.42f, 0.10f));
            sweepImage.sprite = SoftGradientSprite();
            sweep = sweepImage.rectTransform;
            sweep.anchorMin = new Vector2(0.5f, 0f);
            sweep.anchorMax = new Vector2(0.5f, 1f);
            sweep.sizeDelta = new Vector2(520f, 0f);

            TMP_FontAsset font = ResolveFont();
            textGroup = Group(blackout.transform, "Lines");
            caption = Label(textGroup.transform, "Caption", "", 38f, new Color32(220, 218, 208, 255), font, FontStyles.Italic);

            titleGroup = Group(blackout.transform, "Title");
            titleGroup.alpha = 0f;
            var title = Label(titleGroup.transform, "Title", "ЗАБРОШЕННЫЙ ЛЕС", 74f, new Color32(235, 233, 222, 255), font, FontStyles.Normal);
            titleText = title;
            title.characterSpacing = 18f;
            title.rectTransform.anchoredPosition = new Vector2(0f, 30f);
            var subtitle = Label(titleGroup.transform, "Subtitle", "<color=#E0383A>●</color>  LIVE  ·  23:47", 30f,
                new Color32(170, 176, 170, 255), font, FontStyles.Normal);
            subtitle.characterSpacing = 8f;
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, -50f);

            var hint = Label(blackout.transform, "SkipHint", "Пробел — пропустить", 20f, new Color32(120, 124, 120, 255), font, FontStyles.Normal);
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(1f, 0f);
            hint.rectTransform.pivot = new Vector2(1f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(-40f, 30f);
            hint.rectTransform.sizeDelta = new Vector2(400f, 40f);
            hint.alignment = TextAlignmentOptions.Right;
        }

        private TMP_FontAsset ResolveFont()
        {
            var tmp = Resources.Load<TMP_FontAsset>("WakeFont");
            if (tmp != null) return tmp;
            var font = Resources.Load<Font>("WakeFont");
            if (font == null) return null;
            ownedFont = TMP_FontAsset.CreateFontAsset(font);
            return ownedFont;
        }

        private void BuildAudio()
        {
            rumble = gameObject.AddComponent<AudioSource>();
            rumble.loop = true;
            rumble.spatialBlend = 0f;
            rumble.volume = 0f;
            rumble.ignoreListenerPause = true;
            rumbleClip = CreateRumble();
            rumble.clip = rumbleClip;
            rumble.Play();
        }

        /// <summary>Гул мотора/дороги: «коричневый» шум + низкий тон с лёгкой пульсацией. Зациклен без щелчков.</summary>
        private static AudioClip CreateRumble()
        {
            const int rate = 44100;
            const int seconds = 4;
            int samples = rate * seconds;
            var data = new float[samples];
            var random = new System.Random(11);
            float brown = 0f;
            for (int i = 0; i < samples; i++)
            {
                brown = Mathf.Clamp(brown + ((float)random.NextDouble() * 2f - 1f) * 0.02f, -1f, 1f) * 0.998f;
                float t = i / (float)rate;
                // Частоты кратны 1/seconds, чтобы петля была бесшовной.
                float engine = Mathf.Sin(2f * Mathf.PI * 46f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 92f * t) * 0.12f;
                float wobble = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.5f * t);
                data[i] = (brown * 0.9f + engine * 0.5f) * wobble * 0.5f;
            }
            // Сглаживаем стык шума.
            int blend = rate / 10;
            for (int i = 0; i < blend; i++)
            {
                float k = i / (float)blend;
                data[samples - blend + i] = Mathf.Lerp(data[samples - blend + i], data[i], k);
            }
            var clip = AudioClip.Create("RoadRumble", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static Sprite SoftGradientSprite()
        {
            const int size = 64;
            var texture = new Texture2D(size, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Abs(x / (size - 1f) * 2f - 1f);
                texture.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.Pow(1f - d, 2f)));
            }
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, 1), new Vector2(0.5f, 0.5f));
        }

        private static CanvasGroup Group(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform);
            var group = go.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            return group;
        }

        private static Image MakeImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI Label(Transform parent, string name, string text, float size, Color color,
            TMP_FontAsset font, FontStyles style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1500f, 120f);
            var label = go.GetComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            if (active == this) active = null;
            if (rumbleClip != null) Destroy(rumbleClip);
            if (ownedFont != null) Destroy(ownedFont);
        }
    }
}
