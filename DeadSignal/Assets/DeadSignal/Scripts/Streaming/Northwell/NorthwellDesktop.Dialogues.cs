using System;
using TMPro;
using UnityEngine;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    /// <summary>
    /// Переписки в Direct с вариантами ответа.
    /// После первого входа на рабочий стол сообщения приходят по одному (уведомлениями),
    /// на каждое нужно ответить — это задача «Ответить всем». Перед подтверждением места
    /// пишет Аноним; ему можно ответить, но он больше не отвечает.
    /// </summary>
    public sealed partial class NorthwellDesktop
    {
        internal const int RequiredChats = 3;

        private sealed class DialogueChoice
        {
            public string Text;
            public string[] Replies;
            public int Next = -1;
        }

        private sealed class DialogueStep
        {
            public string[] Incoming;
            public DialogueChoice[] Choices;
        }

        private sealed class Dialogue
        {
            public int Contact;
            public DialogueStep[] Steps;
            public bool Silent;
            public int Step = -1;
            public bool Started, Awaiting, Finished;
        }

        private Dialogue[] dialogues;
        private bool openingChatsScheduled, anonymousScheduled;

        /// <summary>Сколько обычных контактов (не Аноним) получили ответ до конца.</summary>
        internal int AnsweredChats
        {
            get
            {
                if (dialogues == null) return 0;
                int count = 0;
                for (int i = 0; i < RequiredChats; i++) if (dialogues[i].Finished) count++;
                return count;
            }
        }

        internal bool AuctionDecided => resultShown;

        private static DialogueChoice Choice(string text, int next, params string[] replies) =>
            new() { Text = text, Replies = replies, Next = next };

        private static DialogueStep Step(string[] incoming, params DialogueChoice[] choices) =>
            new() { Incoming = incoming, Choices = choices };

        private void EnsureDialogues()
        {
            if (dialogues != null) return;
            dialogues = new[]
            {
                // 0 — Менеджер.
                new Dialogue
                {
                    Contact = 1,
                    Steps = new[]
                    {
                        Step(new[]
                            {
                                "Ты живой? Эфир через десять минут, спонсор уже два раза звонил.",
                                "Энергетик «ВОЛЬТ». Пятнадцать секунд нативки в начале. Не облажайся, как в прошлый раз."
                            },
                            Choice("Живой. Рекламу прочитаю, всё будет.", 1,
                                "Вот. Вот это я люблю.", "Только без «эээ» и без «короче», ладно?"),
                            Choice("Я не облажался. Он реально был на вкус как батарейка.", 1,
                                "Ты выплюнул его прямо в камеру.", "Хотя продажи у них после этого выросли. Повтори. Но без плевков."),
                            Choice("А деньги за прошлую интеграцию где?", 1,
                                "Будут. После эфира. Ты же знаешь, как это работает.", "...Ладно. Половину скину сейчас. Не начинай.")),
                        Step(new[] { "И ещё. Аукцион сегодня без самодеятельности. Куда донатеры скажут — туда и едешь." },
                            Choice("А если скажут на Луну?", -1,
                                "Значит, купишь скафандр с донатов. Контент есть контент."),
                            Choice("Понял, начальник.", -1,
                                "Не язви. Иди запускай эфир."),
                            Choice("А если место опасное?", -1,
                                "Опасное — это когда онлайн меньше сотни.", "Всё остальное — контент. Запускай."))
                    }
                },
                // 1 — Мира, модерирует чат.
                new Dialogue
                {
                    Contact = 0,
                    Steps = new[]
                    {
                        Step(new[] { "привет) я сегодня модерю чат, если что", "ты ел вообще? на прошлом стриме был серый, как привидение" },
                            Choice("Ел. Доширак — это еда, Мира.", 1,
                                "это крик о помощи, а не еда", "после эфира закажу тебе нормальной еды. не спорь"),
                            Choice("Привидения хорошо собирают онлайн.", 1,
                                "очень смешно", "я серьёзно волнуюсь, вообще-то"),
                            Choice("Не мамкай.", 1,
                                "кто-то же должен", "ладно-ладно. молчу")),
                        Step(new[]
                            {
                                "слушай, в чате опять тот акк без аватарки",
                                "я его баню, а он через минуту снова пишет. с тем же ником"
                            },
                            Choice("Тролль. Забей.", 2,
                                "наверное", "только он пишет твоё настоящее имя. не ник. откуда он его знает?"),
                            Choice("Скинь скрин, гляну.", 2,
                                "скинула", "...а нет. скрин пустой. странно, я же видела сообщение")),
                        Step(new[] { "ладно. удачи на эфире. я рядом, если что" },
                            Choice("Спасибо. Правда.", -1, "))"),
                            Choice("Если пропаду — моё кресло тебе.", -1, "дурак", "не смешно"))
                    }
                },
                // 2 — Санёк, монтажёр.
                new Dialogue
                {
                    Contact = 2,
                    Steps = new[]
                    {
                        Step(new[] { "братан", "нарезка с прошлого стрима залетела", "момент, где ты падаешь в канаву, — 400к просмотров" },
                            Choice("Это была не канава, а ручей.", 1,
                                "в описании так и написал: «стример падает в ручей (канаву)»"),
                            Choice("А деньги с просмотров где?", 1,
                                "в пути. как и мой гонорар, кстати"),
                            Choice("Удали. Это позор.", 1,
                                "поздно", "её уже переозвучили на пять языков. на испанском ты звучишь солиднее")),
                        Step(new[] { "слушай, если сегодня поедешь в какое-то жуткое место — снимай всё", "каждую минуту. потом нарежу хоррор-кино" },
                            Choice("Если что-то случится — у тебя будет последний кадр.", -1,
                                "типун тебе на язык", "но кадр, да. возьму"),
                            Choice("Только без моих криков в превью.", -1,
                                "крики — это 80% удержания, братан. без вариантов"))
                    }
                },
                // 3 — Аноним. Пишет перед подтверждением места и замолкает навсегда.
                new Dialogue
                {
                    Contact = 3,
                    Silent = true,
                    Steps = new[]
                    {
                        Step(new[] { "Я тебя жду.", "Не выключай стрим." },
                            Choice("Кто ты?", -1),
                            Choice("Это ты закинул 300 тысяч?", -1),
                            Choice("Очень смешно. Иди проспись.", -1),
                            Choice("...", -1))
                    }
                }
            };
        }

        /// <summary>Первый вход на рабочий стол: сообщения приходят по очереди, не сразу.</summary>
        private void ScheduleOpeningChats()
        {
            if (openingChatsScheduled) return;
            openingChatsScheduled = true;
            EnsureDialogues();
            StartDialogue(dialogues[0], 2.5f);
            StartDialogue(dialogues[1], 11f);
            StartDialogue(dialogues[2], 21f);
        }

        /// <summary>Колесо остановилось на лесе — через пару секунд пишет Аноним.</summary>
        private void ScheduleAnonymousChat()
        {
            if (anonymousScheduled) return;
            anonymousScheduled = true;
            EnsureDialogues();
            StartDialogue(dialogues[3], 3f);
        }

        private void StartDialogue(Dialogue dialogue, float delay)
        {
            if (dialogue.Started) return;
            dialogue.Started = true;
            EnterStep(dialogue, 0, Time.unscaledTime + delay);
        }

        private void EnterStep(Dialogue dialogue, int step, float at)
        {
            dialogue.Step = step;
            DialogueStep data = dialogue.Steps[step];
            bool hasChoices = data.Choices != null && data.Choices.Length > 0;
            QueueLines(dialogue, data.Incoming, at, hasChoices ? () => { dialogue.Awaiting = true; RenderDirect(); } : () => Finish(dialogue));
        }

        /// <summary>Ставит строки в очередь с паузой «на набор текста»; возвращает время последней.</summary>
        private float QueueLines(Dialogue dialogue, string[] lines, float at, Action after)
        {
            string contact = contactNames[dialogue.Contact];
            if (lines == null || lines.Length == 0)
            {
                pendingMessages.Add(new PendingMessage { Contact = contact, Body = "", At = at, System = true, After = after });
                return at;
            }
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) at += 0.9f + lines[i].Length * 0.035f;
                pendingMessages.Add(new PendingMessage
                {
                    Contact = contact, Body = lines[i], At = at, After = i == lines.Length - 1 ? after : null
                });
            }
            RenderDirect();
            return at;
        }

        private void Choose(Dialogue dialogue, DialogueChoice choice)
        {
            if (!dialogue.Awaiting) return;
            dialogue.Awaiting = false;
            messages[dialogue.Contact].Add(FormatMessage("Вы", choice.Text, true));
            computer.Sound(Skin.click);

            float at = Time.unscaledTime + 1.4f + choice.Text.Length * 0.02f;
            if (dialogue.Silent)
            {
                // Аноним читает — и молчит.
                pendingMessages.Add(new PendingMessage
                {
                    Contact = contactNames[dialogue.Contact], Body = "Прочитано", At = Time.unscaledTime + 2.6f, System = true,
                    After = () => Finish(dialogue)
                });
                RenderDirect();
                return;
            }

            if (choice.Next >= 0)
            {
                float end = choice.Replies != null && choice.Replies.Length > 0 ? QueueLines(dialogue, choice.Replies, at, null) : at - 1.4f;
                EnterStep(dialogue, choice.Next, end + 1.6f);
            }
            else if (choice.Replies != null && choice.Replies.Length > 0)
                QueueLines(dialogue, choice.Replies, at, () => Finish(dialogue));
            else
                Finish(dialogue);
            RenderDirect();
        }

        private void Finish(Dialogue dialogue)
        {
            if (dialogue.Finished) return;
            dialogue.Finished = true;
            dialogue.Awaiting = false;
            if (!dialogue.Silent && AnsweredChats >= RequiredChats)
                Notify("Direct", "Всем ответил. Можно спокойно запускать эфир.", App.Broadcast, 5, 1, sound: false);
            RenderDirect();
        }

        private void AppendSystemLine(string contact, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            int index = Array.FindIndex(contactNames, name => string.Equals(name, contact, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return;
            messages[index].Add($"<color=#7D8589><size=80%><i>{text}</i></size></color>");
            RenderDirect();
        }

        private bool DialogueAwaiting(int contact)
        {
            if (dialogues == null) return false;
            foreach (Dialogue dialogue in dialogues)
                if (dialogue.Contact == contact && dialogue.Awaiting) return true;
            return false;
        }

        /// <summary>Клавиши 1–4 выбирают ответ, когда открыт Direct.</summary>
        private void HandleChoiceKeys()
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null || dialogues == null || screen != Screen.Desktop || !focused || inputLoss > 0) return;
            if (!windows.TryGetValue(App.Direct, out NorthwellWindow direct) || direct != active || direct.Minimized) return;
            int pressed = keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame ? 0
                : keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame ? 1
                : keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame ? 2
                : keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame ? 3 : -1;
            if (pressed < 0) return;
            foreach (Dialogue dialogue in dialogues)
            {
                if (dialogue.Contact != directIndex || !dialogue.Awaiting) continue;
                DialogueChoice[] choices = dialogue.Steps[dialogue.Step].Choices;
                if (pressed < choices.Length) Choose(dialogue, choices[pressed]);
                return;
            }
        }

        private void RenderChoices()
        {
            if (choicePane == null) return;
            ClearRows(choicePane);
            Dialogue current = null;
            if (dialogues != null)
                foreach (Dialogue dialogue in dialogues)
                    if (dialogue.Contact == directIndex && dialogue.Awaiting) current = dialogue;

            if (current == null)
            {
                bool typing = pendingMessages.Exists(message => message.Contact == contactNames[directIndex]);
                ui.Label(Box(choicePane, "Hint", 4, 6, 690, 34),
                    typing ? "" : directIndex == 3 && messages[3].Count > 0 ? "Аноним не в сети." : "Ответить пока нечего.", 19,
                    color: Skin.muted);
                return;
            }

            DialogueChoice[] choices = current.Steps[current.Step].Choices;
            float height = choices.Length > 3 ? 38 : 46, gap = choices.Length > 3 ? 4 : 6;
            for (int i = 0; i < choices.Length; i++)
            {
                DialogueChoice choice = choices[i];
                var button = ui.Button(Box(choicePane, "Choice " + i, 0, i * (height + gap), 700, height),
                    $"{i + 1}.  {choice.Text}", () => Choose(current, choice), alignment: TextAlignmentOptions.MidlineLeft);
                var label = button.GetComponentInChildren<TMP_Text>();
                if (label != null)
                {
                    label.fontSize = choices.Length > 3 ? 18 : 19;
                    label.overflowMode = TextOverflowModes.Ellipsis;
                }
            }
        }
    }
}
