using System;
using Unity.Netcode;
using UnityEngine;

namespace WrongWay
{
    // A short, in-memory playout buffer. Each datagram carries 20 ms of mono PCM.
    [RequireComponent(typeof(AudioSource))]
    internal sealed class NavigatorMusic : MonoBehaviour
    {
        const int Rate = 24000;
        internal const int Frames = Rate / 50;
        internal const int PacketBytes = Frames * sizeof(short);
        const int Capacity = 16;
        const int Prebuffer = 5;
        byte[] incoming = new byte[PacketBytes];
        readonly float[] samples = new float[Capacity * Frames];
        readonly uint[] tags = new uint[Capacity];
        readonly bool[] filled = new bool[Capacity];
        uint first, latest;
        bool started, buffering, haveSequence;
        double position, step;
        float lastArrival;
        volatile float targetVolume;
        float volume;
        AudioClip silence;
        internal AudioSource Speaker { get; private set; }
        internal bool Active => started;

        void Awake()
        {
            step = (double)Rate / AudioSettings.outputSampleRate;
            Speaker = GetComponent<AudioSource>();
            Speaker.loop = true;
            Speaker.playOnAwake = false;
            silence = AudioClip.Create("Driver USB", 4096, 1, Rate, false);
            Speaker.clip = silence;
        }

        internal void Receive(FastBufferReader reader)
        {
            int length = reader.Length - reader.Position;
            if (length != sizeof(uint) && length != sizeof(uint) + PacketBytes) return;
            reader.ReadValueSafe(out uint sequence);
            int delta = unchecked((int)(sequence - latest));
            if (length == sizeof(uint))
            {
                if (haveSequence && delta <= 0) return;
                latest = sequence;
                haveSequence = true;
                StopStream();
                return;
            }
            if (!started && haveSequence && delta <= 0) return;
            reader.ReadBytesSafe(ref incoming, PacketBytes);
            lock (samples)
            {
                int ahead = unchecked((int)(sequence - first));
                if (started && ahead < 0) return;
                if (!started || ahead >= Capacity)
                {
                    Array.Clear(filled, 0, filled.Length);
                    first = sequence;
                    position = 0;
                    buffering = true;
                }
                if (!started || delta > 0) latest = sequence;
                haveSequence = true;
                int slot = (int)(sequence % Capacity);
                for (int i = 0; i < Frames; i++)
                {
                    short value = unchecked((short)(incoming[2*i] | incoming[2*i+1] << 8));
                    samples[slot * Frames + i] = value / 32768f;
                }
                tags[slot] = sequence;
                filled[slot] = true;
                started = true;
                lastArrival = Time.unscaledTime;
            }
        }

        internal void StopStream()
        {
            lock (samples) started = false;
            Speaker.Stop();
        }

        internal void PlayAt(float volume)
        {
            if (Time.unscaledTime - lastArrival > .45f)
            {
                StopStream();
                return;
            }
            targetVolume = volume;
            if (!Speaker.isPlaying) Speaker.Play();
        }

        float Sample(uint sequence, int offset)
        {
            int slot = (int)(sequence % Capacity);
            return filled[slot] && tags[slot] == sequence ? samples[slot * Frames + offset] : 0;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            Array.Clear(data, 0, data.Length);
            lock (samples)
            {
                if (!started || (buffering && unchecked((int)(latest - first)) < Prebuffer - 1)) return;
                buffering = false;
                for (int i = 0; i < data.Length; i += channels)
                {
                    int index = (int)position;
                    float a = Sample(first, index);
                    float b = index + 1 < Frames ? Sample(first, index + 1) : Sample(unchecked(first + 1), 0);
                    volume += (targetVolume - volume) * (float)(step / 240);
                    float value = volume * (a + (b - a) * (float)(position - index));
                    for (int c = 0; c < channels; c++) data[i + c] = value;
                    position += step;
                    if (position < Frames) continue;
                    position -= Frames;
                    buffering = first == latest;
                    first = unchecked(first + 1);
                    if (buffering) break;
                }
            }
        }

        void OnDestroy()
        {
            if (silence) Destroy(silence);
        }
    }
}
