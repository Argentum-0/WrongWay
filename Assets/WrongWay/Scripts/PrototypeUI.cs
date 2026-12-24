using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WrongWay
{
    internal static class SoundLevels
    {
        internal static float Music = 1f;
        internal static float Engine = 1f;
        internal static volatile float Effects = 1f;
        internal static volatile float VoiceChat = 1f;
    }

    public class PrototypeUI : MonoBehaviour
    {
        public bool isMenu;
        public GameObject homePanel, settingsPanel, hudPanel, resultPanel, pausePanel;
        public TMP_Text speed, timer, distance, countdown, warning, resultTitle, resultDetail, visionLabel, fullscreenLabel;
        public Button play, settings, quit, settingsBack, vision, fullscreen, restart, menu, resume, pauseRestart, pauseMenu;
        public Slider volume;
        public Slider progress;
        private RectTransform pausePages;
        private RectTransform resultPage;
        private GameObject settingsOrigin;
        private Button returnButton;
        private void Awake()
        {
            RaceSession race = null;
            if (isMenu)
            {
                SketchMenu.Build(this);
                play.onClick.AddListener(() => SceneManager.LoadScene("StraightTrack"));
                quit.onClick.AddListener(Application.Quit);
            }
            else
            {
                race = FindFirstObjectByType<RaceSession>();
                pausePages = SketchMenu.BuildPause(this);
                restart.onClick.AddListener(race.Restart); menu.onClick.AddListener(race.Menu);
                resume.onClick.AddListener(race.TogglePause); pauseRestart.onClick.AddListener(race.Restart); pauseMenu.onClick.AddListener(race.Menu);
            }
            settings.onClick.AddListener(() => OpenSettings(homePanel, settings));
            settingsBack.onClick.AddListener(CloseSettings);
            vision.onClick.AddListener(() =>
            {
                PlayerPrefs.SetInt("LimitedVision", 1 - PlayerPrefs.GetInt("LimitedVision", 0));
                if (race) race.ApplyVision();
                SettingsLabels();
            });
            fullscreen.onClick.AddListener(() => Screen.fullScreen = !Screen.fullScreen);
            SketchMenu.BuildVolumeControls(this);
            SettingsLabels();
        }

        internal void OpenSettings(GameObject origin, Button opener)
        {
            settingsOrigin = origin;
            returnButton = opener;
            origin.SetActive(false);
            settingsPanel.SetActive(true);
            volume.Select();
        }

        internal void CloseSettings()
        {
            settingsPanel.SetActive(false);
            settingsOrigin.SetActive(true);
            returnButton.Select();
            PlayerPrefs.Save();
        }
        private void Start()
        {
            if (isMenu && homePanel.activeSelf) play.Select();
        }
        private void Update()
        {
            if (settingsPanel.activeInHierarchy) SettingsLabels();
            if (!isMenu) return;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null || !keyboard.escapeKey.wasPressedThisFrame) return;
            if (settingsPanel.activeInHierarchy) CloseSettings();
            else if (CoopSession.Current) CoopSession.Current.LeaveLobby();
        }
        private void SettingsLabels()
        {
            visionLabel.text = "LIMITED VISION: " + (PlayerPrefs.GetInt("LimitedVision", 0) == 1 ? "ON" : "OFF");
            fullscreenLabel.text = "FULLSCREEN: " + (Screen.fullScreen ? "ON" : "OFF");
        }
        public void UpdateRace(RaceSession race, float offTrack)
        {
            speed.text = Mathf.RoundToInt(race.car.SpeedKph).ToString("000") + " <size=20>KM/H</size>";
            int tenths = Mathf.FloorToInt(race.Elapsed * 10);
            string stopwatch = $"{tenths / 600:00}:{tenths / 10 % 60:00}.{tenths % 10}";
            timer.text = stopwatch;
            if (race.car.Replica || race.path == null)
                distance.SetText("{0} M TO FINISH", Mathf.Max(0, Mathf.CeilToInt(race.finishDistance - race.Travelled)));
            else
                distance.SetText(race.car.Reversing ? "R    /    {1} RPM" : "GEAR {0}    /    {1} RPM",
                    race.car.Gear+1, 100*Mathf.Round(race.car.EngineState.x/100));
            progress.value = race.Progress;
            countdown.gameObject.SetActive(race.State == RaceState.Countdown);
            countdown.text = Mathf.CeilToInt(race.Countdown).ToString();
            if (offTrack > 0) warning.text = "RETURN TO THE ROAD!";
            else if (race.Damage > 0)
                warning.SetText(race.Elapsed-race.LastImpact < 1.8f ? "IMPACT   /   DAMAGE {0}%" : "DAMAGE {0}%", race.Damage);
            else warning.text = "";
            bool ended = race.State == RaceState.Won || race.State == RaceState.Lost;
            bool showingResults = ended && !resultPanel.activeSelf;
            if (ended && !resultPage) resultPage = SketchMenu.BuildResults(this);
            resultPanel.SetActive(ended);
            bool paused = race.State == RaceState.Paused;
            if (pausePanel.activeSelf != paused)
            {
                pausePanel.SetActive(paused);
                if (paused)
                {
                    pausePanel.transform.SetAsLastSibling();
                    resume.Select();
                }
            }
            if (paused)
            {
                var area = ((RectTransform)pausePages.parent).rect;
                pausePages.localScale = Vector3.one * Mathf.Min(area.width / 1280f, area.height / 720f);
            }
            if (ended)
            {
                if (showingResults)
                {
                    resultPanel.transform.SetAsLastSibling();
                    (restart.interactable ? restart : menu).Select();
                }
                var area = ((RectTransform)resultPage.parent).rect;
                resultPage.localScale = Vector3.one * Mathf.Min(area.width / 1280f, area.height / 720f);
                resultTitle.text = race.State == RaceState.Won ? "Finish!" : "Try Again";
                resultDetail.text = race.ResultReason + "\nTime   " + stopwatch +
                    (race.Damage > 0 ? $"\nDamage   {race.Damage}%" : "");
            }
        }
    }
}
