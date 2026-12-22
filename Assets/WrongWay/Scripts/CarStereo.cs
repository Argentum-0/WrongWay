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
        RaceSession race;
        TMP_Text display;
        AudioSource music;
        AudioClip custom;
        UnityWebRequest request;
        string[] tracks = Array.Empty<string>();
        int station, track, failures;
        bool paused;

        internal void Setup(RaceSession session, TMP_Text screen)
        {
            race = session;
            display = screen;
            music = gameObject.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.volume = .18f;
            display.richText = false;
            display.text = "M  /  OFF";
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
            music.loop = index == 1 || index == 2;
            if (index == 0) { display.text = "M  /  OFF"; return; }
            if (index < 3)
            {
                display.text = index == 1 ? "01 ORCHARD" : "02 RIDGE";
                music.clip = Resources.Load<AudioClip>(index == 1 ? "OrchardFM" : "RidgeFM");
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
                display.text = "MUSIC ERROR";
                tracks = Array.Empty<string>();
                return;
            }
            if (tracks.Length == 0) { display.text = "MUSIC EMPTY"; return; }
            track = 0;
            LoadTrack();
        }

        void LoadTrack()
        {
            Clear();
            string path = tracks[track];
            display.text = "USB  " + (track + 1).ToString("00");
            request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, Format(path));
            request.SendWebRequest();
        }

        void Advance()
        {
            track = (track + 1) % tracks.Length;
            LoadTrack();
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
            if (inactive) return;
            var keys = Keyboard.current;
            if (keys?.mKey.wasPressedThisFrame == true) Tune(station == 0 ? 1 : 0);
            else if (keys?.nKey.wasPressedThisFrame == true) Tune(station % 3 + 1);
            else if (station == 3 && tracks.Length > 0 && keys?.bKey.wasPressedThisFrame == true)
            {
                failures = 0;
                Advance();
            }
            float target = race.Radio && race.Radio.VoiceActive ? .035f : .18f;
            music.volume = Mathf.MoveTowards(music.volume, target, Time.deltaTime * 1.6f);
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
                    else { Clear(); display.text = "BAD TRACKS"; }
                    return;
                }
                failures = 0;
                music.clip = custom;
                music.Play();
            }
            else if (custom && !music.isPlaying) Advance();
        }

        void OnDestroy()
        {
            request?.Dispose();
            if (custom) Destroy(custom);
        }
    }
}
