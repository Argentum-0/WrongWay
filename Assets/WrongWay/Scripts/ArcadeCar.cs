using UnityEngine;
using UnityEngine.InputSystem;

namespace WrongWay
{
    [RequireComponent(typeof(Rigidbody))]
    public class ArcadeCar : MonoBehaviour
    {
        public WheelCollider[] wheels;
        public float motorTorque = 850f;
        public float brakeTorque = 2400f;
        public float maxSpeed = 28f;
        public bool CanDrive { get; set; }
        public float SpeedKph => Replica ? RemoteSpeed : Body.linearVelocity.magnitude * 3.6f;
        public bool Replica { get; set; }
        public float RemoteSpeed { get; private set; }
        public void ReceiveMotion(float steering, float speed) { Steering = steering; RemoteSpeed = speed; }
        public Rigidbody Body { get; private set; }
        public float Throttle { get; private set; }
        public float Steering { get; private set; }
        public event System.Action<Vector3> Impact;
        private void OnCollisionEnter(Collision hit)
        {
            if (Replica || hit.relativeVelocity.sqrMagnitude < 36) return;
            // Only velocity into the obstacle contributes to the impact.
            float strongest = 0;
            Vector3 direction = Vector3.zero;
            for (int i = 0; i < hit.contactCount; i++)
            {
                var normal = hit.GetContact(i).normal;
                float speed = Mathf.Abs(Vector3.Dot(hit.relativeVelocity, normal));
                if (speed <= strongest) continue;
                strongest = speed;
                direction = -normal;
            }
            if (strongest >= 6)
                Impact?.Invoke(transform.InverseTransformDirection(direction) * strongest);
        }
        private AudioSource engine, tyres;
        internal float Slip { get; private set; }

        internal void ReceiveAudio(float throttle, float slip)
        {
            Throttle = Mathf.Clamp(throttle, -1, 1);
            Slip = Mathf.Clamp01(slip);
        }

        internal void MixDrive(bool active, bool speaking)
        {
            if (!active)
            {
                engine.Pause();
                tyres.Pause();
                return;
            }
            engine.UnPause();
            tyres.UnPause();
            float speed = SpeedKph;
            float load = Mathf.Abs(Throttle);
            // Approximate successive gear changes without changing the car physics.
            float ratio = speed < 24 ? speed / 24 : speed < 48 ? speed / 48 :
                speed < 74 ? speed / 74 : speed / 100;
            float dt = Time.deltaTime;
            float gain = speaking ? .42f : 1;
            engine.pitch = Mathf.MoveTowards(engine.pitch, .57f + ratio * 1.28f + load * .21f, dt * 4);
            engine.volume = Mathf.MoveTowards(engine.volume, gain * (.085f + .12f * load + .055f * ratio), dt);
            tyres.pitch = .86f + .23f * Slip + speed * .0015f;
            tyres.volume = Mathf.MoveTowards(tyres.volume, gain * .46f * Slip, dt * 3);
        }
        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Body.centerOfMass = new Vector3(0, 0.15f, 0);
            // The original chassis ends at 1.18 m. Protect the cabin during rolls
            // without moving the tuned centre of mass or changing normal handling.
            var inertia = Body.inertiaTensor;
            var axes = Body.inertiaTensorRotation;
            var cabin = gameObject.AddComponent<BoxCollider>();
            cabin.center = new Vector3(0,1.61f,-.41f);
            cabin.size = new Vector3(1.92f,.90f,1.94f);
            Body.inertiaTensorRotation = axes;
            Body.inertiaTensor = inertia;
            engine = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
            tyres = gameObject.AddComponent<AudioSource>();
            engine.clip = Resources.Load<AudioClip>("RallyMotor");
            tyres.clip = Resources.Load<AudioClip>("TyreSlip");
            foreach (var source in new[] { engine, tyres })
            {
                source.loop = true;
                source.volume = 0;
                source.spatialBlend = 0;
                source.Play();
            }
        }
        internal bool RemoteDriver { get; set; }
        private byte remoteButtons;
        private float inputExpiry;
        private byte Buttons => !RemoteDriver ? ReadControls() :
            Time.unscaledTime < inputExpiry ? remoteButtons : (byte)16;

        internal void ReceiveControls(byte buttons)
        {
            remoteButtons = buttons;
            inputExpiry = Time.unscaledTime + .35f;
        }

        internal static byte ReadControls()
        {
            var k = Keyboard.current;
            if (k == null) return 0;
            return (byte)((k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0)
                | (k.sKey.isPressed || k.downArrowKey.isPressed ? 2 : 0)
                | (k.dKey.isPressed || k.rightArrowKey.isPressed ? 4 : 0)
                | (k.aKey.isPressed || k.leftArrowKey.isPressed ? 8 : 0)
                | (k.spaceKey.isPressed ? 16 : 0));
        }

        private void Update()
        {
            if (Replica) return;
            int keys = CanDrive ? Buttons : 0;
            Throttle = (keys & 1) - ((keys >> 1) & 1);
            float target = ((keys >> 2) & 1) - ((keys >> 3) & 1);
            Steering = Mathf.MoveTowards(Steering, target, Time.deltaTime * 3);

        }
        private void FixedUpdate()
        {
            if (Replica) return;
            float forward = Vector3.Dot(Body.linearVelocity, transform.forward);
            bool brake = !CanDrive || (Buttons & 16) != 0 || (Throttle * forward < -0.7f);
            float torque = brake ? 0 : Throttle * motorTorque;
            if ((forward > maxSpeed && torque > 0) || (forward < -7 && torque < 0)) torque = 0;
            float slip = 0;
            for (int i = 0; i < wheels.Length; i++)
            {
                if (wheels[i].GetGroundHit(out var hit))
                {
                    float lateral = Mathf.InverseLerp(.2f, .65f, Mathf.Abs(hit.sidewaysSlip));
                    float longitudinal = Mathf.InverseLerp(.32f, 1, Mathf.Abs(hit.forwardSlip));
                    slip = Mathf.Max(slip, Mathf.Max(lateral, longitudinal));
                }
                wheels[i].motorTorque = torque;
                wheels[i].brakeTorque = brake ? brakeTorque : (Mathf.Abs(Throttle) < 0.01f ? 65 : 0);
                wheels[i].steerAngle = i < 2 ? Steering * Mathf.Lerp(28, 10, Mathf.Abs(forward) / maxSpeed) : 0;
            }
            Slip = slip * Mathf.InverseLerp(5, 18, SpeedKph);
            if (System.Array.Exists(wheels, w => w.isGrounded)) Body.AddForce(-transform.up * Body.linearVelocity.sqrMagnitude * 1.6f);
        }
    }
}
