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
        private RawImage broadcastPreview;
        private TMP_Text broadcastState, broadcastTimer, previewState, sceneName, sourceState, micText, screenText, recordText;
        private Button broadcastAction, micButton, screenButton, recordButton;
        private ScrollRect streamLog;
        private TMP_Text streamLogText;
        private Image[] meterBars;
        private RectTransform broadcastTools;
        private int sceneIndex;
        private bool screenSource = true, microphoneSource = true, micEnabled = true, screenEnabled = true, recording, wasLive;
        private float recordStarted, nextMeter;
        private int lastStudioRevision = -1;

        private NorthwellAuctionWheel wheel;
        private TMP_Text auctionTime, auctionLead, auctionTotal, auctionAnnouncement;
        private TMP_Text[] bidLabels, bidderLabels;
        private Image[] auctionRows;
        private Button beginAuction, endAuction, spinAuction, acceptDestination;
        private ScrollRect auctionLog;
        private TMP_Text auctionLogText;
        private readonly List<string> auctionHistory = new();
        private int shownDonations = -1, winner = -1, ticks;
        private float spinElapsed, spinFrom, spinTo, wheelAngle, resultAlpha;
        private bool spinning, resultShown;

        private void BuildBroadcast(RectTransform parent)
        {
            var side = Sidebar(parent, "StudioControls", 208);
            SideButton(side, "Трансляция", 14, 208, () => StudioPanel(0));
            SideButton(side, "Сцены", 62, 208, () => StudioPanel(1));
            SideButton(side, "Источники", 110, 208, () => StudioPanel(2));
            SideButton(side, "Звук", 158, 208, () => StudioPanel(3));
            SideButton(side, "Настройки эфира", 206, 208, () => StudioPanel(4));
            SideButton(side, "К аукциону", 293, 208, () => OpenApp(App.Auction));

            var body = Fill(parent, "Studio", 220, 0, 8, 0);
            broadcastState = ui.Label(Box(body, "Connection", 14, 11, 280, 33), "ОЖИДАНИЕ", 24);
            broadcastTimer = ui.Label(Box(body, "Elapsed", 304, 11, 450, 33), "00:00:00", 23,
                TextAlignmentOptions.MidlineRight, Skin.muted);
            var view = Box(body, "Preview", 14, 52, 740, 330);
            Paint(view, Skin.deep);
            broadcastPreview = Art(Fill(view, "ScreenFeed"), null);
            var previewAspect = broadcastPreview.gameObject.AddComponent<AspectRatioFitter>();
            previewAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            previewAspect.aspectRatio = 16f / 9;
            previewState = ui.Label(Fill(view, "PreviewState"), "", 31, TextAlignmentOptions.Center, Skin.muted);
            sceneName = ui.Label(Box(body, "SceneName", 14, 391, 480, 36), "", 23);
            sourceState = ui.Label(Box(body, "Sources", 14, 428, 405, 29), "", 19, color: Skin.muted);
            broadcastAction = ActionButton(body, "Начать эфир", 563, 396, 191, ToggleBroadcast, true, 55);
            micButton = ActionButton(body, "Микр. вкл.", 14, 471, 125, () => { micEnabled = !micEnabled; RefreshStudio(); });
            screenButton = ActionButton(body, "Экран вкл.", 146, 471, 146, () => { screenEnabled = !screenEnabled; UpdatePreview(); });
            recordButton = ActionButton(body, "Запись", 300, 471, 137, ToggleRecording);
            micText = micButton.GetComponentInChildren<TMP_Text>();
            screenText = screenButton.GetComponentInChildren<TMP_Text>();
            recordText = recordButton.GetComponentInChildren<TMP_Text>();
            meterBars = new Image[18];
            for (int i = 0; i < meterBars.Length; i++)
                meterBars[i] = Paint(Box(body, "MixerSegment", 444 + i * 17, 486, 13, 13), Skin.surface);
            streamLog = ui.Scroll(Fill(body, "SessionLog", 14, 532, 21, 13));
            streamLogText = ui.ScrollText(streamLog, 19);
            broadcastTools = Fill(body, "ToolPanel", 14, 52, 21, 13);
            Paint(broadcastTools, Skin.graphite, true);
            broadcastTools.gameObject.SetActive(false);
            RefreshStudio();
        }

        private void ToggleBroadcast()
        {
            var session = computer.Session;
            if (session.IsLive) session.StopStream();
            else if (online && !networkFault) session.StartStream();
            else Notify("Broadcast Studio", "Подключитесь к сети, чтобы начать трансляцию.", App.Settings, 6, 1);
        }

        private void ToggleRecording()
        {
            recording = !recording;
            if (recording) recordStarted = Time.unscaledTime;
            else
            {
                int duration = Mathf.FloorToInt(Time.unscaledTime - recordStarted);
                string name = $"Запись экрана {Clock:yyyy-MM-dd HH-mm-ss}.txt";
                AddVirtualFile("/Recordings/" + name, $"Журнал записи Broadcast Studio\nДлительность: {Duration(duration)}\nСцена: {CurrentScene}");
                Notify("Broadcast Studio", "Журнал записи сохранён в папке «Записи».", App.Explorer);
            }
            UpdatePreview();
        }

        private string CurrentScene => sceneIndex == 0 ? "Захват экрана" : "Заставка ожидания";

        private void StudioPanel(int panel)
        {
            ClearRows(broadcastTools);
            broadcastTools.gameObject.SetActive(panel != 0);
            switch (panel)
            {
                case 1:
                    Heading(broadcastTools, "Сцены");
                    ActionButton(broadcastTools, "Захват экрана", 29, 98, 225, () => SelectScene(0), sceneIndex == 0);
                    ActionButton(broadcastTools, "Заставка ожидания", 29, 154, 225, () => SelectScene(1), sceneIndex == 1);
                    break;
                case 2:
                    Heading(broadcastTools, "Источники");
                    ActionButton(broadcastTools, screenSource ? "Захват экрана подключён" : "Захват экрана отключён", 29, 98, 308,
                        () => { screenSource = !screenSource; UpdatePreview(); StudioPanel(2); });
                    ActionButton(broadcastTools, microphoneSource ? "Микрофон подключён" : "Микрофон отключён", 29, 154, 287,
                        () => { microphoneSource = !microphoneSource; StudioPanel(2); });
                    break;
                case 3:
                    Heading(broadcastTools, "Микшер звука");
                    ui.Label(Box(broadcastTools, "Microphone", 29, 85, 560, 45), "Настольный микрофон · имитация звука", 24);
                    ActionButton(broadcastTools, micEnabled ? "Выключить микрофон" : "Включить микрофон", 29, 149, 270,
                        () => { micEnabled = !micEnabled; RefreshStudio(); StudioPanel(3); });
                    break;
                case 4:
                    Heading(broadcastTools, "Настройки эфира");
                    ui.Label(Box(broadcastTools, "Title", 29, 82, 360, 34), "Название трансляции", 21, color: Skin.muted);
                    var nameInput = ui.Input(Box(broadcastTools, "StreamTitle", 29, 119, 565, 49), "Название трансляции", computer.Session.Title);
                    nameInput.characterLimit = 58;
                    bool alerts = computer.Session.AlertsEnabled;
                    var button = ActionButton(broadcastTools, alerts ? "Оповещения о донатах вкл." : "Оповещения о донатах выкл.", 29, 193, 336,
                        null);
                    ui.Bind(button, () =>
                    {
                        alerts = !alerts;
                        button.GetComponentInChildren<TMP_Text>().text = alerts ? "Оповещения о донатах вкл." : "Оповещения о донатах выкл.";
                    });
                    ActionButton(broadcastTools, "Применить", 29, 260, 152, () =>
                    {
                        computer.Session.UpdateSettings(nameInput.text, alerts);
                        StudioPanel(0);
                    }, true);
                    break;
            }
        }

        private void SelectScene(int index)
        {
            sceneIndex = index;
            UpdatePreview();
            StudioPanel(0);
        }

        private void UpdatePreview()
        {
            if (broadcastPreview == null) return;
            bool visible = (screen is Screen.Desktop or Screen.Unlocking) &&
                windows.TryGetValue(App.Broadcast, out var studio) && studio.Running && !studio.Minimized;
            bool enabled = screen != Screen.Off && sceneIndex == 0 && screenEnabled && screenSource;
            var feed = computer.CaptureScreen(enabled && (visible || computer.Session.IsLive || recording));
            broadcastPreview.texture = feed;
            broadcastPreview.enabled = visible && feed != null;
            previewState.text = sceneIndex == 1 ? "ОЖИДАНИЕ" : !screenEnabled || !screenSource ? "ЗАХВАТ ВЫКЛ." :
                feed == null ? "ЭКРАН НЕДОСТУПЕН" : "";
            RefreshStudio();
        }

        private void OnStreamChanged()
        {
            var session = computer.Session;
            if (wasLive != session.IsLive)
            {
                wasLive = session.IsLive;
                Notify("Broadcast Studio", wasLive ? "Трансляция началась." : "Трансляция завершилась.", App.Broadcast);
                UpdatePreview();
            }
            else RefreshStudio();
            RefreshAuction();
            RefreshOrbitSite();
        }

        private void RefreshStudio()
        {
            if (broadcastState == null) return;
            var session = computer.Session;
            bool connection = online && !networkFault;
            broadcastState.text = !connection ? "НЕТ СОЕДИНЕНИЯ" : session.IsLive ? "В ЭФИРЕ" : "ОЖИДАНИЕ";
            broadcastState.color = !connection || session.IsLive ? Skin.accent : Skin.success;
            broadcastTimer.text = $"{Duration(session.LiveSeconds)}  ·  Зрители: {session.Viewers.ToString("N0", Russian)}";
            broadcastAction.GetComponentInChildren<TMP_Text>().text = session.IsLive ? "Завершить эфир" : "Начать эфир";
            sceneName.text = CurrentScene;
            sourceState.text = session.Title;
            micText.text = micEnabled ? "Микр. вкл." : "Микр. выкл.";
            screenText.text = screenEnabled ? "Экран вкл." : "Экран выкл.";
            recordText.text = recording ? "Стоп записи" : "Запись";
            if (lastStudioRevision == session.ChatRevision) return;
            lastStudioRevision = session.ChatRevision;
            SetScrollText(streamLog, streamLogText, session.Chat.Count == 0 ? "Чат подключится после начала эфира." :
                string.Join("\n", session.Chat.Select(line => $"{StreamDisplayName(line.Name)}   {line.Message}")), true);
        }

        private void BuildAuction(RectTransform parent)
        {
            Heading(parent, "Место следующего стрима");
            auctionTime = ui.Label(Box(parent, "Countdown", 694, 14, 281, 52), "", 31,
                TextAlignmentOptions.MidlineRight, Skin.accent);
            var wheelPanel = Box(parent, "WheelPanel", 20, 83, 420, 459);
            Paint(wheelPanel, Skin.deep);
            var wheelRect = Rect(wheelPanel, "Wheel");
            wheelRect.anchorMin = wheelRect.anchorMax = new Vector2(.5f, .52f);
            wheelRect.sizeDelta = new Vector2(365, 365);
            wheel = wheelRect.gameObject.AddComponent<NorthwellAuctionWheel>();
            wheel.raycastTarget = false;
            wheel.SetSegments(StreamSession.Destinations.Count, -1);
            wheelRect.localRotation = Quaternion.Euler(0, 0, wheelAngle);
            var pointer = Box(wheelPanel, "Pointer", 193, 25, 34, 34);
            pointer.localRotation = Quaternion.Euler(0, 0, 45);
            Paint(pointer, Skin.accent);
            auctionAnnouncement = ui.Label(Box(wheelPanel, "Result", 11, 410, 398, 42), "", 22, TextAlignmentOptions.Center, Skin.accent);
            auctionLead = ui.Label(Box(parent, "Leading", 459, 80, 524, 34), "", 21, color: Skin.muted);
            auctionTotal = ui.Label(Box(parent, "Total", 460, 116, 524, 43), "", 27);
            int count = StreamSession.Destinations.Count;
            bidLabels = new TMP_Text[count];
            bidderLabels = new TMP_Text[count];
            auctionRows = new Image[count];
            for (int i = 0; i < count; i++)
            {
                var row = Box(parent, $"Destination{i}", 459, 170 + i * 60, 523, 55);
                auctionRows[i] = Paint(row, Skin.surface);
                ui.Label(Box(row, "Location", 13, 2, 356, 28), StreamSession.Destinations[i], 20);
                bidderLabels[i] = ui.Label(Box(row, "Donor", 14, 29, 332, 22), "—", 17, color: Skin.muted);
                bidLabels[i] = ui.Label(Box(row, "Amount", 354, 0, 155, 55), "", 20, TextAlignmentOptions.MidlineRight);
            }
            auctionLog = ui.Scroll(Box(parent, "History", 459, 419, 523, 123));
            auctionLogText = ui.ScrollText(auctionLog, 18);
            beginAuction = ActionButton(parent, "Начать аукцион", 20, 561, 198, () =>
            {
                if (!computer.Session.StartAuction()) return;
                resultShown = false;
                winner = -1;
                wheel.SetSegments(StreamSession.Destinations.Count, -1);
                RefreshAuction();
            }, true, 53);
            endAuction = ActionButton(parent, "Закрыть ставки", 227, 561, 198, () => computer.Session.FinishAuction(), height: 53);
            spinAuction = ActionButton(parent, "Крутить колесо", 434, 561, 198, StartSpin, height: 53);
            acceptDestination = ActionButton(parent, "Подтвердить место", 645, 561, 337, () =>
            {
                if (AnsweredChats < RequiredChats)
                {
                    Notify("Direct", $"Сначала ответь всем в Direct ({AnsweredChats}/{RequiredChats}). Тебя ждут.", App.Direct, 5, 2);
                    return;
                }
                computer.Session.AcknowledgeForest();
            }, height: 53);
            RefreshAuction();
        }

        private void RefreshAuction()
        {
            if (wheel == null || beginAuction == null) return;
            var session = computer.Session;
            var state = session.Auction;
            bool bidding = state == StreamSession.AuctionState.Running;
            int leader = 0, total = 0;
            for (int i = 0; i < bidLabels.Length; i++)
            {
                int amount = session.BidAmount(i);
                total += amount;
                if (amount > session.BidAmount(leader)) leader = i;
                bidLabels[i].text = Rub(amount);
                bidderLabels[i].text = StreamDisplayName(session.Bidder(i)) ?? "—";
                auctionRows[i].color = resultShown && i == winner ? Color.Lerp(Skin.surface, Skin.accent, .47f) : Skin.surface;
            }
            auctionTime.text = bidding ? $"00:{session.AuctionSecondsRemaining:00}" : state == StreamSession.AuctionState.Locked ? "ВНЕ ЭФИРА" : "ОЖИДАНИЕ";
            auctionLead.text = total == 0 ? "Ставок пока нет" : "Лидирует: " + StreamSession.Destinations[leader];
            auctionTotal.text = "Собрано: " + Rub(total);
            auctionAnnouncement.text = resultShown && winner >= 0 ? StreamSession.Destinations[winner] :
                spinning ? "Выбираем место…" : session.WinningDestination >= 0 ? "Можно крутить колесо" : "";
            beginAuction.interactable = session.IsLive && !bidding && !spinning && state != StreamSession.AuctionState.AwaitingAcknowledgement
                && (session.WinningDestination < 0 || resultShown);
            endAuction.interactable = bidding && !spinning;
            spinAuction.interactable = !bidding && !spinning && !resultShown && session.WinningDestination >= 0;
            acceptDestination.gameObject.SetActive(resultShown && state == StreamSession.AuctionState.AwaitingAcknowledgement);
            if (shownDonations != session.Donations.Count) RenderAuctionLog();
        }

        private void RenderAuctionLog()
        {
            if (auctionLog == null) return;
            var donations = computer.Session.Donations;
            shownDonations = donations.Count;
            var lines = auctionHistory.Concat(donations.Select(item => $"{StreamDisplayName(item.Donor)}  ·  {Rub(item.Amount)}")).ToArray();
            SetScrollText(auctionLog, auctionLogText,
                lines.Length == 0 ? "Здесь появятся донаты и итоги аукционов." : string.Join("\n", lines), true);
        }

        private void StartSpin()
        {
            if (spinning || resultShown || computer.Session.WinningDestination < 0 ||
                computer.Session.Auction == StreamSession.AuctionState.Running) return;
            winner = computer.Session.WinningDestination;
            spinFrom = Mathf.Repeat(wheelAngle, 360);
            spinTo = spinFrom + 360 * 4 + Mathf.Repeat(winner * (360f / StreamSession.Destinations.Count) - spinFrom, 360);
            spinElapsed = 0;
            ticks = -1;
            spinning = true;
            RefreshAuction();
        }

        private void AdvanceSpin(float dt)
        {
            if (spinning)
            {
                spinElapsed += dt;
                float t = Mathf.Clamp01(spinElapsed / 4.2f);
                float travelled = t < .2f ? t * t / .4f : t < .55f ? t - .1f : .675f - (1 - t) * (1 - t) / .9f;
                wheelAngle = Mathf.Lerp(spinFrom, spinTo, travelled / .675f);
                wheel.rectTransform.localRotation = Quaternion.Euler(0, 0, wheelAngle);
                int step = Mathf.FloorToInt(wheelAngle / (360f / StreamSession.Destinations.Count));
                if (step != ticks)
                {
                    ticks = step;
                    if (screen == Screen.Desktop && windows.TryGetValue(App.Auction, out var window) && !window.Minimized && window.Running)
                        computer.Sound(Skin.tick, .36f);
                }
                if (t >= 1)
                {
                    spinning = false;
                    resultShown = true;
                    resultAlpha = 0;
                    wheel.SetSegments(StreamSession.Destinations.Count, winner);
                    string location = StreamSession.Destinations[winner];
                    auctionHistory.Add($"Итог · {location}");
                    if (auctionHistory.Count > 20) auctionHistory.RemoveAt(0);
                    RenderAuctionLog();
                    RefreshAuction();
                    computer.Sound(Skin.result);
                    Notify("Результат аукциона", location, App.Auction, 7, 2);
                    if (computer.Session.Auction == StreamSession.AuctionState.AwaitingAcknowledgement)
                        ScheduleAnonymousChat();
                }
            }
            if (resultShown && resultAlpha < 1)
            {
                resultAlpha = Mathf.MoveTowards(resultAlpha, 1, dt / .25f);
                auctionAnnouncement.alpha = resultAlpha;
            }
        }

        private void OnDonation(StreamSession.Donation donation, bool story)
        {
            if (computer.Session.AlertsEnabled)
            {
                bool auctionActive = computer.Session.Auction == StreamSession.AuctionState.Running;
                string alertTitle = auctionActive ? "Донат на аукцион" : "Донат";
                computer.Sound(Skin.donation, story ? .9f : .55f);
                Notify(alertTitle, $"{StreamDisplayName(donation.Donor)} · {Rub(donation.Amount)}",
                    App.Auction, story ? 8 : 3.5f, story ? 3 : 0, sound: false);
            }
            RenderAuctionLog();
        }

        private static string StreamDisplayName(string name) => name switch { "SYSTEM" => "Система", "Anonymous" => "Аноним", _ => name };
        private static string Rub(int value) => value.ToString("N0", Russian) + " руб.";
        private static string Duration(int seconds) => $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}";
    }
}
