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
                play.onClick.AddListener(() =>
                {
                    Career.Vehicle = Career.Selected;
                    SceneManager.LoadScene("StraightTrack");
                });
                settings.onClick.AddListener(() => { homePanel.SetActive(false); settingsPanel.SetActive(true); });
                settingsBack.onClick.AddListener(() => { settingsPanel.SetActive(false); homePanel.SetActive(true); PlayerPrefs.Save(); });
                quit.onClick.AddListener(Application.Quit);
                vision.onClick.AddListener(() => { PlayerPrefs.SetInt("LimitedVision", RaceSession.LimitedVision ? 0 : 1); SettingsLabels(); });
                fullscreen.onClick.AddListener(() => { Screen.fullScreen = !Screen.fullScreen; });
                volume.SetValueWithoutNotify(AudioListener.volume);
                volume.onValueChanged.AddListener(v => { AudioListener.volume = v; PlayerPrefs.SetFloat("MasterVolume", v); });
                SettingsLabels();
            }
            else
            {
                var race = FindFirstObjectByType<RaceSession>();
                // Keep both readouts inside the driver camera at the default look angle.
                var dash = timer.transform.parent.parent.GetComponent<RectTransform>();
                dash.anchoredPosition = new Vector2(.185f,1.12f);
                timer.fontSize = 34;
                resultDetail.fontSize = 26;
                resultDetail.rectTransform.sizeDelta = new Vector2(820,132);
                restart.onClick.AddListener(race.Restart); menu.onClick.AddListener(race.Menu);
                resume.onClick.AddListener(race.TogglePause); pauseRestart.onClick.AddListener(race.Restart); pauseMenu.onClick.AddListener(race.Menu);
            }
        }
        private void Update() { if (isMenu && settingsPanel.activeSelf) SettingsLabels(); }
        private void SettingsLabels()
        {
            visionLabel.text = "LIMITED VISION: " + (RaceSession.LimitedVision ? "ON" : "OFF");
            fullscreenLabel.text = "FULLSCREEN: " + (Screen.fullScreen ? "ON" : "OFF");
        }
        public void UpdateRace(RaceSession race)
        {
            speed.text = Mathf.RoundToInt(race.car.SpeedKph).ToString("000") + " <size=20>KM/H</size>";
            int tenths = Mathf.FloorToInt(race.DeliveryTime * 10);
            string stopwatch = $"{tenths / 600:00}:{tenths / 10 % 60:00}.{tenths % 10}";
            int seconds = Mathf.CeilToInt(race.Remaining);
            timer.text = $"{seconds/60:00}:{seconds%60:00}";
            timer.color = seconds <= 15 ? new Color(1,.32f,.16f) : new Color(1,.73f,.24f);
            distance.text = Mathf.Max(0, Mathf.CeilToInt(race.finishDistance - race.Travelled)) + " M TO FINISH";
            progress.value = race.Progress;
            countdown.gameObject.SetActive(race.State == RaceState.Countdown);
            countdown.text = Mathf.CeilToInt(race.Countdown).ToString();
            if (race.State == RaceState.Running && race.OffTrackSeconds > 0)
            {
                int remaining = Mathf.Max(1, Mathf.CeilToInt((RaceSession.OffTrackLimit - race.OffTrackSeconds) * 10));
                warning.SetText("RETURN TO ROAD  {0}.{1}s", remaining / 10, remaining % 10);
            }
            else if (race.State == RaceState.Running && race.Elapsed - race.LastImpact < 1.8f)
                warning.SetText("IMPACT  -{0}s    DAMAGE  {1}%", RaceSession.ImpactPenalty, race.Damage);
            else warning.text = "";
            bool ended = race.State == RaceState.Won || race.State == RaceState.Lost;
            resultPanel.SetActive(ended); pausePanel.SetActive(race.State == RaceState.Paused);
            if (ended)
            {
                bool delivered = race.State == RaceState.Won;
                resultTitle.text = delivered ? "DELIVERED!" : "TRY AGAIN";
                resultDetail.text = (delivered ? $"{Career.Crop}   /   +{Career.Payment(race.DeliveryTime)}   /   BALANCE  {Career.Money}" : race.ResultReason) + "\n" + "TIME  " + stopwatch +
                    (race.PenaltySeconds > 0 ? $"  (incl. +{race.PenaltySeconds}s)" : "") +
                    (race.Damage > 0 ? $"   /   DAMAGE {race.Damage}%" : "") + "\n" + race.UnlockNotice;
            }
        }
    }
}
