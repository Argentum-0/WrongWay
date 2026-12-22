using System;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

namespace WrongWay
{
    public sealed partial class CoopSession : MonoBehaviour
    {
        public static CoopSession Current { get; private set; }
        public bool Online => (local || session != null) && network.IsListening;
        public bool Navigator => Online && seat == Seat.Navigator;
        public bool IsGuest => Online && !network.IsServer;
        public bool WaitingForTrack => Online && network.IsServer && !trackReady;
        private NetworkManager network;
        private ISession session;
        private bool busy, racing, leaving, trackReady, stageConfirmed;
        private float nextSnapshot;
        private float nextLook;
        private RaceSession activeRace;
        private const string Voice = "WrongWay.Radio";
        private uint voiceSequence;
        private const string Look = "WrongWay.CrewLook";
        private readonly LanDiscovery discovery = new();
        private bool local, localHost;
        private float joinDeadline;
        private ulong? guestId;
        private TextMeshProUGUI message;
        private const string Snapshot = "WrongWay.RaceSnapshot";
        private static byte StageSelection => (byte)(RallyStage.Index + 16 * Career.Vehicle);
        private const string Stage = "WrongWay.Stage";
        private const string Ready = "WrongWay.GuestReady";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var root = new GameObject("WrongWay online session");
            DontDestroyOnLoad(root);
            Current = root.AddComponent<CoopSession>();
            Current.AddMenu(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        }

        private void Awake()
        {
            var transport = gameObject.AddComponent<UnityTransport>();
            network = gameObject.AddComponent<NetworkManager>();
            network.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = true,
                ProtocolVersion = 14
            };
            network.OnClientConnectedCallback += Connected;
            network.OnClientDisconnectCallback += OnDisconnected;
            SceneManager.sceneLoaded += AddMenu;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= AddMenu;
            discovery.Dispose();
            Current = null;
        }

        private async Task Connect(string code)
        {
            if (busy || Online || network.ShutdownInProgress) return;
            network.NetworkConfig.ConnectionApproval = false;
            network.ConnectionApprovalCallback = null;
            busy = true;
            Show("CONNECTING...");
            try
            {
                await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                session = code == null
                    ? await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions
                        { MaxPlayers = 2, IsPrivate = true }.WithRelayNetwork())
                    : await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                session.RemovedFromSession += Exit;
                RegisterMessages();
                LobbyInfo("CODE   " + session.Code);
            }
            catch (Exception error)
            {
                await Leave(false);
                Show("CONNECTION FAILED\n" + error.Message);
            }
            finally { busy = false; }
        }

        private void RegisterMessages()
        {
            network.CustomMessagingManager.RegisterNamedMessageHandler(Voice, ReceiveRadio);
            network.CustomMessagingManager.RegisterNamedMessageHandler(Snapshot, Receive);
            network.CustomMessagingManager.RegisterNamedMessageHandler(Look, ReceiveLook);
            nextLook = 0;
            network.CustomMessagingManager.RegisterNamedMessageHandler(Choice, ReceiveChoice);
            network.CustomMessagingManager.RegisterNamedMessageHandler(Retry, ReceiveRetry);
            if (network.IsServer)
            {
                network.SceneManager.OnLoadEventCompleted += TrackLoaded;
                network.CustomMessagingManager.RegisterNamedMessageHandler(Ready, (sender, reader) =>
                {
                    if (sender == NetworkManager.ServerClientId || !network.ConnectedClients.ContainsKey(sender)) return;
                    reader.ReadValueSafe(out byte selected);
                    if (selected == StageSelection)
                    {
                        guestId = sender;
                        LinkLobby();
                    }
                    else
                    {
                        using var reply = new FastBufferWriter(1, Allocator.Temp);
                        reply.WriteValueSafe(StageSelection);
                        network.CustomMessagingManager.SendNamedMessage(Stage,sender,reply);
                    }
                });
            }
            else
            {
                // Confirm the route before scene loading so TrackPath.Awake builds the same road.
                network.CustomMessagingManager.RegisterNamedMessageHandler(Stage, (sender,reader) =>
                {
                    if (sender != NetworkManager.ServerClientId) return;
                    reader.ReadValueSafe(out byte selected);
                    if (selected % 16 >= RallyStage.All.Length || selected / 16 >= Career.Cars.Length) return;
                    RallyStage.Select(selected % 16);
                    Career.Vehicle = selected / 16;
                    using var ack = new FastBufferWriter(1, Allocator.Temp);
                    ack.WriteValueSafe(selected);
                    network.CustomMessagingManager.SendNamedMessage(Ready,sender,ack);
                    LinkLobby();
                });
                using var writer = new FastBufferWriter(1, Allocator.Temp);
                writer.WriteValueSafe(byte.MaxValue);
                network.CustomMessagingManager.SendNamedMessage(Ready, NetworkManager.ServerClientId, writer);
            }
        }

        private void StartLocal(string address)
        {
            if (busy || Online || network.ShutdownInProgress) return;
            discovery.Dispose();
            local = true;
            localHost = address == null;
            var transport = GetComponent<UnityTransport>();
            transport.UseEncryption = false;
            transport.UseWebSockets = false;
            transport.SetConnectionData(address ?? "127.0.0.1", LanDiscovery.GamePort, "0.0.0.0");
            network.NetworkConfig.ConnectionApproval = true;
            network.ConnectionApprovalCallback = localHost ? Approve : null;
            try
            {
                if (localHost)
                {
                    if (!network.StartHost()) { LocalFailure("COULD NOT HOST ON UDP 7777"); return; }
                    RegisterMessages();
                    discovery.Advertise();
                    LobbyInfo("IP   " +
                         (discovery.Addresses.Length == 0 ? "NO PRIVATE NETWORK FOUND" : discovery.Addresses));
                }
                else
                {
                    joinDeadline = Time.realtimeSinceStartup + 10;
                    if (!network.StartClient()) LocalFailure("COULD NOT CONNECT");
                }
            }
            catch (Exception error) { LocalFailure(error.Message); }
        }

        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            bool self = request.ClientNetworkId == NetworkManager.ServerClientId;
            response.Approved = self || (!racing && !guestId.HasValue);
            response.CreatePlayerObject = false;
            if (!response.Approved) response.Reason = "ROOM FULL";
            else if (!self) guestId = request.ClientNetworkId;
        }

        private void Connected(ulong client)
        {
            if (!local || localHost || client != network.LocalClientId) return;
            joinDeadline = 0;
            RegisterMessages();
            LobbyInfo("LOCAL NETWORK");
        }

        private void LocalFailure(string reason)
        {
            _ = Leave(false);
            Show(reason);
        }

        private void Update()
        {
            if (discovery.Tick()) DrawRooms();
            if (joinDeadline > 0 && Time.realtimeSinceStartup >= joinDeadline)
                LocalFailure("NO RESPONSE. CHECK IP AND WI-FI.");
            if (!Online || !network.IsServer) return;
            if (!racing && CanStart && network.ConnectedClients.Count == 2)
            {
                discovery.Dispose();
                racing = network.SceneManager.LoadScene("StraightTrack", LoadSceneMode.Single) == SceneEventProgressStatus.Started;
                return;
            }
            if (!racing || network.ConnectedClients.Count < 2 || Time.unscaledTime < nextSnapshot) return;
            var race = FindFirstObjectByType<RaceSession>();
            if (race == null) return;
            nextSnapshot = Time.unscaledTime + .05f;
            using var writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteValueSafe(race.car.transform.position);
            writer.WriteValueSafe(race.car.transform.rotation);
            writer.WriteValueSafe(race.car.Steering);
            writer.WriteValueSafe(race.car.SpeedKph);
            writer.WriteValueSafe(race.car.Throttle);
            writer.WriteValueSafe(race.car.Slip);
            writer.WriteValueSafe(race.Elapsed);
            writer.WriteValueSafe(race.Countdown);
            writer.WriteValueSafe((byte)race.State);
            writer.WriteValueSafe(race.DropId);
            writer.WriteValueSafe((byte)race.Damage);
            writer.WriteValueSafe(race.LastImpact);
            writer.WriteValueSafe(race.Recoil);
            writer.WriteValueSafe(race.MapDown);
            writer.WriteValueSafe(race.Wiping);
            writer.WriteValueSafe(new FixedString128Bytes(race.ResultReason ?? ""));
            writer.WriteValueSafe(race.OffTrackSeconds);
            writer.WriteValueSafe(race.Lights);
            writer.WriteValueSafe(race.BumpId);
            foreach (ulong client in network.ConnectedClientsIds)
                if (client != NetworkManager.ServerClientId)
                    network.CustomMessagingManager.SendNamedMessage(Snapshot, client, writer, NetworkDelivery.UnreliableSequenced);
        }

        internal void SendRadio(byte[] packet)
        {
            if (leaving || !Online || network.ShutdownInProgress) return;
            using var writer = new FastBufferWriter(RadioCodec.Header+RadioCodec.Samples,Allocator.Temp);
            writer.WriteValueSafe(++voiceSequence);
            if (packet!=null) writer.WriteBytesSafe(packet);
            // Voice has its own sequence numbers. Lost frames must not delay gameplay.
            if (network.IsServer)
            {
                foreach (ulong peer in network.ConnectedClientsIds)
                    if (peer!=NetworkManager.ServerClientId)
                        network.CustomMessagingManager.SendNamedMessage(Voice,peer,writer,NetworkDelivery.Unreliable);
            }
            else network.CustomMessagingManager.SendNamedMessage(Voice,NetworkManager.ServerClientId,writer,NetworkDelivery.Unreliable);
        }

        private void ReceiveRadio(ulong sender, FastBufferReader reader)
        {
            if (!Online || leaving || sender==network.LocalClientId) return;
            if (network.IsServer ? !network.ConnectedClients.ContainsKey(sender) : sender!=NetworkManager.ServerClientId) return;
            if (!activeRace) activeRace=FindFirstObjectByType<RaceSession>();
            if (activeRace && activeRace.Radio) activeRace.Radio.Receive(reader);
        }

        public void SendLook(Vector2 angles, RaceSession race)
        {
            if (!Online || Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + .05f;
            using var writer = new FastBufferWriter(16, Allocator.Temp);
            writer.WriteValueSafe(angles);
            if (Navigator)
            {
                writer.WriteValueSafe(race.Raised);
                writer.WriteValueSafe(race.PickupId);
            }
            else if (IsGuest) writer.WriteValueSafe(race.DriverButtons);
            if (network.IsServer)
            {
                foreach (var client in network.ConnectedClientsIds)
                    if (client != NetworkManager.ServerClientId)
                        network.CustomMessagingManager.SendNamedMessage(Look, client, writer, NetworkDelivery.UnreliableSequenced);
            }
            else
                network.CustomMessagingManager.SendNamedMessage(Look, NetworkManager.ServerClientId, writer, NetworkDelivery.UnreliableSequenced);
        }

        private void ReceiveLook(ulong sender, FastBufferReader reader)
        {
            if (!Online || sender == network.LocalClientId || reader.Length - reader.Position != (Navigator ? (network.IsServer ? 9 : 8) : 13)) return;
            if (network.IsServer ? !network.ConnectedClients.ContainsKey(sender) : sender != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out Vector2 angles);
            if (!float.IsFinite(angles.x) || !float.IsFinite(angles.y)) return;
            if (activeRace == null) activeRace = FindFirstObjectByType<RaceSession>();
            if (activeRace == null) return;
            activeRace.ReceiveLook(angles);
            if (network.IsServer && Navigator)
            {
                reader.ReadValueSafe(out byte buttons);
                activeRace.DriverInput(buttons);
            }
            else if (!Navigator)
            {
                reader.ReadValueSafe(out bool raised);
                reader.ReadValueSafe(out int pickup);
                activeRace.NavigatorInput(raised, pickup);
            }
        }

        private void Receive(ulong sender, FastBufferReader reader)
        {
            if (!IsGuest || sender != NetworkManager.ServerClientId) return;
            var race = FindFirstObjectByType<RaceSession>();
            if (race == null) return;
            reader.ReadValueSafe(out Vector3 position);
            reader.ReadValueSafe(out Quaternion rotation);
            reader.ReadValueSafe(out float steering);
            reader.ReadValueSafe(out float speed);
            reader.ReadValueSafe(out float throttle);
            reader.ReadValueSafe(out float slip);
            race.car.ReceiveAudio(throttle, slip);
            reader.ReadValueSafe(out float elapsed);
            reader.ReadValueSafe(out float countdown);
            reader.ReadValueSafe(out byte state);
            reader.ReadValueSafe(out int dropId);
            reader.ReadValueSafe(out byte damage);
            reader.ReadValueSafe(out float hitTime);
            reader.ReadValueSafe(out Vector3 recoil);
            reader.ReadValueSafe(out bool down);
            reader.ReadValueSafe(out bool wiping);
            race.ReadStage(dropId, down, wiping, damage, hitTime, recoil);
            reader.ReadValueSafe(out FixedString128Bytes reason);
            reader.ReadValueSafe(out float offTrack);
            reader.ReadValueSafe(out bool lights);
            reader.ReadValueSafe(out int bump);
            race.ReadBump(bump);
            if (Navigator) race.ReadLights(lights);
            race.ReceiveOnline(position, rotation, steering, speed, elapsed, countdown, (RaceState)state, reason.ToString(), offTrack);
        }

        public void Restart()
        {
            if (IsGuest && !Navigator)
            {
                using var request = new FastBufferWriter(1, Allocator.Temp);
                request.WriteValueSafe(true);
                network.CustomMessagingManager.SendNamedMessage(Retry, NetworkManager.ServerClientId, request);
            }
            else if (Online && network.IsServer)
            {
                if (network.SceneManager.LoadScene("StraightTrack", LoadSceneMode.Single) == SceneEventProgressStatus.Started)
                    trackReady = false;
            }
        }

        private void TrackLoaded(string sceneName, LoadSceneMode mode,
            System.Collections.Generic.List<ulong> completed, System.Collections.Generic.List<ulong> timedOut)
        {
            if (sceneName != "StraightTrack") return;
            if (completed.Count == 2) trackReady = true;
            else Exit();
        }

        public async void Exit() => await Leave(true);

        private void OnDisconnected(ulong client)
        {
            if (local && !leaving)
            {
                if (localHost && client != guestId) return;
                if (localHost || racing || joinDeadline == 0) Exit();
                else LocalFailure(string.IsNullOrEmpty(network.DisconnectReason) ? "CONNECTION FAILED" : network.DisconnectReason);
                return;
            }
            if (network.IsServer && client == guestId) ResetLobby();
            if (session != null && !leaving && (racing || !network.IsServer || client == network.LocalClientId))
                Exit();
        }

        private async Task Leave(bool returnToMenu)
        {
            if (leaving) return;
            leaving = true;
            if (activeRace && activeRace.Radio) activeRace.Radio.Shutdown();
            discovery.Dispose();
            local = false;
            joinDeadline = 0;
            guestId = null;
            var old = session;
            session = null;
            racing = false;
            trackReady = false;
            ResetLobby();
            try
            {
                if (old != null)
                {
                    old.RemovedFromSession -= Exit;
                    await old.LeaveAsync();
                }
            }
            catch (Exception error) { Debug.LogWarning(error.Message); }
            finally
            {
                if (network.IsListening) network.Shutdown();
                leaving = false;
                if (returnToMenu)
                {
                    Time.timeScale = 1;
                    SceneManager.LoadScene("MainMenu");
                }
            }
        }

        private void Show(string text)
        {
            if (message != null) message.text = text;
        }

    }
}
