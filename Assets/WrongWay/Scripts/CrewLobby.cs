using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WrongWay
{
    public sealed partial class CoopSession
    {
        TextMeshProUGUI lobbyTitle;
        RawImage mole, beaver;
        TMP_Text emptySeat;
        Button launch, lobbyBack, lobbySettings;
        bool driverSeat;
        float lobbyOpened;

        bool CanLaunch => driverSeat && !busy && !leaving && !racing && Online &&
            network.IsServer && !network.ShutdownInProgress && guestReady && network.ConnectedClients.Count == 2;

        void BuildLobby(Page back)
        {
            driverSeat = back == Page.Host;
            lobbyOpened = Time.unscaledTime;
            panel.name = "Crew lobby";
            panel.sizeDelta = new Vector2(1280, 720);
            panel.GetComponent<Image>().color = SketchMenu.Paper;
            var paper = Picture("Paper", Resources.Load<Texture2D>("WrongWaySketch"), 0, 0, 1280, 720);
            paper.uvRect = new Rect(.015f, .23f, .22f, .38f);
            paper.color = new Color(1, 1, 1, .52f);

            lobbyTitle = Label(panel, "Connecting...", 280, 54);
            lobbyTitle.rectTransform.sizeDelta = new Vector2(760, 92);
            message = Label(panel, "", 209, 26);
            message.richText = false;
            message.enableAutoSizing = true;
            message.fontSizeMin = 14;
            message.fontSizeMax = 26;
            message.rectTransform.sizeDelta = new Vector2(920, 68);
            message.color = SketchMenu.Red;

            var sheet = Resources.Load<Texture2D>("LobbyCrew");
            mole = Picture("Mole", sheet, -265, -13, 280, 420);
            beaver = Picture("Beaver", sheet, 265, -13, 280, 420);
            emptySeat = Label(panel, "+", 0, 150);
            emptySeat.rectTransform.sizeDelta = new Vector2(190, 200);
            emptySeat.rectTransform.anchoredPosition = new Vector2(265, -10);
            emptySeat.color = new Color32(148, 135, 117, 255);
            Role(-265, "Driver", driverSeat);
            Role(265, "Navigator", !driverSeat);

            lobbySettings = IconButton("Settings", 562, 281, true);
            lobbySettings.onClick.AddListener(() => menu.OpenSettings(panel.gameObject, lobbySettings));
            lobbyBack = IconButton("Leave room", -502, 281, false);
            lobbyBack.GetComponent<RectTransform>().sizeDelta = new Vector2(208, 88);
            lobbyBack.targetGraphic.rectTransform.anchoredPosition = new Vector2(-60, 0);
            var leaveLabel = lobbyBack.GetComponentInChildren<TMP_Text>();
            leaveLabel.text = "Leave";
            SketchMenu.Letter(leaveLabel, 34);
            leaveLabel.rectTransform.offsetMin = new Vector2(60, 0);
            lobbyBack.onClick.AddListener(LeaveLobby);
            launch = Action("Go!", -278, StartFromLobby, 516, 194);
            launch.GetComponent<RectTransform>().sizeDelta = new Vector2(194, 110);
            var word = launch.GetComponentInChildren<TMP_Text>();
            SketchMenu.Letter(word, 78);
            word.transform.localRotation = Quaternion.Euler(0, 0, 6);
            StyleLobbyButton(launch, word);
            launch.interactable = false;
            beaver.gameObject.SetActive(false);
            emptySeat.gameObject.SetActive(true);
            lobbySettings.Select();
        }

        RawImage Picture(string name, Texture texture, float x, float y, float width, float height)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(panel, false);
            image.rectTransform.sizeDelta = new Vector2(width, height);
            image.rectTransform.anchoredPosition = new Vector2(x, y);
            image.texture = texture;
            image.raycastTarget = false;
            return image;
        }

        void Role(float x, string role, bool mine)
        {
            var label = Label(panel, mine ? role + "  (you)" : role, -219, 32);
            label.rectTransform.anchoredPosition = new Vector2(x, -219);
            if (mine) label.color = SketchMenu.Red;
        }

        Button IconButton(string name, float x, float y, bool gear)
        {
            var button = Action("", y, null, x, 88);
            button.name = name;
            button.GetComponent<RectTransform>().sizeDelta = new Vector2(88, 88);
            var icon = new GameObject(name, typeof(RectTransform), typeof(LobbyIcon)).GetComponent<LobbyIcon>();
            icon.transform.SetParent(button.transform, false);
            icon.rectTransform.sizeDelta = new Vector2(50, 50);
            icon.gear = gear;
            StyleLobbyButton(button, icon);
            return button;
        }

        static void StyleLobbyButton(Button button, Graphic graphic)
        {
            button.image.color = Color.clear;
            button.image.raycastTarget = true;
            graphic.color = Color.white;
            graphic.raycastTarget = false;
            button.targetGraphic = graphic;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = SketchMenu.Ink;
            colors.selectedColor = colors.highlightedColor = SketchMenu.Red;
            colors.pressedColor = new Color32(140, 27, 11, 255);
            colors.disabledColor = new Color32(162, 149, 129, 255);
            button.colors = colors;
        }

        internal void LeaveLobby()
        {
            if (!lobbyTitle || !panel || !panel.gameObject.activeInHierarchy || racing) return;
            // Unity Services may still be creating the room. Connect cleans up a late result.
            if (busy) cancelConnection = true;
            else if (!leaving) _ = Leave(false);
            lobbyTitle = null;
            message = null;
            Open(Page.Home);
        }

        void UpdateLobby()
        {
            bool connected = Online && !leaving && (driverSeat ? network.IsServer : network.IsConnectedClient);
            bool paired = connected && (!driverSeat || (guestReady && network.ConnectedClients.Count == 2));
            string heading;
            if (racing) heading = "Starting...";
            else if (leaving) heading = "Leaving...";
            else if (!connected) heading = busy || joinDeadline > 0 ? "Connecting..." : "Connection failed";
            else if (!paired) heading = "Waiting for a navigator...";
            else heading = driverSeat ? "Ready to race!" : "Waiting for the driver...";
            if (lobbyTitle.text != heading) lobbyTitle.text = heading;
            beaver.gameObject.SetActive(paired);
            emptySeat.gameObject.SetActive(!paired);
            float time = Time.unscaledTime - lobbyOpened;
            Pose(mole, time % 5.2f, true);
            if (paired) Pose(beaver, (time + 1.4f) % 4.7f, false);
            else emptySeat.transform.localScale = Vector3.one * (1 + .055f * Mathf.Sin(time * 3));
            lobbyBack.interactable = !racing;
            lobbySettings.interactable = !leaving && !racing;
            launch.interactable = CanLaunch;
        }

        static void Pose(RawImage actor, float time, bool driver)
        {
            // Each row has three drawings. Align the boots across the uneven gutters.
            int frame = time < 1.9f || time > 4f ? 0 : time < 2.45f || time > 3.55f ? 1 : 2;
            float left = frame == 0 ? 0 : frame == 1 ? 394 : 808;
            float bottom = driver ? 627 : 7;
            actor.uvRect = new Rect(left / 1254f, bottom / 1254f, 388f / 1254f, 582f / 1254f);
        }

        void StartFromLobby()
        {
            if (!CanLaunch) return;
            var status = network.SceneManager.LoadScene("StraightTrack", LoadSceneMode.Single);
            if (status != SceneEventProgressStatus.Started)
            {
                Show("COULD NOT START  /  TRY AGAIN");
                return;
            }
            racing = true;
            discovery.Dispose();
            UpdateLobby();
        }
    }
}
