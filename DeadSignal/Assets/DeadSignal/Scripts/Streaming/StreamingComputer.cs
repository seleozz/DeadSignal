using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSignal.Streaming
{
    [DisallowMultipleComponent]
    public sealed class StreamingComputer : MonoBehaviour
    {
        [SerializeField] private StreamDashboardView dashboard;
        [SerializeField] private Camera previewCamera;
        [SerializeField] private AudioSource audioOutput;
        [SerializeField] private AudioClip donationChime;
        [SerializeField] private AudioClip anonymousAlert;

        private readonly StreamSession session = new();
        private FirstPersonController operatorPlayer;
        private RenderTexture roomFeed;
        private bool hasPlayedAnonymousAlert;

        public StreamSession Session => session;
        public bool IsOpen => operatorPlayer != null;
        public event Action ForestAccepted;

        private void Awake()
        {
            dashboard.Bind(this);
            session.Changed += Refresh;
            session.DonationReceived += OnDonation;
            session.ForestAccepted += NotifyForestAccepted;
        }

        private void Update() => session.Advance(Time.unscaledDeltaTime);

        private void LateUpdate()
        {
            if (IsOpen && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                Close();
        }

        public void Open(FirstPersonController player)
        {
            if (IsOpen || player == null) return;
            operatorPlayer = player;
            operatorPlayer.SetGameplayInputBlocked(true);
            if (roomFeed == null)
            {
                roomFeed = new RenderTexture(640, 360, 24) { name = "DeadSignal Room Feed" };
                previewCamera.targetTexture = roomFeed;
            }
            previewCamera.enabled = true;
            dashboard.Show(roomFeed, session);
            if (session.Auction == StreamSession.AuctionState.AwaitingAcknowledgement)
                PlayAnonymousAlertOnce();
        }

        public void Close()
        {
            if (!IsOpen) return;
            dashboard.Hide();
            previewCamera.enabled = false;
            operatorPlayer.SetGameplayInputBlocked(false);
            operatorPlayer = null;
        }

        private void Refresh()
        {
            if (IsOpen) dashboard.Render(session);
        }

        private void OnDonation(StreamSession.Donation donation, bool isStoryEvent)
        {
            if (!IsOpen) return;
            if (isStoryEvent)
                PlayAnonymousAlertOnce();
            else if (session.AlertsEnabled && donationChime != null)
                audioOutput.PlayOneShot(donationChime, 0.60f);
        }

        private void PlayAnonymousAlertOnce()
        {
            if (hasPlayedAnonymousAlert) return;
            hasPlayedAnonymousAlert = true;
            if (session.AlertsEnabled && anonymousAlert != null)
                audioOutput.PlayOneShot(anonymousAlert, 0.82f);
        }

        private void NotifyForestAccepted() => ForestAccepted?.Invoke();

        private void OnDisable() => Close();

        private void OnDestroy()
        {
            session.Changed -= Refresh;
            session.DonationReceived -= OnDonation;
            session.ForestAccepted -= NotifyForestAccepted;
            if (roomFeed != null)
            {
                roomFeed.Release();
                Destroy(roomFeed);
            }
        }
    }
}
