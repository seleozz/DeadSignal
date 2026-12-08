using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSignal
{
    /// <summary>
    /// Сценарий поездки в лес (~3 минуты): герой ведёт машину по лесовозной дороге и болтает с чатом —
    /// реплики-субтитры, вопросы зрителей с вариантами ответа (1/2/3), донаты, радио-помехи,
    /// брошенная машина и фигура у дороги. В конце — остановка у шлагбаума, герой выходит из машины
    /// и идёт к тропе; затем загрузка сцены леса.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DriveDirector : MonoBehaviour
    {
        private const string ForestScene = "Forest";
        private const string ForestScenePath = "Assets/DeadSignal/Scenes/Forest.unity";

        [SerializeField] private CarController car;
        [SerializeField] private GameObject roadsideFigure;
        [SerializeField] private float figureDistance = 1750f;
        [SerializeField] private float abandonedCarDistance = 900f;
        [SerializeField] private Transform trailStart;
        [SerializeField] private Streaming.NorthwellSkin donationStyle;

        private StreamOverlay overlay;
        private DriveDashboard dashboard;
        private CanvasGroup hudGroup, subtitleGroup, choiceGroup, hintGroup;
        private TextMeshProUGUI subtitleLabel, choiceTitle, hintLabel;
        private readonly TextMeshProUGUI[] choiceLabels = new TextMeshProUGUI[3];
        private RectTransform choiceTimer;
        private float subtitleUntil;
        private bool cutscene;
        private AudioSource sfx;
        private AudioClip staticClip, stepClip, doorClip, doorShutClip;
        private float lastEdgeLine = -20f, lastSpeedLine = -20f;

        private float Stop => car.Route.StopDistance;

        private void Start()
        {
            if (car == null) car = FindAnyObjectByType<CarController>();
            if (car == null || car.Route == null)
            {
                Debug.LogError("[DriveDirector] Нет машины или маршрута. Пересобери сцену: DeadSignal → Build Drive Location.");
                enabled = false;
                return;
            }

            overlay = car.gameObject.AddComponent<StreamOverlay>();
            overlay.Driving = true;
            overlay.UseDonationAnimation(donationStyle);
            dashboard = car.GetComponentInChildren<DriveDashboard>();
            car.EdgeHit += OnEdgeHit;

            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            staticClip = RadioStatic();
            stepClip = Step();
            doorClip = DoorCreak();
            doorShutClip = DoorShut();

            BuildUi();
            StartCoroutine(Script());
        }

        private void Update()
        {
            if (car == null) return;
            hudGroup.alpha = Mathf.MoveTowards(hudGroup.alpha, cutscene ? 0f : 1f, Time.deltaTime * 3f);
            subtitleGroup.alpha = Mathf.MoveTowards(subtitleGroup.alpha, Time.time < subtitleUntil ? 1f : 0f, Time.deltaTime * 4f);
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, Time.timeSinceLevelLoad < 14f && !cutscene ? 1f : 0f, Time.deltaTime * 2f);

            if (!cutscene && car.KilometresPerHour > 52f && Time.time - lastSpeedLine > 25f)
            {
                lastSpeedLine = Time.time;
                StreamState.PostRandom(Pick("не гони!!", "куда так летишь", "тормози на поворотах", "ну и скорость"));
            }
        }

        private void OnEdgeHit()
        {
            if (cutscene || Time.time - lastEdgeLine < 8f) return;
            lastEdgeLine = Time.time;
            StreamState.PostRandom(Pick("ахах водитель", "ЭЙ на дорогу смотри", "права купил?", "чуть в кювет не улетел", "аккуратнее!!"));
            if (UnityEngine.Random.value < 0.5f) Say(Pick("Ой. Всё нормально, всё под контролем.", "Чёрт, дорога узкая.", "Так, спокойно."), 2.5f);
        }

        // ───────────────────────────── Сценарий ─────────────────────────────

        private IEnumerator At(float fraction) => AtDistance(Stop * fraction);

        private IEnumerator AtDistance(float distance)
        {
            while (car.Distance < distance) yield return null;
        }

        private IEnumerator Script()
        {
            yield return new WaitForSeconds(1.5f);
            Say("Так, чат, мы в пути. Навигатор говорит — три километра по лесовозке.", 4.5f);
            Chat("Max228", "погнали!!", 2f);
            Chat("Lera", "а права у тебя есть?", 3.5f);

            yield return At(0.06f);
            yield return Choice("Max228", "зачем тебе туда вообще?", new[]
            {
                "Ради контента. И ради вас.",
                "Проверить, правда ли там пропадают люди.",
                "Деньги. Мне нужны деньги.",
            }, pick =>
            {
                if (pick == 0) { Chat("Nika_R", "респект", 1.5f); Chat("dimon_rf", "лучший стример", 3f); StreamState.Hype(0.08f); }
                else if (pick == 1) { Chat("ghosthunter", "правда", 1.5f); Chat("???", "правда", 3.2f, StreamState.Kind.Creepy); }
                else { Chat("kotik_off", "честно хоть", 1.5f); Donate("Gleb_Z", 300, "на бензин", 3.5f); }
            });

            yield return At(0.15f);
            Say("Связь пока держится. Если пропаду — значит, лес победил. Ха.", 4f);
            Chat("Lera", "не шути так", 2.5f);
            Chat("phantom_echo", "плохая шутка", 4f);

            yield return At(0.21f);
            Donate("Lera", 200, "включи музыку", 0f);
            yield return new WaitForSeconds(2f);
            Say("Музыку? Сейчас... Радио тут не ловит, только шипит.", 3.5f);
            yield return new WaitForSeconds(1.5f);
            sfx.PlayOneShot(staticClip, 0.35f);
            Chat("Danya_404", "там голос был??", 3.2f);
            Chat("Kira_Night", "я слышала своё имя", 4.5f);
            yield return new WaitForSeconds(4f);
            Say("Выключаю. Нафиг.", 2f);

            yield return At(0.28f);
            yield return Choice("Nika_R", "тебе не страшно?", new[]
            {
                "Не, я же в машине. Тут двери, печка.",
                "Немного. Говорите со мной, ладно?",
                "(промолчать)",
            }, pick =>
            {
                if (pick == 0) Chat("stalker_77", "двери это не защита", 2f);
                else if (pick == 1) { Chat("Lera", "мы тут, мы с тобой", 1.5f); Chat("Max228", "не бойся бро", 2.6f); Chat("Sova_MSK", "мы рядом", 3.6f); StreamState.Hype(0.05f); }
                else { Chat("CyberCot", "он игнорит", 2f); Chat("MAMA", "мне страшно", 4f, StreamState.Kind.Creepy); }
            });

            yield return AtDistance(abandonedCarDistance - 60f);
            Say("О... машина на обочине. Аварийка мигает.", 3.5f);
            Chat("velvet_fog", "ОСТАНОВИСЬ ПРОВЕРЬ", 1.5f);
            Chat("Rina_Moon", "не останавливайся!!", 2.4f);
            yield return AtDistance(abandonedCarDistance + 5f);
            Say("Пустая. Двери открыты. И никого.", 3.5f);
            Chat("moth", "это чья вообще", 2f);
            Chat("linza", "там на сиденье что-то лежало", 3.5f);

            yield return At(0.44f);
            yield return Choice("stalker_77", "а кто тебя заберёт обратно?", new[]
            {
                "Утром вызову такси.",
                "Разберусь как-нибудь.",
                "Никто.",
            }, pick =>
            {
                if (pick == 0) { Chat("dimon_rf", "такси в лес? ахах", 1.5f); Chat("artem_k", "удачи с этим", 3f); }
                else if (pick == 1) Chat("Max228", "звучит как план (нет)", 1.8f);
                else { Chat("MAMA", "я заберу", 2.5f, StreamState.Kind.Creepy); Chat("Lera", "кто это MAMA??", 4.5f); StreamState.Hype(0.1f); }
            });

            yield return At(0.52f);
            Say("Навигатор перестраивает маршрут... Хотя я никуда не сворачивал.", 4.5f);
            if (dashboard != null) dashboard.SetGpsSignalLost(true);
            StreamState.Post("SYSTEM", "GPS: потеря сигнала", StreamState.Kind.System);
            Chat("Gleb_Z", "у меня карта тоже глючит на стриме", 3f);
            yield return new WaitForSeconds(12f);
            if (dashboard != null) dashboard.SetGpsSignalLost(false);
            Say("О, вернулся. Ладно.", 2.5f);

            yield return At(0.6f);
            Donate("ghosthunter", 500, "посигналь три раза", 0f);
            yield return new WaitForSeconds(1.5f);
            bool honked = false;
            yield return Choice("ghosthunter", "посигналь три раза", new[] { "Посигналить", "Не буду. Мало ли кто услышит." }, pick => honked = pick == 0);
            if (honked)
            {
                for (int i = 0; i < 3; i++) { car.Honk(); yield return new WaitForSeconds(0.6f); }
                yield return new WaitForSeconds(2.2f);
                // Ответ из леса.
                Vector3 ahead = car.Route.Point(car.Distance + 160f) + Vector3.up * 2f;
                for (int i = 0; i < 3; i++) { PlayAt(HornEcho(), ahead, 0.35f); yield return new WaitForSeconds(0.75f); }
                Say("...Это эхо. Это же эхо?", 3f);
                Chat("Kira_Night", "ЭТО НЕ ЭХО", 1.5f);
                Chat("ghosthunter", "я пошутил... кто это", 3f);
                StreamState.Hype(0.15f);
            }
            else Chat("ghosthunter", "скучно", 2f);

            // Фигура у дороги.
            yield return AtDistance(figureDistance - 55f);
            Chat("Sova_MSK", "справа!!", 0.5f);
            Chat("moth", "КТО ЭТО", 1.2f);
            Say("Там... кто-то стоит? Ночью. В лесу.", 3.5f);
            yield return WaitFigure();

            yield return At(0.8f);
            Say("Сигнал падает... Чат, вы тут?", 3.5f);
            StreamState.Post("SYSTEM", "Нестабильное соединение", StreamState.Kind.System);
            Chat("Lera", "тут", 2f);
            Chat("Max228", "тут!", 2.6f);

            yield return At(0.87f);
            yield return Choice("MAMA", "развернись", new[] { "Мам?..", "Модеры, баньте её.", "(не отвечать)" }, pick =>
            {
                if (pick == 0) { Chat("MAMA", "развернись пока можешь", 2.5f, StreamState.Kind.Creepy); Chat("Nika_R", "мне не по себе", 4f); }
                else if (pick == 1) { Chat("MODERATOR", "[сообщение удалено]", 1.5f, StreamState.Kind.Creepy); Chat("MODERATOR", "[сообщение удалено]", 2.5f, StreamState.Kind.Creepy); Chat("Lera", "Мира, это ты удаляешь?", 4f); }
                else Chat("???", "она подождёт", 3f, StreamState.Kind.Creepy);
            }, creepyQuestion: true);

            yield return At(0.95f);
            Say("Всё, вижу шлагбаум. Дальше пешком.", 3.5f);
            Chat("dimon_rf", "погнали в лес", 2f);
            yield return Arrive();
        }

        private IEnumerator WaitFigure()
        {
            while (car.Distance < figureDistance + 15f)
            {
                if (roadsideFigure != null && roadsideFigure.activeSelf && car.Distance > figureDistance - 14f)
                {
                    roadsideFigure.SetActive(false); // исчезает, когда подъезжаешь
                    Chat("velvet_fog", "КУДА ОН ДЕЛСЯ", 0.4f);
                    Chat("linza", "он просто исчез", 1.4f);
                    Chat("???", "он сзади", 3.5f, StreamState.Kind.Creepy);
                    Say("Его... нет. Он же только что стоял.", 3.5f);
                    StreamState.Hype(0.2f);
                }
                yield return null;
            }
        }

        // ───────────────────────────── Прибытие ─────────────────────────────

        private IEnumerator Arrive()
        {
            // Мягкая остановка у обочины перед шлагбаумом.
            car.InputLocked = true;
            car.AutopilotLateral = -(car.Route.RoadHalfWidth - 1.4f);
            while (car.Distance < Stop - 0.5f && car.Speed > 0.05f || car.Distance < Stop - 6f)
            {
                float left = Stop - car.Distance;
                car.AutopilotSpeed = Mathf.Clamp(left * 0.45f, 0f, 9f);
                yield return null;
            }
            car.AutopilotSpeed = 0f;
            while (car.Speed > 0.05f) yield return null;

            cutscene = true;
            overlay.ForceHidden = true;
            yield return new WaitForSeconds(0.6f);
            car.EngineOff();
            Say("Приехали.", 2f);
            yield return new WaitForSeconds(1.8f);

            // Выход из машины.
            car.LookEnabled = false;
            Transform eye = car.Eye;
            eye.SetParent(null, true);
            Vector3 p0 = eye.position;
            Quaternion r0 = eye.rotation;
            Vector3 p1 = car.transform.TransformPoint(new Vector3(-0.95f, 1.0f, -0.05f));
            Quaternion r1 = car.transform.rotation * Quaternion.Euler(15f, -80f, 0f);
            Vector3 p2 = car.transform.TransformPoint(new Vector3(-1.75f, 1.66f, -0.35f));
            Vector3 trail = trailStart != null ? trailStart.position : car.transform.TransformPoint(new Vector3(-8f, 0f, 6f));
            Quaternion r2 = Quaternion.LookRotation(Flat(trail - p2).normalized + Vector3.down * 0.08f);

            sfx.PlayOneShot(doorClip, 0.5f);
            StartCoroutine(SwingDoor(0f, 68f, 1f));
            yield return Move(eye, p0, r0, p1, r1, 1.3f, bob: false);
            yield return Move(eye, p1, r1, p2, car.transform.rotation * Quaternion.Euler(0f, -40f, 0f), 1.2f, bob: false);
            Chat("Lera", "ну всё, мы в лесу", 0.5f);
            StartCoroutine(CloseDoorLater(0.6f));
            yield return Move(eye, p2, eye.rotation, p2, r2, 1.4f, bob: false);

            // Несколько шагов к тропе (фары светят в спину).
            overlay.ForceHidden = false;
            Vector3 walkEnd = p2 + Flat(trail - p2).normalized * Mathf.Min(6f, Flat(trail - p2).magnitude);
            walkEnd.y = p2.y + (trail.y - car.transform.position.y) * 0.5f;
            Say("Ладно. Поехали... то есть пошли.", 3f);
            yield return Move(eye, p2, r2, walkEnd, r2, 4.5f, bob: true);

            SceneFader.Load(ForestScene, ForestScenePath, "ЗАБРОШЕННЫЙ ЛЕС", $"<color=#E0383A>●</color>  LIVE  ·  {StreamState.LiveTimeText}");
        }

        private IEnumerator SwingDoor(float from, float to, float seconds)
        {
            Transform door = car.DriverDoor;
            if (door == null) yield break;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                door.localRotation = Quaternion.Euler(0f, Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)), 0f);
                yield return null;
            }
            door.localRotation = Quaternion.Euler(0f, to, 0f);
        }

        private IEnumerator CloseDoorLater(float delay)
        {
            yield return new WaitForSeconds(delay);
            yield return SwingDoor(68f, 0f, 0.45f);
            sfx.PlayOneShot(doorShutClip, 0.6f);
        }

        private IEnumerator Move(Transform target, Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, float seconds, bool bob)
        {
            float nextStep = 0.25f;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                Vector3 p = Vector3.Lerp(fromPos, toPos, bob ? t / seconds : k);
                if (bob)
                {
                    p.y += Mathf.Abs(Mathf.Sin(t * Mathf.PI * 1.9f)) * 0.045f;
                    if (t >= nextStep)
                    {
                        nextStep += 0.53f;
                        sfx.pitch = UnityEngine.Random.Range(0.85f, 1.1f);
                        sfx.PlayOneShot(stepClip, 0.45f);
                    }
                }
                target.SetPositionAndRotation(p, Quaternion.Slerp(fromRot, toRot, k));
                yield return null;
            }
            sfx.pitch = 1f;
            target.SetPositionAndRotation(toPos, toRot);
        }

        // ───────────────────────────── Реплики, чат, выбор ─────────────────────────────

        private void Say(string text, float seconds)
        {
            subtitleLabel.text = $"<color=#C9A46A>Ты:</color>  {text}";
            subtitleUntil = Time.time + seconds;
        }

        private void Chat(string nick, string text, float delay, StreamState.Kind kind = StreamState.Kind.Normal) =>
            StartCoroutine(Delayed(delay, () => StreamState.Post(nick, text, kind)));

        private void Donate(string nick, int amount, string text, float delay) =>
            StartCoroutine(Delayed(delay, () => StreamState.Donate(nick, amount, text)));

        private static IEnumerator Delayed(float delay, Action action)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            action();
        }

        /// <summary>Вопрос из чата с вариантами ответа (1–3). Без ответа за 12 с — последний вариант.</summary>
        private IEnumerator Choice(string nick, string question, string[] options, Action<int> onPick, bool creepyQuestion = false)
        {
            StreamState.Post(nick, question, creepyQuestion ? StreamState.Kind.Creepy : StreamState.Kind.Normal);
            string nickShown = nick == "MAMA" || nick == "???" ? $"<color=#E0383A>{nick}</color>" : $"<color=#62C4ED>{nick}</color>";
            choiceTitle.text = $"Ответить в чат  ·  {nickShown}: {question}";
            for (int i = 0; i < choiceLabels.Length; i++)
            {
                choiceLabels[i].gameObject.SetActive(i < options.Length);
                if (i < options.Length) choiceLabels[i].text = $"<color=#C9A46A>{i + 1}</color>   {options[i]}";
            }

            const float timeout = 12f;
            int pick = -1;
            for (float t = 0f; t < timeout && pick < 0; t += Time.deltaTime)
            {
                choiceGroup.alpha = Mathf.MoveTowards(choiceGroup.alpha, 1f, Time.deltaTime * 5f);
                choiceTimer.localScale = new Vector3(1f - t / timeout, 1f, 1f);
                var keyboard = Keyboard.current;
                if (keyboard != null)
                {
                    if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) pick = 0;
                    else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) pick = 1;
                    else if ((keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) && options.Length > 2) pick = 2;
                }
                yield return null;
            }
            if (pick < 0) pick = options.Length - 1;

            string answer = options[pick];
            if (!answer.StartsWith("(")) Say(answer, 3.5f);
            onPick(pick);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                choiceGroup.alpha = 1f - t / 0.3f;
                yield return null;
            }
            choiceGroup.alpha = 0f;
        }

        private static string Pick(params string[] options) => options[UnityEngine.Random.Range(0, options.Length)];

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private void PlayAt(AudioClip clip, Vector3 position, float volume)
        {
            var go = new GameObject("Echo");
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 20f;
            source.maxDistance = 400f;
            source.pitch = 0.82f;
            source.volume = volume;
            source.clip = clip;
            source.Play();
            Destroy(go, clip.length / 0.8f + 0.5f);
        }

        // ───────────────────────────── UI ─────────────────────────────

        private void BuildUi()
        {
            Canvas canvas = UiKit.Canvas("Drive HUD", 105);

            const float labelInset = 60f, rightPadding = 20f;
            Vector2 topLeft = new Vector2(0f, 1f);
            RectTransform objective = UiKit.Rect(canvas.transform, "Objective", new Vector2(40f, -36f), new Vector2(0f, 50f), topLeft, topLeft);
            hudGroup = objective.gameObject.AddComponent<CanvasGroup>();
            UiKit.RoundedImage(objective, "Back", new Color32(12, 15, 19, 200), stretch: true);

            var badgeColor = Color.Lerp(UiKit.Panel, UiKit.Accent, 0.24f);
            RectTransform badge = UiKit.RoundedImage(objective, "Waypoint Badge", badgeColor).rectTransform;
            Vector2 leftMiddle = new Vector2(0f, 0.5f);
            badge.anchorMin = badge.anchorMax = badge.pivot = leftMiddle;
            badge.anchoredPosition = new Vector2(8f, 0f);
            badge.sizeDelta = new Vector2(37f, 34f);
            RectTransform waypoint = UiKit.Image(badge, "Waypoint", UiKit.Accent).rectTransform;
            waypoint.sizeDelta = Vector2.one * 14f;
            waypoint.localRotation = Quaternion.Euler(0f, 0f, 45f);
            UiKit.Image(waypoint, "Center", badgeColor).rectTransform.sizeDelta = Vector2.one * 8f;

            var objectiveLabel = UiKit.Text(objective, "Label", "Доехать до леса", 24f, UiKit.Ivory, TextAlignmentOptions.Left);
            objectiveLabel.textWrappingMode = TextWrappingModes.NoWrap;
            objective.sizeDelta = new Vector2(Mathf.Ceil(objectiveLabel.preferredWidth) + labelInset + rightPadding, objective.sizeDelta.y);
            UiKit.Stretch(objectiveLabel.rectTransform);
            objectiveLabel.rectTransform.offsetMin = new Vector2(labelInset, 0f);
            objectiveLabel.rectTransform.offsetMax = new Vector2(-rightPadding, 0f);

            RectTransform subtitle = UiKit.Rect(canvas.transform, "Subtitle", new Vector2(0f, 150f), new Vector2(1300f, 70f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            subtitleGroup = subtitle.gameObject.AddComponent<CanvasGroup>();
            subtitleGroup.alpha = 0f;
            UiKit.RoundedImage(subtitle, "Back", new Color(0f, 0f, 0f, 0.55f), stretch: true);
            subtitleLabel = UiKit.Text(subtitle, "Text", "", 26f, UiKit.Ivory, TextAlignmentOptions.Center);
            UiKit.Stretch(subtitleLabel.rectTransform, 12f);

            RectTransform choice = UiKit.Rect(canvas.transform, "Choice", new Vector2(40f, 230f), new Vector2(620f, 200f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            choiceGroup = choice.gameObject.AddComponent<CanvasGroup>();
            choiceGroup.alpha = 0f;
            UiKit.RoundedImage(choice, "Back", new Color32(14, 18, 23, 225), stretch: true);
            choiceTitle = UiKit.Text(choice, "Title", "", 20f, UiKit.Muted);
            Place(choiceTitle.rectTransform, new Vector2(20f, -14f), new Vector2(580f, 52f));
            for (int i = 0; i < choiceLabels.Length; i++)
            {
                choiceLabels[i] = UiKit.Text(choice, "Option " + i, "", 22f, UiKit.Ivory);
                choiceLabels[i].textWrappingMode = TextWrappingModes.NoWrap;
                choiceLabels[i].overflowMode = TextOverflowModes.Ellipsis;
                Place(choiceLabels[i].rectTransform, new Vector2(20f, -70f - i * 38f), new Vector2(580f, 34f));
            }
            var timer = UiKit.Image(choice, "Timer", UiKit.Accent);
            choiceTimer = timer.rectTransform;
            choiceTimer.anchorMin = choiceTimer.anchorMax = new Vector2(0f, 0f);
            choiceTimer.pivot = new Vector2(0f, 0f);
            choiceTimer.anchoredPosition = new Vector2(20f, 10f);
            choiceTimer.sizeDelta = new Vector2(580f, 3f);

            RectTransform hint = UiKit.Rect(canvas.transform, "Hint", new Vector2(0f, 60f), new Vector2(1100f, 44f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
            hintLabel = UiKit.Text(hint, "Text",
                "<color=#C9A46A>W / S</color>  газ и тормоз     <color=#C9A46A>A / D</color>  руль     <color=#C9A46A>Мышь</color>  осмотреться     <color=#C9A46A>1 2 3</color>  ответить чату",
                20f, UiKit.Muted, TextAlignmentOptions.Center);
            UiKit.Stretch(hintLabel.rectTransform);
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // ───────────────────────────── Звуки ─────────────────────────────

        private const int Rate = 44100;

        private static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Шипение радио, сквозь которое проступает что-то похожее на голос.</summary>
        private static AudioClip RadioStatic()
        {
            var data = new float[Rate * 4];
            var random = new System.Random(8);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = ((float)random.NextDouble() * 2f - 1f) * 0.5f;
                float voice = Mathf.Sin(2f * Mathf.PI * (180f + Mathf.Sin(t * 7f) * 40f) * t) * Mathf.Clamp01(Mathf.Sin(t * 4.2f)) * Mathf.Clamp01((t - 1.2f) * 2f) * Mathf.Clamp01((3.2f - t) * 2f);
                float env = Mathf.Clamp01(t * 6f) * Mathf.Clamp01((4f - t) * 3f);
                data[i] = (noise + voice * 0.35f) * env * 0.6f;
            }
            return Clip("RadioStatic", data);
        }

        private static AudioClip HornEcho()
        {
            var data = new float[(int)(Rate * 0.5f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((0.5f - t) / 0.15f);
                data[i] = (Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 380f * t)) * 0.25f + Mathf.Sin(2f * Mathf.PI * 470f * t) * 0.3f) * env * 0.4f;
            }
            return Clip("HornEcho", data);
        }

        private static AudioClip Step()
        {
            var data = new float[(int)(Rate * 0.22f)];
            var random = new System.Random(9);
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                low += (((float)random.NextDouble() * 2f - 1f) - low) * 0.3f;
                data[i] = low * Mathf.Exp(-t * 22f) * 0.9f;
            }
            return Clip("Step", data);
        }

        private static AudioClip DoorCreak()
        {
            var data = new float[(int)(Rate * 0.9f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 320f + Mathf.Sin(t * 9f) * 60f + t * 80f;
                float grit = Mathf.Pow(Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 38f * t)), 8f);
                data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * grit * Mathf.Clamp01(t * 8f) * Mathf.Clamp01((0.9f - t) * 4f) * 0.4f;
            }
            return Clip("DoorCreak", data);
        }

        private static AudioClip DoorShut()
        {
            var data = new float[Rate / 2];
            var random = new System.Random(10);
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                data[i] = (Mathf.Sin(2f * Mathf.PI * 70f * t) * 0.9f + ((float)random.NextDouble() * 2f - 1f) * 0.5f * Mathf.Exp(-t * 40f)) * Mathf.Exp(-t * 12f);
            }
            return Clip("DoorShut", data);
        }

        private void OnDestroy()
        {
            if (car != null) car.EdgeHit -= OnEdgeHit;
            foreach (AudioClip clip in new[] { staticClip, stepClip, doorClip, doorShutClip })
                if (clip != null) Destroy(clip);
        }
    }
}
