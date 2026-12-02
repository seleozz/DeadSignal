using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    public sealed partial class NorthwellDesktop
    {
        private NorthwellFileSystem files;
        private NorthwellFileSystem Files => files ??= new NorthwellFileSystem(computer.Content);
        private RectTransform explorerResults;
        private ScrollRect explorerScroll;
        private TMP_InputField explorerAddress, explorerSearch;
        private Button explorerBack, explorerForward, explorerView;
        private readonly List<string> fileHistory = new() { "/" };
        private int fileIndex;
        private bool fileList;

        private const string StreamicAddress = "streamic.local";
        private const string AuctionAddress = "auction.local";
        private static readonly Color32 StreamicPurple = new(111, 63, 206, 255);
        private RectTransform orbitTabs, orbitHome, orbitPage;
        private TMP_InputField orbitAddress, orbitSearch;
        private Button orbitBack, orbitForward, orbitStreamicAction, orbitAuctionAction;
        private ScrollRect orbitScroll;
        private TMP_Text orbitHeading, orbitBody;
        private NorthwellIcon orbitPageIcon;
        private string orbitSiteDescription;
        private readonly List<OrbitTab> tabs = new() { new OrbitTab() };
        private int tabIndex;

        private sealed class OrbitTab
        {
            internal readonly List<string> History = new() { "" };
            internal int Index;
            internal string Address => History[Index];
        }

        private ScrollRect terminalScroll;
        private TextMeshProUGUI terminalText;
        private TMP_InputField terminalInput;
        private string terminalPath = "/";
        private readonly List<string> terminalLines = new() { "Northwell OS [Версия 3.7.4]", "Northwell Systems", "" };

        private void BuildApp(App app, RectTransform client)
        {
            switch (app)
            {
                case App.Explorer: BuildExplorer(client); break;
                case App.Broadcast: BuildBroadcast(client); break;
                case App.Orbit: BuildOrbit(client); break;
                case App.Vault: BuildVault(client); break;
                case App.Auction: BuildAuction(client); break;
                case App.Direct: BuildDirect(client); break;
                case App.Settings: BuildSettings(client); break;
                case App.Terminal: BuildTerminal(client); break;
            }
        }

        private void Heading(Transform parent, string title, float x = 26, float y = 16, float width = 670)
        {
            var heading = ui.Label(Box(parent, "Heading", x, y, width, 54), title, 36);
            heading.fontStyle = FontStyles.Bold;
        }

        private RectTransform Sidebar(RectTransform parent, string name, float width, float top = 0)
        {
            var side = Fill(parent, name, 0, top);
            side.anchorMax = Vector2.up;
            side.offsetMax = new Vector2(width, -top);
            Paint(side, Skin.deep);
            return side;
        }

        private Button ActionButton(Transform parent, string text, float x, float y, float width, Action action,
            bool accent = false, float height = 43) =>
            ui.Button(Box(parent, text, x, y, width, height), text, action, accent);

        private Button SideButton(Transform parent, string text, float y, float width, Action action) =>
            ui.Button(Box(parent, text, 11, y, width - 22, 43), text, action, transparent: true,
                alignment: TextAlignmentOptions.MidlineLeft);

        private void BuildExplorer(RectTransform parent)
        {
            var rail = Fill(parent, "Navigation", 0, 0);
            rail.anchorMin = Vector2.up;
            rail.offsetMin = new Vector2(0, -68);
            Paint(rail, Skin.deep);
            explorerBack = ActionButton(rail, "‹", 13, 12, 42, () => { fileIndex--; RefreshExplorer(); });
            explorerForward = ActionButton(rail, "›", 61, 12, 42, () => { fileIndex++; RefreshExplorer(); });
            ActionButton(rail, "↑", 109, 12, 41, () => Browse(Parent(fileHistory[fileIndex])));
            explorerAddress = ui.Input(Box(rail, "Address", 159, 12, 478, 44), "Путь к папке");
            explorerAddress.onSubmit.AddListener(value => Browse(Files.ResolveUserPath(fileHistory[fileIndex], value)));
            explorerSearch = ui.Input(Box(rail, "Search", 648, 12, 215, 44), "Поиск файлов");
            explorerSearch.onValueChanged.AddListener(_ => RenderFiles());
            explorerView = ActionButton(rail, "Список", 874, 12, 108, () =>
            {
                fileList = !fileList;
                explorerView.GetComponentInChildren<TMP_Text>().text = fileList ? "Плитки" : "Список";
                RenderFiles();
            });

            var side = Sidebar(parent, "Locations", 206, 69);
            string[] shortcuts = { "/Desktop", "/Downloads", "/Documents", "/Pictures", "/Videos", "/Streams", "/Projects", "/" };
            for (int i = 0; i < shortcuts.Length; i++)
            {
                string path = shortcuts[i];
                string label = path == "/" ? "Локальный диск" : NorthwellFileSystem.DisplayName(path);
                SideButton(side, label, 11 + i * 49, 206, () => Browse(path));
            }
            explorerScroll = ui.Scroll(Fill(parent, "Files", 219, 81, 13, 12));
            explorerResults = explorerScroll.content;
            RefreshExplorer();
        }

        private void OpenExplorer(string path)
        {
            OpenApp(App.Explorer);
            Browse(path);
        }

        private void Browse(string path)
        {
            if (!Files.Folder(path))
            {
                computer.Sound(Skin.error);
                Notify("This PC", "Не удалось открыть папку.", App.Explorer, 4, 1);
                return;
            }
            if (!path.Equals(fileHistory[fileIndex], StringComparison.OrdinalIgnoreCase))
            {
                fileHistory.RemoveRange(fileIndex + 1, fileHistory.Count - fileIndex - 1);
                fileHistory.Add(path);
                fileIndex = fileHistory.Count - 1;
            }
            RefreshExplorer();
        }

        private void RefreshExplorer()
        {
            explorerBack.interactable = fileIndex > 0;
            explorerForward.interactable = fileIndex < fileHistory.Count - 1;
            explorerAddress.SetTextWithoutNotify(NorthwellFileSystem.DisplayPath(fileHistory[fileIndex]));
            explorerSearch.SetTextWithoutNotify("");
            RenderFiles();
        }

        private void RenderFiles()
        {
            ClearRows(explorerResults);
            int i = 0;
            foreach (var file in Files.Read(fileHistory[fileIndex], explorerSearch.text.Trim()))
            {
                string name = NorthwellFileSystem.DisplayName(file.path);
                int cols = 4;
                float x = fileList ? 12 : 12 + i % cols * 174;
                float y = fileList ? 12 + i * 49 : 12 + i / cols * 119;
                var tile = Box(explorerResults, name, x, y, fileList ? 735 : 166, fileList ? 46 : 110);
                ui.Button(tile, "", () =>
                {
                    if (file.folder) Browse(file.path);
                    else ShowModal(name, file.contents ?? "", null, "Закрыть");
                }, transparent: true);
                AddIcon(Box(tile, "Icon", fileList ? 10 : 62, fileList ? 8 : 13, fileList ? 28 : 42, fileList ? 28 : 42),
                    file.folder ? NorthwellIcon.Glyph.Explorer : NorthwellIcon.Glyph.Terminal, Skin.text);
                if (fileList)
                    ui.Label(Box(tile, "Name", 52, 4, 550, 39), name, 21);
                else
                    ui.Label(Box(tile, "Name", 5, 58, 156, 47), name, 19, TextAlignmentOptions.Center, wrap: true);
                i++;
            }
            if (i == 0) ui.Label(Box(explorerResults, "Empty", 20, 17, 570, 46), "Здесь ничего нет.", 23, color: Skin.muted);
            explorerResults.sizeDelta = new Vector2(0, Mathf.Max(explorerScroll.viewport.rect.height,
                (fileList ? i * 49 : Mathf.CeilToInt(i / 4f) * 119) + 24));
            explorerScroll.verticalNormalizedPosition = 1;
        }

        private void BuildOrbit(RectTransform parent)
        {
            orbitTabs = Box(parent, "Tabs", 11, 6, 781, 43);
            ActionButton(parent, "+", 808, 6, 46, () =>
            {
                if (tabs.Count == 5) { Notify("Orbit", "Закройте одну из вкладок, чтобы открыть новую.", App.Orbit); return; }
                tabs.Add(new OrbitTab());
                tabIndex = tabs.Count - 1;
                RenderOrbit();
            }, height: 40);
            orbitBack = ActionButton(parent, "‹", 11, 55, 42, () => { tabs[tabIndex].Index--; RenderOrbit(); });
            orbitForward = ActionButton(parent, "›", 60, 55, 42, () => { tabs[tabIndex].Index++; RenderOrbit(); });
            ActionButton(parent, "Обновить", 109, 55, 111, RenderOrbit);
            orbitAddress = ui.Input(Box(parent, "Address", 228, 55, 616, 43), "Поиск или адрес сайта");
            orbitAddress.onSubmit.AddListener(Visit);
            ActionButton(parent, "Главная", 856, 55, 127, () => Visit(""));
            BuildOrbitHome(parent);
            orbitPage = Fill(parent, "Page", 11, 110, 11, 12);
            Paint(orbitPage, Skin.deep);
            var mark = Box(orbitPage, "SiteMark", 38, 29, 59, 59);
            AddIcon(mark, NorthwellIcon.Glyph.Orbit, Skin.text);
            orbitPageIcon = mark.GetComponent<NorthwellIcon>();
            orbitHeading = ui.Label(Box(orbitPage, "PageTitle", 113, 24, 660, 67), "", 45);
            orbitStreamicAction = OrbitPageAction("В студию", () => OpenApp(App.Broadcast));
            orbitAuctionAction = OrbitPageAction("К аукциону", () => OpenApp(App.Auction));
            orbitScroll = ui.Scroll(Fill(orbitPage, "PageContent", 26, 105, 26, 18));
            orbitBody = ui.ScrollText(orbitScroll, 26);
            RenderOrbit();
        }

        private void BuildOrbitHome(RectTransform parent)
        {
            orbitHome = Fill(parent, "StartPage", 11, 110, 11, 12);
            Paint(orbitHome, Skin.deep);
            var center = Rect(orbitHome, "SearchAndBookmarks");
            center.anchorMin = center.anchorMax = new Vector2(.5f, .84f);
            center.pivot = new Vector2(.5f, 1);
            center.sizeDelta = new Vector2(640, 340);

            AddIcon(Box(center, "OrbitMark", 205, 18, 58, 58), NorthwellIcon.Glyph.Orbit, Skin.accent);
            var wordmark = ui.Label(Box(center, "Wordmark", 274, 0, 205, 95), "Orbit", 72);
            wordmark.fontStyle = FontStyles.Bold;
            wordmark.overflowMode = TextOverflowModes.Overflow;

            var searchBar = Box(center, "SearchBar", 0, 123, 640, 64);
            Paint(searchBar, Skin.edge);
            orbitSearch = ui.Input(Box(searchBar, "Search", 1, 1, 529, 62), "Введите запрос или адрес сайта");
            orbitSearch.targetGraphic.color = Skin.surface;
            orbitSearch.onSubmit.AddListener(SubmitOrbitSearch);
            ActionButton(searchBar, "Найти", 537, 7, 96, () => SubmitOrbitSearch(orbitSearch.text), true, 50);

            OrbitBookmark(center, "Streamic", StreamicAddress, NorthwellIcon.Glyph.Streamic, StreamicPurple, 177);
            OrbitBookmark(center, "Auction", AuctionAddress, NorthwellIcon.Glyph.Auction, Skin.surface, 331);
        }

        private void OrbitBookmark(RectTransform parent, string title, string address, NorthwellIcon.Glyph glyph, Color tile, float x)
        {
            var bookmark = Box(parent, title, x, 215, 132, 105);
            ui.Button(bookmark, "", () => Visit(address), transparent: true);
            Paint(Box(bookmark, "Tile", 38, 5, 56, 56), tile);
            AddIcon(Box(bookmark, "Icon", 45, 12, 42, 42), glyph,
                glyph == NorthwellIcon.Glyph.Streamic ? Color.white : Skin.accent);
            ui.Label(Box(bookmark, "Name", 0, 65, 132, 32), title, 22, TextAlignmentOptions.Center);
        }

        private Button OrbitPageAction(string title, Action action)
        {
            var button = ActionButton(orbitPage, title, -207, 32, 180, action, true, 48);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = Vector2.one;
            return button;
        }

        private void SubmitOrbitSearch(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return;
            orbitSearch.DeactivateInputField();
            orbitSearch.SetTextWithoutNotify("");
            Visit(query);
        }

        private void Visit(string address)
        {
            address = address.Trim();
            foreach (string scheme in new[] { "https://", "http://" })
                if (address.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)) address = address.Substring(scheme.Length);
            var tab = tabs[tabIndex];
            if (tab.Address != address)
            {
                tab.History.RemoveRange(tab.Index + 1, tab.History.Count - tab.Index - 1);
                tab.History.Add(address);
                tab.Index = tab.History.Count - 1;
            }
            RenderOrbit();
        }

        private IEnumerable<NorthwellContent.Page> Pages()
        {
            yield return new NorthwellContent.Page { address = StreamicAddress, title = "Streamic",
                body = "Прямые трансляции и каналы авторов." };
            yield return new NorthwellContent.Page { address = AuctionAddress, title = "Auction",
                body = "Голосуйте донатами за место следующего стрима." };
            yield return new NorthwellContent.Page { address = "relay.home", title = "Relay",
                body = "Портал для авторов\n\nКанал готов к эфиру. Откройте Broadcast Studio, проверьте захват экрана и начните трансляцию." };
            yield return new NorthwellContent.Page { address = "relay.guide", title = "Руководство Relay",
                body = "Перед эфиром\n\nПроверьте микрофон, название трансляции и источники выбранной сцены.\n\nАукцион места следующего стрима доступен после начала эфира." };
            yield return new NorthwellContent.Page { address = "gamevault.news", title = "Новости GameVault",
                body = "Обновление библиотеки\n\nНа этом компьютере установлены Strikepoint 2 и Ancient Rift. Доступность игр и активность друзей видны в GameVault." };
            if (computer.Content != null)
                foreach (var page in computer.Content.pages)
                    if (!string.IsNullOrWhiteSpace(page.address)) yield return page;
        }

        private void RenderOrbit()
        {
            ClearRows(orbitTabs);
            ClearOrbitResults();
            for (int i = 0; i < tabs.Count; i++)
            {
                int index = i;
                string title = tabs[i].Address.Length == 0 ? "Новая вкладка" : tabs[i].Address;
                var tabButton = ActionButton(orbitTabs, title, i * 160, 0, 132, () => { tabIndex = index; RenderOrbit(); }, i == tabIndex, 40);
                var tabLabel = tabButton.GetComponentInChildren<TMP_Text>();
                tabLabel.fontSize = 17;
                tabLabel.rectTransform.offsetMin = new Vector2(4, 0);
                tabLabel.rectTransform.offsetMax = new Vector2(-4, 0);
                var close = ActionButton(orbitTabs, "×", i * 160 + 133, 0, 26, () =>
                {
                    tabs.RemoveAt(index);
                    tabIndex = Mathf.Clamp(tabIndex - (index < tabIndex ? 1 : 0), 0, tabs.Count - 1);
                    RenderOrbit();
                }, height: 40);
                close.interactable = tabs.Count > 1;
            }
            var tab = tabs[tabIndex];
            string address = tab.Address;
            orbitBack.interactable = tab.Index > 0;
            orbitForward.interactable = tab.Index < tab.History.Count - 1;
            orbitAddress.SetTextWithoutNotify(address);
            string normalized = address.TrimEnd('/');
            bool home = normalized.Length == 0;
            orbitHome.gameObject.SetActive(home);
            orbitPage.gameObject.SetActive(!home);
            orbitStreamicAction.gameObject.SetActive(false);
            orbitAuctionAction.gameObject.SetActive(false);
            if (home) return;

            orbitPageIcon.Shape = NorthwellIcon.Glyph.Orbit;
            orbitPageIcon.color = Skin.text;
            var page = Pages().LastOrDefault(site => site.address.Equals(normalized, StringComparison.OrdinalIgnoreCase));
            string body;
            if (!online || networkFault)
            {
                orbitHeading.text = "Нет подключения";
                body = "Проверьте настройки сети и обновите страницу.";
            }
            else if (page.address != null)
            {
                orbitHeading.text = page.title;
                body = page.body;
                bool streamic = StreamicAddress.Equals(page.address, StringComparison.OrdinalIgnoreCase);
                bool auction = AuctionAddress.Equals(page.address, StringComparison.OrdinalIgnoreCase);
                orbitStreamicAction.gameObject.SetActive(streamic);
                orbitAuctionAction.gameObject.SetActive(auction);
                if (streamic || auction)
                {
                    orbitPageIcon.Shape = streamic ? NorthwellIcon.Glyph.Streamic : NorthwellIcon.Glyph.Auction;
                    orbitPageIcon.color = streamic ? StreamicPurple : Skin.accent;
                    orbitSiteDescription = body ?? "";
                    RefreshOrbitSite();
                    orbitScroll.verticalNormalizedPosition = 1;
                    return;
                }
            }
            else
            {
                orbitHeading.text = "Результаты поиска";
                var matches = Pages().Where(site => (site.title + " " + site.address + " " + site.body)
                    .IndexOf(normalized, StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
                body = matches.Length == 0 ? "Ничего не найдено." : "Выберите результат, чтобы открыть страницу.";
                for (int i = 0; i < matches.Length; i++)
                {
                    NorthwellContent.Page result = matches[i];
                    var link = ActionButton(orbitScroll.content, result.title + "  ·  " + result.address, 14, 73 + i * 52, 712,
                        () => Visit(result.address), height: 44);
                    link.gameObject.name = "SearchResult";
                }
            }
            SetScrollText(orbitScroll, orbitBody, body ?? "");
            if (orbitScroll.content.childCount > 1)
                orbitScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    Mathf.Max(orbitScroll.viewport.rect.height, 85 + (orbitScroll.content.childCount - 1) * 52));
            orbitScroll.verticalNormalizedPosition = 1;
        }

        private void RefreshOrbitSite()
        {
            if (orbitPage == null || !orbitPage.gameObject.activeSelf || !online || networkFault) return;
            var session = computer.Session;
            string status;
            if (orbitStreamicAction.gameObject.activeSelf)
            {
                status = session.IsLive
                    ? $"В ЭФИРЕ · Зрители: {session.Viewers.ToString("N0", Russian)}\n\n{session.Title}"
                    : "Канал вне эфира. Запустите трансляцию в Broadcast Studio.";
            }
            else if (orbitAuctionAction.gameObject.activeSelf)
            {
                string state = session.Auction switch
                {
                    StreamSession.AuctionState.Running => $"Ставки открыты · Осталось {session.AuctionSecondsRemaining} с",
                    StreamSession.AuctionState.AwaitingAcknowledgement or StreamSession.AuctionState.Acknowledged => "Ставки закрыты",
                    _ => "Ожидание нового аукциона"
                };
                var totals = StreamSession.Destinations.Select((destination, i) => $"{destination}  ·  {Rub(session.BidAmount(i))}");
                status = state + "\n\n" + string.Join("\n", totals);
            }
            else return;

            string body = orbitSiteDescription + "\n\n" + status;
            if (orbitBody.text != body) SetScrollText(orbitScroll, orbitBody, body);
        }

        private void ClearOrbitResults()
        {
            for (int i = orbitScroll.content.childCount - 1; i >= 0; i--)
            {
                var child = orbitScroll.content.GetChild(i);
                if (child.name != "SearchResult") continue;
                child.SetParent(null, false);
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        private void BuildTerminal(RectTransform parent)
        {
            terminalScroll = ui.Scroll(Fill(parent, "Output", 12, 12, 12, 77));
            terminalText = ui.ScrollText(terminalScroll, 23);
            if (Skin.terminalFont != null) terminalText.font = Skin.terminalFont;
            terminalInput = ui.Input(Fill(parent, "Command", 12, 0, 12, 13), "");
            var rect = (RectTransform)terminalInput.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.anchorMax = Vector2.right;
            rect.offsetMin = new Vector2(12, 13);
            rect.offsetMax = new Vector2(-12, 62);
            if (Skin.terminalFont != null)
            {
                terminalInput.textComponent.font = Skin.terminalFont;
                ((TMP_Text)terminalInput.placeholder).font = Skin.terminalFont;
            }
            terminalInput.onSubmit.AddListener(RunCommand);
            RenderTerminal();
        }

        private void RunCommand(string value)
        {
            string input = value.Trim();
            if (input.Length == 0) return;
            string[] parts = input.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            string command = parts[0].ToLowerInvariant();
            string arg = parts.Length == 2 ? parts[1].Trim().Trim('"') : "";
            string response = null;
            terminalLines.Add($"northwell:{NorthwellFileSystem.DisplayPath(terminalPath)}> {input}");
            switch (command)
            {
                case "help": response = "help  clear  dir  cd  whoami  date  time  status  exit"; break;
                case "clear": terminalLines.Clear(); break;
                case "dir":
                    string path = Files.ResolveUserPath(terminalPath, arg);
                    response = !Files.Folder(path) ? "Каталог недоступен." :
                        string.Join("\n", Files.Read(path).Select(file => (file.folder ? "<ПАПКА>  " : "         ") + NorthwellFileSystem.DisplayName(file.path)));
                    break;
                case "cd":
                    string destination = Files.ResolveUserPath(terminalPath, arg.Length == 0 ? "/" : arg);
                    if (Files.Folder(destination)) terminalPath = destination;
                    else response = "Каталог недоступен.";
                    break;
                case "whoami": response = "northwell\\streamer"; break;
                case "date": response = Clock.ToString("yyyy-MM-dd"); break;
                case "time": response = Clock.ToString("HH:mm:ss"); break;
                case "status": response = $"Сеть: {(online && !networkFault ? "подключена" : "отключена")}\nТрансляция: {(computer.Session.IsLive ? "в эфире" : "ожидание")}"; break;
                case "exit":
                    windows[App.Terminal].close.onClick.Invoke();
                    break;
                default:
                    if (computer.Content != null)
                        response = Array.Find(computer.Content.terminalCommands,
                            entry => string.Equals(entry.command, command, StringComparison.OrdinalIgnoreCase)).response;
                    response ??= $"Неизвестная команда: {command}";
                    break;
            }
            if (!string.IsNullOrEmpty(response)) terminalLines.Add(response);
            terminalInput.SetTextWithoutNotify("");
            if (command != "exit") terminalInput.ActivateInputField();
            RenderTerminal();
        }

        internal void AppendTerminal(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            terminalLines.Add(value);
            RenderTerminal();
        }

        private void RenderTerminal()
        {
            if (terminalLines.Count > 150) terminalLines.RemoveRange(0, terminalLines.Count - 150);
            if (terminalInput == null) return;
            ((TMP_Text)terminalInput.placeholder).text = $"northwell:{NorthwellFileSystem.DisplayPath(terminalPath)}> ";
            SetScrollText(terminalScroll, terminalText, string.Join("\n", terminalLines), true);
        }

        internal void CorruptFile(string path)
        {
            if (!string.IsNullOrWhiteSpace(path) && Files.Corrupt(path) && explorerResults != null) RenderFiles();
        }

        internal void AddVirtualFile(string path, string body)
        {
            Files.Write(path, false, body);
            if (explorerResults != null) RenderFiles();
        }

        private static void ClearRows(RectTransform rect)
        {
            for (int i = rect.childCount - 1; i >= 0; i--)
            {
                var child = rect.GetChild(i);
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
        }

        private static string Parent(string path) => NorthwellFileSystem.Parent(path);
    }
}
