using System;
using System.IO;
using UnityEngine;

namespace Volleyball.Game
{
    /// <summary>Keeps everything the game would play, and plays silence instead. The self-test uses it to check the mix without bothering anyone.</summary>
    public class SoundRecorder : MonoBehaviour
    {
        readonly MemoryStream heard = new MemoryStream();
        int channels = 2;

        public int Rate { get; private set; }
        /// <summary>Seconds recorded so far.</summary>
        public float Length { get { lock (heard) return heard.Length / 2f / channels / Rate; } }

        void Awake() => Rate = AudioSettings.outputSampleRate;

        // Unity calls this on the sound thread, on the object that listens.
        void OnAudioFilterRead(float[] data, int count)
        {
            var bytes = new byte[data.Length * 2];
            for (int i = 0; i < data.Length; i++)
            {
                short value = (short)(Math.Clamp(data[i], -1f, 1f) * 32767);
                bytes[i * 2] = (byte)value;
                bytes[i * 2 + 1] = (byte)(value >> 8);
                data[i] = 0;
            }
            lock (heard)
            {
                channels = count;
                heard.Write(bytes, 0, bytes.Length);
            }
        }

        /// <summary>Writes a WAV file.</summary>
        public void Save(string path)
        {
            byte[] sound;
            lock (heard) sound = heard.ToArray();
            using (var file = new BinaryWriter(File.Create(path)))
            {
                file.Write(new[] { 'R', 'I', 'F', 'F' });
                file.Write(36 + sound.Length);
                file.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                file.Write(16);
                file.Write((short)1);
                file.Write((short)channels);
                file.Write(Rate);
                file.Write(Rate * channels * 2);
                file.Write((short)(channels * 2));
                file.Write((short)16);
                file.Write(new[] { 'd', 'a', 't', 'a' });
                file.Write(sound.Length);
                file.Write(sound);
            }
        }
    }
}
