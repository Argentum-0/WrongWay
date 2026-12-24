using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Events;

namespace WrongWay
{
    public sealed partial class CoopSession
    {
        private enum Page { Home, Host, Join, Code, Search, IP, Waiting }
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
            var card = menu.homePanel.transform.Find("MenuCard");
            card.Find("JoinGame").GetComponent<Button>().onClick.AddListener(() => Open(Page.Join));
            card.Find("HostGame").GetComponent<Button>().onClick.AddListener(() => Open(Page.Host));
        }

        private void Open(Page page, Page back = Page.Home)
        {
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
                Destroy(panel.gameObject);
            }
            discovery.Dispose();
            menu.homePanel.SetActive(page == Page.Home);
            if (page == Page.Home) { menu.play.Select(); return; }
            panel = new GameObject("Multiplayer",typeof(RectTransform),typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(menu.transform,false);
            if (page == Page.Waiting)
            {
                BuildLobby(back);
                return;
            }
            panel.sizeDelta = new Vector2(600,550);
            panel.GetComponent<Image>().color = SketchMenu.Paper;
            var title = Label(panel,"",216,36);
            message = Label(panel,"",150,18);
            message.richText = false;
            message.rectTransform.sizeDelta = new Vector2(550,78);
            message.enableAutoSizing = true;
            message.fontSizeMin = 13;
            message.fontSizeMax = 19;
            message.color = SketchMenu.Red;
            switch (page)
            {
                case Page.Host:
                    title.text = "Host Game";
                    Show("DRIVER   /   CREATE A ROOM");
                    Action("ONLINE",46,() => Begin(false,null));
                    Action("LOCAL NETWORK",-26,() => Begin(true,null));
                    break;
                case Page.Join:
                    title.text = "Join Game";
                    Show("NAVIGATOR   /   JOIN A ROOM");
                    Action("JOIN BY CODE",62,() => Open(Page.Code,Page.Join));
                    Action("FIND LOCAL GAME",-10,() => Open(Page.Search,Page.Join));
                    Action("JOIN BY IP",-82,() => Open(Page.IP,Page.Join));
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
                    Action("REFRESH",-120,() => Open(Page.Search,Page.Join),-177,160);
                    Action("JOIN BY IP",-120,() => Open(Page.IP,Page.Search),0,170);
                    next = Action("NEXT",-120,() => { offset += rows.Length; DrawRooms(); },177,160);
                    DrawRooms();
                    if (!discovery.Search()) Show("SEARCH UNAVAILABLE   /   USE JOIN BY IP");
                    break;
            }
            Action("BACK",-207,() =>
            {
                if (back == Page.Search) Open(Page.Search, Page.Join);
                else Open(back);
            });
            panel.GetComponentInChildren<Selectable>()?.Select();
        }

        private void Begin(bool lan,string value)
        {
            if (busy || leaving || network.ShutdownInProgress) { Show("PLEASE TRY AGAIN IN A MOMENT"); return; }
            Open(Page.Waiting,value == null ? Page.Host : Page.Join);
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
            image.color = Color.white;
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
            var button = Instantiate(menu.settingsBack,panel,false);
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
            SketchMenu.Letter(label, size);
            label.text = text;
            label.raycastTarget = false;
            return label;
        }
    }
}
