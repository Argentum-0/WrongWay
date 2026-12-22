using System.Collections.Generic;
using UnityEngine;

namespace WrongWay
{
    public class TrackPath : MonoBehaviour
    {
        // Points traced from the sketch, with the narrow hairpin widened for the car.
        internal static readonly Vector2[] Original =
        {
            new(101,85), new(210,85), new(251,98), new(280,132), new(273,221),
            new(274,270), new(338,270), new(349,247), new(353,152), new(356,111),
            new(391,104), new(406,127), new(400,226), new(401,277), new(435,287),
            new(496,255), new(529,227), new(539,194), new(521,178), new(488,153),
            new(492,120), new(512,101), new(578,101), new(618,113), new(648,151),
            new(654,196), new(646,252), new(618,288), new(590,305), new(539,305),
            new(506,318), new(485,343), new(483,447)
        };

        public const float RoadHalfWidth = 4.5f;
        public float length = 600;
        private const float Runoff = 20;
        private const float Step = 1;
        private Vector3[] samples;
        private Mesh[] meshes;
        private Forest forest;

        private void Awake()
        {
            EnsureSamples();
            if (transform.Find("RoadSurface") != null)
            {
                UpdateRoad();
                forest = new Forest(this);
            }
        }

        private void EnsureSamples()
        {
            if (samples != null) return;
            var sketch = RallyStage.Current.Route;
            var points = new List<Vector2> { sketch[0] };
            for (int i = 1; i < sketch.Length - 1; i++)
            {
                var previous = sketch[i - 1];
                var corner = sketch[i];
                var next = sketch[i + 1];
                float trim = Mathf.Min(29, .49f * Mathf.Min((corner - previous).magnitude, (next - corner).magnitude));
                var entry = Vector2.MoveTowards(corner, previous, trim);
                var exit = Vector2.MoveTowards(corner, next, trim);
                for (int j = 0; j <= 12; j++)
                {
                    float t = j / 12f;
                    points.Add(Vector2.Lerp(Vector2.Lerp(entry, corner, t), Vector2.Lerp(corner, exit, t), t));
                }
            }
            points.Add(sketch[sketch.Length - 1]);

            var distances = new float[points.Count];
            for (int i = 1; i < points.Count; i++)
                distances[i] = distances[i - 1] + Vector2.Distance(points[i - 1], points[i]);
            float sourceLength = distances[distances.Length - 1];
            float scale = length / sourceLength;
            samples = new Vector3[Mathf.CeilToInt(length / Step) + 1];
            int segment = 1;
            for (int i = 0; i < samples.Length; i++)
            {
                float target = Mathf.Min(sourceLength, i * Step / scale);
                while (segment < points.Count - 1 && distances[segment] < target) segment++;
                float t = Mathf.InverseLerp(distances[segment - 1], distances[segment], target);
                var offset = (Vector2.Lerp(points[segment - 1], points[segment], t) - points[0]) * scale;
                samples[i] = new Vector3(offset.y, 0, offset.x);
            }
        }

        public Vector3 Point(float distance)
        {
            EnsureSamples();
            if (distance < 0) return samples[0] + Vector3.forward * distance;
            if (distance >= length)
                return samples[samples.Length - 1] + (samples[samples.Length - 1] - samples[samples.Length - 2]).normalized * (distance - length);
            int i = Mathf.FloorToInt(distance / Step);
            return Vector3.Lerp(samples[i], samples[i + 1], (distance - i * Step) / Mathf.Min(Step, length - i * Step));
        }

        public Vector3 Direction(float distance) => (Point(distance + .5f) - Point(distance - .5f)).normalized;

        public void Project(Vector3 position, float previous, out float distance, out float lateral)
        {
            // Limit matching to the current stretch so an adjacent hairpin cannot skip progress.
            position.y = 0;
            float best = float.PositiveInfinity;
            distance = previous;
            int start = Mathf.Max(-(int)Runoff, Mathf.FloorToInt(previous - 12));
            int end = Mathf.Min(Mathf.CeilToInt(length + Runoff), Mathf.CeilToInt(previous + 12));
            for (int i = start; i < end; i++)
            {
                var a = Point(i);
                var delta = Point(i + 1) - a;
                float t = Mathf.Clamp01(Vector3.Dot(position - a, delta) / delta.sqrMagnitude);
                float square = (position - a - delta * t).sqrMagnitude;
                if (square >= best) continue;
                best = square;
                distance = i + t;
            }
            lateral = Mathf.Sqrt(best);
        }

        private void UpdateRoad()
        {
            meshes = new[]
            {
                SetRibbon("RoadSurface", -RoadHalfWidth, RoadHalfWidth, 0),
                SetRibbon("LeftEdge", -4.25f, -4.12f, .018f),
                SetRibbon("RightEdge", 4.12f, 4.25f, .018f)
            };
            int dash = 0, post = 0, reflector = 0;
            foreach (Transform child in transform)
            {
                switch (child.name)
                {
                    case "CenterDash":
                        Place(child, dash++ * 12 - 18, 0, .025f);
                        break;
                    case "RoadPost":
                        int p = post++;
                        Place(child, 12 + p / 2 * 23, p % 2 == 0 ? -5.2f : 5.2f, .5f);
                        break;
                    case "Reflector":
                        int r = reflector++;
                        Place(child, 11.91f + r / 2 * 23, r % 2 == 0 ? -5.2f : 5.2f, .84f);
                        break;
                    case "BendMarker":
                        child.gameObject.SetActive(false);
                        break;
                    case "FinishGate":
                        Place(child, length, 0, 0);
                        child.localScale = new Vector3(.75f, 1, 1);
                        break;
                }
            }
        }

        private void Place(Transform item, float distance, float offset, float height)
        {
            var rotation = Quaternion.LookRotation(Direction(distance));
            item.SetPositionAndRotation(Point(distance) + rotation * new Vector3(offset, height, 0), rotation);
        }

        private Mesh SetRibbon(string name, float left, float right, float height)
        {
            int count = Mathf.CeilToInt(length + 2 * Runoff) + 1;
            var vertices = new Vector3[count * 2];
            var triangles = new int[(count - 1) * 6];
            for (int i = 0; i < count; i++)
            {
                float s = i - Runoff;
                var center = Point(s) + Vector3.up * height;
                var across = Vector3.Cross(Vector3.up, Direction(s));
                int a = i * 2;
                vertices[a] = center + across * left;
                vertices[a + 1] = center + across * right;
                if (i == count - 1) continue;
                int k = i * 6;
                triangles[k] = a;
                triangles[k + 1] = a + 2;
                triangles[k + 2] = a + 1;
                triangles[k + 3] = a + 1;
                triangles[k + 4] = a + 2;
                triangles[k + 5] = a + 3;
            }
            var mesh = new Mesh { name = name + " · Sketch Route", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var surface = transform.Find(name);
            surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            if (surface.TryGetComponent<MeshCollider>(out var collider)) collider.sharedMesh = mesh;
            return mesh;
        }

        private void OnDestroy()
        {
            forest?.Dispose();
            if (meshes == null) return;
            foreach (var mesh in meshes) Destroy(mesh);
        }
    }
}
