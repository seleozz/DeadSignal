using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Журнал задач текущей сцены. Задачи добавляют сценарии (<see cref="Questline"/>),
    /// показывает их <see cref="QuestHud"/>.
    /// </summary>
    public static class QuestLog
    {
        public sealed class Quest
        {
            public string Id;
            public string Title;
            public string Progress;
            public bool Done;
            public float ChangedAt;
        }

        private static readonly List<Quest> quests = new();

        public static IReadOnlyList<Quest> Quests => quests;
        public static event Action<Quest> Added;
        public static event Action<Quest> Updated;
        public static event Action<Quest> Completed;
        public static event Action Cleared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            quests.Clear();
            Added = Updated = Completed = null;
            Cleared = null;
        }

        public static Quest Find(string id) => quests.Find(quest => quest.Id == id);
        public static bool IsDone(string id) => Find(id)?.Done == true;

        public static Quest Add(string id, string title)
        {
            Quest quest = Find(id);
            if (quest != null) return quest;
            quest = new Quest { Id = id, Title = title, ChangedAt = Time.unscaledTime };
            quests.Add(quest);
            Added?.Invoke(quest);
            return quest;
        }

        public static void SetProgress(string id, string progress)
        {
            Quest quest = Find(id);
            if (quest == null || quest.Done || quest.Progress == progress) return;
            quest.Progress = progress;
            Updated?.Invoke(quest);
        }

        public static void Complete(string id)
        {
            Quest quest = Find(id);
            if (quest == null || quest.Done) return;
            quest.Done = true;
            quest.ChangedAt = Time.unscaledTime;
            Completed?.Invoke(quest);
        }

        public static void Clear()
        {
            quests.Clear();
            Cleared?.Invoke();
        }
    }
}
