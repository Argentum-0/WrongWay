using UnityEngine;

namespace WrongWay
{
    public class DriverCockpit : MonoBehaviour
    {
        public ArcadeCar car;
        public Transform steeringWheel;
        public float steeringRotation = 145;
        private Quaternion rest;
        private void Awake() { rest = steeringWheel.localRotation; }
        private void LateUpdate()
        {
            steeringWheel.localRotation = rest * Quaternion.AngleAxis(-car.Steering * steeringRotation, Vector3.forward);
        }
    }
}
