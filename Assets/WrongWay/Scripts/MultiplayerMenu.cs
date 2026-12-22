using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Events;

namespace WrongWay
{
    public sealed partial class CoopSession
    {
        private enum Page { Home, Stages, Multiplayer, Online, Code, Local, Search, IP, Waiting }
        private PrototypeUI menu;
        private RectTransform panel;
        private readonly Button[] rows = new Button[3];
        private Button next;
        private int offset;

        private void AddMenu(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenu") return;
            menu = FindFirstObjectByType<PrototypeUI>();
            if (menu == null) return;
            var multi = menu.homePanel.transform.Find("MenuCard/HostGame").GetComponent<Button>();
            multi.interactable = true;
            multi.GetComponentInChildren<TMP_Text>().text = "MULTIPLAYER";
            multi.onClick.AddListener(() => Open(Page.Multiplayer));
            var playRect = menu.play.GetComponent<RectTransform>();
            var multiRect = multi.GetComponent<RectTransform>();
            if (playRect.anchoredPosition.y < multiRect.anchoredPosition.y)
                (playRect.anchoredPosition,multiRect.anchoredPosition) = (multiRect.anchoredPosition,playRect.anchoredPosition);
        }

        public void SelectStage() => Open(Page.Stages,Page.Home);

        private void Open(Page page, Page back = Page.Multiplayer)
        {
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
                Destroy(panel.gameObject);
            }
            discovery.Dispose();
            menu.homePanel.SetActive(page == Page.Home);
            if (page == Page.Home) return;
            panel = new GameObject("Multiplayer",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(menu.transform,false);
            panel.sizeDelta = new Vector2(600,550);
            panel.GetComponent<Image>().color = new Color(.07f,.13f,.16f);
            if (page == Page.Stages) { Farm(back); return; }
            var title = Label(panel,"",216,36);
            message = Label(panel,"",150,18);
            message.richText = false;
            message.rectTransform.sizeDelta = new Vector2(550,78);
            message.enableAutoSizing = true;
            message.fontSizeMin = 13;
            message.fontSizeMax = 19;
            message.color = new Color(1,.8f,.47f);
            switch (page)
            {
                case Page.Multiplayer:
                    title.text = "MULTIPLAYER";
                    Show("TWO PLAYERS   /   ONE CAR");
                    Action("ONLINE",46,() => Open(Page.Online));
                    Action("LOCAL NETWORK",-26,() => Open(Page.Local));
                    back = Page.Home;
                    break;
                case Page.Online:
                case Page.Local:
                    bool lan = page == Page.Local;
                    title.text = lan ? "LOCAL NETWORK" : "ONLINE";
                    Show(lan ? "SAME WI-FI OR ETHERNET" : "UNITY RELAY   /   INTERNET REQUIRED");
                    Action("HOST GAME",62,() => Open(Page.Stages,page));
                    if (lan) Action("FIND GAME",-10,() => Open(Page.Search,Page.Local));
                    Action(lan ? "JOIN BY IP" : "JOIN BY CODE",lan ? -82 : -10,
                        () => Open(lan ? Page.IP : Page.Code,page));
                    break;
                case Page.Code:
                case Page.IP:
                    bool ip = page == Page.IP;
                    title.text = ip ? "JOIN BY IP" : "JOIN BY CODE";
                    Show("NAVIGATOR   /   ENTER THE DRIVER'S " + (ip ? "IP ADDRESS" : "ROOM CODE"));
                    var input = Field(ip ? "192.168.1.10" : "ROOM CODE");
                    Action("CONNECT",-42,() =>
                    {
                        var value = input.text.Trim().ToUpperInvariant();
                        if (ip && !LanDiscovery.Valid(value)) Show("ENTER A VALID IPv4 ADDRESS");
                        else if (value.Length == 0) Show("ENTER A ROOM CODE");
                        else Begin(ip,value);
                    });
                    break;
                case Page.Search:
                    title.text = "LOCAL NETWORK";
                    offset = 0;
                    for (int i=0; i<rows.Length; i++)
                    {
                        var row = Action("",78-i*64,null);
                        row.GetComponent<RectTransform>().sizeDelta = new Vector2(526,54);
                        row.GetComponentInChildren<TMP_Text>().fontSize = 19;
                        rows[i] = row;
                    }
                    Action("REFRESH",-120,() => Open(Page.Search,Page.Local),-177,160);
                    Action("JOIN BY IP",-120,() => Open(Page.IP,Page.Local),0,170);
                    next = Action("NEXT",-120,() => { offset += rows.Length; DrawRooms(); },177,160);
                    DrawRooms();
                    if (!discovery.Search()) Show("SEARCH UNAVAILABLE   /   USE JOIN BY IP");
                    break;
                case Page.Waiting:
                    title.text = back == Page.Local ? "LOCAL NETWORK" : "ONLINE";
                    message.rectTransform.anchoredPosition = Vector2.zero;
                    message.rectTransform.sizeDelta = new Vector2(540,240);
                    Show("CONNECTING...");
                    break;
            }
            Action(page == Page.Waiting ? "BACK / LEAVE" : "BACK",-207,async () =>
            {
                if (busy || leaving) return;
                if (page == Page.Waiting) await Leave(false);
                Open(back);
            });
        }

        private void Begin(bool lan,string value)
        {
            if (busy || leaving || network.ShutdownInProgress) { Show("PLEASE TRY AGAIN IN A MOMENT"); return; }
            Open(Page.Waiting,lan ? Page.Local : Page.Online);
            if (lan) StartLocal(value);
            else _ = Connect(value);
        }

        private void DrawRooms()
        {
            var rooms = discovery.Rooms;
            if (offset >= rooms.Count) offset = 0;
            Show(rooms.Count == 0 ? "SEARCHING FOR ROOMS..." : "AVAILABLE ROOMS   /   JOIN AS NAVIGATOR");
            next.interactable = rooms.Count > rows.Length;
            for (int i=0; i<rows.Length; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(offset+i < rooms.Count);
                if (!row.gameObject.activeSelf) continue;
                string address = rooms[offset+i];
                row.GetComponentInChildren<TMP_Text>().text = address + "      1/2      JOIN";
                row.onClick.RemoveAllListeners();
                row.onClick.AddListener(() => Begin(true,address));
            }
        }

        private TMP_InputField Field(string hint)
        {
            var rect = new GameObject("Address",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
            rect.SetParent(panel,false);
            rect.sizeDelta = new Vector2(390,56);
            rect.anchoredPosition = new Vector2(0,44);
            var image = rect.GetComponent<Image>();
            image.color = new Color(.13f,.23f,.26f);
            var input = rect.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = image;
            input.textViewport = rect;
            input.textComponent = Label(rect,"",0,23);
            input.textComponent.rectTransform.sizeDelta = new Vector2(370,48);
            input.placeholder = Label(rect,hint,0,21);
            input.placeholder.color = Color.gray;
            input.characterLimit = 16;
            input.richText = false;
            input.lineType = TMP_InputField.LineType.SingleLine;
            return input;
        }

        private Button Action(string text,float y,UnityAction listener,float x=0,float width=390)
        {
            var button = Instantiate(menu.play,panel,false);
            button.name = text;
            var rect = button.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(x,y);
            rect.sizeDelta = new Vector2(width,56);
            var label = button.GetComponentInChildren<TMP_Text>();
            label.text = text;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(6,0);
            label.rectTransform.offsetMax = new Vector2(-6,0);
            label.alignment = TextAlignmentOptions.Center;
            if (width < 200) label.fontSize = 18;
            button.onClick = new Button.ButtonClickedEvent();
            if (listener != null) button.onClick.AddListener(listener);
            return button;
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
    }
}
