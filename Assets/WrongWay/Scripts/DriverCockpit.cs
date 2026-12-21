using UnityEngine;

namespace WrongWay
{
    // Apply steering before RaceSession positions the paws in LateUpdate.
    [DefaultExecutionOrder(-10)]
    public class DriverCockpit : MonoBehaviour
    {
        public ArcadeCar car;
        public Transform steeringWheel;
        public float steeringRotation = 145;
        public float WheelAngle => -car.Steering * steeringRotation;
        private Quaternion rest;
        private void Awake() { rest = steeringWheel.localRotation; }
        private void LateUpdate()
        {
            steeringWheel.localRotation = rest * Quaternion.AngleAxis(WheelAngle, Vector3.forward);
        }
    }
}
