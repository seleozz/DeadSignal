using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static DeadSignal.Streaming.NorthwellLayout;

namespace DeadSignal.Streaming
{
    public sealed partial class NorthwellDesktop
    {
        private RectTransform auctionPage, auctionTable, auctionWheelPanel;
        private NorthwellAuctionWheel wheel;
        private TMP_Text auctionTime, auctionStatus, auctionTotal, auctionEmpty, auctionResult;
        private Button beginAuction, spinAuction, acceptDestination;
        private ScrollRect auctionFeed;
        private TMP_Text auctionFeedText;
        private AuctionRow[] lotRows, wheelLegend;
        private readonly int[] auctionAmounts = new int[StreamSession.Destinations.Count];
        private int shownAuctionDonations = -1, auctionSum, winner = -1, previousSegment;
        private float spinElapsed, spinFrom, spinTo, wheelAngle;
        private bool spinning, resultShown;

        private sealed class AuctionRow
        {
            internal RectTransform Rect;
            internal Image Background;
            internal TMP_Text Bid;
        }

        private void BuildAuctionPage(RectTransform parent)
        {
            auctionPage = parent;
            Paint(parent, Skin.deep);
            AddIcon(Box(parent, "AuctionMark", 15, 13, 36, 36), NorthwellIcon.Glyph.Auction, Skin.accent);
            Heading(parent, "Место следующего стрима", 62, 4, 570);

            var sidebar = Fill(parent, "AuctionFeed", 0, 62, 12, 12);
            sidebar.anchorMin = Vector2.right;
            sidebar.offsetMin = new Vector2(-310, 12);
            Paint(sidebar, Skin.graphite);
            auctionTime = ui.Label(Box(sidebar, "Countdown", 12, 9, 274, 66), "01:00", 54,
                TextAlignmentOptions.Center, Skin.accent);
            auctionStatus = ui.Label(Box(sidebar, "Status", 12, 79, 274, 38), "", 18,
                TextAlignmentOptions.Center, Skin.muted, wrap: true);
            Paint(Box(sidebar, "Divider", 12, 126, 274, 1), Skin.edge);
            ui.Label(Box(sidebar, "DonationHeading", 13, 134, 274, 33), "Донаты за места", 22);
            auctionFeed = ui.Scroll(Fill(sidebar, "Donations", 10, 175, 10, 10));
            auctionFeedText = ui.ScrollText(auctionFeed, 18);

            auctionTable = Fill(parent, "Bidding", 12, 62, 324, 12);
            Paint(auctionTable, Skin.graphite);
            ui.Label(Box(auctionTable, "DestinationColumn", 16, 5, 245, 40), "МЕСТО", 17, color: Skin.muted);
            var bidColumn = Fill(auctionTable, "BidColumn", 0, 5, 16);
            bidColumn.anchorMin = Vector2.up;
            bidColumn.offsetMin = new Vector2(0, -45);
            ui.Label(bidColumn, "СУММА  /  ДОЛЯ", 17, TextAlignmentOptions.MidlineRight, Skin.muted);
            lotRows = BuildAuctionRows(auctionTable, compact: false);
            auctionEmpty = ui.Label(Box(auctionTable, "Empty", 16, 60, 480, 68), "Первый донат добавит место в список.",
                21, color: Skin.muted);
            auctionTotal = ui.Label(Bottom(auctionTable, "Total", 15, 10, 290, 49), "", 21);
            beginAuction = ui.Button(Bottom(auctionTable, "Start", 0, 10, 206, 49), "Начать аукцион", () => computer.Session.StartAuction(), true);
            var startRect = (RectTransform)beginAuction.transform;
            startRect.anchorMin = startRect.anchorMax = startRect.pivot = Vector2.right;
            startRect.anchoredPosition = new Vector2(-12, 10);

            auctionWheelPanel = Fill(parent, "WheelStage", 12, 62, 324, 12);
            Paint(auctionWheelPanel, Skin.graphite);
            var legend = Box(auctionWheelPanel, "Legend", 11, 6, 185, 344);
            ui.Label(Box(legend, "Heading", 6, 0, 172, 37), "Места", 22);
            wheelLegend = BuildAuctionRows(legend, compact: true);
            var wheelArea = Fill(auctionWheelPanel, "WheelArea", 204, 12, 13, 104);
            var wheelFrame = Rect(wheelArea, "WheelFrame");
            var aspect = wheelFrame.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectRatio = 1f;
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            wheel = Fill(wheelFrame, "Wheel", 7, 7, 7, 7).gameObject.AddComponent<NorthwellAuctionWheel>();
            wheel.raycastTarget = false;
            var pointer = Box(wheelFrame, "Pointer", -8, 0, 16, 16);
            pointer.anchorMin = pointer.anchorMax = new Vector2(.5f, 1f);
            pointer.pivot = new Vector2(.5f, .5f);
            pointer.anchoredPosition = Vector2.up * -8f;
            pointer.localRotation = Quaternion.Euler(0, 0, 45f);
            Paint(pointer, Skin.text);

            var result = Fill(auctionWheelPanel, "ResultControls", 12, 0, 12, 8);
            result.anchorMax = Vector2.right;
            result.offsetMax = new Vector2(-12, 94);
            auctionResult = ui.Label(Fill(result, "Result", 0, 0, 0, 48), "", 22,
                TextAlignmentOptions.Center, Skin.text, wrap: true);
            spinAuction = AuctionWheelButton(result, "Крутить колесо", StartSpin);
            acceptDestination = AuctionWheelButton(result, "Подтвердить место", ConfirmAuctionDestination);
        }

        private Button AuctionWheelButton(RectTransform parent, string title, Action action)
        {
            var button = Bottom(parent, title, 0, 0, 240, 46);
            button.anchorMin = button.anchorMax = button.pivot = new Vector2(.5f, 0);
            button.anchoredPosition = Vector2.zero;
            return ui.Button(button, title, action, true);
        }

        private AuctionRow[] BuildAuctionRows(RectTransform parent, bool compact)
        {
            var rows = new AuctionRow[StreamSession.Destinations.Count];
            for (int i = 0; i < rows.Length; i++)
            {
                var rect = Box(parent, $"Lot{i}", 8, 44, -16, 43);
                rect.anchorMax = Vector2.one;
                var background = Paint(rect, Skin.surface);
                var stripe = Fill(rect, "Color");
                stripe.anchorMax = Vector2.up;
                stripe.offsetMax = new Vector2(3, 0);
                Paint(stripe, NorthwellAuctionWheel.SegmentColor(i));
                ui.Label(Fill(rect, "Destination", 12, 0, compact ? 46 : 164), StreamSession.Destinations[i], compact ? 14 : 21,
                    wrap: compact);
                var bid = ui.Label(Fill(rect, "Bid", 0, 0, 10), "", compact ? 14 : 19, TextAlignmentOptions.MidlineRight);
                rows[i] = new AuctionRow { Rect = rect, Background = background, Bid = bid };
            }
            return rows;
        }

        private void RefreshAuction()
        {
            if (auctionPage == null || !auctionPage.gameObject.activeSelf) return;
            var session = computer.Session;
            var state = session.Auction;
            bool showWheel = session.WinningDestination >= 0;
            auctionTable.gameObject.SetActive(!showWheel);
            auctionWheelPanel.gameObject.SetActive(showWheel);
            auctionTime.text = showWheel ? "00:00" : $"{session.AuctionSecondsRemaining / 60:00}:{session.AuctionSecondsRemaining % 60:00}";
            auctionStatus.text = state switch
            {
                StreamSession.AuctionState.Ready when session.IsLive => "Можно открыть ставки",
                StreamSession.AuctionState.Locked or StreamSession.AuctionState.Ready => "Чтобы начать, запустите эфир",
                StreamSession.AuctionState.Running when !session.IsLive => "Пауза до возобновления эфира",
                StreamSession.AuctionState.Running => "Ставки открыты",
                _ => "Ставки закрыты"
            };
            beginAuction.gameObject.SetActive(state is StreamSession.AuctionState.Ready or StreamSession.AuctionState.Locked);
            beginAuction.interactable = session.IsLive && state == StreamSession.AuctionState.Ready;

            if (shownAuctionDonations != session.AuctionDonations.Count) RefreshAuctionBids();
            if (!showWheel) return;

            spinAuction.gameObject.SetActive(!resultShown);
            spinAuction.interactable = !spinning;
            acceptDestination.gameObject.SetActive(resultShown && state == StreamSession.AuctionState.AwaitingAcknowledgement);
            auctionResult.text = resultShown ? StreamSession.Destinations[winner] : spinning ? "Колесо крутится…" : "Куда поедем?";
            if (resultShown)
                wheelLegend[winner].Background.color = Color.Lerp(Skin.surface, NorthwellAuctionWheel.SegmentColor(winner), .38f);
        }

        private void RefreshAuctionBids()
        {
            var session = computer.Session;
            var donations = session.AuctionDonations;
            shownAuctionDonations = donations.Count;
            for (int i = 0; i < auctionAmounts.Length; i++) auctionAmounts[i] = session.BidAmount(i);
            auctionSum = auctionAmounts.Sum();
            wheel.SetSegments(auctionAmounts, auctionSum, resultShown ? winner : -1);
            auctionTotal.text = $"Собрано · {Rub(auctionSum)}";
            auctionEmpty.gameObject.SetActive(auctionSum == 0);
            int rank = 0;
            foreach (int i in Enumerable.Range(0, auctionAmounts.Length).OrderByDescending(i => auctionAmounts[i]))
            {
                int amount = auctionAmounts[i];
                bool hasBids = amount > 0;
                lotRows[i].Rect.gameObject.SetActive(hasBids);
                wheelLegend[i].Rect.gameObject.SetActive(hasBids);
                if (!hasBids) continue;
                string share = (amount * 100f / auctionSum).ToString("0.0", Russian) + "%";
                var position = new Vector2(8, -44 - rank++ * 48);
                lotRows[i].Rect.anchoredPosition = wheelLegend[i].Rect.anchoredPosition = position;
                lotRows[i].Bid.text = $"{Rub(amount)}  ·  {share}";
                wheelLegend[i].Bid.text = share;
            }
            var lines = donations.Select(entry =>
            {
                var donation = entry.Donation;
                string destination = StreamSession.Destinations[entry.Destination];
                string line = $"{StreamDisplayName(donation.Donor)}  ·  {Rub(donation.Amount)}\n{destination}";
                return donation.Message == destination ? line : line + "\n" + donation.Message;
            });
            SetScrollText(auctionFeed, auctionFeedText, donations.Count == 0
                ? "Здесь будут донаты зрителей за места."
                : string.Join("\n\n", lines), follow: true);
        }

        private void ConfirmAuctionDestination()
        {
            if (!resultShown) return;
            if (AnsweredChats < RequiredChats)
            {
                Notify("Direct", $"Сначала ответь всем в Direct ({AnsweredChats}/{RequiredChats}). Тебя ждут.", App.Direct, 5, 2);
                return;
            }
            computer.Session.AcknowledgeForest();
        }

        private void StartSpin()
        {
            if (spinning || resultShown || computer.Session.WinningDestination < 0) return;
            winner = computer.Session.WinningDestination;
            spinFrom = Mathf.Repeat(wheelAngle, 360f);
            spinTo = spinFrom + 360f * 4 + Mathf.Repeat(wheel.SegmentCenter(winner) - spinFrom, 360f);
            spinElapsed = 0;
            previousSegment = -1;
            spinning = true;
            RefreshAuction();
        }

        private void AdvanceSpin(float dt)
        {
            if (!spinning) return;
            spinElapsed += dt;
            float t = Mathf.Clamp01(spinElapsed / 4.2f);
            float distance = t < .2f ? t * t / .4f : t < .55f ? t - .1f : .675f - (1 - t) * (1 - t) / .9f;
            wheelAngle = Mathf.Lerp(spinFrom, spinTo, distance / .675f);
            wheel.rectTransform.localRotation = Quaternion.Euler(0, 0, wheelAngle);
            int segment = wheel.SegmentAtRotation(wheelAngle);
            if (segment != previousSegment && t < 1f && screen == Screen.Desktop && auctionPage.gameObject.activeInHierarchy)
                computer.Sound(Skin.tick, .36f);
            previousSegment = segment;
            if (t < 1f) return;

            spinning = false;
            resultShown = true;
            wheel.SetSegments(auctionAmounts, auctionSum, winner);
            RefreshAuction();
            computer.Sound(Skin.result);
            Notify("Результат аукциона", StreamSession.Destinations[winner], App.Orbit, 7, 2, clicked: () =>
            {
                OpenApp(App.Orbit);
                Visit(AuctionAddress);
            });
            if (computer.Session.Auction == StreamSession.AuctionState.AwaitingAcknowledgement) ScheduleAnonymousChat();
        }
    }
}
