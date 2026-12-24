using UnityEngine;
using System;

namespace WrongWay
{
    // Mono synthesis, duplicated into all output channels. Only the main thread touches Unity objects.
    [RequireComponent(typeof(AudioSource))]
    public sealed class RallyAudio : MonoBehaviour
    {
        ArcadeCar car;
        RaceSession race;
        AudioClip silence;
        AudioSource tyres;
        AudioSource rain;
        internal AudioSource MusicSource { private get; set; }
        volatile float engineTarget = 1f;
        float engineVolume = 1f;
        float effectsVolume = 1f;
        volatile float revs=1100, throttle, road, skid, gain, wiper, rate;
        volatile int impacts, splashes;
        int lastImpact,lastSplash;
        float rpm=1100, load, gravel, volume, impact, splash, low, mid, wipe;
        float rpmTarget = 1100, turboLoad, roadRumble;
        volatile float brakeTarget, padTarget;
        float brakeVolume, padVolume;
        BrakeResonator gravelBite, padFriction;
        double sweep, filteredEngine;
        EngineLoop idle, drive, power;

        // Resonant bands excited by surface irregularities, with no repeating tone.
        sealed class BrakeResonator
        {
            readonly double feedback, decay, excitation;
            double previous, older;

            public BrakeResonator(double frequency, double bandwidth, int sampleRate)
            {
                double angle = 2 * Math.PI * frequency / sampleRate;
                double radius = Math.Exp(-Math.PI * bandwidth / sampleRate);
                feedback = 2 * radius * Math.Cos(angle);
                decay = radius * radius;
                excitation = Math.Sin(angle) * Math.Sqrt(2 * (1 - decay));
            }

            public double Process(float noise)
            {
                double sample = feedback * previous - decay * older + excitation * noise;
                older = previous;
                previous = sample;
                return sample;
            }
        }

        // Unity clips are read on the main thread. The mixer only reads mono PCM.
        sealed class EngineLoop
        {
            readonly float[] samples;
            readonly double samplesPerRevolution;
            double cursor;

            public EngineLoop(string resource, double referenceRpm)
            {
                var clip = Resources.Load<AudioClip>(resource);
                if (!clip || clip.channels != 1)
                    throw new InvalidOperationException($"Missing mono engine loop: {resource}");

                samples = new float[clip.samples];
                if (!clip.GetData(samples, 0))
                    throw new InvalidOperationException($"Cannot read engine loop: {resource}");
                samplesPerRevolution = clip.frequency * 60 / referenceRpm;
            }

            public double Read(double revolutions)
            {
                int index = (int)cursor;
                int next = index + 1 == samples.Length ? 0 : index + 1;
                double value = samples[index] + (cursor - index) * (samples[next] - samples[index]);
                cursor = (cursor + revolutions * samplesPerRevolution) % samples.Length;
                return value;
            }
        }
        uint seed = 1985;
        private volatile float hitLevel;
        public void Hit(float strength)
        {
            hitLevel = Mathf.Lerp(.32f,.8f,Mathf.InverseLerp(.4f,1f,strength));
            impacts++;
        }
        public void Splash() => splashes++;

        void Awake()
        {
            car = GetComponent<ArcadeCar>();
            int sampleRate = AudioSettings.outputSampleRate;
            // Reference RPM follows the dominant firing frequency (five pulses per two turns).
            idle = new EngineLoop("QuattroIdle", 1272);
            drive = new EngineLoop("QuattroDrive", 3600);
            power = new EngineLoop("QuattroPower", 6960);
            gravelBite = new BrakeResonator(175, 155, sampleRate);
            padFriction = new BrakeResonator(1420, 48, sampleRate);
            rate = sampleRate;
            var source = GetComponent<AudioSource>();
            source.Stop();
            source.clip = silence = AudioClip.Create("Quattro DSP",4096,1,(int)rate,false);
            source.spatialBlend = 0;
            source.volume = source.pitch = 1;
            source.loop = true;
            source.Play();
            // The engine filter replaces its own source buffer. Mix the tyre sample separately.
            var wheelAudio = new GameObject("Gravel tyres");
            wheelAudio.transform.SetParent(transform,false);
            tyres = wheelAudio.AddComponent<AudioSource>();
            tyres.clip = Resources.Load<AudioClip>("TyreSlip");
            tyres.volume = 0;
            tyres.loop = true;
            tyres.Play();

            var cabin = new GameObject("Cabin rain");
            cabin.transform.SetParent(transform, false);
            rain = cabin.AddComponent<AudioSource>();
            rain.playOnAwake = false;
            rain.clip = Resources.Load<AudioClip>("CabinRain");
            rain.loop = true;
            rain.volume = 0f;
        }
        void Start() => race = FindFirstObjectByType<RaceSession>();
        void Update()
        {
            var state = car.EngineState;
            float musicLevel = MusicSource && MusicSource.isPlaying ? SoundLevels.Music : 0f;
            engineTarget = SoundLevels.Engine * Mathf.Lerp(1f, .70f, musicLevel);
            revs = state.x;
            throttle = state.y;
            road = Mathf.Sqrt(Mathf.Clamp01(car.SpeedKph/180));
            skid = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.95f,state.z*road));
            float speed = car.SpeedKph;
            float moving = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.5f, 9f, speed));
            float braking = car.BrakeSoundLevel * moving;
            brakeTarget = braking * Mathf.Lerp(.35f, 1f, road) * (1 - .45f * skid);
            padTarget = braking * Mathf.Lerp(1f, .22f, Mathf.InverseLerp(12f, 65f, speed)) * (1 - skid);
            gain = Time.timeScale>0 && race && (race.State==RaceState.Running || race.State==RaceState.Countdown)
                ? (race.Radio && race.Radio.VoiceActive ? .42f : 1f) : 0;
            tyres.pitch = Mathf.MoveTowards(tyres.pitch,.86f + .18f*skid + .0012f*car.SpeedKph,Time.unscaledDeltaTime);
            tyres.volume = Mathf.MoveTowards(tyres.volume, .17f*gain*skid*SoundLevels.Effects, Time.unscaledDeltaTime*1.1f);
            float rainTarget = gain > 0f ? .62f * gain * SoundLevels.Effects * race.RainIntensity : 0f;
            rain.volume = Mathf.MoveTowards(rain.volume, rainTarget, Time.unscaledDeltaTime * 2f);
            if (rain.volume > 0f && !rain.isPlaying && rain.clip) rain.Play();
            else if (rain.volume == 0f && rain.isPlaying) rain.Stop();
            wiper = race && race.Wiping ? 1 : 0;
        }
        void OnDestroy() { if (silence) Destroy(silence); }

        static double Crossfade(double from, double to, double position)
        {
            double t = Math.Clamp(position, 0, 1);
            t *= t * (3 - 2 * t);
            return from * Math.Sqrt(1 - t) + to * Math.Sqrt(t);
        }

        double EngineSample(float dt, double cabinFilter)
        {
            double turns = rpm * dt / 60;
            double lowRev = idle.Read(turns);
            double midRev = drive.Read(turns);
            double highRev = power.Read(turns);
            double engine = Crossfade(lowRev, midRev, (rpm - 1500) / 1150);
            engine = Crossfade(engine, highRev, (rpm - 3900) / 1800);

            // The closed throttle softens the intake during shifts and engine braking.
            turboLoad += dt * (load > turboLoad ? 5 : 9) * (load - turboLoad);
            filteredEngine += cabinFilter * (engine - filteredEngine);
            double brightness = .12 + .55 * load + .18 * turboLoad;
            double level = .37 + .32 * load + .12 * turboLoad + .000018 * rpm;
            return level * (filteredEngine + brightness * (engine - filteredEngine));
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (rate<=0) return;
            const double tau = 2*Math.PI;
            float dt = 1/rate;
            float effectsTarget = SoundLevels.Effects;
            double cabinFilter = 1 - Math.Exp(-tau * 520 * dt);
            float rumbleFilter = (float)(1 - Math.Exp(-tau * 105 * dt));
            if (lastImpact!=impacts) { lastImpact=impacts; impact=hitLevel; }
            if (lastSplash!=splashes) { lastSplash=splashes; splash=1; }
            for (int i=0;i<data.Length;i+=channels)
            {
                // Gear changes step the physics RPM instantly. Ease into the pitch change
                // and let the intake reopen gradually when the torque cut ends.
                rpmTarget += (revs - rpmTarget) * dt * 30;
                rpm += (rpmTarget - rpm) * dt * 30;
                load += (throttle - load) * dt * 24;
                gravel += (road-gravel)*dt*20;
                volume += (gain-volume)*dt*50;
                engineVolume += (engineTarget - engineVolume) * dt * 12;
                effectsVolume += (effectsTarget - effectsVolume) * dt * 50;
                wipe += (wiper-wipe)*dt*10;
                sweep = (sweep+dt)%1;
                seed = unchecked(seed*1664525u+1013904223u);
                float noise = seed/2147483648f-1;
                low += .027f*(noise-low);
                mid += .31f*(noise-mid);
                // Keep rolling noise low and let the separate tyre recording handle skids.
                roadRumble += rumbleFilter * (low - roadRumble);
                double surface = gravel * gravel * (.26 * roadRumble);
                // Smooth pedal input and network updates to avoid clicks at either edge.
                brakeVolume += (brakeTarget - brakeVolume) * dt * 30;
                padVolume += (padTarget - padVolume) * dt * 24;
                surface += .085 * brakeVolume * gravelBite.Process(noise)
                    + .026 * padVolume * padFriction.Process(noise);
                double effects = surface
                    + low*(impact*3+splash)
                    +(mid-low)*.5*splash
                    +mid*wipe*.07*Math.Abs(Math.Sin(sweep*tau));
                // Pressure lingers briefly as the throttle closes. Both signals are
                // smoothed per sample, so the valve sound never starts with a hard edge.
                double pressure = Math.Max(0, turboLoad - load);
                double boost = Math.Clamp((rpm - 2500) / 3000, 0, 1);
                double engine = EngineSample(dt, cabinFilter) + .045 * pressure * boost * (mid - low);
                double mix = engineVolume * engine + effectsVolume * effects;
                float sample = volume*(float)(mix/(1+Math.Abs(mix)*.9));
                splash *= 1-dt*4;
                impact *= 1-dt*15;
                for(int c=0;c<channels;c++) data[i+c]=sample;
            }
        }
    }
}
