using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace WrongWay
{
    public enum RaceState { Countdown, Running, Paused, Won, Lost }
    public class RaceSession : MonoBehaviour
    {
        public ArcadeCar car;
        public PrototypeUI ui;
        public Volume visionVolume;
        public TrackPath path;
        public float finishDistance = 600;
        public float timeLimit = 45;
        public RaceState State { get; private set; } = RaceState.Countdown;
        public float Remaining { get; private set; }
        public float Countdown { get; private set; } = 3;
        public string ResultReason { get; private set; }
        public float Elapsed => timeLimit - Remaining;
        public float Travelled { get; private set; }
        public float LateralDistance { get; private set; }
        public float Progress => Mathf.Clamp01(Travelled / finishDistance);
        private float offTrack;
        private void Start() { Time.timeScale = 1; Remaining = timeLimit; ApplyVision(); }
        private void Update()
        {
            if (path != null)
            {
                path.Project(car.transform.position, out float along, out float lateral);
                Travelled = along; LateralDistance = lateral;
            }
            else { Travelled = car.transform.position.z; LateralDistance = Mathf.Abs(car.transform.position.x); }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) TogglePause();
            if (State == RaceState.Countdown)
            {
                Countdown -= Time.deltaTime;
                if (Countdown <= 0) { State = RaceState.Running; car.CanDrive = true; }
            }
            if (State == RaceState.Running)
            {
                Remaining = Mathf.Max(0, Remaining - Time.deltaTime);
                offTrack = LateralDistance > 8 ? offTrack + Time.deltaTime : 0;
                if (car.transform.position.y < -3 || offTrack > 2) Finish(false, "You left the course.");
                else if (Remaining <= 0) Finish(false, "Time is up.");
                else if (Travelled >= finishDistance && LateralDistance <= 6) Finish(true, "First stage complete.");
            }
            ui.UpdateRace(this, offTrack);
        }
        public void Finish(bool won, string reason)
        {
            if (State != RaceState.Running) return;
            ResultReason = reason; State = won ? RaceState.Won : RaceState.Lost; car.CanDrive = false;
        }
        public void TogglePause()
        {
            if (State == RaceState.Running) { State = RaceState.Paused; Time.timeScale = 0; car.CanDrive = false; }
            else if (State == RaceState.Paused) { State = RaceState.Running; Time.timeScale = 1; car.CanDrive = true; }
        }
        public void Restart() { Time.timeScale = 1; SceneManager.LoadScene("StraightTrack"); }
        public void Menu() { Time.timeScale = 1; SceneManager.LoadScene("MainMenu"); }
        public void ApplyVision()
        {
            if (visionVolume != null && visionVolume.profile.TryGet<DepthOfField>(out var depth)) depth.active = PlayerPrefs.GetInt("LimitedVision", 0) == 1;
        }
        private void OnDestroy() { Time.timeScale = 1; }
    }
}
