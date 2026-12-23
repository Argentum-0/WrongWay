using UnityEngine;
using UnityEngine.Rendering;

namespace WrongWay
{
    internal enum Conditions : byte { Clear, Rain, Fog, Night, NightRain }

    internal sealed class StageWeather : System.IDisposable
    {
        static readonly string[] Names = { "CLEAR", "RAIN", "FOG", "NIGHT", "NIGHT RAIN" };
        public static string Title(Conditions mode) => Names[(int)mode];
        readonly RaceSession race;
        readonly Light[] beams = new Light[2];
        readonly AudioSource rain, wipers, effects;
        readonly AudioClip rainClip, wiperClip, crash;
        readonly Material glass;
        readonly Mesh streaks;
        readonly GameObject drops, shower;
        readonly Light sun;
        readonly float originalIntensity;
        readonly Color originalSun;
        readonly Color sky, equator, ground, fog, background;
        readonly float start, end;
        readonly Camera camera;
        readonly Renderer road;
        readonly MaterialPropertyBlock wet = new();
        int lastHit;
        bool raining;
        Conditions? current;

        public StageWeather(RaceSession session)
        {
            race = session;
            camera = Camera.main;
            background = camera.backgroundColor;
            sky = RenderSettings.ambientSkyColor;
            equator = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            fog = RenderSettings.fogColor;
            start = RenderSettings.fogStartDistance;
            end = RenderSettings.fogEndDistance;
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) { sun = light; break; }
            if (sun) { originalIntensity = sun.intensity; originalSun = sun.color; }
            road = race.path.transform.Find("RoadSurface")?.GetComponent<Renderer>();
            wet.SetFloat("_Smoothness", .35f);
            if (road) wet.SetColor("_BaseColor", road.sharedMaterial.color * .78f);
            for (int i=0; i<2; i++)
            {
                float side = i*2-1;
                var lamp = Child("Low beam",new Vector3(side*.63f,.78f,2.12f)).AddComponent<Light>();
                lamp.type = LightType.Spot;
                lamp.range = 43;
                lamp.spotAngle = 52;
                lamp.innerSpotAngle = 28;
                lamp.intensity = 460;
                lamp.color = new Color(1,.89f,.69f);
                lamp.transform.localRotation = Quaternion.Euler(5,side*7,0);
                beams[i] = lamp;
            }
            glass = new Material(Resources.Load<Shader>("StageRain"));
            drops = GameObject.CreatePrimitive(PrimitiveType.Quad);
            drops.name = "Rain on windscreen";
            drops.GetComponent<Collider>().enabled = false;
            drops.transform.SetParent(race.car.transform,false);
            drops.transform.localPosition = new Vector3(0,1.52f,.39f);
            drops.transform.localScale = new Vector3(1.86f,.68f,1);
            drops.GetComponent<Renderer>().sharedMaterial = glass;
            shower = Child("Rain outside",Vector3.zero);
            streaks = BuildRain();
            shower.AddComponent<MeshFilter>().sharedMesh = streaks;
            var renderer = shower.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = glass;

            rainClip = Sound(0,5);
            wiperClip = Sound(1,1);
            rain = Loop("Rain on roof",rainClip,.44f);
            wipers = Loop("Wiper rubber",wiperClip,.42f);
            crash = Sound(2,.68f);
            effects = Child("Impact",Vector3.zero).AddComponent<AudioSource>();
            Tick(0);
        }

        GameObject Child(string name, Vector3 position)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(race.car.transform,false);
            obj.transform.localPosition = position;
            return obj;
        }

        static Mesh BuildRain()
        {
            const int count = 1400;
            var vertices = new Vector3[count*4];
            var uv = new Vector2[vertices.Length];
            var indices = new int[count*6];
            var rng = new System.Random(812);
            for (int i=0; i<count; i++)
            {
                var point = new Vector3((float)rng.NextDouble()*28-14,(float)rng.NextDouble()*8,2+(float)rng.NextDouble()*21);
                int v = i*4, t = i*6;
                for (int j=0; j<4; j++)
                {
                    vertices[v+j] = point;
                    uv[v+j] = new Vector2(j%2,j/2);
                }
                indices[t]=v; indices[t+1]=v+2; indices[t+2]=v+1;
                indices[t+3]=v+1; indices[t+4]=v+2; indices[t+5]=v+3;
            }
            return new Mesh { name="Rain streaks", vertices=vertices, uv=uv, triangles=indices,
                bounds=new Bounds(new Vector3(0,4,12),new Vector3(30,10,26)) };
        }

        void SetConditions(Conditions mode)
        {
            current = mode;
            bool night = mode == Conditions.Night || mode == Conditions.NightRain;
            raining = mode == Conditions.Rain || mode == Conditions.NightRain;
            drops.SetActive(raining);
            shower.SetActive(raining);
            if (road) road.SetPropertyBlock(raining ? wet : null);
            if (sun)
            {
                sun.intensity = night ? .19f : raining ? .65f : mode == Conditions.Fog ? .85f : originalIntensity;
                sun.color = night ? new Color(.52f,.66f,1) : mode == Conditions.Clear ? new Color(1,.91f,.74f) : originalSun;
            }
            RenderSettings.ambientSkyColor = night ? new Color(.22f,.28f,.42f) : sky;
            RenderSettings.ambientEquatorColor = night ? new Color(.17f,.20f,.30f) : equator;
            RenderSettings.ambientGroundColor = night ? new Color(.09f,.10f,.15f) : ground;
            var mist = night ? new Color(.06f,.105f,.19f) : raining ? new Color(.47f,.56f,.64f) : fog;
            RenderSettings.fogColor = mist;
            camera.backgroundColor = mode == Conditions.Clear ? new Color32(143,212,216,255) : mist;
            if (!race.car.Replica && raining)
            {
                foreach (var wheel in race.car.wheels)
                {
                    var forward = wheel.forwardFriction;
                    var sideways = wheel.sidewaysFriction;
                    forward.stiffness *= .84f;
                    sideways.stiffness *= .74f;
                    wheel.forwardFriction = forward;
                    wheel.sidewaysFriction = sideways;
                }
            }
            var stage = race.ui.hudPanel.transform.Find("Stage");
            if (stage)
            {
                var label = stage.GetComponent<TMPro.TMP_Text>();
                label.text = $"{RallyStage.Index+1:00}  /  {RallyStage.Current.Caption}";
                label.enableAutoSizing = true;
                label.fontSizeMax = 23;
                label.fontSizeMin = 16;
                if (night || raining)
                {
                    label.color = race.ui.distance.color = new Color(1,.94f,.78f);
                    foreach(var text in new[]{label,race.ui.distance})
                    {
                        text.outlineWidth = .16f;
                        text.outlineColor = new Color32(14,22,32,255);
                    }
                }
            }
        }

        public void Tick(float angle)
        {
            if (current != race.Weather) SetConditions(race.Weather);
            foreach (var beam in beams) beam.enabled = race.Lights;
            bool paused = race.State == RaceState.Paused;
            Playback(rain, raining && !paused);
            Playback(wipers, race.Wiping && !paused);
            if (lastHit != race.DropId)
            {
                effects.PlayOneShot(crash, Mathf.Lerp(.25f,.61f,Mathf.InverseLerp(.4f,1,race.Recoil.magnitude)));
                lastHit = race.DropId;
            }
            bool dense = current == Conditions.Fog;
            float wave = .5f+.5f*Mathf.Sin(race.Elapsed*.27f);
            float near = dense ? 4 : raining ? 9 : current == Conditions.Night ? 12 : start;
            float far = dense ? 24+wave*23 : raining ? 47+wave*28 : current == Conditions.Night ? 85 : end;
            RenderSettings.fogStartDistance = near;
            RenderSettings.fogEndDistance = far;
            Shader.SetGlobalVector("_StageMist", new Vector4(near,far,
                current == Conditions.Night || current == Conditions.NightRain ? .075f : raining ? .58f : 1,1));
            if (!raining) return;
            glass.SetFloat("_Clock",race.Elapsed-race.Countdown);
            glass.SetFloat("_Speed",race.car.SpeedKph/3.6f);
            glass.SetFloat("_Blade",angle*Mathf.Deg2Rad);
            wetness = race.Wiping ? 0 : Mathf.Min(1,wetness+Time.deltaTime*.44f);
            glass.SetFloat("_Wet",wetness);
        }
        float wetness = 1;

        static void Playback(AudioSource source,bool active)
        {
            if (active && !source.isPlaying) source.Play();
            if (!active && source.isPlaying) source.Stop();
        }

        AudioSource Loop(string name,AudioClip clip,float volume)
        {
            var source = Child(name,Vector3.zero).AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volume;
            source.loop = true;
            return source;
        }

        static AudioClip Sound(int kind,float seconds)
        {
            const int rate = 24000;
            var samples = new float[Mathf.RoundToInt(rate*seconds)];
            var random = new System.Random(809+kind);
            float low=0, mid=0, tap=0;
            for (int i=0; i<samples.Length; i++)
            {
                float t = (float)i/rate;
                float noise = (float)random.NextDouble()*2-1;
                low += .06f*(noise-low);
                mid += .44f*(noise-mid);
                if (random.Next(500)==0) tap=.42f;
                tap *= .973f;
                float pulse = Mathf.Abs(Mathf.Sin(2*Mathf.PI*t));
                float value = kind switch
                {
                    0 => .25f*mid+.32f*low+tap*Mathf.Sin(t*5240),
                    1 => pulse*(.24f*mid+.27f*low+.06f*Mathf.Sin(t*565+7*pulse)),
                    _ => Mathf.Exp(-8*t)*(.60f*Mathf.Sin(t*405-160*t*t)+1.4f*low)+.48f*noise*Mathf.Exp(-22*t)
                };
                samples[i] = Mathf.Clamp(value,-1,1)*Mathf.Clamp01(Mathf.Min(t,seconds-t)*240);
            }
            var clip = AudioClip.Create(new[]{"Rain","Sweep","Crash"}[kind],samples.Length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        public void Dispose()
        {
            Shader.SetGlobalVector("_StageMist",Vector4.zero);
            Object.Destroy(glass);
            Object.Destroy(streaks);
            Object.Destroy(rainClip);
            Object.Destroy(wiperClip);
            Object.Destroy(crash);
        }
    }
}
