using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace WrongWay
{
    // One transparent mesh for airborne streaks and water on the shared windshield.
    internal sealed class StageRain
    {
        const int Streaks = 2400;
        const int Drops = 540;
        const int Capacity = Streaks + Drops;
        readonly Transform car;
        readonly Transform[] blades;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Vector3[] vertices = new Vector3[Capacity * 4];
        readonly Color32[] colors = new Color32[Capacity * 4];
        readonly int[] indices = new int[Capacity * 6];
        readonly Vector3[] seeds = new Vector3[Capacity];
        readonly int[] clearedCycle = new int[Drops];
        int count;
        float wetness;

        internal StageRain(Transform root, Transform[] wipers, List<Object> generated)
        {
            car = root;
            blades = wipers;
            var rain = new GameObject("Kailajärvi rain", typeof(MeshFilter), typeof(MeshRenderer));
            rain.transform.SetParent(root, false);
            renderer = rain.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var material = new Material(Resources.Load<Shader>("StageRain"));
            renderer.sharedMaterial = material;
            generated.Add(material);
            mesh = new Mesh { name = "Rain and windshield beads" };
            mesh.MarkDynamic();
            generated.Add(mesh);
            rain.GetComponent<MeshFilter>().sharedMesh = mesh;
            var random = new System.Random(7510);
            float Unit() => (float)random.NextDouble();
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < Capacity; i++)
            {
                seeds[i] = new Vector3(Unit(), Unit(), Unit());
                int v = i * 4;
                uv[v] = new Vector2(-1, -1);
                uv[v+1] = new Vector2(1, -1);
                uv[v+2] = new Vector2(1, 1);
                uv[v+3] = new Vector2(-1, 1);
                int k = i * 6;
                indices[k] = indices[k+3] = v;
                indices[k+1] = v+1;
                indices[k+2] = indices[k+4] = v+2;
                indices[k+5] = v+3;
            }
            System.Array.Fill(clearedCycle, -1);
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 80);
        }

        internal void Draw(RaceSession race, float previousAngle, float angle)
        {
            float intensity = race.RainIntensity;
            wetness = Mathf.MoveTowards(wetness, intensity, Time.deltaTime * .35f);
            renderer.enabled = intensity > 0 || wetness > 0;
            if (!renderer.enabled) return;
            count = 0;
            float time = race.WeatherTime;
            if (intensity > 0) DrawStreaks(time, intensity, race.car.SpeedKph);
            float start = Mathf.Min(previousAngle, angle);
            float end = Mathf.Max(previousAngle, angle);
            for (int i = 0; i < Drops; i++)
            {
                Vector3 seed = seeds[Streaks + i];
                // Independent lifetimes keep the sheet of water from resetting all at once.
                float clock = time / (2.4f + 3.6f * seed.z) + seed.y;
                int cycle = Mathf.FloorToInt(clock);
                if (clearedCycle[i] == cycle) continue;
                float age = clock - cycle;
                float x = Mathf.Repeat(seed.x + cycle * .618034f, 1);
                float y = Mathf.Repeat(seed.y + cycle * .414214f, 1);
                float run = Mathf.Max(0, age - .35f);
                var point = new Vector3(Mathf.Lerp(-.86f, .81f, x),
                    1.21f + .62f*y - run*run*seed.z*.49f, .355f);
                if (point.y < 1.205f) continue;
                if (end > 0 && Swept(point, start, end))
                {
                    clearedCycle[i] = cycle;
                    continue;
                }
                float alpha = Mathf.Clamp01(wetness * 1.4f - i / (float)Drops + .12f);
                alpha *= Mathf.Clamp01(wetness * 6) * Mathf.Clamp01(age * 24) * Mathf.Clamp01((1-age)*8);
                if (alpha <= 0) continue;
                float radius = .004f + .009f * seed.z * seed.z;
                Quad(point, Vector3.right * radius, Vector3.up * (radius * (1.1f + run * seed.z)),
                    new Color32(255, 0, 0, (byte)(255 * alpha)));
            }
            mesh.vertices = vertices;
            mesh.colors32 = colors;
            mesh.SetTriangles(indices, 0, count * 6, 0, false);
        }

        bool Swept(Vector3 point, float start, float end)
        {
            foreach (var pivot in blades)
            {
                Vector2 delta = point - pivot.localPosition;
                float radius = delta.magnitude;
                if (radius < .10f || radius > .79f) continue;
                float direction = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
                float margin = Mathf.Rad2Deg * .018f / radius;
                if (direction >= start - margin && direction <= end + margin) return true;
            }
            return false;
        }

        void DrawStreaks(float time, float intensity, float speed)
        {
            // Wrap a world-aligned volume around the moving car. Drops stay vertical on bends.
            Vector3 center = car.position + car.forward * 6 + Vector3.up * 2;
            var toLocal = car.worldToLocalMatrix;
            Vector3 wind = toLocal.MultiplyVector(new Vector3(.9f, -10, 0));
            Vector3 trail = (wind - Vector3.forward * (speed / 3.6f)) * .006f;
            int visible = Mathf.CeilToInt(Streaks * intensity);
            for (int i = 0; i < visible; i++)
            {
                Vector3 seed = seeds[i];
                float x = Mathf.Repeat(seed.x*24 + time*.9f - center.x, 24) - 12;
                float y = Mathf.Repeat(seed.y*10 - time*(9 + 2*seed.x) - center.y, 10) - 5;
                float z = Mathf.Repeat(seed.z*26 - center.z, 26) - 13;
                var p = toLocal.MultiplyPoint3x4(center + new Vector3(x,y,z));
                if (p.y < .05f || (p.z < 1.6f && p.z > -3 && Mathf.Abs(p.x) < 1.45f)) continue;
                float width = .004f + .0007f * Mathf.Abs(p.z);
                Quad(p, Vector3.right * width, trail * (.75f + seed.y * .55f),
                    new Color32(0, 0, 0, (byte)(65 + 58 * seed.z)));
            }
        }

        void Quad(Vector3 p, Vector3 right, Vector3 up, Color32 color)
        {
            int v = count++ * 4;
            vertices[v] = p - right - up;
            vertices[v+1] = p + right - up;
            vertices[v+2] = p + right + up;
            vertices[v+3] = p - right + up;
            colors[v] = colors[v+1] = colors[v+2] = colors[v+3] = color;
        }
    }
}
