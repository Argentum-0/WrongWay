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
        public const float OffTrackLimit = 2f;
        private float strandedTime;
        public float OffTrackSeconds { get; private set; }
        internal CrewRadio Radio { get; private set; }
        internal int BumpId { get; private set; }
        internal void ReadBump(int id) => BumpId = id;
        float previousVertical, lastBump=-1;
        void FixedUpdate()
        {
            if (!car || car.Replica || !car.Body || State!=RaceState.Running) return;
            float vertical=car.Body.linearVelocity.y;
            // A sudden suspension jolt, not ordinary steering or the idle crew sway.
            if (Mathf.Abs(vertical-previousVertical)>.85f && car.SpeedKph>10 &&
                Elapsed-lastBump>.45f && System.Array.Exists(car.wheels,w=>w.isGrounded))
            {
                BumpId++;
                lastBump=Elapsed;
            }
            previousVertical=vertical;
        }
        public int DropId { get; private set; }
        public bool MapDown { get; private set; }
        public bool Raised { get; private set; }
        public int PickupId { get; private set; }
        public bool Wiping { get; private set; }
        internal float WiperEpoch { get; private set; } = -10f;
        private float snapshotTime;
        private float remoteRain = -1;

        internal float RainIntensity
        {
            get
            {
                if (car.Replica && remoteRain >= 0) return remoteRain;
                float entering = Mathf.InverseLerp(300, 550, Travelled);
                float leaving = Mathf.InverseLerp(1000, 800, Travelled);
                return Mathf.SmoothStep(0, 1, Mathf.Min(entering, leaving));
            }
        }

        // Interpolate between network updates without advancing the race timer itself.
        internal float WeatherTime
        {
            get
            {
                if (State == RaceState.Countdown) return -Countdown;
                if (!car.Replica || State != RaceState.Running) return Elapsed;
                return Elapsed + Mathf.Min(.08f, Time.time - snapshotTime);
            }
        }

        internal float WiperSweep => Wiping
            ? Mathf.PingPong(Mathf.Max(0, WeatherTime - WiperEpoch) * 2, 1)
            : Mathf.Clamp01((WiperEpoch - WeatherTime) * 2);

        private void SetWipers(bool enabled)
        {
            if (enabled == Wiping) return;
            // While running the epoch is the start of a cycle. When off it is the parking time.
            WiperEpoch = WeatherTime + (enabled ? -.5f : .5f) * WiperSweep;
            Wiping = enabled;
        }

        internal void ReadWeather(byte intensity, float epoch)
        {
            remoteRain = intensity / 255f;
            WiperEpoch = epoch;
        }

        public float LastImpact { get; private set; } = -10;

        public int Damage { get; private set; }
        internal Vector3 Recoil { get; private set; }

        private void SetDamage(int amount)
        {
            Damage = Mathf.Clamp(amount, 0, 100);
            car.Wear = Damage * .01f;
            if (!car.Replica) car.Body.maxLinearVelocity = 220f/3.6f * (1 - .20f * car.Wear);
        }

        // Damped impulse response in host race time, independent of frame rate.
        internal Vector3 Deflection(float frequency, float damping)
        {
            float age = Elapsed - LastImpact;
            if (age < 0 || age >= 1) return Vector3.zero;
            return Recoil * (Mathf.Sin(frequency * age) * Mathf.Exp(-damping * age));
        }

        private void Impact(Vector3 velocity)
        {
            if (car.Replica || State != RaceState.Running || Elapsed - LastImpact < 1f) return;
            float severity = Mathf.InverseLerp(6, 22, velocity.magnitude);
            Recoil = velocity.normalized * Mathf.Lerp(.4f, 1, severity);
            SetDamage(Damage + Mathf.RoundToInt(Mathf.Lerp(8, 32, severity)));
            LastImpact = Elapsed;
            car.Sound.Hit(Recoil.magnitude);
            DropId++;
            MapDown = true;
            Raised = false;
        }

        public void NavigatorInput(bool raised, int pickup)
        {
            if (pickup == DropId) MapDown = false;
            Raised = raised && !MapDown;
        }

        internal void ReadStage(int id, bool down, bool wiping, byte damage, float hitTime, Vector3 recoil)
        {
            if (id != DropId)
            {
                if (id > 0) car.Sound.Hit(recoil.magnitude);
                LastImpact = hitTime;
                Recoil = recoil;
                SetDamage(damage);
            }
            DropId = id;
            MapDown = down;
            SetWipers(wiping);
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
            SetDamage(0);
            if (car.Replica)
            {
                car.Body.collisionDetectionMode = CollisionDetectionMode.Discrete;
                car.Body.isKinematic = true;
                ui.restart.interactable = false;
            }
            TMPro.TMP_Text hint=null;
            if (ui.hudPanel.transform.Find("Controls") is Transform controls)
            {
                bool online = CoopSession.Current != null && CoopSession.Current.Online;
                var role = car.Replica ? "NAVIGATOR   /   RMB MAP   E RECOVER   C CENTER" : "WASD   SPACE BRAKE   LSHIFT HANDBRAKE   F WIPERS   RMB CENTER";
                hint=controls.GetComponent<TMPro.TMP_Text>();
                hint.enableAutoSizing=true;
                hint.fontSizeMin=11;
                hint.fontSizeMax=15;
                hint.text =
                    role + "   M MUSIC   N NEXT   MOUSE LOOK     ESC   " + (online ? "LEAVE" : "PAUSE");
            }
            if (path != null)
            {
                if (!car.Replica) DriverMap.Create(this);
                car.Impact += Impact;
                crew = new CrewVisuals(this,car.Replica);
                look = new CockpitLook(Camera.main.transform,car.Replica);
            }
            if (CoopSession.Current && CoopSession.Current.Online)
            {
                var radio = new GameObject("Crew radio");
                radio.transform.SetParent(transform,false);
                Radio=radio.AddComponent<CrewRadio>();
                Radio.Setup(this,hint);
            }
            ApplyVision();
        }

        public void ReceiveOnline(Vector3 position, Quaternion rotation, float steering, float speed,
            float elapsed, float countdown, RaceState state, string reason, float offTrackSeconds)
        {
            if (!car.Replica) return;
            remotePosition = position;
            remoteRotation = rotation;
            if (!received) car.transform.SetPositionAndRotation(position,rotation);
            received = true;
            car.ReceiveMotion(steering,speed);
            Elapsed = elapsed;
            snapshotTime = Time.time;
            Countdown = countdown;
            OffTrackSeconds = offTrackSeconds;
            State = state;
            ResultReason = reason;
        }

        private void LateUpdate()
        {
            look?.Update(State);
            look?.Shake(Deflection(38, 9));
            if (State == RaceState.Running || State == RaceState.Countdown)
            {
                if (car.Replica)
                {
                    if (MapDown && Keyboard.current?.eKey.wasPressedThisFrame == true) PickupId = DropId;
                    Raised = !MapDown && Mouse.current?.rightButton.isPressed == true;
                }
                else if (Keyboard.current != null)
                {
                    if (Keyboard.current.fKey.wasPressedThisFrame) SetWipers(!Wiping);
                }
            }
            if (look != null && CoopSession.Current != null)
                CoopSession.Current.SendLook(look.Angles, this);
            crew?.Update(this);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) look?.Release();
        }

        private void OnDisable()
        {
            look?.Release();
            if (Radio) Radio.Shutdown();
        }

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
                ui.UpdateRace(this, OffTrackSeconds);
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
                OffTrackSeconds = LateralDistance > (path != null ? TrackPath.RoadHalfWidth + 2 : 8) ? OffTrackSeconds + Time.deltaTime : 0;
                // A moving roll can still land on the wheels. Only end a run
                // after the car has settled on its roof or side for two seconds.
                bool stranded = car.transform.up.y < .25f && car.Body.linearVelocity.sqrMagnitude < 1f
                    && car.Body.angularVelocity.sqrMagnitude < .16f;
                strandedTime = stranded ? strandedTime + Time.deltaTime : 0;
                if (car.transform.position.y < (path != null ? path.Point(Travelled).y : 0) - 3 || OffTrackSeconds > OffTrackLimit) Finish(false, "You left the course.");
                else if (strandedTime >= 2f) Finish(false, "CAR OVERTURNED");
                else if (car.transform.up.y >= .25f && Travelled >= finishDistance && LateralDistance <= (path != null ? TrackPath.RoadHalfWidth : 6)) Finish(true, "KAILAJÄRVI COMPLETE");
            }
            ui.UpdateRace(this, OffTrackSeconds);
        }
        public void Finish(bool won, string reason)
        {
            if (State != RaceState.Running) return;
            ResultReason = reason; State = won ? RaceState.Won : RaceState.Lost; car.CanDrive = false;
        }
        public void TogglePause()
        {
            if (CoopSession.Current != null && CoopSession.Current.Online) return;
            if (State == RaceState.Paused && ui.settingsPanel.activeSelf)
            {
                ui.CloseSettings();
                return;
            }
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
