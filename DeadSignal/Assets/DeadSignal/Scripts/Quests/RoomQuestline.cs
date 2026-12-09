using DeadSignal.Streaming;
using UnityEngine;

namespace DeadSignal
{
    /// <summary>
    /// Задачи в комнате стримера: включить комп → ответить всем в Direct → эфир → аукцион → подтвердить место.
    /// </summary>
    public sealed class RoomQuestline : Questline
    {
        private NorthwellComputer computer;

        protected override void Define()
        {
            computer = FindAnyObjectByType<NorthwellComputer>();
            if (computer == null) return;

            Add("pc", "Включить компьютер", () => computer.Powered);

            var chats = Add("chats", "Ответить всем в Direct", () => computer.AnsweredChats >= NorthwellDesktop.RequiredChats, "pc");
            chats.Progress = () => $"{computer.AnsweredChats}/{NorthwellDesktop.RequiredChats}";
            chats.OnReveal = () => Think("Гена опять будет орать, если не отвечу...");

            Add("stream", "Запустить эфир в Broadcast Studio", () => computer.Session.IsLive, "pc");

            var auction = Add("auction", "Провести аукцион на auction.local в Orbit", () => computer.AuctionDecided, "stream");
            auction.OnComplete = () => Think("Лес. Ну конечно, лес.");

            Add("confirm", "Подтвердить место поездки", () =>
                computer.Session.Auction == StreamSession.AuctionState.Acknowledged, "auction", "chats");
        }
    }
}
