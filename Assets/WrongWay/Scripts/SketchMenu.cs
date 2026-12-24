using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WrongWay
{
    internal static class SketchMenu
    {
        internal static readonly Color Ink = new Color32(39, 32, 27, 255);
        internal static readonly Color Paper = new Color32(255, 242, 219, 255);
        internal static readonly Color Red = new Color32(216, 47, 24, 255);
        static TMP_FontAsset lettering;

        static void LoadLettering()
        {
            if (!lettering)
                lettering = TMP_FontAsset.CreateFontAsset(Resources.Load<Font>("Kalam/Kalam-Bold"));
        }

        internal static RectTransform BuildPause(PrototypeUI ui)
        {
            LoadLettering();
            var panel = ui.pausePanel.GetComponent<RectTransform>();
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.sizeDelta = Vector2.zero;
            panel.GetComponent<Image>().color = Paper;
            panel.Find("PauseTitle").gameObject.SetActive(false);

            var pages = new GameObject("Pause pages", typeof(RectTransform)).GetComponent<RectTransform>();
            pages.SetParent(panel, false);
            pages.sizeDelta = new Vector2(1280, 720);
            var art = new GameObject("Map break", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            art.transform.SetParent(pages, false);
            art.rectTransform.sizeDelta = pages.sizeDelta;
            art.texture = Resources.Load<Texture2D>("PauseSketch");
            art.raycastTarget = false;
            ui.homePanel = art.gameObject;
            BuildPauseSettings(ui, pages);
            ui.settings = Object.Instantiate(ui.resume, art.transform, false);
            ui.settings.name = "Settings";
            ui.settings.onClick = new Button.ButtonClickedEvent();
            Button[] buttons = { ui.resume, ui.pauseRestart, ui.settings, ui.pauseMenu };
            foreach (var button in buttons) button.transform.SetParent(art.transform, false);
            BuildButtons(art.rectTransform, buttons, new[] { "Resume", "Restart", "Settings", "Main Menu" },
                ui.resume, new Vector2(-402, 36), 78);
            return pages;
        }

        internal static RectTransform BuildResults(PrototypeUI ui)
        {
            LoadLettering();
            var panel = ui.resultPanel.GetComponent<RectTransform>();
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            panel.GetComponent<Image>().color = Paper;
            var art = new GameObject("Stage results", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            art.transform.SetParent(panel, false);
            art.rectTransform.sizeDelta = new Vector2(1280, 720);
            art.texture = Resources.Load<Texture2D>("ResultSketch");
            art.raycastTarget = false;

            const float x = -375;
            void Place(TMP_Text text, float y, float height, int size)
            {
                var rect = text.rectTransform;
                rect.SetParent(art.transform, false);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                rect.sizeDelta = new Vector2(452, height);
                rect.anchoredPosition = new Vector2(x, y);
                Letter(text, size);
                text.alignment = TextAlignmentOptions.Center;
                text.margin = Vector4.zero;
                text.raycastTarget = false;
            }
            Place(ui.resultTitle, 222, 150, 94);
            ui.resultTitle.rectTransform.localRotation = Quaternion.Euler(0, 0, 4);
            Place(ui.resultDetail, 46, 166, 33);
            ui.resultDetail.enableAutoSizing = true;
            ui.resultDetail.fontSizeMin = 22;
            ui.resultDetail.fontSizeMax = 33;

            void Stroke(float dx, float y, float length, float thickness, float angle)
            {
                var line = new GameObject("Red pencil", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                line.transform.SetParent(art.transform, false);
                line.rectTransform.sizeDelta = new Vector2(length, thickness);
                line.rectTransform.anchoredPosition = new Vector2(x + dx, y);
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
                line.color = Red;
                line.raycastTarget = false;
            }
            Stroke(0, 158, 384, 6, 4);
            Stroke(-16, 153, 318, 3, 5);

            ui.restart.transform.SetParent(art.transform, false);
            ui.menu.transform.SetParent(art.transform, false);
            if (ui.restart.interactable)
            {
                BuildButtons(art.rectTransform, new[] { ui.restart, ui.menu }, new[] { "Restart", "Main Menu" },
                    ui.restart, new Vector2(x, -110), 86, showRing: false);
            }
            else
            {
                // Only the driver can restart a shared stage.
                ui.restart.gameObject.SetActive(false);
                var hint = Object.Instantiate(ui.resultDetail, art.transform, false);
                Place(hint, -104, 68, 26);
                hint.text = "Waiting for the driver to restart";
                BuildButtons(art.rectTransform, new[] { ui.menu }, new[] { "Main Menu" },
                    ui.menu, new Vector2(x, -196), 86, showRing: false);
            }
            return art.rectTransform;
        }

        static void BuildPauseSettings(PrototypeUI ui, RectTransform pages)
        {
            ui.settingsPanel = new GameObject("SettingsPanel", typeof(RectTransform));
            var page = ui.settingsPanel.GetComponent<RectTransform>();
            page.SetParent(pages, false);
            page.sizeDelta = pages.sizeDelta;
            ui.settingsPanel.SetActive(false);

            void Title(string name, string text, int size)
            {
                var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI))
                    .GetComponent<TextMeshProUGUI>();
                label.transform.SetParent(page, false);
                label.rectTransform.sizeDelta = new Vector2(600, 90);
                label.alignment = TextAlignmentOptions.Center;
                label.raycastTarget = false;
                label.text = text;
                Letter(label, size);
            }

            Button Action(string name, float y)
            {
                var button = Object.Instantiate(ui.resume, page, false);
                button.name = name;
                button.onClick = new Button.ButtonClickedEvent();
                button.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, y);
                button.GetComponentInChildren<TMP_Text>(true).text = name;
                StyleAction(button);
                return button;
            }

            Title("Heading", "SETTINGS", 58);
            Title("VolumeTitle", "MASTER VOLUME", 24);
            ui.vision = Action("Limited Vision", -5);
            ui.fullscreen = Action("Fullscreen", -85);
            ui.settingsBack = Action("BACK", -205);
            ui.visionLabel = ui.vision.GetComponentInChildren<TMP_Text>(true);
            ui.fullscreenLabel = ui.fullscreen.GetComponentInChildren<TMP_Text>(true);

            var bar = new GameObject("Volume", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bar.transform.SetParent(page, false);
            bar.rectTransform.anchoredPosition = new Vector2(0, 80);
            bar.rectTransform.sizeDelta = new Vector2(430, 24);
            bar.color = Ink;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            fill.transform.SetParent(bar.transform, false);
            fill.rectTransform.sizeDelta = Vector2.zero;
            fill.color = Red;
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            handle.transform.SetParent(bar.transform, false);
            handle.rectTransform.sizeDelta = new Vector2(20, 14);
            ui.volume = bar.gameObject.AddComponent<Slider>();
            ui.volume.fillRect = fill.rectTransform;
            ui.volume.handleRect = handle.rectTransform;
            ui.volume.targetGraphic = handle;
        }

        internal static void Build(PrototypeUI ui)
        {
            LoadLettering();
            var scaler = ui.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var paper = new GameObject("Paper", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            paper.transform.SetParent(ui.transform, false);
            paper.transform.SetAsFirstSibling();
            paper.rectTransform.anchorMin = Vector2.zero;
            paper.rectTransform.anchorMax = Vector2.one;
            paper.rectTransform.sizeDelta = Vector2.zero;
            paper.color = Paper;
            paper.raycastTarget = false;

            var art = new GameObject("Kailajärvi", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            art.transform.SetParent(ui.homePanel.transform, false);
            art.transform.SetAsFirstSibling();
            art.rectTransform.sizeDelta = new Vector2(1280, 720);
            art.texture = Resources.Load<Texture2D>("WrongWaySketch");
            art.raycastTarget = false;
            ui.homePanel.transform.Find("StageTag").gameObject.SetActive(false);
            var card = ui.homePanel.transform.Find("MenuCard").GetComponent<RectTransform>();
            card.GetComponent<Image>().enabled = false;
            card.anchoredPosition = new Vector2(-476, -78);
            foreach (Transform child in card)
                if (!child.GetComponent<Button>()) child.gameObject.SetActive(false);

            var host = card.Find("HostGame").GetComponent<Button>();
            host.interactable = true;
            var join = Object.Instantiate(host, card, false);
            join.name = "JoinGame";
            join.onClick = new Button.ButtonClickedEvent();
            Button[] buttons = { join, host, ui.play, ui.settings, ui.quit };
            string[] names = { "Join Game", "Host Game", "Play Offline", "Settings", "Exit Game" };
            BuildButtons(card, buttons, names, ui.play, new Vector2(0, 144), 72);
            var settings = ui.settingsPanel;
            settings.GetComponent<Image>().color = Paper;
            Letter(settings.transform.Find("Heading").GetComponent<TMP_Text>(), 58);
            Letter(settings.transform.Find("VolumeTitle").GetComponent<TMP_Text>(), 24);
            StyleAction(ui.vision);
            StyleAction(ui.fullscreen);
            StyleAction(ui.settingsBack);
        }

        internal static void BuildVolumeControls(PrototypeUI ui)
        {
            var page = ui.settingsPanel.transform;
            page.Find("Heading").GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 269);
            ui.vision.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -100);
            ui.fullscreen.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -170);
            ui.settingsBack.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -260);

            var title = page.Find("VolumeTitle").GetComponent<TMP_Text>();
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = Ink;
            colors.highlightedColor = colors.selectedColor = new Color32(255, 176, 55, 255);
            colors.pressedColor = Red;
            void Row(string caption, float y, Slider slider, TMP_Text label, string key,
                float defaultValue, System.Action<float> apply)
            {
                label.text = caption;
                label.fontSize = 29;
                label.alignment = TextAlignmentOptions.Left;
                label.rectTransform.sizeDelta = new Vector2(220, 48);
                label.rectTransform.anchoredPosition = new Vector2(-265, y);
                label.raycastTarget = false;

                slider.name = caption + " Slider";
                var rect = slider.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(410, 18);
                rect.anchoredPosition = new Vector2(60, y);
                slider.GetComponent<Image>().color = Ink;
                slider.fillRect.GetComponent<Image>().color = Red;
                slider.handleRect.GetComponent<Image>().color = Color.white;
                slider.handleRect.sizeDelta = new Vector2(18, 18);
                slider.colors = colors;

                var percent = Object.Instantiate(label, page, false);
                percent.name = caption + " Value";
                percent.alignment = TextAlignmentOptions.Right;
                percent.rectTransform.sizeDelta = new Vector2(96, 48);
                percent.rectTransform.anchoredPosition = new Vector2(327, y);
                void UpdateLevel(float value)
                {
                    apply(value);
                    percent.text = Mathf.RoundToInt(value * 100) + "%";
                }
                float initial = Mathf.Clamp01(PlayerPrefs.GetFloat(key, defaultValue));
                slider.SetValueWithoutNotify(initial);
                UpdateLevel(initial);
                slider.onValueChanged.AddListener(value =>
                {
                    UpdateLevel(value);
                    PlayerPrefs.SetFloat(key, value);
                });
            }

            void Channel(string caption, float y, string key, System.Action<float> apply)
            {
                Row(caption, y, Object.Instantiate(ui.volume, page, false),
                    Object.Instantiate(title, page, false), key, 1f, apply);
            }
            Channel("Music", 129, "MusicVolume", value => SoundLevels.Music = value);
            Channel("Engine", 74, "EngineVolume", value => SoundLevels.Engine = value);
            Channel("Sound Effects", 19, "EffectsVolume", value => SoundLevels.Effects = value);
            Channel("Voice Chat", -36, "VoiceChatVolume", value => SoundLevels.VoiceChat = value);
            Row("Master Volume", 184, ui.volume, title, "MasterVolume", .65f, value => AudioListener.volume = value);
        }

        static void BuildButtons(RectTransform card, Button[] buttons, string[] names,
            Button initial, Vector2 first, float spacing, bool showRing = false)
        {
            var circle = new GameObject("Pencil", typeof(RectTransform), typeof(CanvasRenderer), typeof(SketchRing)).GetComponent<SketchRing>();
            circle.transform.SetParent(card, false);
            circle.raycastTarget = false;
            circle.color = showRing ? Red : Color.clear;
            for (int i = 0; i < buttons.Length; i++)
            {
                var button = buttons[i];
                var rect = button.GetComponent<RectTransform>();
                rect.anchoredPosition = first + Vector2.down * (i * spacing);
                rect.sizeDelta = new Vector2(300, 70);
                button.transition = Selectable.Transition.None;
                button.image.color = Color.clear;
                button.image.raycastTarget = true;
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.text = names[i];
                Letter(label, 41);
                label.alignment = TextAlignmentOptions.Center;
                label.rectTransform.sizeDelta = rect.sizeDelta;
                var events = button.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ =>
                {
                    circle.Highlight(button, label);
                    button.Select();
                });
                events.triggers.Add(enter);
                var select = new EventTrigger.Entry { eventID = EventTriggerType.Select };
                select.callback.AddListener(_ => circle.Highlight(button, label));
                events.triggers.Add(select);
                if (button == initial) circle.Highlight(button, label);
            }
        }

        internal static void Letter(TMP_Text label, int size)
        {
            label.font = lettering;
            label.fontStyle = FontStyles.Normal;
            label.color = Ink;
            label.characterSpacing = 0;
            label.enableAutoSizing = false;
            label.fontSize = size;
        }

        static void StyleAction(Button button)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            Letter(label, 25);
            button.image.color = Color.white;
            var colors = ColorBlock.defaultColorBlock;
            colors.normalColor = new Color32(246, 224, 193, 255);
            colors.selectedColor = colors.highlightedColor = new Color32(255, 193, 142, 255);
            colors.pressedColor = new Color32(241, 150, 103, 255);
            button.colors = colors;
        }
    }
}
