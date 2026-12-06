using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DeadSignal
{
    /// <summary>
    /// Переход между сценами: затемнение → титр → фоновая загрузка → проявление.
    /// Живёт между сценами (DontDestroyOnLoad) и удаляет себя после проявления.
    /// </summary>
    public sealed class SceneFader : MonoBehaviour
    {
        private string sceneName, scenePath, title, subtitle;
        private float fadeOut;
        private CanvasGroup black, titleGroup;

        public static void Load(string sceneName, string scenePath, string title, string subtitle, float fadeOut = 1.6f)
        {
            var go = new GameObject("SceneFader");
            DontDestroyOnLoad(go);
            var fader = go.AddComponent<SceneFader>();
            fader.sceneName = sceneName;
            fader.scenePath = scenePath;
            fader.title = title;
            fader.subtitle = subtitle;
            fader.fadeOut = fadeOut;
        }

        private void Start()
        {
            Canvas canvas = UiKit.Canvas("Fader", short.MaxValue - 1, transform);
            black = canvas.GetComponent<CanvasGroup>();
            black.alpha = 0f;
            UiKit.Image(canvas.transform, "Black", Color.black, stretch: true);

            RectTransform titleRoot = UiKit.Rect(canvas.transform, "Title", Vector2.zero, new Vector2(1600f, 220f));
            titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();
            titleGroup.alpha = 0f;
            TextMeshProUGUI big = UiKit.Text(titleRoot, "Big", title ?? "", 74f, new Color32(235, 233, 222, 255), TextAlignmentOptions.Center);
            big.characterSpacing = 18f;
            big.rectTransform.anchorMin = big.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            big.rectTransform.sizeDelta = new Vector2(1600f, 110f);
            big.rectTransform.anchoredPosition = new Vector2(0f, 30f);
            TextMeshProUGUI small = UiKit.Text(titleRoot, "Small", subtitle ?? "", 30f, new Color32(170, 176, 170, 255), TextAlignmentOptions.Center);
            small.characterSpacing = 8f;
            small.rectTransform.anchorMin = small.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            small.rectTransform.sizeDelta = new Vector2(1600f, 60f);
            small.rectTransform.anchoredPosition = new Vector2(0f, -50f);
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return Fade(black, 0f, 1f, fadeOut);
            AsyncOperation load = Begin();
            if (load == null)
            {
                Debug.LogError($"[SceneFader] Сцена «{sceneName}» не найдена. Запусти DeadSignal → Add Scenes To Build.");
                yield return Fade(black, 1f, 0f, 1f);
                Destroy(gameObject);
                yield break;
            }
            load.allowSceneActivation = false;
            if (!string.IsNullOrEmpty(title)) yield return Fade(titleGroup, 0f, 1f, 1.2f);
            float shown = 0f;
            while (load.progress < 0.9f || shown < 2.2f)
            {
                shown += Time.unscaledDeltaTime;
                yield return null;
            }
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;
            yield return null;
            yield return Fade(titleGroup, titleGroup.alpha, 0f, 0.9f);
            yield return Fade(black, 1f, 0f, 2f);
            Destroy(gameObject);
        }

        private AsyncOperation Begin()
        {
            if (Application.CanStreamedLevelBeLoaded(sceneName))
                return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(scenePath) && System.IO.File.Exists(scenePath))
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            return null;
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
    }
}
