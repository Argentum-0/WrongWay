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
using UnityEngine.UI;
using TMPro;

namespace WrongWay
{
    public sealed class CoopSession : MonoBehaviour
    {
        public static CoopSession Current { get; private set; }
        public bool Online => session != null && network.IsListening;
        public bool Navigator => Online && !network.IsServer;
        public bool WaitingForTrack => Online && network.IsServer && !trackReady;
        private NetworkManager network;
        private ISession session;
        private bool busy, racing, leaving, trackReady, guestReady;
        private float nextSnapshot;
        private string status;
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
                ProtocolVersion = 1
            };
            network.OnClientDisconnectCallback += OnDisconnected;
            SceneManager.sceneLoaded += AddMenu;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= AddMenu;
            Current = null;
        }

        private async Task Connect(string code)
        {
            if (busy || Online) return;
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
                network.CustomMessagingManager.RegisterNamedMessageHandler(Snapshot, Receive);
                if (network.IsServer)
                {
                    network.SceneManager.OnLoadEventCompleted += TrackLoaded;
                    network.CustomMessagingManager.RegisterNamedMessageHandler(Ready, (sender, reader) =>
                    {
                        if (sender != NetworkManager.ServerClientId && network.ConnectedClients.ContainsKey(sender))
                            guestReady = true;
                    });
                }
                else
                {
                    using var writer = new FastBufferWriter(1, Allocator.Temp);
                    writer.WriteValueSafe((byte)1);
                    network.CustomMessagingManager.SendNamedMessage(Ready, NetworkManager.ServerClientId, writer);
                }
                Show(network.IsServer ? "DRIVER  /  CODE: " + session.Code : "NAVIGATOR  /  WAITING FOR DRIVER");
            }
            catch (Exception error)
            {
                await Leave(false);
                Show("CONNECTION FAILED\n" + error.Message);
            }
            finally { busy = false; }
        }

        private void Update()
        {
            if (!Online || !network.IsServer) return;
            if (!racing && guestReady && network.ConnectedClients.Count == 2)
            {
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
            writer.WriteValueSafe(race.Remaining);
            writer.WriteValueSafe(race.Countdown);
            writer.WriteValueSafe((byte)race.State);
            writer.WriteValueSafe(new FixedString128Bytes(race.ResultReason ?? ""));
            foreach (ulong client in network.ConnectedClientsIds)
                if (client != NetworkManager.ServerClientId)
                    network.CustomMessagingManager.SendNamedMessage(Snapshot, client, writer, NetworkDelivery.UnreliableSequenced);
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
            reader.ReadValueSafe(out float remaining);
            reader.ReadValueSafe(out float countdown);
            reader.ReadValueSafe(out byte state);
            reader.ReadValueSafe(out FixedString128Bytes reason);
            race.ReceiveOnline(position, rotation, steering, speed, remaining, countdown, (RaceState)state, reason.ToString());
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
            if (network.IsServer && client != NetworkManager.ServerClientId) guestReady = false;
            if (session != null && !leaving && (racing || Navigator || client == network.LocalClientId))
                Exit();
        }

        private async Task Leave(bool returnToMenu)
        {
            if (leaving) return;
            leaving = true;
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
                    status = "SESSION CLOSED";
                    Time.timeScale = 1;
                    SceneManager.LoadScene("MainMenu");
                }
            }
        }

        private void Show(string text)
        {
            status = text;
            if (message != null) message.text = text;
        }

        private void AddMenu(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenu") return;
            var ui = FindFirstObjectByType<PrototypeUI>();
            if (ui == null) return;
            var host = ui.homePanel.transform.Find("MenuCard/HostGame").GetComponent<Button>();
            host.interactable = true;
            host.GetComponentInChildren<TMP_Text>().text = "ONLINE CO-OP";
            var panel = new GameObject("Online panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(ui.transform,false);
            var rect = panel.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(580,490);
            panel.GetComponent<Image>().color = new Color(.07f,.13f,.16f);
            Label(rect,"ONLINE CO-OP",183,38);
            message = Label(rect,status ?? "CREATE A ROOM OR ENTER A FRIEND'S CODE",100,20);
            message.rectTransform.sizeDelta = new Vector2(530,110);
            var inputObject = new GameObject("Join code",typeof(RectTransform),typeof(Image),typeof(TMP_InputField));
            inputObject.transform.SetParent(rect,false);
            var inputRect = inputObject.GetComponent<RectTransform>();
            inputRect.sizeDelta = new Vector2(330,48);
            inputRect.anchoredPosition = new Vector2(0,-45);
            inputObject.GetComponent<Image>().color = new Color(.13f,.23f,.26f);
            var input = inputObject.GetComponent<TMP_InputField>();
            input.textViewport = inputRect;
            input.textComponent = Label(inputRect,"",0,24);
            input.textComponent.rectTransform.sizeDelta = new Vector2(320,44);
            input.placeholder = Label(inputRect,"ROOM CODE",0,20);
            input.placeholder.rectTransform.sizeDelta = new Vector2(320,44);
            input.characterLimit = 16;
            AddButton(ui.play,rect,"HOST AS DRIVER",19,() => _ = Connect(null));
            AddButton(ui.play,rect,"JOIN AS NAVIGATOR",-110,() =>
            {
                var code = input.text.Trim().ToUpperInvariant();
                if (code.Length == 0) Show("ENTER A ROOM CODE");
                else _ = Connect(code);
            });
            AddButton(ui.play,rect,"BACK / LEAVE",-180,async () =>
            {
                if (busy) return;
                await Leave(false);
                panel.SetActive(false);
                ui.homePanel.SetActive(true);
            });
            host.onClick.AddListener(() => { ui.homePanel.SetActive(false); panel.SetActive(true); });
            panel.SetActive(false);
        }

        private static TextMeshProUGUI Label(RectTransform parent,string text,float y,int size)
        {
            var obj = new GameObject("Label",typeof(RectTransform),typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent,false);
            var label = obj.GetComponent<TextMeshProUGUI>();
            label.rectTransform.sizeDelta = new Vector2(530,50);
            label.rectTransform.anchoredPosition = new Vector2(0,y);
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = size;
            label.text = text;
            label.raycastTarget = false;
            return label;
        }

        private static void AddButton(Button template,RectTransform parent,string text,float y,UnityEngine.Events.UnityAction action)
        {
            var button = Instantiate(template,parent,false);
            button.gameObject.SetActive(true);
            button.GetComponent<RectTransform>().anchoredPosition = new Vector2(0,y);
            button.GetComponentInChildren<TMP_Text>().text = text;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(action);
        }
    }
}
