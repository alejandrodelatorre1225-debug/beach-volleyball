using System.Threading.Tasks;
using UnityEngine;
using Volleyball.Core;
using Volleyball.Places;

namespace Volleyball.Game
{
    /// <summary>All sounds are made in code, so the game needs no audio files.</summary>
    public class Sounds
    {
        readonly AudioSource source, around;
        Task<float[]> working;
        Place place;
        readonly AudioClip hit, whistle;

        public Sounds(GameObject owner)
        {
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
            const float loudness = 0.22f;
            if (working == null)
            {
                around.volume = Mathf.MoveTowards(around.volume, loudness, Time.unscaledDeltaTime * 0.15f);
                return;
            }
            around.volume = Mathf.MoveTowards(around.volume, 0, Time.unscaledDeltaTime * 0.5f);
            if (!working.IsCompleted || around.volume > 0) return;
            if (around.clip != null) Object.Destroy(around.clip);
            float[] data = working.Result;
            working = null;
            around.clip = AudioClip.Create(place.ToString(), data.Length, 1, Ambience.Rate, false);
            around.clip.SetData(data, 0);
            around.Play();
        }

        public void Hit(float strength)
        {
            source.pitch = Mathf.Lerp(0.85f, 1.25f, strength);
            source.PlayOneShot(hit, Mathf.Lerp(0.35f, 1f, strength));
        }

        public void Whistle()
        {
            source.pitch = 1;
            source.PlayOneShot(whistle, 0.4f);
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
