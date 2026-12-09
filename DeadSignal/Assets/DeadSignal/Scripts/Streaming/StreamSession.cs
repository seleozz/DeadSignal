using System;
using System.Collections.Generic;

namespace DeadSignal.Streaming
{
    public sealed class StreamSession
    {
        public const string DefaultTitle = "Поздняя смена / Вы выбираете место";
        public const int AnonymousAmount = 300_000;
        public const string AnonymousMessage = "Езжай в лес. И что бы ни случилось, не выключай стрим.";
        public const int ForestIndex = 3;
        public const float AuctionLength = 60f;
        private const float AnonymousDonationLeadSeconds = 10f;

        public enum AuctionState { Locked, Ready, Running, AwaitingAcknowledgement, Acknowledged }

        public readonly struct ChatLine
        {
            public readonly string Name;
            public readonly string Message;
            public ChatLine(string name, string message) { Name = name; Message = message; }
        }

        public readonly struct Donation
        {
            public readonly string Donor;
            public readonly int Amount;
            public readonly string Message;
            public Donation(string donor, int amount, string message) { Donor = donor; Amount = amount; Message = message; }
        }

        private readonly struct Bid
        {
            public readonly float At;
            public readonly int Destination;
            public readonly string Bidder;
            public readonly int Amount;
            public readonly bool BrowserOnly;
            public Bid(float at, int destination, string bidder, int amount, bool browserOnly = false)
            { At = at; Destination = destination; Bidder = bidder; Amount = amount; BrowserOnly = browserOnly; }
        }

        public static IReadOnlyList<string> Destinations { get; } = Array.AsReadOnly(new[]
        {
            "Заброшенная больница", "Старая шахта", "Заброшенный завод", "Загадочный заброшенный лес",
            "Станция на болоте", "Затопленный карьер"
        });

        private static readonly ChatLine[] Audience =
        {
            new("Max228", "Наконец-то ты в эфире!"),
            new("Lera", "Куда сегодня едем?"),
            new("GhostHunter", "Покажи что-нибудь интересное!"),
            new("Alex", "Запускай аукцион!"),
            new("Vika", "У меня звук чистый."),
            new("Sidequest", "Успел к самому началу."),
            new("lumen", "Кто-нибудь запишите клип, когда выберем место."),
            new("STATIC_91", "С этой камерой в комнате атмосферно."),
            new("moth", "Привет с ночной смены."),
            new("Kira_Night", "Чай налит, я готов к ночному рейду."),
            new("Danya_404", "Онлайн прям летит сегодня!"),
            new("Nocturne", "Только не больница, там в прошлый раз жутко было."),
            new("Sova_MSK", "Всем привет из чата!"),
            new("reanimator", "Ставлю на завод, там топовый вайб."),
            new("Tanya_V", "О, успела до начала рулетки."),
            new("k0smos", "Звук микрофона стал намного лучше."),
            new("Belyi_Shum", "Давайте в шахту, давно не были."),
            new("Nika_R", "Я за заброшенный лес, название интригует."),
            new("Denchik_PRO", "Аукцион на минуту — это жёстко."),
            new("velvet_fog", "Кто с телефона смотрит?"),
            new("artem_k", "Накидывайте варианты, парни."),
            new("Mila_S", "Удачи сегодня, береги себя там."),
            new("Zmei_Gorynych", "Ждём эпичных ставок!"),
            new("phantom_echo", "У меня мурашки уже от превью."),
            new("Oleg_SPB", "Закинул бы, но карта пустая("),
            new("linza", "Свет в комнате прям киношный."),
            new("CyberCot", "Погнали, начинай уже!"),
            new("Rina_Moon", "Привет всем полуночникам."),
            new("stalker_77", "Чат, вы за какую локацию?"),
            new("fantomka", "Смотрю на фоне, пока делаю курсач."),
            new("Gleb_Z", "Шахта или завод — вот в чём вопрос."),
            new("alisa_wonder", "Интересно, кто сегодня затащит аук.")
        };

        private static readonly ChatLine[] PostAnonymousChat =
        {
            new("Kira_Night", "ЧТО?! 300 ТЫСЯЧ?!"),
            new("Danya_404", "ЭТО ВООБЩЕ РЕАЛЬНО?!"),
            new("Nocturne", "Ник Anonymous... мне не по себе."),
            new("Sova_MSK", "Перечитайте сообщение доната..."),
            new("Nika_R", "Лес победил без шансов!"),
            new("stalker_77", "Бро, может не надо в этот лес?"),
            new("velvet_fog", "Чат в шоке, онлайн растёт!"),
            new("CyberCot", "Я это заскринил, жесть.")
        };

        private static readonly Bid[] ScheduledBids =
        {
            new(2.0f, 0, "GhostHunter", 1_500),
            new(6.5f, 2, "Vika", 2_500),
            new(11.0f, 1, "Sidequest", 3_800),
            new(14.0f, 4, "STATIC_91", 2_000, browserOnly: true),
            new(16.5f, 0, "Max228", 7_500),
            new(21.0f, 3, "moth", 4_000),
            new(26.0f, 2, "lumen", 9_000),
            new(31.5f, 1, "Lera", 8_000),
            new(34.0f, 5, "velvet_fog", 6_500, browserOnly: true),
            new(37.0f, 2, "reanimator", 14_500),
            new(42.5f, 0, "Zmei_Gorynych", 16_000),
            new(45.0f, 4, "Nocturne", 8_000, browserOnly: true),
            new(47.0f, 1, "Belyi_Shum", 19_500),
            // Ставки ПОСЛЕ 300к от Anonymous (50-я секунда) только на другие варианты, лес остаётся на 304 000 (4 000 + 300 000)
            new(53.0f, 2, "CyberCot", 21_000),
            new(57.0f, 0, "Danya_404", 24_000)
        };

        private static readonly Donation[] ExtraOrdinaryDonations =
        {
            new("Lera", 600, "За уютный ночной эфир."),
            new("Max228", 1_200, "За ночной вайб!"),
            new("Nocturne", 450, "Давно ждал такой эфир."),
            new("phantom_echo", 700, "Круто, что чат сегодня решает."),
            new("Rina_Moon", 900, "В записи досмотрю, если усну.")
        };

        private static readonly float[] ExtraOrdinaryDonationTimes = { 44f, 62f, 82f, 105f, 130f };

        private readonly List<ChatLine> chat = new();
        private readonly List<Donation> donations = new();
        private readonly List<(int Destination, Donation Donation)> auctionDonations = new();
        private readonly int[] bids = new int[Destinations.Count];
        private readonly string[] bidders = new string[Destinations.Count];
        private float liveElapsed;
        private float auctionElapsed;
        private float nextChatAt = 0.5f;
        private int chatIndex;
        private int postAnonChatIndex;
        private int bidIndex;
        private int ordinaryDonations;
        private bool manualAuction;
        private bool pendingAnonymousBid;
        private bool anonymousDonationSentInAuction;

        public event Action Changed;
        public event Action<Donation, bool> DonationReceived;
        public event Action ForestAccepted;
        /// <summary>Срабатывает, когда в любой сессии подтвердили лес (запускает переход в сцену леса).</summary>
        public static event Action AnyForestAccepted;

        public bool IsLive { get; private set; }
        public bool AlertsEnabled { get; private set; } = true;
        public string Title { get; private set; } = DefaultTitle;
        public AuctionState Auction { get; private set; }
        public int LiveSeconds => (int)liveElapsed;
        public int Viewers
        {
            get
            {
                if (!IsLive) return 0;
                // Быстрый взлёт от 0 до ~1520 за первые 8 секунд, затем уверенный плавный рост (~12-15 зрителей/сек)
                if (liveElapsed <= 8f)
                {
                    float t = liveElapsed / 8f;
                    float eased = 1f - (1f - t) * (1f - t);
                    return (int)Math.Round(1520f * eased);
                }
                int afterBurst = (int)(liveElapsed - 8f);
                return 1520 + afterBurst * 13 + (afterBurst / 3) * 4 - (afterBurst / 5) * 2;
            }
        }
        public int AuctionSecondsRemaining => Math.Max(0, (int)Math.Ceiling(AuctionLength - auctionElapsed));
        public int WinningDestination { get; private set; } = -1;
        public int ChatRevision { get; private set; }
        public IReadOnlyList<ChatLine> Chat => chat;
        public IReadOnlyList<Donation> Donations => donations;
        internal IReadOnlyList<(int Destination, Donation Donation)> AuctionDonations => auctionDonations;

        public int BidAmount(int index) => bids[index];
        public string Bidder(int index) => bidders[index];

        internal void UseManualAuction() => manualAuction = true;

        public bool StopStream()
        {
            if (!IsLive) return false;
            if (!manualAuction && Auction == AuctionState.Running) FinishAuction();
            IsLive = false;
            Changed?.Invoke();
            return true;
        }

        public void UpdateSettings(string title, bool alertsEnabled)
        {
            string value = string.IsNullOrWhiteSpace(title) ? DefaultTitle : title.Trim();
            if (value.Length > 58) value = value.Substring(0, 58);
            if (Title == value && AlertsEnabled == alertsEnabled) return;
            Title = value;
            AlertsEnabled = alertsEnabled;
            Changed?.Invoke();
        }

        public bool StartStream()
        {
            if (IsLive) return false;
            IsLive = true;
            liveElapsed = 0;
            nextChatAt = 0.5f;
            chatIndex = ordinaryDonations = 0;
            if (!manualAuction || Auction == AuctionState.Locked) Auction = AuctionState.Ready;
            AddChat("SYSTEM", "Чат подключён.");
            Changed?.Invoke();
            return true;
        }

        public bool StartAuction()
        {
            if (!IsLive || Auction != AuctionState.Ready) return false;
            Array.Clear(bids, 0, bids.Length);
            Array.Clear(bidders, 0, bidders.Length);
            auctionDonations.Clear();
            bidIndex = 0;
            postAnonChatIndex = 0;
            auctionElapsed = 0;
            anonymousDonationSentInAuction = false;
            WinningDestination = -1;
            Auction = AuctionState.Running;
            AddChat("SYSTEM", "Ставки открыты. Выберите место.");
            if (pendingAnonymousBid) TriggerAnonymousDonation();
            Changed?.Invoke();
            return true;
        }

        public void TriggerAnonymousDonation()
        {
            if (Auction != AuctionState.Running)
            {
                pendingAnonymousBid = true;
                return;
            }
            if (bids[ForestIndex] >= AnonymousAmount) return;
            pendingAnonymousBid = false;
            anonymousDonationSentInAuction = true;
            bids[ForestIndex] += AnonymousAmount;
            bidders[ForestIndex] = "Anonymous";
            AcceptAuctionDonation(ForestIndex, new Donation("Anonymous", AnonymousAmount, AnonymousMessage), true);
            AddChat("Lera", "Погодите. Кто это прислал?");
            Changed?.Invoke();
        }

        public bool FinishAuction()
        {
            if (Auction != AuctionState.Running || (manualAuction && auctionElapsed < AuctionLength)) return false;
            if (!anonymousDonationSentInAuction) TriggerAnonymousDonation();
            WinningDestination = 0;
            for (int i = 1; i < bids.Length; i++)
                if (bids[i] > bids[WinningDestination]) WinningDestination = i;
            Auction = bids[ForestIndex] >= AnonymousAmount && WinningDestination == ForestIndex
                ? AuctionState.AwaitingAcknowledgement : AuctionState.Acknowledged;
            Changed?.Invoke();
            return true;
        }

        public bool AcknowledgeForest()
        {
            if (Auction != AuctionState.AwaitingAcknowledgement) return false;
            Auction = AuctionState.Acknowledged;
            AddChat("SYSTEM", "Место выбрано: " + Destinations[ForestIndex] + ".");
            Changed?.Invoke();
            ForestAccepted?.Invoke();
            AnyForestAccepted?.Invoke();
            return true;
        }

        public void Advance(float seconds)
        {
            if (!IsLive || seconds <= 0f) return;
            int previousViewers = Viewers;
            int previousSecond = LiveSeconds;
            int previousAuctionSecond = AuctionSecondsRemaining;
            int previousRevision = ChatRevision;
            int previousBidIndex = bidIndex;
            AuctionState previousAuction = Auction;
            liveElapsed += seconds;

            while (nextChatAt <= liveElapsed)
            {
                if (anonymousDonationSentInAuction && postAnonChatIndex < PostAnonymousChat.Length)
                {
                    ChatLine reaction = PostAnonymousChat[postAnonChatIndex++];
                    AddChat(reaction.Name, reaction.Message);
                    nextChatAt += 1.25f;
                }
                else
                {
                    ChatLine line = Audience[chatIndex % Audience.Length];
                    AddChat(line.Name, line.Message);
                    chatIndex++;
                    nextChatAt += !IsAuctionFinished && chatIndex <= 6 ? 1.35f : 2.1f + (chatIndex % 3) * 0.6f;
                }
            }

            bool donationChanged = false;
            if (ordinaryDonations == 0 && liveElapsed >= 5f)
            {
                AcceptDonation(new Donation("Vika", 350, "Звук норм, с началом эфира!"), false);
                ordinaryDonations++;
                donationChanged = true;
            }
            if (ordinaryDonations == 1 && liveElapsed >= 12f)
            {
                AcceptDonation(new Donation("Sidequest", 850, "Привет с ночной смены."), false);
                ordinaryDonations++;
                donationChanged = true;
            }
            if (ordinaryDonations == 2 && liveElapsed >= 28f)
            {
                AcceptDonation(new Donation("Sova_MSK", 500, "Объясни, как сегодня выбираем место?"), false);
                ordinaryDonations++;
                donationChanged = true;
            }
            int extraIndex = ordinaryDonations - 3;
            if (extraIndex >= 0 && extraIndex < ExtraOrdinaryDonations.Length &&
                liveElapsed >= ExtraOrdinaryDonationTimes[extraIndex])
            {
                AcceptDonation(ExtraOrdinaryDonations[extraIndex], false);
                ordinaryDonations++;
                donationChanged = true;
            }

            if (Auction == AuctionState.Running)
            {
                auctionElapsed += seconds;
                while (bidIndex < ScheduledBids.Length && ScheduledBids[bidIndex].At <= auctionElapsed)
                {
                    Bid bid = ScheduledBids[bidIndex++];
                    if (manualAuction)
                    {
                        bids[bid.Destination] += bid.Amount;
                        if (bid.Destination != ForestIndex || bids[ForestIndex] < AnonymousAmount)
                            bidders[bid.Destination] = bid.Bidder;
                        AcceptAuctionDonation(bid.Destination, new Donation(bid.Bidder, bid.Amount, Destinations[bid.Destination]), false);
                    }
                    else if (!bid.BrowserOnly)
                    {
                        bids[bid.Destination] = bid.Amount;
                        bidders[bid.Destination] = bid.Bidder;
                    }
                }

                if (!anonymousDonationSentInAuction && auctionElapsed >= AuctionLength - AnonymousDonationLeadSeconds)
                {
                    TriggerAnonymousDonation();
                    donationChanged = true;
                }

                if (auctionElapsed >= AuctionLength)
                {
                    FinishAuction();
                }
            }

            if (previousViewers != Viewers || previousSecond != LiveSeconds || previousAuctionSecond != AuctionSecondsRemaining ||
                previousRevision != ChatRevision || previousBidIndex != bidIndex || previousAuction != Auction || donationChanged)
                Changed?.Invoke();
        }

        private bool IsAuctionFinished => Auction == AuctionState.AwaitingAcknowledgement || Auction == AuctionState.Acknowledged;

        private void AddChat(string name, string message)
        {
            if (chat.Count == 36) chat.RemoveAt(0);
            chat.Add(new ChatLine(name, message));
            ChatRevision++;
        }

        private void AcceptDonation(Donation donation, bool isStoryEvent)
        {
            // Храним до 6 последних донатов (в обычном режиме), чтобы лента не выглядела пустой
            if (donations.Count == (manualAuction ? 40 : 6)) donations.RemoveAt(0);
            donations.Add(donation);
            DonationReceived?.Invoke(donation, isStoryEvent);
        }

        private void AcceptAuctionDonation(int destination, Donation donation, bool isStoryEvent)
        {
            auctionDonations.Add((destination, donation));
            AcceptDonation(donation, isStoryEvent);
        }
    }
}
