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
        volatile float revs=1100, throttle, road, skid, gain, wiper, rate;
        volatile int impacts, splashes;
        int lastImpact,lastSplash;
        float rpm=1100, load, gravel, slide, volume, hiss, impact, splash, low, mid, stone, wipe;
        double phase, turbo, sweep;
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
            rate = AudioSettings.outputSampleRate;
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
        }
        void Start() => race = FindFirstObjectByType<RaceSession>();
        void Update()
        {
            var state = car.EngineState;
            revs = state.x;
            throttle = state.y;
            road = Mathf.Sqrt(Mathf.Clamp01(car.SpeedKph/180));
            skid = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.95f,state.z*road));
            gain = Time.timeScale>0 && race && (race.State==RaceState.Running || race.State==RaceState.Countdown)
                ? (race.Radio && race.Radio.VoiceActive ? .42f : 1f) : 0;
            tyres.pitch = Mathf.MoveTowards(tyres.pitch,.86f + .18f*skid + .0012f*car.SpeedKph,Time.unscaledDeltaTime);
            tyres.volume = Mathf.MoveTowards(tyres.volume, .17f*gain*skid, Time.unscaledDeltaTime*1.1f);
            wiper = race && race.Wiping ? 1 : 0;
        }
        void OnDestroy() { if (silence) Destroy(silence); }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (rate<=0) return;
            const double tau = 2*Math.PI;
            float dt = 1/rate;
            if (lastImpact!=impacts) { lastImpact=impacts; impact=hitLevel; }
            if (lastSplash!=splashes) { lastSplash=splashes; splash=1; }
            if (throttle<.2f && load>.85f && rpm>3900) hiss=.24f;
            for (int i=0;i<data.Length;i+=channels)
            {
                rpm += (revs-rpm)*dt*22;
                load += (throttle-load)*dt*48;
                gravel += (road-gravel)*dt*20;
                slide += (skid-slide)*dt*26;
                volume += (gain-volume)*dt*50;
                wipe += (wiper-wipe)*dt*10;
                phase = (phase+rpm*dt/120)%1;
                turbo = (turbo+(700+rpm*.19)*dt)%1;
                sweep = (sweep+dt)%1;
                seed = unchecked(seed*1664525u+1013904223u);
                float noise = seed/2147483648f-1;
                low += .027f*(noise-low);
                mid += .31f*(noise-mid);
                if (noise>.999f && gravel>.1f) stone=.34f;
                double cycle = tau*phase;
                // Five exhaust pulses per two crank revolutions, with unequal pulse strengths.
                double exhaust = Math.Sin(5*cycle)+.42*Math.Sin(10*cycle+.5)+.2*Math.Sin(15*cycle)
                    +.32*Math.Sin(2*cycle)+.22*Math.Sin(3*cycle)+.16*Math.Sin(7*cycle);
                double mix = (.065+.08*load+rpm*.000004)*exhaust
                    +load*rpm*.000003*Math.Sin(turbo*tau)
                    +(noise-mid)*hiss + low*(gravel*.75+impact*3+splash)
                    +(mid-low)*(.12*gravel+stone*gravel+.25*slide+.5*splash+.1*load)
                    +mid*wipe*.14*Math.Abs(Math.Sin(sweep*tau));
                float sample = volume*(float)(mix/(1+Math.Abs(mix)*.9));
                hiss *= 1-dt*10;
                stone *= 1-dt*380;
                splash *= 1-dt*4;
                impact *= 1-dt*15;
                for(int c=0;c<channels;c++) data[i+c]=sample;
            }
        }
    }
}
