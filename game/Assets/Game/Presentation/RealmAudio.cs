using System.Collections.Generic;
using UnityEngine;

namespace LivingNation.Presentation
{
    // Plays the game's sounds and cross-fades its music. It never reads or changes the simulation.
    // Clips are made by tools/soundsmith.mjs and loaded from Resources/Sound.
    public sealed class RealmAudio
    {
        private const string PrefMusic = "LN_MusicLevel", PrefEffects = "LN_EffectsLevel";
        private const int Voices = 12;
        private const float FadeSeconds = 2.2f, MinimumTrackSeconds = 6f;
        private static readonly float[] Levels = { 0f, 0.35f, 0.65f, 1f };
        private static readonly string[] LevelNames = { "꺼짐", "작게", "보통", "크게" };

        private readonly AudioSource[] voices = new AudioSource[Voices];
        private readonly AudioSource[] decks = new AudioSource[2];
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        private int nextVoice, deck;
        private float trackSince = float.NegativeInfinity;

        public int MusicLevel { get; private set; }
        public int EffectsLevel { get; private set; }
        public string CurrentTrack { get; private set; }
        public string LastEffect { get; private set; }

        public RealmAudio(GameObject host)
        {
            MusicLevel = Mathf.Clamp(PlayerPrefs.GetInt(PrefMusic, 2), 0, Levels.Length - 1);
            EffectsLevel = Mathf.Clamp(PlayerPrefs.GetInt(PrefEffects, 2), 0, Levels.Length - 1);
            var root = new GameObject("Audio");
            root.transform.SetParent(host.transform, false);
            // Every sound is 2D, so one listener anywhere is enough for both camera views.
            root.AddComponent<AudioListener>();
            // Screenshot runs open the game unattended; they must not make noise on the desktop.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-capture") >= 0) AudioListener.volume = 0f;
            for (int i = 0; i < Voices; i++) voices[i] = Source(root, false);
            for (int i = 0; i < decks.Length; i++) decks[i] = Source(root, true);
        }

        private static AudioSource Source(GameObject root, bool loop)
        {
            var s = root.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.loop = loop;
            s.volume = 0f;
            return s;
        }

        public static string LevelName(int level) { return LevelNames[level]; }

        public void CycleMusic()
        {
            MusicLevel = (MusicLevel + 1) % Levels.Length;
            PlayerPrefs.SetInt(PrefMusic, MusicLevel);
            PlayerPrefs.Save();
        }

        public void CycleEffects()
        {
            EffectsLevel = (EffectsLevel + 1) % Levels.Length;
            PlayerPrefs.SetInt(PrefEffects, EffectsLevel);
            PlayerPrefs.Save();
        }

        public AudioClip Clip(string name)
        {
            AudioClip clip;
            if (!clips.TryGetValue(name, out clip))
            {
                clip = Resources.Load<AudioClip>("Sound/" + name);
                if (clip == null) Debug.LogError("Missing sound: Sound/" + name);
                clips.Add(name, clip);
            }
            return clip;
        }

        // The same effect cannot repeat within `gap` seconds, so a crowded battle stays readable.
        public bool Play(string name, float now, float volume = 1f, float gap = 0.08f, float pan = 0f, float pitch = 1f)
        {
            float last;
            if (EffectsLevel == 0 || (lastPlayed.TryGetValue(name, out last) && now - last < gap)) return false;
            AudioClip clip = Clip(name);
            if (clip == null) return false;
            lastPlayed[name] = now;
            LastEffect = name;
            AudioSource s = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            s.Stop();
            s.clip = clip;
            s.volume = volume * Levels[EffectsLevel];
            s.panStereo = Mathf.Clamp(pan, -0.7f, 0.7f);
            s.pitch = pitch;
            s.Play();
            return true;
        }

        // `track` is the music wanted now; null fades to silence. Short changes of mind do not switch it.
        public void Tick(string track, float now, float dt, float duck)
        {
            if (track != CurrentTrack && (track == null || CurrentTrack == null || now - trackSince >= MinimumTrackSeconds))
            {
                CurrentTrack = track;
                trackSince = now;
                deck = 1 - deck;
                decks[deck].Stop();
                decks[deck].volume = 0f;
                decks[deck].clip = track == null ? null : Clip(track);
                if (decks[deck].clip != null) decks[deck].Play();
            }
            float full = 0.5f * Levels[MusicLevel] * duck, step = dt / FadeSeconds;
            for (int i = 0; i < decks.Length; i++)
            {
                AudioSource d = decks[i];
                d.volume = Mathf.MoveTowards(d.volume, i == deck && CurrentTrack != null ? full : 0f, step);
                if (i != deck && d.isPlaying && d.volume <= 0f) d.Stop();
            }
        }
    }
}
