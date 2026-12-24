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
        public bool Navigator => Online && !network.IsServer;
        public bool WaitingForTrack => Online && network.IsServer && !trackReady;
        private NetworkManager network;
        private ISession session;
        private bool busy, racing, leaving, trackReady, guestReady;
        private bool cancelConnection;
        private float nextSnapshot;
        private float nextLook;
        private RaceSession activeRace;
        private const string Voice = "WrongWay.Radio";
        private const string UsbAudio = "WrongWay.UsbAudio";
        private uint musicSequence;
        internal NavigatorMusic MusicReceiver { get; set; }
        internal CarStereo Stereo { get; set; }
        private uint voiceSequence;
        private const string Look = "WrongWay.CrewLook";
        private readonly LanDiscovery discovery = new();
        private bool local, localHost;
        private float joinDeadline;
        private ulong? navigatorId;
        private TextMeshProUGUI message;
        private const string Snapshot = "WrongWay.RaceSnapshot";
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
                ProtocolVersion = 16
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
            cancelConnection = false;
            busy = true;
            Show("CONNECTING...");
            try
            {
                await UnityServices.InitializeAsync();
                if (cancelConnection) return;
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                if (cancelConnection) return;
                session = code == null
                    ? await MultiplayerService.Instance.CreateSessionAsync(new SessionOptions
                        { MaxPlayers = 2, IsPrivate = true }.WithRelayNetwork())
                    : await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
                if (cancelConnection)
                {
                    await Leave(false);
                    return;
                }
                session.RemovedFromSession += Exit;
                RegisterMessages();
                Show("ROOM CODE   " + session.Code);
            }
            catch (Exception error)
            {
                await Leave(false);
                if (!cancelConnection) Show("CONNECTION FAILED\n" + error.Message);
            }
            finally { busy = false; }
        }

        private void RegisterMessages()
        {
            network.CustomMessagingManager.RegisterNamedMessageHandler(Voice, ReceiveRadio);
            network.CustomMessagingManager.RegisterNamedMessageHandler(UsbAudio, ReceiveMusic);
            network.CustomMessagingManager.RegisterNamedMessageHandler(Snapshot, Receive);
            network.CustomMessagingManager.RegisterNamedMessageHandler(Look, ReceiveLook);
            nextLook = 0;
            if (network.IsServer)
            {
                network.SceneManager.OnLoadEventCompleted += TrackLoaded;
                network.CustomMessagingManager.RegisterNamedMessageHandler(Ready, (sender, reader) =>
                {
                    if (sender == NetworkManager.ServerClientId || !network.ConnectedClients.ContainsKey(sender)) return;
                    guestReady = true;
                    if (localHost) discovery.Dispose();
                });
            }
            else
            {
                using var writer = new FastBufferWriter(1, Allocator.Temp);
                writer.WriteValueSafe((byte)1);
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
                    Show("IP   " +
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
            response.Approved = self || (!racing && !navigatorId.HasValue);
            response.CreatePlayerObject = false;
            if (!response.Approved) response.Reason = "ROOM FULL";
            else if (!self) navigatorId = request.ClientNetworkId;
        }

        private void Connected(ulong client)
        {
            if (!local || localHost || client != network.LocalClientId) return;
            joinDeadline = 0;
            RegisterMessages();
            Show("LOCAL NETWORK");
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
            if (lobbyTitle) UpdateLobby();
            if (!Online || !network.IsServer) return;
            if (!racing || network.ConnectedClients.Count < 2 || Time.unscaledTime < nextSnapshot) return;
            var race = FindFirstObjectByType<RaceSession>();
            if (race == null) return;
            nextSnapshot = Time.unscaledTime + .05f;
            using var writer = new FastBufferWriter(256, Allocator.Temp);
            writer.WriteValueSafe(race.car.transform.position);
            writer.WriteValueSafe(race.car.transform.rotation);
            writer.WriteValueSafe(race.car.Steering);
            writer.WriteValueSafe(race.car.SpeedKph);
            writer.WriteValueSafe(race.car.EngineState);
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
            writer.WriteValueSafe(race.BumpId);
            writer.WriteValueSafe((byte)Mathf.RoundToInt(race.car.BrakeSoundLevel * 255));
            writer.WriteValueSafe(Stereo ? Stereo.StationIndex : (byte)0);
            writer.WriteValueSafe(Stereo ? Stereo.PlaybackFrame : 0);
            writer.WriteValueSafe((byte)Mathf.RoundToInt(race.RainIntensity * 255));
            writer.WriteValueSafe(race.WiperEpoch);
            foreach (ulong client in network.ConnectedClientsIds)
                if (client != NetworkManager.ServerClientId)
                    network.CustomMessagingManager.SendNamedMessage(Snapshot, client, writer, NetworkDelivery.UnreliableSequenced);
        }

        internal void SendMusic(byte[] packet)
        {
            if (leaving || !Online || !network.IsServer || !trackReady || network.ShutdownInProgress) return;
            using var writer = new FastBufferWriter(sizeof(uint) + NavigatorMusic.PacketBytes, Allocator.Temp);
            writer.WriteValueSafe(++musicSequence);
            if (packet != null) writer.WriteBytesSafe(packet);
            foreach (ulong client in network.ConnectedClientsIds)
                if (client != NetworkManager.ServerClientId)
                    network.CustomMessagingManager.SendNamedMessage(UsbAudio, client, writer,
                        packet == null ? NetworkDelivery.ReliableSequenced : NetworkDelivery.Unreliable);
        }

        private void ReceiveMusic(ulong sender, FastBufferReader reader)
        {
            if (leaving || !Navigator || sender != NetworkManager.ServerClientId || !MusicReceiver) return;
            MusicReceiver.Receive(reader);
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
            if (!Online || sender == network.LocalClientId || reader.Length - reader.Position != (network.IsServer ? 13 : 8)) return;
            if (network.IsServer ? !network.ConnectedClients.ContainsKey(sender) : sender != NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out Vector2 angles);
            if (!float.IsFinite(angles.x) || !float.IsFinite(angles.y)) return;
            if (activeRace == null) activeRace = FindFirstObjectByType<RaceSession>();
            if (activeRace == null) return;
            activeRace.ReceiveLook(angles);
            if (network.IsServer)
            {
                reader.ReadValueSafe(out bool raised);
                reader.ReadValueSafe(out int pickup);
                activeRace.NavigatorInput(raised, pickup);
            }
        }

        private void Receive(ulong sender, FastBufferReader reader)
        {
            if (!Navigator || sender != NetworkManager.ServerClientId) return;
            var race = FindFirstObjectByType<RaceSession>();
            if (race == null) return;
            reader.ReadValueSafe(out Vector3 position);
            reader.ReadValueSafe(out Quaternion rotation);
            reader.ReadValueSafe(out float steering);
            reader.ReadValueSafe(out float speed);
            reader.ReadValueSafe(out Vector3 engineState);
            race.car.EngineState = engineState;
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
            reader.ReadValueSafe(out int bump);
            // Older hosts end the snapshot at the bump counter.
            byte brakeLevel = 0;
            if (reader.Position < reader.Length) reader.ReadValueSafe(out brakeLevel);
            race.car.BrakeSoundLevel = brakeLevel / 255f;
            // Older drivers send no stereo state and keep independent station controls.
            if (reader.Length - reader.Position >= sizeof(byte) + sizeof(int))
            {
                reader.ReadValueSafe(out byte station);
                reader.ReadValueSafe(out int frame);
                if (Stereo) Stereo.FollowDriver(station, frame);
            }
            if (reader.Length - reader.Position >= sizeof(byte) + sizeof(float))
            {
                reader.ReadValueSafe(out byte rain);
                reader.ReadValueSafe(out float epoch);
                if (float.IsFinite(epoch)) race.ReadWeather(rain, epoch);
            }
            race.ReadBump(bump);
            race.ReceiveOnline(position, rotation, steering, speed, elapsed, countdown, (RaceState)state, reason.ToString(), offTrack);
        }

        public void Restart()
        {
            if (Online && network.IsServer)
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
                if (localHost && client != navigatorId) return;
                if (localHost && !racing && network.IsListening)
                {
                    navigatorId = null;
                    guestReady = false;
                    discovery.Advertise();
                    return;
                }
                if (localHost || racing || joinDeadline == 0) Exit();
                else LocalFailure(string.IsNullOrEmpty(network.DisconnectReason) ? "CONNECTION FAILED" : network.DisconnectReason);
                return;
            }
            if (network.IsServer && client != NetworkManager.ServerClientId) guestReady = false;
            if (session != null && !leaving && (racing || Navigator || client == network.LocalClientId))
                Exit();
        }

        private async Task Leave(bool returnToMenu)
        {
            if (leaving) return;
            leaving = true;
            if (menu && menu.settingsPanel.activeInHierarchy) PlayerPrefs.Save();
            if (activeRace && activeRace.Radio) activeRace.Radio.Shutdown();
            discovery.Dispose();
            local = false;
            joinDeadline = 0;
            navigatorId = null;
            var old = session;
            session = null;
            racing = false;
            trackReady = false;
            guestReady = false;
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
