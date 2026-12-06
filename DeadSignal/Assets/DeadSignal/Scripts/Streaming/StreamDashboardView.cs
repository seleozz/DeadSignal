using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DeadSignal.Streaming
{
    [DisallowMultipleComponent]
    public sealed class StreamDashboardView : MonoBehaviour
    {
        [SerializeField] private CanvasGroup screen;
        [SerializeField] private CanvasGroup controls;
        [SerializeField] private RawImage preview;
        [SerializeField] private TMP_Text title, status, viewers, clock, previewBadge;
        [SerializeField] private Image statusLight;
        [SerializeField] private TMP_Text chatBody, donationBody, auctionStatus;
        [SerializeField] private ScrollRect chatScroll;
        [SerializeField] private TMP_Text[] bidLabels, bidderLabels;
        [SerializeField] private Image[] bidBars;
        [SerializeField] private Button startStream, startAuction, settingsButton, closeButton;
        [SerializeField] private TMP_Text startStreamLabel, startAuctionLabel;
        [SerializeField] private CanvasGroup settingsModal, storyModal;
        [SerializeField] private TMP_InputField titleInput;
        [SerializeField] private Toggle alertsToggle;
        [SerializeField] private Button saveSettings, cancelSettings, acknowledge;
        [SerializeField] private TMP_Text storyAmount, storyMessage;
        [SerializeField] private Image storyAccent;

        private static readonly Color LiveRed = new Color32(255, 108, 125, 255);
        private static readonly Color Muted = new Color32(157, 177, 174, 255);
        private static readonly Color Mint = new Color32(116, 230, 192, 255);
        private static readonly Color Story = new Color32(247, 145, 161, 255);
        private static readonly CultureInfo AmountCulture = CultureInfo.GetCultureInfo("en-US");
        private readonly StringBuilder textBuffer = new();
        private StreamingComputer computer;
        private DonationAlertOverlay donationAlerts;
        private int chatRevision = -1;
        private int renderedDonations = -1;
        private float revealTime;
        private float storyTime;

        internal void Bind(StreamingComputer owner)
        {
            computer = owner;
            donationAlerts = new DonationAlertOverlay((RectTransform)screen.transform, donationBody.font,
                donation => $"{donation.Donor} — {DonationAlertOverlay.FormatAmount(donation.Amount)}!", owner.PlayDonationAlert);
            startStream.onClick.AddListener(() => computer.Session.StartStream());
            startAuction.onClick.AddListener(() => computer.Session.StartAuction());
            settingsButton.onClick.AddListener(OpenSettings);
            closeButton.onClick.AddListener(computer.ReturnToDesktop);
            saveSettings.onClick.AddListener(SaveSettings);
            cancelSettings.onClick.AddListener(CloseSettings);
            acknowledge.onClick.AddListener(() => computer.Session.AcknowledgeForest());
        }

        internal void Show(RenderTexture roomFeed, StreamSession session)
        {
            preview.texture = roomFeed;
            revealTime = 0;
            screen.alpha = 0;
            screen.interactable = true;
            screen.blocksRaycasts = true;
            screen.gameObject.SetActive(true);
            chatRevision = -1;
            Render(session);
        }

        internal void Hide()
        {
            ClearSelection();
            donationAlerts.Clear();
            settingsModal.gameObject.SetActive(false);
            storyModal.gameObject.SetActive(false);
            controls.interactable = true;
            screen.gameObject.SetActive(false);
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime;
            revealTime += delta;
            screen.alpha = Mathf.Clamp01(revealTime / 0.16f);
            if (storyModal.gameObject.activeSelf)
            {
                storyTime += delta;
                storyModal.alpha = Mathf.Clamp01(storyTime / 0.28f);
                storyAccent.color = Color.Lerp(Color.white, Story, Mathf.Clamp01(storyTime / 0.9f));
            }
            if (screen.gameObject.activeSelf) donationAlerts.Advance(delta);
        }

        internal void ShowDonation(StreamSession.Donation donation, bool story) => donationAlerts.Enqueue(donation, story);

        internal void Render(StreamSession session)
        {
            title.text = session.Title;
            status.text = session.IsLive ? "LIVE" : "OFFLINE";
            status.color = session.IsLive ? LiveRed : Muted;
            statusLight.color = status.color;
            previewBadge.text = session.IsLive ? "ON AIR" : "PREVIEW";
            previewBadge.color = session.IsLive ? LiveRed : Mint;
            viewers.text = session.Viewers.ToString("N0", AmountCulture);
            clock.text = $"{session.LiveSeconds / 3600:00}:{session.LiveSeconds / 60 % 60:00}:{session.LiveSeconds % 60:00}";
            startStream.interactable = !session.IsLive;
            startStreamLabel.text = session.IsLive ? "STREAMING" : "START STREAM";
            RenderAuction(session);
            RenderChat(session);
            RenderDonations(session.Donations);
            RenderStory(session);
        }

        private void RenderAuction(StreamSession session)
        {
            var state = session.Auction;
            startAuction.interactable = state == StreamSession.AuctionState.Ready;
            startAuctionLabel.text = state switch
            {
                StreamSession.AuctionState.Running => $"BIDDING  /  {session.AuctionSecondsRemaining:00}s",
                StreamSession.AuctionState.Acknowledged or StreamSession.AuctionState.AwaitingAcknowledgement => "AUCTION ENDED",
                _ => "START AUCTION"
            };
            auctionStatus.text = state switch
            {
                StreamSession.AuctionState.Locked => "Go live to open bidding.",
                StreamSession.AuctionState.Ready => "Bidding is ready to open.",
                StreamSession.AuctionState.Running => "Highest bid selects the destination.",
                StreamSession.AuctionState.AwaitingAcknowledgement => "Winner: Mysterious Abandoned Forest",
                _ => "Next objective: Prepare to leave for the forest."
            };
            auctionStatus.color = session.WinningDestination >= 0 ? Story : Muted;

            int leadingAmount = 1;
            for (int i = 0; i < bidBars.Length; i++) leadingAmount = Mathf.Max(leadingAmount, session.BidAmount(i));
            for (int i = 0; i < bidBars.Length; i++)
            {
                int amount = session.BidAmount(i);
                bool won = session.WinningDestination == i;
                bidLabels[i].text = amount > 0 ? FormatRub(amount) : "—";
                bidLabels[i].color = won ? Story : amount > 0 ? Mint : Muted;
                bidderLabels[i].text = won ? "WINNER  /  Anonymous" : session.Bidder(i) ?? "No bids";
                bidderLabels[i].color = won ? Story : Muted;
                bidBars[i].fillAmount = (float)amount / leadingAmount;
                bidBars[i].color = won ? Story : Mint;
            }
        }

        private void RenderChat(StreamSession session)
        {
            if (chatRevision == session.ChatRevision) return;
            bool follow = chatRevision < 0 || chatScroll.verticalNormalizedPosition <= 0.025f ||
                chatScroll.content.rect.height <= chatScroll.viewport.rect.height + 1f;
            chatRevision = session.ChatRevision;
            textBuffer.Clear();
            if (session.Chat.Count == 0)
                textBuffer.Append("<color=#9DB1AE>Chat connects when you go live.</color>");
            foreach (var line in session.Chat)
            {
                if (textBuffer.Length > 0) textBuffer.Append('\n');
                textBuffer.Append(line.Name == "SYSTEM" ? "<color=#9DB1AE>" : "<color=#74E6C0>");
                textBuffer.Append(line.Name).Append("</color>  ").Append(line.Message);
            }
            chatBody.text = textBuffer.ToString();
            Canvas.ForceUpdateCanvases();
            chatBody.ForceMeshUpdate();
            chatScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(chatScroll.viewport.rect.height, chatBody.preferredHeight + 20));
            Canvas.ForceUpdateCanvases();
            if (follow) chatScroll.verticalNormalizedPosition = 0;
        }

        private void RenderDonations(IReadOnlyList<StreamSession.Donation> donations)
        {
            if (renderedDonations == donations.Count) return;
            renderedDonations = donations.Count;
            textBuffer.Clear();
            if (donations.Count == 0) textBuffer.Append("<color=#9DB1AE>No donations yet.</color>");
            for (int i = donations.Count - 1; i >= 0; i--)
            {
                var donation = donations[i];
                if (textBuffer.Length > 0) textBuffer.Append('\n');
                bool story = donation.Amount == StreamSession.AnonymousAmount;
                textBuffer.Append(story ? "<color=#F791A1>" : "<color=#74E6C0>");
                textBuffer.Append(FormatRub(donation.Amount)).Append("</color>  ·  ").Append(donation.Donor);
                if (!story) textBuffer.Append("  <color=#9DB1AE>— ").Append(donation.Message).Append("</color>");
            }
            donationBody.text = textBuffer.ToString();
        }

        private void RenderStory(StreamSession session)
        {
            bool show = session.Auction == StreamSession.AuctionState.AwaitingAcknowledgement;
            if (show == storyModal.gameObject.activeSelf) return;
            ClearSelection();
            if (show)
            {
                CloseSettings();
                storyAmount.text = FormatRub(StreamSession.AnonymousAmount);
                storyMessage.text = StreamSession.AnonymousMessage;
                storyTime = 0;
                storyModal.alpha = 0;
            }
            storyModal.gameObject.SetActive(show);
            controls.interactable = !show;
        }

        private void OpenSettings()
        {
            titleInput.SetTextWithoutNotify(computer.Session.Title);
            alertsToggle.SetIsOnWithoutNotify(computer.Session.AlertsEnabled);
            controls.interactable = false;
            settingsModal.gameObject.SetActive(true);
            titleInput.ActivateInputField();
        }

        private void SaveSettings()
        {
            computer.Session.UpdateSettings(titleInput.text, alertsToggle.isOn);
            CloseSettings();
        }

        private void CloseSettings()
        {
            titleInput.DeactivateInputField();
            settingsModal.gameObject.SetActive(false);
            controls.interactable = !storyModal.gameObject.activeSelf;
            ClearSelection();
        }

        private static void ClearSelection() => EventSystem.current?.SetSelectedGameObject(null);
        private static string FormatRub(int amount) => amount.ToString("N0", AmountCulture) + " RUB";
    }
}
