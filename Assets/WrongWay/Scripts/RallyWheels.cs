using UnityEngine;

namespace WrongWay
{
    // The mesh keeps its own track width. Steering and suspension follow the existing car.
    public sealed class RallyWheels : MonoBehaviour
    {
        public Transform[] hubs;
        private readonly Quaternion[] rest = new Quaternion[4];
        private ArcadeCar car;
        private float roll;

        private void Awake()
        {
            car = GetComponentInParent<ArcadeCar>();
            if (!car) { enabled = false; return; }
            for (int i = 0; i < hubs.Length; i++) rest[i] = hubs[i].localRotation;
        }

        private void LateUpdate()
        {
            var forwardSpeed = car.Replica ? car.SpeedKph / 3.6f :
                Vector3.Dot(car.Body.linearVelocity, car.transform.forward);
            roll = (roll + forwardSpeed * Time.deltaTime * Mathf.Rad2Deg / .39f) % 360;
            for (int i = 0; i < hubs.Length; i++)
            {
                var wheel = car.wheels[i];
                var angle = car.Replica ? (i < 2 ? car.Steering * ArcadeCar.SteeringLock(car.SpeedKph) : 0) : wheel.steerAngle;
                var hub = hubs[i];
                hub.localRotation = Quaternion.Euler(0, angle, 0) * Quaternion.Euler(roll, 0, 0) * rest[i];
                if (car.Replica) continue;
                wheel.GetWorldPose(out var position, out _);
                var offset = hub.localPosition;
                offset.y = car.transform.InverseTransformPoint(position).y - wheel.radius + .39f;
                hub.localPosition = offset;
            }
        }
    }
}
