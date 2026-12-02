using System;
using System.Collections.Generic;
using System.Linq;

namespace DeadSignal.Streaming
{
    internal sealed class NorthwellFileSystem
    {
        private static readonly Dictionary<string, string> DisplayNames = new(StringComparer.OrdinalIgnoreCase)
        {
            ["/Desktop"] = "Рабочий стол",
            ["/Downloads"] = "Загрузки",
            ["/Documents"] = "Документы",
            ["/Pictures"] = "Изображения",
            ["/Videos"] = "Видео",
            ["/Streams"] = "Стримы",
            ["/Projects"] = "Проекты",
            ["/Recordings"] = "Записи",
            ["/Editing"] = "Монтаж",
            ["/Archive"] = "Архив",
            ["/Recycle Bin"] = "Корзина",
            ["/Streams/Run of show.txt"] = "План эфира.txt",
            ["/Projects/Channel notes.txt"] = "Заметки канала.txt",
            ["/Documents/Equipment.txt"] = "Оборудование.txt",
            ["/Downloads/Orbit readme.txt"] = "Справка Orbit.txt"
        };

        private readonly Dictionary<string, NorthwellContent.File> entries = new(StringComparer.OrdinalIgnoreCase);

        internal NorthwellFileSystem(NorthwellContent content)
        {
            Write("/", true);
            foreach (string folder in new[] { "Desktop", "Downloads", "Documents", "Pictures", "Videos", "Streams",
                "Projects", "Recordings", "Editing", "Archive", "Recycle Bin" })
                Write("/" + folder, true);
            Write("/Streams/Run of show.txt", false, "Поздняя смена\nПроверь захват экрана и микрофон. Начни эфир и открой аукцион, когда чат будет готов.");
            Write("/Projects/Channel notes.txt", false, "Следующий ролик\nЗапиши вступление с камеры в комнате. Оставь последний кадр свободным для заставки.");
            Write("/Documents/Equipment.txt", false, "Камера в комнате, настольный микрофон, карта захвата. Запасной кабель в верхнем ящике.");
            Write("/Downloads/Orbit readme.txt", false, "Orbit хранит закладки и архивы на этом компьютере.");
            if (content != null)
                foreach (var file in content.files) Write(file.path, file.folder, file.contents);
        }

        internal static string Resolve(string current, string input)
        {
            string path = input.Trim().Replace('\\', '/');
            var names = new List<string>();
            foreach (string part in (path.StartsWith("/") ? path : current + "/" + path).Split('/'))
            {
                if (part == "" || part == ".") continue;
                if (part == "..")
                {
                    if (names.Count > 0) names.RemoveAt(names.Count - 1);
                }
                else names.Add(part);
            }
            return "/" + string.Join("/", names);
        }

        internal static string Name(string path) => path.Substring(path.LastIndexOf('/') + 1);
        internal static string Parent(string path) => path.LastIndexOf('/') <= 0 ? "/" : path.Substring(0, path.LastIndexOf('/'));
        internal bool Folder(string path) => entries.TryGetValue(path, out var item) && item.folder;

        internal static string DisplayName(string path) => DisplayNames.TryGetValue(path, out var label) ? label : Name(path);

        internal static string DisplayPath(string path)
        {
            if (path == "/") return path;
            return DisplayPath(Parent(path)).TrimEnd('/') + "/" + DisplayName(path);
        }

        internal string ResolveUserPath(string current, string input)
        {
            string value = input.Trim().Replace('\\', '/');
            string path = value.StartsWith("/") ? "/" : current;
            foreach (string part in value.Split('/'))
            {
                if (part == "" || part == ".") continue;
                if (part == "..")
                {
                    path = Parent(path);
                    continue;
                }

                string candidate = path.TrimEnd('/') + "/" + part;
                if (!entries.ContainsKey(candidate))
                {
                    string alias = Read(path).FirstOrDefault(item =>
                        DisplayName(item.path).Equals(part, StringComparison.OrdinalIgnoreCase)).path;
                    if (alias != null) candidate = alias;
                }
                path = candidate;
            }
            return path;
        }

        internal IEnumerable<NorthwellContent.File> Read(string folder, string query = "") =>
            entries.Values.Where(item => item.path != "/" && (query.Length == 0
                    ? Parent(item.path).Equals(folder, StringComparison.OrdinalIgnoreCase)
                    : item.path.StartsWith(folder.TrimEnd('/') + "/", StringComparison.OrdinalIgnoreCase) &&
                      (DisplayName(item.path).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                       Name(item.path).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)))
                .OrderByDescending(item => item.folder).ThenBy(item => Name(item.path), StringComparer.OrdinalIgnoreCase);

        internal void Write(string path, bool folder, string body = "")
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            path = Resolve("/", path);
            if (path == "/" && !folder) return;
            if (entries.TryGetValue(path, out var existing) && existing.folder && !folder) return;
            if (path != "/" && !Folder(Parent(path)))
            {
                Write(Parent(path), true);
                if (!Folder(Parent(path))) return;
            }
            entries[path] = new NorthwellContent.File { path = path, folder = folder, contents = body };
        }

        internal bool Corrupt(string path)
        {
            path = Resolve("/", path);
            if (!entries.TryGetValue(path, out var file) || file.folder) return false;
            file.contents = "Ошибка чтения. Не удалось прочитать содержимое файла.";
            entries[path] = file;
            return true;
        }
    }
}
