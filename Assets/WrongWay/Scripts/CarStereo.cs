using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;

namespace WrongWay
{
    internal sealed class CarStereo : MonoBehaviour
    {
        const float MusicVolume = .60f;
        const float VoiceOverVolume = .035f;
        float radioLevel = MusicVolume;
        static readonly string[] Stations = { "Orchard", "Ridge", "Gravel", "Aurora", "Pines" };
        static int UsbStation => Stations.Length + 1;
        RaceSession race;
        TMP_Text display;
        AudioSource music;
        AudioClip custom;
        UnityWebRequest request;
        string[] tracks = Array.Empty<string>();
        int station, track, failures;
        bool paused;
        NavigatorMusic receiver;
        bool mutedDriver, sending, followingDriver;
        internal byte StationIndex => (byte)station;
        internal int PlaybackFrame => station > 0 && station < UsbStation && music.clip ? music.timeSamples : 0;
        string localLabel = "M  /  OFF";
        readonly byte[] packet = new byte[NavigatorMusic.PacketBytes];
        float[] pcm;
        int nextFrame;

        internal void Setup(RaceSession session, TMP_Text screen)
        {
            race = session;
            display = screen;
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.volume = radioLevel * SoundLevels.Music;
            race.car.Sound.MusicSource = music;
            display.richText = false;
            display.text = localLabel;
            if (CoopSession.Current && CoopSession.Current.Online)
                CoopSession.Current.Stereo = this;
            if (race.car.Replica)
            {
                var speaker = new GameObject("Driver USB");
                speaker.transform.SetParent(transform, false);
                receiver = speaker.AddComponent<NavigatorMusic>();
                CoopSession.Current.MusicReceiver = receiver;
            }
        }

        static AudioType Format(string path) => Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".wav" => AudioType.WAV,
            ".ogg" => AudioType.OGGVORBIS,
            ".mp3" => AudioType.MPEG,
            _ => AudioType.UNKNOWN
        };

        void Clear()
        {
            StopBroadcast();
            request?.Dispose();
            request = null;
            music.Stop();
            music.clip = null;
            if (custom) Destroy(custom);
            custom = null;
        }

        void Tune(int index)
        {
            Clear();
            station = index;
            failures = 0;
            music.loop = index > 0 && index < UsbStation;
            if (index == 0) { localLabel = "M  /  OFF"; return; }
            if (index < UsbStation)
            {
                string name = Stations[index - 1];
                localLabel = $"{index:00} {name.ToUpperInvariant()}";
                music.clip = Resources.Load<AudioClip>(name + "FM");
                music.Play();
                return;
            }
            try
            {
                var folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Music"));
                Directory.CreateDirectory(folder);
                tracks = Directory.GetFiles(folder).Where(p => Format(p) != AudioType.UNKNOWN)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                localLabel = "MUSIC ERROR";
                tracks = Array.Empty<string>();
                return;
            }
            if (tracks.Length == 0) { localLabel = "MUSIC EMPTY"; return; }
            track = 0;
            LoadTrack();
        }

        internal void FollowDriver(byte index, int frame)
        {
            if (!receiver || index > UsbStation || frame < 0) return;
            bool changed = !followingDriver || station != index;
            followingDriver = true;
            if (changed)
            {
                if (index == UsbStation)
                {
                    // The passenger receives USB audio over the network, never from their folder.
                    Clear();
                    station = index;
                    localLabel = "DRIVER USB";
                }
                else
                {
                    if (receiver.Active) receiver.StopStream();
                    Tune(index);
                    if (paused) music.Pause();
                }
            }
            if (index == 0 || index == UsbStation || paused || !music.clip) return;
            int length = music.clip.samples;
            if (frame >= length) return;
            // Compare across the loop boundary too, so normal network jitter won't cause seeks.
            int difference = Math.Abs(music.timeSamples - frame);
            int drift = Math.Min(difference, length - difference);
            if (changed || drift > music.clip.frequency * .15f)
                music.timeSamples = frame;
        }

        void LoadTrack()
        {
            Clear();
            string path = tracks[track];
            localLabel = "USB  " + (track + 1).ToString("00");
            request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, Format(path));
            request.SendWebRequest();
        }

        void Advance()
        {
            track = (track + 1) % tracks.Length;
            LoadTrack();
        }

        void StopBroadcast()
        {
            if (sending && CoopSession.Current) CoopSession.Current.SendMusic(null);
            sending = false;
            nextFrame = 0;
        }

        void Broadcast(CoopSession session)
        {
            // Read only the driver's decoded USB clip. Keep a small lead over playback
            // so the passenger can buffer jitter without accumulating a growing delay.
            int frames = custom.frequency / 50;
            int channels = custom.channels;
            int now = music.timeSamples;
            int end = Mathf.Min(custom.samples, now + 5 * frames);
            if (pcm == null || pcm.Length != frames * channels) pcm = new float[frames * channels];
            if (nextFrame < now - frames * 2) nextFrame = now;
            while (nextFrame < end)
            {
                if (!custom.GetData(pcm, nextFrame)) return;
                int valid = Mathf.Min(frames, custom.samples - nextFrame);
                for (int i = 0; i < NavigatorMusic.Frames; i++)
                {
                    int start = i * frames / NavigatorMusic.Frames;
                    int limit = Math.Max(start + 1, (i + 1) * frames / NavigatorMusic.Frames);
                    float sum = 0;
                    for (int j = start * channels; j < Math.Min(valid, limit) * channels; j++)
                        sum += pcm[j];
                    float mono = sum / ((limit - start) * channels);
                    int value = Mathf.RoundToInt(Mathf.Clamp(mono, -1, 1) * 32767);
                    packet[2*i] = (byte)(value & 255);
                    packet[2*i+1] = (byte)((value >> 8) & 255);
                }
                session.SendMusic(packet);
                sending = true;
                nextFrame += frames;
            }
        }

        void Update()
        {
            if (!race) return;
            bool inactive = race.State != RaceState.Running && race.State != RaceState.Countdown;
            if (paused != inactive)
            {
                paused = inactive;
                if (paused) music.Pause(); else music.UnPause();
            }
            var session = CoopSession.Current;
            bool online = session && session.Online;
            if (receiver && receiver.Active && (inactive || !online)) receiver.StopStream();
            if (inactive)
            {
                StopBroadcast();
                return;
            }
            var keys = Keyboard.current;
            if (receiver && (followingDriver || receiver.Active))
            {
                if ((station != 0 || receiver.Active) && keys?.mKey.wasPressedThisFrame == true)
                    mutedDriver = !mutedDriver;
            }
            else if (keys?.mKey.wasPressedThisFrame == true) Tune(station == 0 ? 1 : 0);
            else if (keys?.nKey.wasPressedThisFrame == true) Tune(station % UsbStation + 1);
            else if (station == UsbStation && tracks.Length > 0 && keys?.bKey.wasPressedThisFrame == true)
            {
                failures = 0;
                Advance();
            }
            bool speaking = race.Radio && race.Radio.VoiceActive;
            float target = speaking ? VoiceOverVolume : MusicVolume;
            float fadeSeconds = speaking ? .09f : .35f;
            float step = (MusicVolume - VoiceOverVolume) * Time.deltaTime / fadeSeconds;
            radioLevel = Mathf.MoveTowards(radioLevel, target, step);
            music.volume = radioLevel * SoundLevels.Music;
            if (request != null)
            {
                if (!request.isDone) return;
                if (request.result == UnityWebRequest.Result.Success)
                    custom = DownloadHandlerAudioClip.GetContent(request);
                request.Dispose();
                request = null;
                if (!custom || custom.samples == 0)
                {
                    if (++failures < tracks.Length) Advance();
                    else { Clear(); localLabel = "BAD TRACKS"; }
                    return;
                }
                failures = 0;
                music.clip = custom;
                music.Play();
            }
            else if (custom && !music.isPlaying) Advance();
        }

        void LateUpdate()
        {
            if (!race || paused) return;
            var session = CoopSession.Current;
            if (!receiver)
            {
                if (custom && music.isPlaying && session && session.Online && !session.WaitingForTrack)
                    Broadcast(session);
                else if (sending) StopBroadcast();
            }
            else
            {
                if (receiver.Active && followingDriver && station != UsbStation) receiver.StopStream();
                if (receiver.Active) receiver.PlayAt(mutedDriver ? 0 : music.volume);
                bool muted = mutedDriver && (followingDriver || receiver.Active);
                music.mute = receiver.Active || muted;
                race.car.Sound.MusicSource = muted ? null : (receiver.Active ? receiver.Speaker : music);
            }
            string label = receiver && receiver.Active ? "DRIVER USB" : localLabel;
            display.text = music.mute && mutedDriver && (station != 0 || receiver.Active) ? "M  /  MUTE" : label;
        }

        void OnDestroy()
        {
            StopBroadcast();
            if (CoopSession.Current && CoopSession.Current.Stereo == this)
                CoopSession.Current.Stereo = null;
            if (CoopSession.Current && CoopSession.Current.MusicReceiver == receiver)
                CoopSession.Current.MusicReceiver = null;
            request?.Dispose();
            if (custom) Destroy(custom);
        }
    }
}
