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
        public float finishDistance = 7510;
        public RaceState State { get; private set; } = RaceState.Countdown;
        public float Elapsed { get; private set; }
        public float Countdown { get; private set; } = 3;
        public string ResultReason { get; private set; }
        public float Travelled { get; private set; }
        public float LateralDistance { get; private set; }
        public float Progress => Mathf.Clamp01(Travelled / finishDistance);
        private float offTrack;
        public int DropId { get; private set; }
        public bool MapDown { get; private set; }
        public bool Raised { get; private set; }
        public int PickupId { get; private set; }
        public bool Wiping { get; private set; }

        public void Impact()
        {
            if (car.Replica || State != RaceState.Running || MapDown) return;
            DropId++;
            MapDown = true;
            Raised = false;
        }

        public void NavigatorInput(bool raised, int pickup)
        {
            if (pickup == DropId) MapDown = false;
            Raised = raised && !MapDown;
        }

        public void ReadStage(int id, bool down, bool wiping)
        {
            DropId = id;
            MapDown = down;
            Wiping = wiping;
        }

        private CrewVisuals crew;
        private CockpitLook look;
        public void ReceiveLook(Vector2 angles) => crew?.SetPartnerLook(angles);
        private Vector3 remotePosition;
        private Quaternion remoteRotation;
        private bool received;
        private void Start()
        {
            Time.timeScale = 1;
            if (path != null)
            {
                finishDistance = path.length;
                var stageLabel = ui.hudPanel.transform.Find("Stage");
                if (stageLabel != null) stageLabel.GetComponent<TMPro.TMP_Text>().text = "01  /  KAILAJÄRVI";
            }
            car.Replica = CoopSession.Current != null && CoopSession.Current.Navigator;
            if (car.Replica)
            {
                car.Body.isKinematic = true;
                ui.restart.interactable = false;
            }
            if (ui.hudPanel.transform.Find("Controls") is Transform controls)
            {
                bool online = CoopSession.Current != null && CoopSession.Current.Online;
                var role = car.Replica ? "NAVIGATOR   /   RMB MAP   E RECOVER   C CENTER" : "WASD DRIVE   SPACE BRAKE   LSHIFT HANDBRAKE   F WIPERS   RMB CENTER";
                controls.GetComponent<TMPro.TMP_Text>().text =
                    role + "     MOUSE LOOK     ESC   " + (online ? "LEAVE" : "PAUSE");
            }
            if (path != null)
            {
                if (!car.Replica) DriverMap.Create(this);
                car.Impact += Impact;
                crew = new CrewVisuals(this,car.Replica);
                look = new CockpitLook(Camera.main.transform,car.Replica);
            }
            ApplyVision();
        }

        public void ReceiveOnline(Vector3 position, Quaternion rotation, float steering, float speed,
            float elapsed, float countdown, RaceState state, string reason)
        {
            if (!car.Replica) return;
            remotePosition = position;
            remoteRotation = rotation;
            if (!received) car.transform.SetPositionAndRotation(position,rotation);
            received = true;
            car.ReceiveMotion(steering,speed);
            Elapsed = elapsed;
            Countdown = countdown;
            State = state;
            ResultReason = reason;
        }

        private void LateUpdate()
        {
            look?.Update(State);
            if (State == RaceState.Running || State == RaceState.Countdown)
            {
                if (car.Replica)
                {
                    if (MapDown && Keyboard.current?.eKey.wasPressedThisFrame == true) PickupId = DropId;
                    Raised = !MapDown && Mouse.current?.rightButton.isPressed == true;
                }
                else if (Keyboard.current?.fKey.wasPressedThisFrame == true) Wiping = !Wiping;
            }
            if (look != null && CoopSession.Current != null)
                CoopSession.Current.SendLook(look.Angles, this);
            crew?.Update(this);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) look?.Release();
        }

        private void OnDisable() => look?.Release();

        private void Update()
        {
            if (CoopSession.Current != null && CoopSession.Current.Online &&
                Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Menu();
                return;
            }
            if (car.Replica && received)
            {
                float blend = 1-Mathf.Exp(-18*Time.deltaTime);
                car.transform.SetPositionAndRotation(Vector3.Lerp(car.transform.position,remotePosition,blend),
                    Quaternion.Slerp(car.transform.rotation,remoteRotation,blend));
            }
            if (path != null)
            {
                path.Project(car.transform.position, Travelled, out float along, out float lateral);
                Travelled = along; LateralDistance = lateral;
                path.UpdateForest(along);
            }
            else { Travelled = car.transform.position.z; LateralDistance = Mathf.Abs(car.transform.position.x); }
            if (car.Replica)
            {
                ui.UpdateRace(this,0);
                return;
            }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) TogglePause();
            if (State == RaceState.Countdown)
            {
                if (CoopSession.Current == null || !CoopSession.Current.WaitingForTrack)
                    Countdown -= Time.deltaTime;
                if (Countdown <= 0) { State = RaceState.Running; car.CanDrive = true; }
            }
            if (State == RaceState.Running)
            {
                Elapsed += Time.deltaTime;
                offTrack = LateralDistance > (path != null ? TrackPath.RoadHalfWidth + 2 : 8) ? offTrack + Time.deltaTime : 0;
                if (car.transform.position.y < (path != null ? path.Point(Travelled).y : 0) - 3 || offTrack > 2) Finish(false, "You left the course.");
                else if (Travelled >= finishDistance && LateralDistance <= (path != null ? TrackPath.RoadHalfWidth : 6)) Finish(true, "First stage complete.");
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
            if (CoopSession.Current != null && CoopSession.Current.Online) return;
            if (State == RaceState.Running) { State = RaceState.Paused; Time.timeScale = 0; car.CanDrive = false; }
            else if (State == RaceState.Paused) { State = RaceState.Running; Time.timeScale = 1; car.CanDrive = true; }
        }
        public void Restart()
        {
            if (CoopSession.Current != null && CoopSession.Current.Online) { CoopSession.Current.Restart(); return; }
            Time.timeScale = 1; SceneManager.LoadScene("StraightTrack");
        }
        public void Menu()
        {
            look?.Release();
            look = null;
            if (CoopSession.Current != null && CoopSession.Current.Online) { CoopSession.Current.Exit(); return; }
            Time.timeScale = 1; SceneManager.LoadScene("MainMenu");
        }
        public void ApplyVision()
        {
            if (visionVolume != null && visionVolume.profile.TryGet<DepthOfField>(out var depth)) depth.active = !car.Replica &&
                    ((CoopSession.Current != null && CoopSession.Current.Online) || PlayerPrefs.GetInt("LimitedVision", 0) == 1);
        }
        private void OnDestroy() { if (car != null) car.Impact -= Impact; crew?.Dispose(); Time.timeScale = 1; }
    }
}
