using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DeadSignal.Streaming
{
    [DisallowMultipleComponent]
    public sealed class StreamingComputer : MonoBehaviour
    {
        private enum Screen { Closed, Locked, Unlocking, Desktop, Dashboard }

        private const float UnlockDuration = 0.42f;

        [SerializeField] private StreamDashboardView dashboard;
        [SerializeField] private Camera previewCamera;
        [SerializeField] private AudioSource audioOutput;
        [SerializeField] private AudioClip donationChime;
        [SerializeField] private AudioClip anonymousAlert;
        [SerializeField] private string deskThoughtText = "Мой любимый комп...";
        [SerializeField] private string[] auctionFinishedThoughts =
        {
            "Спасибо всем за стрим...",
            "Тогда я офаю.",
            "Увидимся уже в заброшенном лесу."
        };
        [SerializeField, Min(0.5f)] private float thoughtLineDuration = 2.8f;

        private readonly StreamSession session = new();
        private FirstPersonController operatorPlayer;
        private RenderTexture roomFeed;
        private bool hasShownAnonymousAlert;
        private bool hasShownDeskThought;
        private bool hasShownAuctionFinishedThoughts;
        private ComputerDesktopView desktop;
        private Screen screen;
        private int openedFrame;
        private float unlockElapsed;

        public StreamSession Session => session;
        public bool IsOpen => screen != Screen.Closed;
        public event Action ForestAccepted;

        private void Awake()
        {
            dashboard.Bind(this);
            session.Changed += Refresh;
            session.DonationReceived += OnDonation;
            session.ForestAccepted += NotifyForestAccepted;
        }

        private void Update()
        {
            float delta = Time.unscaledDeltaTime;
            session.Advance(delta);
            CheckAuctionFinishedThoughts();

            if (screen != Screen.Unlocking) return;

            unlockElapsed += delta;
            if (unlockElapsed >= UnlockDuration)
            {
                screen = Screen.Desktop;
                desktop.ShowDesktop();
            }
            else
            {
                desktop.SetUnlockProgress(unlockElapsed / UnlockDuration);
            }
        }

        private void LateUpdate()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return;

            var keyboard = Keyboard.current;
            if (keyboard?.escapeKey.wasPressedThisFrame == true)
            {
                if (screen == Screen.Dashboard)
                    ReturnToDesktop();
                else
                    Close();
            }
            else if (screen == Screen.Locked && (keyboard?.anyKey.wasPressedThisFrame == true ||
                Gamepad.current?.buttonSouth.wasPressedThisFrame == true))
            {
                Unlock();
            }
        }

        public void Open(FirstPersonController player)
        {
            if (IsOpen || player == null) return;
            operatorPlayer = player;
            operatorPlayer.SetComputerInputMode(true);
            if (!hasShownDeskThought && !string.IsNullOrWhiteSpace(deskThoughtText))
            {
                hasShownDeskThought = true;
                operatorPlayer.ShowThought(deskThoughtText, thoughtLineDuration);
            }
            openedFrame = Time.frameCount;
            screen = Screen.Locked;
            desktop ??= new ComputerDesktopView(transform, Unlock, OpenDashboard);
            desktop.ShowLockScreen();
        }

        private void CheckAuctionFinishedThoughts()
        {
            if (hasShownAuctionFinishedThoughts) return;
            bool finished = session.Auction == StreamSession.AuctionState.AwaitingAcknowledgement ||
                session.Auction == StreamSession.AuctionState.Acknowledged;
            if (!finished) return;

            hasShownAuctionFinishedThoughts = true;
            if (operatorPlayer != null && auctionFinishedThoughts != null && auctionFinishedThoughts.Length > 0)
            {
                operatorPlayer.ShowThoughtSequence(auctionFinishedThoughts, thoughtLineDuration);
            }
        }

        private void Unlock()
        {
            if (screen != Screen.Locked || Time.frameCount == openedFrame) return;
            screen = Screen.Unlocking;
            unlockElapsed = 0f;
            desktop.BeginUnlock();
        }

        private void OpenDashboard()
        {
            if (screen != Screen.Desktop) return;
            screen = Screen.Dashboard;
            desktop.Hide();
            if (roomFeed == null)
            {
                roomFeed = new RenderTexture(640, 360, 24) { name = "DeadSignal Room Feed" };
                previewCamera.targetTexture = roomFeed;
            }
            previewCamera.enabled = true;
            dashboard.Show(roomFeed, session);
            if (!hasShownAnonymousAlert && session.Auction == StreamSession.AuctionState.AwaitingAcknowledgement)
            {
                dashboard.ShowDonation(new StreamSession.Donation("Anonymous", StreamSession.AnonymousAmount,
                    StreamSession.AnonymousMessage), true);
            }
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (screen == Screen.Dashboard)
                HideDashboard();
            desktop.Hide();
            screen = Screen.Closed;
            if (operatorPlayer != null)
                operatorPlayer.SetComputerInputMode(false);
            operatorPlayer = null;
        }

        internal void ReturnToDesktop()
        {
            if (screen != Screen.Dashboard) return;
            HideDashboard();
            screen = Screen.Desktop;
            desktop.ShowDesktop();
        }

        private void HideDashboard()
        {
            dashboard.Hide();
            previewCamera.enabled = false;
        }

        private void Refresh()
        {
            if (screen == Screen.Dashboard) dashboard.Render(session);
        }

        private void OnDonation(StreamSession.Donation donation, bool isStoryEvent)
        {
            if (screen == Screen.Dashboard)
                dashboard.ShowDonation(donation, isStoryEvent);
        }

        internal void PlayDonationAlert(bool story)
        {
            if (!story)
            {
                var clip = GameplayAudio.Donation(false, donationChime);
                if (session.AlertsEnabled && clip != null) audioOutput.PlayOneShot(clip, 0.31f);
                return;
            }

            if (hasShownAnonymousAlert) return;
            hasShownAnonymousAlert = true;
            var storyClip = GameplayAudio.Donation(true, anonymousAlert);
            if (session.AlertsEnabled && storyClip != null) audioOutput.PlayOneShot(storyClip, 0.42f);
        }

        private void NotifyForestAccepted() => ForestAccepted?.Invoke();

        private void OnDisable() => Close();

        private void OnDestroy()
        {
            desktop?.Dispose();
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
