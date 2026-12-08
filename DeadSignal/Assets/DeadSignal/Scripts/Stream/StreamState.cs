using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// «Прямой эфир» в лесу: онлайн, чат и донаты. Живёт между кадрами как статическое состояние;
    /// продвигает его <see cref="StreamOverlay"/> (передаёт контекст: темно ли, бежит ли герой и т.п.).
    /// Онлайн: день 1 — сотни, растёт и скачет от событий; день 2 — тысячи; дальше — десятки тысяч.
    /// </summary>
    public static class StreamState
    {
        public enum Kind { Normal, Creepy, Donation, System }

        public sealed class Message
        {
            public string Nick, Text, Color;
            public Kind Kind;
            public int Amount;
            public float Time;
        }

        public struct Context
        {
            public bool Dark, FlashlightOn, Sprinting, Exhausted, InCabin, LowHealth, PhoneOpen, Driving;
            public int Day;
        }

        public enum Event { ItemPicked, ItemUsed, ItemDropped, FlashlightOn, FlashlightOff, Hurt, Slept, EnteredCabin, MapOpened, LowBattery, OwlSeen, OwlFled, BirdsPassed, TwigSnap }

        private const int MaxMessages = 60;
        private const int DriveStartingViewers = 850;
        private static readonly List<Message> chat = new();
        private static readonly List<Message> donations = new();
        private static System.Random random = new();
        private static bool started;
        private static float viewers, viewerTarget, spike;
        private static float nextChat, nextDonation, nextViewerStep;
        private static int shownViewers, previousShown;
        private static bool anonymousDonated;
        private static int lastLine = -1;

        public static IReadOnlyList<Message> Chat => chat;
        public static IReadOnlyList<Message> Donations => donations;
        public static float LiveSeconds { get; private set; }
        public static int Viewers => started ? shownViewers : 347;
        /// <summary>Изменение онлайна за последний шаг (для стрелочки ↑/↓).</summary>
        public static int ViewerDelta => shownViewers - previousShown;
        public static string ViewersText => Format(Viewers);
        public static int TotalDonated { get; private set; }
        public static string LiveTimeText
        {
            get
            {
                int s = Mathf.FloorToInt(LiveSeconds);
                return $"{s / 3600:00}:{s / 60 % 60:00}:{s % 60:00}";
            }
        }

        public static event Action<Message> MessageAdded;
        public static event Action<Message> DonationReceived;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            chat.Clear();
            donations.Clear();
            started = false;
            anonymousDonated = false;
            LiveSeconds = 0f;
            TotalDonated = 0;
            MessageAdded = null;
            DonationReceived = null;
        }

        public static void Begin() => Begin(false);

        /// <summary>Начать эфир. driving — эфир стартует в машине по дороге в лес.</summary>
        public static void Begin(bool driving)
        {
            if (started) return;
            started = true;
            random = new System.Random(Environment.TickCount);
            int startingViewers = driving ? DriveStartingViewers : 347;
            viewers = viewerTarget = startingViewers;
            shownViewers = previousShown = startingViewers;
            nextChat = 1.5f;
            nextDonation = 15f;
            nextViewerStep = 1f;
            if (driving)
            {
                Add("SYSTEM", "Трансляция продолжается с телефона.", Kind.System);
                Add("Max228", "о, едем!");
                Add("Lera", "пристегнись хоть");
                return;
            }
            Add("SYSTEM", "Трансляция продолжается с телефона.", Kind.System);
            Add("Max228", "о, лес! погнали");
            Add("Lera", "темно капец");
        }

        public static string Format(int value) =>
            value.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("ru-RU")).Replace(' ', ' ');

        // ───────────────────────────── Ход времени ─────────────────────────────

        public static void Tick(float dt, Context context)
        {
            if (!started) Begin(context.Driving);
            LiveSeconds += dt;

            // Онлайн.
            float minutes = LiveSeconds / 60f;
            float baseline = context.Driving ? DriveStartingViewers + minutes * 55f
                           : context.Day <= 1 ? 347f + minutes * 22f
                           : context.Day == 2 ? 2300f + minutes * 40f
                           : 17000f + minutes * 300f;
            if (context.Dark && !context.FlashlightOn) baseline *= 1.08f; // в темноте смотрят внимательнее
            if (context.LowHealth) baseline *= 1.25f;                     // драма собирает онлайн
            spike = Mathf.MoveTowards(spike, 0f, dt * 0.012f);
            viewerTarget = baseline * (1f + spike);
            viewers = Mathf.Lerp(viewers, viewerTarget, 1f - Mathf.Exp(-dt * 0.25f));

            nextViewerStep -= dt;
            if (nextViewerStep <= 0f)
            {
                nextViewerStep = 0.8f + (float)random.NextDouble() * 1.6f;
                float noise = ((float)random.NextDouble() - 0.45f) * Mathf.Max(4f, viewers * 0.012f);
                previousShown = shownViewers;
                shownViewers = Mathf.Max(1, Mathf.RoundToInt(viewers + noise));
            }

            // Чат.
            nextChat -= dt;
            if (nextChat <= 0f)
            {
                float pace = context.Day <= 1 ? 1f : 0.7f;
                nextChat = (1.8f + (float)random.NextDouble() * 3.2f) * pace;
                ChatterLine(context);
            }

            // Донаты.
            nextDonation -= dt;
            if (nextDonation <= 0f)
            {
                nextDonation = 45f + (float)random.NextDouble() * 45f;
                RandomDonation(context);
            }
        }

        /// <summary>Реакция чата на действие героя.</summary>
        public static void React(Event e, string detail = null)
        {
            if (!started) return;
            switch (e)
            {
                case Event.ItemPicked:
                    Say(Pick("лут!", "бери, пригодится", $"о, {detail?.ToLowerInvariant()}", "+1 к выживанию", "собирай всё"));
                    Bump(0.03f);
                    break;
                case Event.ItemUsed:
                    Say(Pick("ну хоть поел", "вкусно хоть?", "не трать всё сразу", "правильно"));
                    break;
                case Event.ItemDropped:
                    Say(Pick("зачем выкинул??", "ЭЭЭ это же было нужно", "ну и ладно", "чел..."));
                    break;
                case Event.FlashlightOff:
                    Say(Pick("ВКЛЮЧИ ФОНАРЬ", "ничего не видно", "зачем выключил", "свет верни"));
                    Bump(0.05f);
                    break;
                case Event.FlashlightOn:
                    if (random.NextDouble() < 0.4) Say(Pick("так лучше", "о, свет", "фонарь топ"));
                    break;
                case Event.Hurt:
                    Say(Pick("ты как??", "ОЙ", "аккуратнее", "живой?", "F"));
                    Bump(0.12f);
                    break;
                case Event.Slept:
                    Add("SYSTEM", "Стрим идёт уже " + LiveTimeText + ".", Kind.System);
                    Say("ты спал 6 часов. мы смотрели.");
                    Add("???", "мы не спали", Kind.Creepy);
                    Bump(0.2f);
                    break;
                case Event.EnteredCabin:
                    Say(Pick("о, домик", "чей это дом??", "там кто-то живёт?", "не заходи туда"));
                    Bump(0.08f);
                    break;
                case Event.LowBattery:
                    Say(Pick($"у тебя {detail}% заряда!!", "ТЕЛЕФОН САДИТСЯ", "найди батарейки срочно", "если сядешь — мы тебя потеряем"));
                    Say(Pick("в домике были батарейки", "посмотри на пеньках у тропы", "заряди телефон чел"));
                    if (detail == "5") Add("???", "дай ему сесть", Kind.Creepy);
                    Bump(0.1f);
                    break;
                case Event.OwlSeen:
                    if (random.NextDouble() < 0.6) Say(Pick("СОВА", "сова смотрит прямо в камеру", "глаза светятся...", "она за тобой следит", "угугу"));
                    if (random.NextDouble() < 0.15) Add("???", "это не сова", Kind.Creepy);
                    Bump(0.04f);
                    break;
                case Event.OwlFled:
                    Say(Pick("испугал птичку", "фух, это просто сова", "я подпрыгнул", "крылья слышали??"));
                    break;
                case Event.BirdsPassed:
                    if (random.NextDouble() < 0.5) Say(Pick("птицы ночью??", "откуда они летят", "они улетают отсюда. может и тебе?", "стая прошла"));
                    break;
                case Event.TwigSnap:
                    Say(Pick("ЧТО ЭТО БЫЛО", "кто-то наступил на ветку", "сзади!!", "ты слышал?", "это не ты"));
                    Bump(0.08f);
                    break;
                case Event.MapOpened:
                    if (random.NextDouble() < 0.5) Say(Pick("покажи карту ближе", "мы где вообще", "справа был дом, вернись"));
                    break;
            }
        }

        private static void Bump(float amount) => spike = Mathf.Min(0.6f, spike + amount);

        /// <summary>Скачок онлайна (драма, удачный ответ чату и т.п.).</summary>
        public static void Hype(float amount) => Bump(amount);

        /// <summary>Сообщение в чат от конкретного ника (для сценарных реплик).</summary>
        public static void Post(string nick, string text, Kind kind = Kind.Normal)
        {
            if (!started) Begin();
            Add(nick, text, kind);
        }

        /// <summary>Сообщение в чат от случайного зрителя.</summary>
        public static void PostRandom(string text)
        {
            if (!started) Begin();
            Say(text);
        }

        // ───────────────────────────── Реплики ─────────────────────────────

        private static readonly string[] Nicks =
        {
            "Max228", "Lera", "ghosthunter", "stalker_77", "Nika_R", "kotik_off", "dimon_rf", "Kira_Night", "Danya_404",
            "Sova_MSK", "velvet_fog", "CyberCot", "moth", "linza", "Rina_Moon", "phantom_echo", "Gleb_Z", "artem_k"
        };

        private static readonly string[] NickColors = { "#62C4ED", "#C9A46A", "#9FD37E", "#E08A5A", "#C38AE8", "#E0C25A", "#7FD1C1", "#E87F9E" };

        private static readonly string[] General =
        {
            "атмосфера топ", "сколько ты уже идёшь?", "куда идёшь вообще", "звук леса кайф", "ты уже проходил мимо этого дерева",
            "покажи небо", "где ты будешь спать?", "я бы уже домой уехал", "лайк кто с телефона", "это реально лес из легенды?",
            "погнали глубже", "ты точно запомнил дорогу?", "у меня мурашки", "кто-нибудь клипайте", "стрим огонь",
            "налево посмотри", "что за звук был?", "Мира, банни спамеров плз", "чат, не пугайте его", "иди по тропе"
        };

        private static readonly string[] DriveLines =
        {
            "смотри на дорогу", "не гони", "музыку включи", "сколько ещё ехать?", "фары дальние вруби", "деревья как стены",
            "дорога бесконечная", "навигатор что говорит?", "чья тачка?", "я бы уже развернулся", "ремень пристегни",
            "в зеркало глянь", "а бензина хватит?", "лес какой-то слишком густой", "кто-нибудь знает где это?"
        };

        private static readonly string[] DarkLines = { "ВКЛЮЧИ ФОНАРЬ", "ничего не видно чел", "фонарь!!", "чёрный экран у всех?", "ты где вообще" };
        private static readonly string[] SprintLines = { "ОТ КОГО БЕЖИШЬ", "куда так рванул", "что там??", "беги беги беги", "не оборачивайся" };
        private static readonly string[] CabinLines = { "уютненько", "тут кто-то жил", "зеркало зачем завешено?", "проверь шкаф", "дверь закрой" };
        private static readonly string[] HurtLines = { "у тебя кровь?", "тебе плохо", "аптечку юзни", "хп мало!!", "сядь отдохни" };
        private static readonly string[] Creepy =
        {
            "сзади", "ЧЕЛ, У ТЕБЯ ЗА СПИНОЙ", "мы не про тебя", "оно идёт за тобой с самого начала", "не иди на свет",
            "возвращайся домой", "мы видим тебя с другой стороны", "почему ты не отвечаешь, когда тебя зовут?"
        };
        private static readonly string[] CreepyNicks = { "MAMA", "???", "ghost", "user_0", "MODERATOR", "Зритель" };

        private static void ChatterLine(Context context)
        {
            double creepyChance = context.Day <= 1 ? 0.035 : context.Day == 2 ? 0.1 : 0.2;
            if (context.Dark && !context.FlashlightOn) creepyChance *= 1.6;
            if (random.NextDouble() < creepyChance)
            {
                string nick = CreepyNicks[random.Next(CreepyNicks.Length)];
                if (nick == "MODERATOR") Add(nick, "[сообщение удалено]", Kind.Creepy);
                else Add(nick, Creepy[random.Next(Creepy.Length)], Kind.Creepy);
                Bump(0.04f);
                return;
            }

            string[] pool = General;
            if (context.Driving) pool = random.NextDouble() < 0.6 ? DriveLines : General;
            else if (context.Dark && !context.FlashlightOn && random.NextDouble() < 0.6) pool = DarkLines;
            else if (context.Sprinting && random.NextDouble() < 0.55) pool = SprintLines;
            else if (context.LowHealth && random.NextDouble() < 0.5) pool = HurtLines;
            else if (context.InCabin && random.NextDouble() < 0.45) pool = CabinLines;
            Say(PickNoRepeat(pool));
        }

        private static readonly (int amount, string text)[] DriveDonations =
        {
            (100, "на бензин"), (150, "на кофе в дорогу"), (200, "включи что-нибудь для дороги"),
            (250, "не гони на поворотах"), (300, "на мойку после этой дороги"),
            (400, "сколько ещё до леса?"), (500, "за ночную поездку"),
            (700, "держись дороги, обочины тут не видно")
        };

        private static readonly (int amount, string text)[] ForestDonations =
        {
            (100, "на батарейки"), (150, "держись там"), (200, "покажи что в кустах"),
            (500, "поверни камеру назад"), (250, "спой что-нибудь, страшно же"),
            (1000, "иди на звук"), (700, "не выключай фонарь"), (3000, "проведи ночь без костра"), (400, "Мира передаёт привет")
        };

        private static readonly (int amount, string text)[] CabinDonations =
        {
            (100, "на свет в домике"), (200, "покажи, что внутри"), (300, "проверь окна"),
            (500, "лучше прикрой дверь"), (700, "передохни в домике, мы подождём")
        };

        private static void RandomDonation(Context context)
        {
            if (!anonymousDonated && (context.Day >= 2 || LiveSeconds > 900f))
            {
                anonymousDonated = true;
                Donate("Anonymous", 100_000, context.Driving ? "Не сворачивай." : "Не пытайся уходить.");
                return;
            }
            var pool = context.Driving ? DriveDonations : context.InCabin ? CabinDonations : ForestDonations;
            var (amount, text) = pool[random.Next(pool.Length)];
            Donate(Nicks[random.Next(Nicks.Length)], amount, text);
        }

        public static void Donate(string nick, int amount, string text)
        {
            var message = new Message
            {
                Nick = nick, Text = text, Amount = amount, Kind = Kind.Donation,
                Color = nick == "Anonymous" ? "#E0383A" : "#E0C25A", Time = Time.unscaledTime
            };
            donations.Add(message);
            if (donations.Count > MaxMessages) donations.RemoveAt(0);
            TotalDonated += amount;
            Push(message);
            Bump(amount >= 10_000 ? 0.4f : 0.06f);
            DonationReceived?.Invoke(message);
        }

        private static void Say(string text) => Add(Nicks[random.Next(Nicks.Length)], text);

        private static void Add(string nick, string text, Kind kind = Kind.Normal)
        {
            string color = kind switch
            {
                Kind.Creepy => "#E0383A",
                Kind.System => "#8A9094",
                _ => NickColors[Math.Abs(nick.GetHashCode()) % NickColors.Length],
            };
            Push(new Message { Nick = nick, Text = text, Kind = kind, Color = color, Time = Time.unscaledTime });
        }

        private static void Push(Message message)
        {
            chat.Add(message);
            if (chat.Count > MaxMessages) chat.RemoveAt(0);
            MessageAdded?.Invoke(message);
        }

        private static string Pick(params string[] options) => options[random.Next(options.Length)];

        private static string PickNoRepeat(string[] pool)
        {
            int index = random.Next(pool.Length);
            int hash = pool.GetHashCode() ^ index;
            if (hash == lastLine) index = (index + 1) % pool.Length;
            lastLine = pool.GetHashCode() ^ index;
            return pool[index];
        }

        /// <summary>Строка для вывода в чат (TMP rich text).</summary>
        public static string Render(Message message)
        {
            string nick = message.Nick switch { "SYSTEM" => "Система", "Anonymous" => "Аноним", _ => message.Nick };
            return message.Kind switch
            {
                Kind.Donation => $"<color={message.Color}><b>DONATE {Format(message.Amount)} руб.</b></color>  <color={message.Color}>{nick}:</color> {message.Text}",
                Kind.System => $"<color=#8A9094><i>{message.Text}</i></color>",
                Kind.Creepy => $"<color={message.Color}><b>{nick}</b></color>  <color=#D8C4C4>{message.Text}</color>",
                _ => $"<color={message.Color}>{nick}</color>  {message.Text}",
            };
        }
    }
}
