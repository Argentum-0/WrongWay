using UnityEngine;

namespace WrongWay
{
    public class TrackPath : MonoBehaviour
    {
        public float length = 600;
        public float radius = 45;
        public float turnAngle = 45;
        public float TurnLength => radius * turnAngle * Mathf.Deg2Rad;
        public float TurnStart => (length - TurnLength) * .5f;
        public float TurnEnd => TurnStart + TurnLength;
        public Vector3 Point(float distance)
        {
            if (distance <= TurnStart) return new Vector3(0, 0, distance);
            float angle = Mathf.Min(distance - TurnStart, TurnLength) / radius;
            var end = new Vector3(radius * (Mathf.Cos(angle) - 1), 0, TurnStart + radius * Mathf.Sin(angle));
            return distance <= TurnEnd ? end : end + Direction(TurnEnd) * (distance - TurnEnd);
        }
        public Vector3 Direction(float distance)
        {
            float angle = Mathf.Clamp(distance - TurnStart, 0, TurnLength) / radius;
            return new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle));
        }
        public void Project(Vector3 position, out float distance, out float lateral)
        {
            position.y = 0;
            float best = float.PositiveInfinity; distance = 0;
            for (float s = -30; s < length + 30; s += 2)
            {
                var a = Point(s); var delta = Point(s + 2) - a;
                float t = Mathf.Clamp01(Vector3.Dot(position - a, delta) / delta.sqrMagnitude);
                float square = (position - a - delta * t).sqrMagnitude;
                if (square < best) { best = square; distance = s + 2 * t; }
            }
            lateral = Mathf.Sqrt(best);
        }
    }
}
