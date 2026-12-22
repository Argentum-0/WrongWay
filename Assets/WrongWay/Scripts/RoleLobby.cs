using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace WrongWay
{
    public sealed partial class CoopSession
    {
        private enum Seat : byte { None, Driver, Navigator }
        private const string Choice = "WrongWay.Seat";
        private const string Retry = "WrongWay.Retry";
        private Seat seat, partner;
        private bool ready, partnerReady, cancelling;
        private Button driverButton, navigatorButton, readyButton;
        private TMP_Text status;
        private string roomInfo;
        private bool Complementary => seat != Seat.None && partner != Seat.None && seat != partner;
        private bool CanStart => stageConfirmed && Complementary && ready && partnerReady;

        private void BuildLobby()
        {
            driverButton = Action("MOLE / DRIVER",68,() => SelectSeat(Seat.Driver),-138,260);
            navigatorButton = Action("BEAVER / NAVIGATOR",68,() => SelectSeat(Seat.Navigator),138,260);
            foreach (var button in new[] {driverButton,navigatorButton})
                button.GetComponentInChildren<TMP_Text>().fontSize = 21;
            Label(panel,"Drive the car",17,17).rectTransform.anchoredPosition = new Vector2(-138,17);
            Label(panel,"Read the map",17,17).rectTransform.anchoredPosition = new Vector2(138,17);
            status = Label(panel,"",-46,19);
            status.rectTransform.sizeDelta = new Vector2(560,70);
            status.enableAutoSizing = true;
            status.fontSizeMin = 14;
            status.fontSizeMax = 19;
            readyButton = Action("READY",-130,ToggleReady);
            RefreshLobby();
        }

        private void LobbyInfo(string info)
        {
            roomInfo = info;
            RefreshLobby();
        }

        private void LinkLobby()
        {
            stageConfirmed = true;
            SendChoice();
        }

        private void ResetLobby()
        {
            stageConfirmed = ready = partnerReady = cancelling = false;
            seat = partner = Seat.None;
            guestId = null;
            roomInfo = null;
            RefreshLobby();
        }

        private void SelectSeat(Seat selected)
        {
            if (ready || cancelling || racing || !Online) return;
            seat = selected;
            SendChoice();
        }

        private void ToggleReady()
        {
            if (racing || cancelling || !stageConfirmed || (!ready && !Complementary)) return;
            // Keep the guest seat locked until the host acknowledges cancellation.
            cancelling = ready && IsGuest;
            ready = !ready;
            SendChoice();
        }

        private void SendChoice(bool acknowledge = false)
        {
            RefreshLobby();
            if (!stageConfirmed || !Online) return;
            using var writer = new FastBufferWriter(1, Allocator.Temp);
            writer.WriteValueSafe((byte)((int)seat | (ready ? 4 : 0) | (acknowledge ? 8 : 0)));
            network.CustomMessagingManager.SendNamedMessage(Choice,
                guestId ?? NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
        }

        private void ReceiveChoice(ulong sender, FastBufferReader reader)
        {
            if (!Online || racing || !stageConfirmed || sender != (guestId ?? NetworkManager.ServerClientId)
                || reader.Length - reader.Position != 1) return;
            reader.ReadValueSafe(out byte value);
            var choice = (Seat)(value & 3);
            if ((int)choice > 2 || value > 14) return;
            bool wasReady = partnerReady;
            partner = choice;
            partnerReady = (value & 4) != 0;
            if (IsGuest && (value & 8) != 0) cancelling = false;
            if (network.IsServer && wasReady && !partnerReady) SendChoice(true);
            else RefreshLobby();
        }

        private void RefreshLobby()
        {
            if (!readyButton) return;
            Show(roomInfo == null ? "CONNECTING..." : roomInfo + (IsGuest && !stageConfirmed ? "" :
                "\n" + RallyStage.Current.Name + "   /   " + Career.Cars[Career.Vehicle].name));
            driverButton.interactable = navigatorButton.interactable = Online && !ready && !cancelling;
            driverButton.image.color = seat == Seat.Driver ? new Color(.13f,.64f,.52f) : Color.white;
            navigatorButton.image.color = seat == Seat.Navigator ? new Color(.13f,.64f,.52f) : Color.white;
            readyButton.interactable = stageConfirmed && !cancelling && (ready || Complementary);
            readyButton.GetComponentInChildren<TMP_Text>().text = cancelling ? "WAIT..." : ready ? "CANCEL READY" : "READY";
            string Role(Seat s) => s == Seat.None ? "CHOOSING" : s.ToString().ToUpperInvariant();
            status.text = "YOU   " + Role(seat) + (ready ? " (READY)" : "") +
                (stageConfirmed ? "     /     PARTNER   " + Role(partner) + (partnerReady ? " (READY)" : "") : "") +
                "\n" + (!stageConfirmed ? "Waiting for a partner" : CanStart ? "Starting..." :
                seat != Seat.None && seat == partner ? "Same role selected. One player must switch." :
                !Complementary ? "Choose one driver and one navigator" :
                ready ? "Waiting for your partner" : "Confirm your role to start");
        }

        private void ReceiveRetry(ulong sender, FastBufferReader reader)
        {
            if (!network.IsServer || !Navigator || !racing || !trackReady || sender != guestId) return;
            var race = FindFirstObjectByType<RaceSession>();
            if (race && (race.State == RaceState.Won || race.State == RaceState.Lost)) Restart();
        }
    }
}
