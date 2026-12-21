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
        public event System.Action Impact;
        private void OnCollisionEnter(Collision hit)
        {
            if (Replica || hit.relativeVelocity.sqrMagnitude < 36) return;
            for (int i = 0; i < hit.contactCount; i++)
            {
                if (Mathf.Abs(Vector3.Dot(hit.relativeVelocity, hit.GetContact(i).normal)) < 6) continue;
                Impact?.Invoke();
                break;
            }
        }
        private AudioSource engine;
        private void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Body.centerOfMass = new Vector3(0, 0.15f, 0);
            engine = GetComponent<AudioSource>();
        }
        private void Update()
        {
            if (Replica) return;
            var k = Keyboard.current;
            Throttle = CanDrive && k != null ? ((k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0)) : 0;
            float target = CanDrive && k != null ? ((k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0)) : 0;
            Steering = Mathf.MoveTowards(Steering, target, Time.deltaTime * 3);
            if (engine != null) { engine.pitch = 0.65f + SpeedKph / 85f; engine.volume = CanDrive ? 0.13f + Mathf.Abs(Throttle) * 0.08f : 0.06f; }
        }
        private void FixedUpdate()
        {
            if (Replica) return;
            float forward = Vector3.Dot(Body.linearVelocity, transform.forward);
            bool brake = !CanDrive || (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) || (Throttle * forward < -0.7f);
            float torque = brake ? 0 : Throttle * motorTorque;
            if ((forward > maxSpeed && torque > 0) || (forward < -7 && torque < 0)) torque = 0;
            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i].motorTorque = torque;
                wheels[i].brakeTorque = brake ? brakeTorque : (Mathf.Abs(Throttle) < 0.01f ? 65 : 0);
                wheels[i].steerAngle = i < 2 ? Steering * Mathf.Lerp(28, 10, Mathf.Abs(forward) / maxSpeed) : 0;
            }
            if (System.Array.Exists(wheels, w => w.isGrounded)) Body.AddForce(-transform.up * Body.linearVelocity.sqrMagnitude * 1.6f);
        }
    }
}
