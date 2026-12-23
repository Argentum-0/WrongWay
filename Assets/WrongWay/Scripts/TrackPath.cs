using System.Collections.Generic;
using UnityEngine;

namespace WrongWay
{
    public class TrackPath : MonoBehaviour
    {
        public const float RoadHalfWidth = 3f;
        public float length { get; private set; } = 7510;
        private const float Runoff = 20;
        private Vector3[] samples;
        private Mesh road, support;
        private Material gravel;
        private Texture2D grit;
        private Forest forest;

        private void Awake()
        {
            EnsureSamples();
            UpdateRoad();
            forest = new Forest(this);
        }

        public void UpdateForest(float distance) => forest?.Follow(distance);

        private void EnsureSamples()
        {
            if (samples != null) return;
            var rows = Resources.Load<TextAsset>("Kailajarvi").text.Split('\n', System.StringSplitOptions.RemoveEmptyEntries);
            length = rows.Length - 1;
            samples = new Vector3[rows.Length];
            float Number(string value) => float.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < rows.Length; i++)
            {
                var values = rows[i].Split(',');
                samples[i] = new Vector3(Number(values[0]), Number(values[1]), Number(values[2]));
            }
        }

        public Vector3 Point(float distance)
        {
            EnsureSamples();
            if (distance < 0) return samples[0] + Vector3.forward * distance;
            if (distance >= length)
                return samples[samples.Length - 1] + (samples[samples.Length - 1] - samples[samples.Length - 2]).normalized * (distance - length);
            int i = Mathf.FloorToInt(distance);
            return Vector3.Lerp(samples[i], samples[i + 1], distance - i);
        }

        public Vector3 Direction(float distance) => (Point(distance + .5f) - Point(distance - .5f)).normalized;

        public void Project(Vector3 position, float previous, out float distance, out float lateral)
        {
            // Limit matching to the current stretch so an adjacent hairpin cannot skip progress.

            float best = float.PositiveInfinity;
            distance = previous;
            int start = Mathf.Max(-(int)Runoff, Mathf.FloorToInt(previous - 12));
            int end = Mathf.Min(Mathf.CeilToInt(length + Runoff), Mathf.CeilToInt(previous + 12));
            for (int i = start; i < end; i++)
            {
                var a = Point(i);
                var delta = Point(i + 1) - a;
                a.y = position.y;
                delta.y = 0;
                float t = Mathf.Clamp01(Vector3.Dot(position - a, delta) / delta.sqrMagnitude);
                float square = (position - a - delta * t).sqrMagnitude;
                if (square >= best) continue;
                best = square;
                distance = i + t;
            }
            lateral = Mathf.Sqrt(best);
        }

        private static void Solid(Transform part)
        {
            if (!part.TryGetComponent<BoxCollider>(out var box)) box = part.gameObject.AddComponent<BoxCollider>();
            box.enabled = true;
        }

        private void UpdateRoad()
        {
            var surface = transform.Find("RoadSurface");
            road = Ribbon(RoadHalfWidth);
            surface.GetComponent<MeshFilter>().sharedMesh = road;
            // A continuous strip supports the wheels across both verges.
            support = Ribbon(13);
            surface.GetComponent<MeshCollider>().sharedMesh = support;
            var renderer = surface.GetComponent<MeshRenderer>();
            gravel = renderer.material;
            gravel.color = new Color(.73f,.62f,.48f);
            gravel.SetFloat("_Smoothness",.05f);
            grit = new Texture2D(256,256,TextureFormat.RGBA32,true);
            var rng = new System.Random(7510);
            var texels = new Color32[256*256];
            for(int i=0;i<texels.Length;i++)
            {
                float x=(i%256)/256f, y=(i/256)/256f;
                float variation = .66f + .24f*Mathf.PerlinNoise(x*14,y*14) + (float)rng.NextDouble()*.24f;
                if(rng.Next(24)==0) variation *= .55f;
                texels[i] = new Color(variation,variation,variation,1);
            }
            grit.SetPixels32(texels);
            grit.Apply(true,true);
            gravel.SetTexture("_BaseMap",grit);
            int post = 0, reflector = 0;
            foreach (Transform child in transform)
            {
                switch (child.name)
                {
                    case "CenterDash":
                    case "LeftEdge":
                    case "RightEdge":
                    case "WideGround":
                        child.gameObject.SetActive(false);
                        break;
                    case "RoadPost":
                        Solid(child);
                        int p = post++;
                        Place(child, 12 + p / 2 * 148, p % 2 == 0 ? -(RoadHalfWidth + .7f) : (RoadHalfWidth + .7f), .5f);
                        break;
                    case "Reflector":
                        int r = reflector++;
                        Place(child, 11.91f + r / 2 * 148, r % 2 == 0 ? -(RoadHalfWidth + .7f) : (RoadHalfWidth + .7f), .84f);
                        break;
                    case "BendMarker":
                        child.gameObject.SetActive(false);
                        break;
                    case "FinishGate":
                        foreach (Transform piece in child)
                            if (piece.name is "FinishLeft" or "FinishRight" or "FinishBeam") Solid(piece);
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

        private Mesh Ribbon(float halfWidth)
        {
            int count = Mathf.CeilToInt(length + 2 * Runoff) + 1;
            var vertices = new Vector3[count * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[(count - 1) * 6];
            for (int i = 0; i < count; i++)
            {
                float s = i - Runoff;
                var center = Point(s);
                var across = Vector3.Cross(Vector3.up, Direction(s)).normalized;
                int a = i * 2;
                vertices[a] = center - across * halfWidth;
                vertices[a + 1] = center + across * halfWidth;
                uv[a] = new Vector2(0,s/6);
                uv[a+1] = new Vector2(RoadHalfWidth/3,s/6);
                if (i == count - 1) continue;
                int k = i * 6;
                triangles[k] = a;
                triangles[k + 1] = a + 2;
                triangles[k + 2] = a + 1;
                triangles[k + 3] = a + 1;
                triangles[k + 4] = a + 2;
                triangles[k + 5] = a + 3;
            }
            var mesh = new Mesh { name = "Kailajärvi", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            forest?.Dispose();
            Destroy(road);
            Destroy(support);
            Destroy(gravel);
            Destroy(grit);
        }
    }
}
