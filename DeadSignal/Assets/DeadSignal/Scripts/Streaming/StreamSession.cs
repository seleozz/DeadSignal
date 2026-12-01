using System;
using System.Collections.Generic;

namespace DeadSignal.Streaming
{
    public sealed class StreamSession
    {
        public const string DefaultTitle = "Late Shift / You Pick the Location";
        public const int AnonymousAmount = 300_000;
        public const string AnonymousMessage = "Go to the forest. And whatever happens, do not turn off the stream.";
        public const int ForestIndex = 3;
        public const float AuctionLength = 21f;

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
            public Bid(float at, int destination, string bidder, int amount)
            { At = at; Destination = destination; Bidder = bidder; Amount = amount; }
        }

        public static IReadOnlyList<string> Destinations { get; } = Array.AsReadOnly(new[]
        {
            "Abandoned Hospital", "Old Mine", "Abandoned Factory", "Mysterious Abandoned Forest"
        });

        private static readonly ChatLine[] Audience =
        {
            new("Max228", "Finally, you're live!"),
            new("Lera", "Where are we going today?"),
            new("GhostHunter", "Show us something interesting!"),
            new("Alex", "Start the auction!"),
            new("Vika", "Audio is clear on my end."),
            new("Sidequest", "Got here just in time."),
            new("lumen", "Someone clip this when we pick a spot."),
            new("STATIC_91", "That room cam is a vibe."),
            new("moth", "Checking in from the night shift."),
            new("Lera", "Give me a second, getting headphones."),
            new("Alex", "Who's staying until the end?"),
            new("GhostHunter", "Let's see how this goes.")
        };

        private static readonly Bid[] ScheduledBids =
        {
            new(1.0f, 0, "GhostHunter", 1_500), new(3.0f, 2, "Vika", 2_500),
            new(5.2f, 1, "Sidequest", 3_800), new(7.5f, 0, "Max228", 7_500),
            new(9.4f, 3, "moth", 4_000), new(11.9f, 2, "lumen", 9_000),
            new(14.1f, 1, "Lera", 8_000), new(16.7f, 2, "GhostHunter", 14_500),
            new(18.9f, 0, "Max228", 16_000)
        };

        private readonly List<ChatLine> chat = new();
        private readonly List<Donation> donations = new();
        private readonly int[] bids = new int[Destinations.Count];
        private readonly string[] bidders = new string[Destinations.Count];
        private float liveElapsed;
        private float auctionElapsed;
        private float nextChatAt = 0.8f;
        private int chatIndex;
        private int bidIndex;
        private int ordinaryDonations;

        public event Action Changed;
        public event Action<Donation, bool> DonationReceived;
        public event Action ForestAccepted;

        public bool IsLive { get; private set; }
        public bool AlertsEnabled { get; private set; } = true;
        public string Title { get; private set; } = DefaultTitle;
        public AuctionState Auction { get; private set; }
        public int LiveSeconds => (int)liveElapsed;
        public int Viewers => !IsLive ? 0 : 38 + LiveSeconds * 5 + LiveSeconds / 3 * 7;
        public int AuctionSecondsRemaining => Math.Max(0, (int)Math.Ceiling(AuctionLength - auctionElapsed));
        public int WinningDestination { get; private set; } = -1;
        public int ChatRevision { get; private set; }
        public IReadOnlyList<ChatLine> Chat => chat;
        public IReadOnlyList<Donation> Donations => donations;

        public int BidAmount(int index) => bids[index];
        public string Bidder(int index) => bidders[index];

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
            Auction = AuctionState.Ready;
            AddChat("SYSTEM", "Chat is connected.");
            Changed?.Invoke();
            return true;
        }

        public bool StartAuction()
        {
            if (Auction != AuctionState.Ready) return false;
            Auction = AuctionState.Running;
            AddChat("SYSTEM", "Bidding is open. Pick a destination.");
            Changed?.Invoke();
            return true;
        }

        public bool AcknowledgeForest()
        {
            if (Auction != AuctionState.AwaitingAcknowledgement) return false;
            Auction = AuctionState.Acknowledged;
            AddChat("SYSTEM", "Destination locked: Mysterious Abandoned Forest.");
            Changed?.Invoke();
            ForestAccepted?.Invoke();
            return true;
        }

        public void Advance(float seconds)
        {
            if (!IsLive || seconds <= 0f) return;
            int previousSecond = LiveSeconds;
            int previousAuctionSecond = AuctionSecondsRemaining;
            int previousRevision = ChatRevision;
            int previousBidIndex = bidIndex;
            AuctionState previousAuction = Auction;
            liveElapsed += seconds;

            while (nextChatAt <= liveElapsed)
            {
                ChatLine line = Audience[chatIndex % Audience.Length];
                AddChat(line.Name, line.Message);
                chatIndex++;
                nextChatAt += !IsAuctionFinished && chatIndex <= 4 ? 1.65f : 2.8f + chatIndex % 3 * 0.8f;
            }

            bool donationChanged = false;
            if (ordinaryDonations == 0 && liveElapsed >= 6f)
            {
                AcceptDonation(new Donation("Vika", 350, "For coffee on the road."), false);
                ordinaryDonations++;
                donationChanged = true;
            }
            if (ordinaryDonations == 1 && liveElapsed >= 14f)
            {
                AcceptDonation(new Donation("Sidequest", 850, "Night shift checking in."), false);
                ordinaryDonations++;
                donationChanged = true;
            }

            if (Auction == AuctionState.Running)
            {
                auctionElapsed += seconds;
                while (bidIndex < ScheduledBids.Length && ScheduledBids[bidIndex].At <= auctionElapsed)
                {
                    Bid bid = ScheduledBids[bidIndex++];
                    bids[bid.Destination] = bid.Amount;
                    bidders[bid.Destination] = bid.Bidder;
                }

                if (auctionElapsed >= AuctionLength)
                {
                    bids[ForestIndex] = AnonymousAmount;
                    bidders[ForestIndex] = "Anonymous";
                    WinningDestination = ForestIndex;
                    Auction = AuctionState.AwaitingAcknowledgement;
                    AcceptDonation(new Donation("Anonymous", AnonymousAmount, AnonymousMessage), true);
                    AddChat("Max228", "Did anyone else see that amount?");
                    AddChat("Lera", "Wait. Who sent that?");
                }
            }

            if (previousSecond != LiveSeconds || previousAuctionSecond != AuctionSecondsRemaining ||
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
            if (donations.Count == 3) donations.RemoveAt(0);
            donations.Add(donation);
            DonationReceived?.Invoke(donation, isStoryEvent);
        }
    }
}
