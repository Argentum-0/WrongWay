using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace WrongWay
{
    public class PrototypeUI : MonoBehaviour
    {
        public bool isMenu;
        public GameObject homePanel, settingsPanel, hudPanel, resultPanel, pausePanel;
        public TMP_Text speed, timer, distance, countdown, warning, resultTitle, resultDetail, visionLabel, fullscreenLabel;
        public Button play, settings, quit, settingsBack, vision, fullscreen, restart, menu, resume, pauseRestart, pauseMenu;
        public Slider volume;
        public Slider progress;
        private void Awake()
        {
            AudioListener.volume = PlayerPrefs.GetFloat("MasterVolume", 0.65f);
            if (isMenu)
            {
                foreach(var label in GetComponentsInChildren<TMP_Text>(true))
                {
                    if(label.text.Contains("SWITCHBACKS")) label.text="01   /   KAILAJÄRVI\n7.51 KM   /   GRAVEL";
                    if(label.text.Contains("ONE STRAIGHT")) label.text="FINLAND   /   JÄMSÄ";
                }
                play.onClick.AddListener(() => SceneManager.LoadScene("StraightTrack"));
                settings.onClick.AddListener(() => { homePanel.SetActive(false); settingsPanel.SetActive(true); });
                settingsBack.onClick.AddListener(() => { settingsPanel.SetActive(false); homePanel.SetActive(true); PlayerPrefs.Save(); });
                quit.onClick.AddListener(Application.Quit);
                vision.onClick.AddListener(() => { PlayerPrefs.SetInt("LimitedVision", 1 - PlayerPrefs.GetInt("LimitedVision", 0)); SettingsLabels(); });
                fullscreen.onClick.AddListener(() => { Screen.fullScreen = !Screen.fullScreen; });
                volume.SetValueWithoutNotify(AudioListener.volume);
                volume.onValueChanged.AddListener(v => { AudioListener.volume = v; PlayerPrefs.SetFloat("MasterVolume", v); });
                SettingsLabels();
            }
            else
            {
                var race = FindFirstObjectByType<RaceSession>();
                restart.onClick.AddListener(race.Restart); menu.onClick.AddListener(race.Menu);
                resume.onClick.AddListener(race.TogglePause); pauseRestart.onClick.AddListener(race.Restart); pauseMenu.onClick.AddListener(race.Menu);
            }
        }
        private void Update() { if (isMenu && settingsPanel.activeSelf) SettingsLabels(); }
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
            resultPanel.SetActive(ended); pausePanel.SetActive(race.State == RaceState.Paused);
            if (ended)
            {
                resultTitle.text = race.State == RaceState.Won ? "FINISH!" : "TRY AGAIN";
                resultDetail.text = race.ResultReason + "\n" + "TIME  " + stopwatch +
                    (race.Damage > 0 ? $"   /   DAMAGE {race.Damage}%" : "");
            }
        }
    }
}
