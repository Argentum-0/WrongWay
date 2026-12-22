using System;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WrongWay
{
    // One instance per co-op stage. No microphone is opened on joining a room.
    [RequireComponent(typeof(AudioSource))]
    public sealed class CrewRadio : MonoBehaviour
    {
        readonly RadioMixer mixer=new();
        readonly byte[] encoded=new byte[RadioCodec.Samples];
        byte[] incoming=new byte[RadioCodec.Samples];
        AudioClip capture, silence;
        AudioSource speaker;
        float[] samples;
        int cursor, frames, outputRate;
        float pressedAt, lastRead, lastReceive, errorUntil;
        bool talking, receiving, blocked, stopped;
        internal bool VoiceActive => talking || receiving;
        int lastDrop, lastBump;
        RaceSession race;
        TMP_Text hint;
        string controls;
#if !PAIR_CHECK
        const string device=null; // Unity's default input device.
#endif

        internal void Setup(RaceSession session, TMP_Text label)
        {
            race=session;
            hint=label;
            controls=hint ? hint.text : "";
            outputRate=AudioSettings.outputSampleRate;
            speaker=GetComponent<AudioSource>();
            speaker.playOnAwake=false;
            speaker.spatialBlend=0;
            speaker.priority=8;
            speaker.loop=true;
            silence=AudioClip.Create("Radio carrier",16000,1,16000,false);
            speaker.clip=silence;
            speaker.Play();
            Status();
        }

        void Status()
        {
            if (!hint) return;
            string state=errorUntil>Time.unscaledTime ? "<color=#ff9060>MIC UNAVAILABLE</color>" :
                talking ? "<color=#ffbe48>RADIO TX</color>" : receiving ? "<color=#87efcf>RADIO RX</color>" : "HOLD V RADIO";
            hint.text=controls+"    "+state;
        }

        void OnAudioFilterRead(float[] data,int channels)
        {
            int rate=outputRate;
            if (rate<=0) return;
            mixer.Render(data,channels,rate);
#if PAIR_CHECK
            Monitor(data,channels,rate);
            Array.Clear(data,0,data.Length);
#endif
        }

        internal void Receive(FastBufferReader reader)
        {
            if (stopped || !race || !Live) return;
            int length=reader.Length-reader.Position;
            if (length!=RadioCodec.Header && length!=RadioCodec.Header+RadioCodec.Samples) return;
            reader.ReadValueSafe(out uint sequence);
            bool audio=length>RadioCodec.Header;
            if (audio) reader.ReadBytesSafe(ref incoming,RadioCodec.Samples);
            if (!mixer.Accept(sequence,audio ? incoming : null)) return;
            lastReceive=Time.unscaledTime;
            if (receiving!=audio) { receiving=audio; Status(); }
#if PAIR_CHECK
            if (audio) received++;
#endif
        }

        bool Live => race.State==RaceState.Countdown || race.State==RaceState.Running;

        void Update()
        {
            if (stopped || !race) return;
            var session=CoopSession.Current;
            if (!session || !session.Online || !Live) { Shutdown(); return; }
            if (lastDrop!=race.DropId) { lastDrop=race.DropId; mixer.Disturb(true); }
            if (lastBump!=race.BumpId) { lastBump=race.BumpId; mixer.Disturb(false); }
            if (receiving && Time.unscaledTime-lastReceive>.27f)
            {
                receiving=false;
                mixer.Timeout();
                Status();
            }
            if (errorUntil>0 && Time.unscaledTime>=errorUntil) { errorUntil=0; Status(); }
#if PAIR_CHECK
            bool held=TestSource();
#else
            if (!Application.isFocused) { Release(); return; }
            bool held=Keyboard.current?.vKey.isPressed==true;
#endif
            if (!held) { blocked=false; Release(); return; }
            if (blocked) return;
            try
            {
                if (!talking) StartCapture();
                if (capture) Drain();
            }
            catch (Exception e)
            {
                Debug.LogWarning("Radio input unavailable: "+e.GetType().Name);
                Fail();
            }
        }

        void StartCapture()
        {
#if PAIR_CHECK
            // Feed a looping clip through the same GetData and resampling path as live capture.
            capture=AudioClip.Create("Radio test input",48000,2,48000,false);
            var tone=new float[96000];
            for(int i=0;i<48000;i++)
                tone[2*i]=tone[2*i+1]=.27f*Mathf.Sin(2*Mathf.PI*(race.car.Replica ? 950 : 550)*i/48000);
            capture.SetData(tone,0);
#else
            if (Microphone.devices.Length==0) { Fail(); return; }

            Microphone.GetDeviceCaps(device,out int min,out int max);
            int hz=max>0 ? Mathf.Clamp(RadioCodec.Rate,min,max) : RadioCodec.Rate;
            capture=Microphone.Start(device,true,1,hz);
#endif
            if (!capture) { Fail(); return; }
            frames=capture.frequency/50;
            int n=frames*capture.channels;
            if (samples==null || samples.Length!=n) samples=new float[n];
            cursor=0;
            pressedAt=lastRead=Time.unscaledTime;
            Begin();
        }

        void Begin()
        {
            errorUntil=0;
            talking=true;
            mixer.Click(true);
            Status();
        }

        void Drain()
        {
#if PAIR_CHECK
            int head=(int)((Time.unscaledTime-pressedAt)*capture.frequency)%capture.samples;
#else
            int head=Microphone.GetPosition(device);
            if (head<0 || (Time.unscaledTime-pressedAt>1 && !Microphone.IsRecording(device)))
            {
                Fail();
                return;
            }
#endif
            int available=(head-cursor+capture.samples)%capture.samples;
            if (available<frames)
            {
                if (Time.unscaledTime-lastRead>1.5f) Fail();
                return;
            }
            // After a stall prefer recent speech to a burst of stale audio.
            if (available>frames*5) cursor=(head-frames*3+capture.samples)%capture.samples;
            while ((head-cursor+capture.samples)%capture.samples>=frames)
            {
                if (!capture.GetData(samples,cursor)) { Fail(); return; }
                Transmit(samples,capture.channels);
                cursor=(cursor+frames)%capture.samples;
                lastRead=Time.unscaledTime;
            }
        }

        void Transmit(float[] frame,int channels)
        {
            RadioCodec.Encode(frame,channels,encoded);
            CoopSession.Current.SendRadio(encoded);
#if PAIR_CHECK
            sent++;
#endif
        }

        void Fail()
        {
            blocked=true;
            Release();
            errorUntil=Time.unscaledTime+3;
            Status();
        }

        void Release()
        {
            if (capture)
            {
#if !PAIR_CHECK
                try { Microphone.End(device); }
                catch (Exception e) { Debug.LogWarning("Radio device disconnected: "+e.GetType().Name); }
#endif
                Destroy(capture);
                capture=null;
            }
            if (!talking) return;
            talking=false;
            mixer.Click(false);
            if (CoopSession.Current) CoopSession.Current.SendRadio(null);
            Status();
        }

        void OnApplicationFocus(bool focused)
        {
#if !PAIR_CHECK
            if (!focused) { blocked=true; Release(); }
#endif
        }

        internal void Shutdown()
        {
            if (stopped) return;
            stopped=true;
            Release();
            if (speaker) speaker.Stop();
            if (hint) hint.text=controls;
        }

        void OnDisable() => Shutdown();
        void OnDestroy() { Shutdown(); if (silence) Destroy(silence); }

#if PAIR_CHECK
        // Exercise the real network and audio thread without opening a microphone.
        readonly bool testRadio=Array.IndexOf(Environment.GetCommandLineArgs(),"-radio")>=0;
        int received, sent, rendered, crossings;
        float prior;
        double energy;
        volatile bool measuring;
        bool reported;
        void Monitor(float[] data,int channels,int rate)
        {
            if (!measuring) return;
            for(int i=0;i<data.Length;i+=channels)
            {
                if (prior<0 && data[i]>=0) crossings++;
                energy+=data[i]*data[i];
                prior=data[i];
                rendered++;
            }
        }
        bool TestSource()
        {
            if (!testRadio) return false;
            float t=race.Elapsed;
            measuring=t>1.4f && t<3.6f;
            if (t>5 && !reported)
            {
                reported=true;
                Debug.Log($"RADIO sent={sent} received={received} samples={rendered} Hz={crossings*(double)outputRate/Math.Max(1,rendered):F1} RMS={Math.Sqrt(energy/Math.Max(1,rendered)):F3} idle={!talking && !receiving}");
            }
            return t>=.6f && t<4.2f;
        }
#endif
    }
}
