using System.Threading.Tasks;
using UnityEngine;
using Volleyball.Core;
using Volleyball.Places;
using Volleyball.Screens;

namespace Volleyball.Game
{
    public enum MusicTime { Menu, BetweenPoints, Paused, Rally }

    /// <summary>
    /// Hits, the whistle and the surroundings are made in code. The songs are files, written by Tools/Music.
    /// Music plays in the menus and between points. During a rally there's only the game and the birds.
    /// </summary>
    public class Sounds
    {
        static readonly string[] MatchSongs = { "low_tide", "island_time" };
        const string MenuSong = "golden_hour";

        readonly AudioSource source, around, music;
        readonly SoundLevels levels;
        MusicTime time;
        string song;
        int nextSong;
        bool musicHeld;
        Task<float[]> working;
        Place place;
        readonly AudioClip hit, whistle;

        public Sounds(GameObject owner, SoundLevels levels)
        {
            this.levels = levels;
            // Turning up the game's own sounds plays one, to hear how loud it is now.
            levels.Changed += kind => { if (kind == SoundKind.Game) Hit(0.6f); };
            music = owner.AddComponent<AudioSource>();
            music.spatialBlend = 0;
            music.volume = 0;
            nextSong = Random.Range(0, MatchSongs.Length);
            source = owner.AddComponent<AudioSource>();
            source.spatialBlend = 0;
            around = owner.AddComponent<AudioSource>();
            around.spatialBlend = 0;
            around.loop = true;
            around.volume = 0;
            var random = new System.Random(2);
            hit = Clip("Hit", 0.14f, t =>
                (Mathf.Sin(2 * Mathf.PI * (170 - 400 * t) * t) * 0.8f + ((float)random.NextDouble() - 0.5f) * 0.5f)
                * Mathf.Exp(-32 * t));
            whistle = Clip("Whistle", 0.35f, t =>
                Mathf.Sin(2 * Mathf.PI * 2300 * t + 3 * Mathf.Sin(2 * Mathf.PI * 28 * t))
                * 0.3f * Mathf.Clamp01(t * 40) * Mathf.Clamp01((0.35f - t) * 20));
        }

        /// <summary>Changes the quiet sound of the surroundings.</summary>
        public void Surround(Place kind)
        {
            place = kind;
            working = Task.Run(() => Ambience.Of(kind));
        }

        /// <summary>Call every frame. The old sound fades out, and the new one fades in once it's ready.</summary>
        public void Update()
        {
            UpdateMusic();
            float loudness = 0.22f * levels.Loudness(SoundKind.Background);
            if (working == null)
            {
                around.volume = Mathf.MoveTowards(around.volume, loudness, Time.unscaledDeltaTime * 0.3f);
                return;
            }
            around.volume = Mathf.MoveTowards(around.volume, 0, Time.unscaledDeltaTime * 0.5f);
            if (!working.IsCompleted || around.volume > 0) return;
            if (around.clip != null) Object.Destroy(around.clip);
            float[] data = working.Result;
            working = null;
            around.clip = AudioClip.Create(place.ToString(), data.Length / Ambience.Ears, Ambience.Ears, Ambience.Rate, false);
            around.clip.SetData(data, 0);
            around.Play();
        }

        /// <summary>Call every frame with what is going on.</summary>
        public void SetTime(MusicTime now) => time = now;

        void UpdateMusic()
        {
            float loudness = time == MusicTime.Menu ? 0.34f : time == MusicTime.BetweenPoints ? 0.24f : time == MusicTime.Paused ? 0.17f : 0;
            loudness *= levels.Loudness(SoundKind.Music);
            bool wrongSong = song == null || (time == MusicTime.Menu) != (song == MenuSong);
            if (wrongSong) loudness = 0;
            music.volume = Mathf.MoveTowards(music.volume, loudness, Time.unscaledDeltaTime * (loudness > music.volume ? 0.30f : 0.22f));
            if (music.volume > 0)
            {
                if (musicHeld) music.UnPause();
                musicHeld = false;
                // One song after another
                if (!music.isPlaying) Play(time == MusicTime.Menu ? MenuSong : MatchSongs[nextSong++ % MatchSongs.Length]);
            }
            else if (wrongSong && time != MusicTime.Rally)
            {
                Play(time == MusicTime.Menu ? MenuSong : MatchSongs[nextSong++ % MatchSongs.Length]);
            }
            else if (!musicHeld)
            {
                // Quiet, so it waits where it was.
                music.Pause();
                musicHeld = true;
            }
        }

        void Play(string name)
        {
            song = name;
            music.clip = Resources.Load<AudioClip>("Music/" + name);
            music.Play();
            musicHeld = false;
        }

        public void Hit(float strength)
        {
            source.pitch = Mathf.Lerp(0.85f, 1.25f, strength);
            source.PlayOneShot(hit, Mathf.Lerp(0.35f, 1f, strength) * levels.Loudness(SoundKind.Game));
        }

        public void Whistle()
        {
            source.pitch = 1;
            source.PlayOneShot(whistle, 0.4f * levels.Loudness(SoundKind.Game));
        }

        static AudioClip Clip(string name, float seconds, System.Func<float, float> wave)
        {
            const int rate = 44100;
            var data = new float[(int)(seconds * rate)];
            for (int i = 0; i < data.Length; i++) data[i] = wave(i / (float)rate);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
