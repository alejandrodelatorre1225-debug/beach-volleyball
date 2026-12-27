using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using Volleyball.Core;
using Object = UnityEngine.Object;

namespace Volleyball.Game
{
    /// <summary>Puts a built player together from the parts in Resources/Parts, in their shape and colours.</summary>
    static class BuiltPlayers
    {
        class Picture
        {
            public byte[] Pixels;
            public int Width, Height;
        }

        static readonly Dictionary<string, PlayerModel> models = new Dictionary<string, PlayerModel>();
        static readonly Dictionary<string, Picture> pictures = new Dictionary<string, Picture>();
        static byte[] digits;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            models.Clear();
            pictures.Clear();
            digits = null;
        }

        /// <summary>The body first, then what goes on it. The caller destroys the meshes and materials.</summary>
        public static List<(Mesh mesh, Material material)> Make(CustomPlayer player, Color team, out System.Numerics.Vector3[] rest)
        {
            var made = new List<(Mesh, Material)>();
            var color = new System.Numerics.Vector3(team.r, team.g, team.b);
            float[] shape = PlayerPaint.Shape(player);
            rest = null;
            foreach (string file in PlayerPaint.Files(player))
            {
                PlayerModel model = Model(file).Shaped(shape, player.HeightCm / 100f);
                bool isBody = rest == null;
                if (isBody) rest = model.Rest;
                Picture from = PictureOf(file);
                var pixels = new Color32[from.Width * from.Height];
                Span<byte> to = MemoryMarshal.AsBytes(pixels.AsSpan());
                if (isBody) PlayerPaint.Body(player, color, Digits, from.Pixels, to, from.Width, from.Height);
                else PlayerPaint.Part(player, from.Pixels, to);
                var texture = new Texture2D(from.Width, from.Height, TextureFormat.RGBA32, true) { name = file, anisoLevel = 4 };
                texture.SetPixels32(pixels);
                texture.Apply(true, true);
                Material material = Materials.Lit(Color.white, file.EndsWith("glasses") ? 0.75f : 0.28f);
                material.mainTexture = texture;
                made.Add((PlayerView.ToMesh(model, file), material));
            }
            return made;
        }

        static byte[] Digits => digits ??= Resources.Load<TextAsset>("Parts/digits").bytes;

        static PlayerModel Model(string file)
        {
            if (!models.TryGetValue(file, out PlayerModel model))
                models[file] = model = PlayerModel.Read(Resources.Load<TextAsset>("Parts/" + file + "-model").bytes);
            return model;
        }

        static Picture PictureOf(string file)
        {
            if (pictures.TryGetValue(file, out Picture picture)) return picture;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(Resources.Load<TextAsset>("Parts/" + file + "-texture").bytes);
            picture = new Picture
            {
                Pixels = MemoryMarshal.AsBytes(texture.GetPixels32().AsSpan()).ToArray(), Width = texture.width, Height = texture.height
            };
            Object.Destroy(texture);
            return pictures[file] = picture;
        }

        // ---------------------------------------------------------------- saving

        static string Folder => Path.Combine(Application.persistentDataPath, "Players");
        static string FileOf(CustomPlayer player) => Path.Combine(Folder, player.Id + ".txt");

        /// <summary>Reads every saved player into the roster, oldest first.</summary>
        public static void LoadAll()
        {
            Roster.Custom.Clear();
            try
            {
                if (Directory.Exists(Folder))
                {
                    var files = new DirectoryInfo(Folder).GetFiles("custom-*.txt");
                    Array.Sort(files, (a, b) => a.CreationTimeUtc.CompareTo(b.CreationTimeUtc));
                    foreach (FileInfo file in files)
                    {
                        CustomPlayer player = CustomPlayer.Load(File.ReadAllText(file.FullName));
                        if (player != null && Roster.Custom.Count < Roster.MostCustom) Roster.Custom.Add(player);
                    }
                }
            }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
            {
                Debug.LogWarning("Saved players couldn't be read: " + problem.Message);
            }
            Roster.Refresh();
        }

        public static void Save(CustomPlayer player)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                // Written beside the old save first, so a crash can't leave half a player.
                string path = FileOf(player), fresh = path + ".new";
                File.WriteAllText(fresh, player.Save());
                if (File.Exists(path)) File.Replace(fresh, path, null);
                else File.Move(fresh, path);
            }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
            {
                Debug.LogWarning("The player couldn't be saved: " + problem.Message);
            }
        }

        public static void Delete(CustomPlayer player)
        {
            try
            {
                File.Delete(FileOf(player));
            }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
            {
                Debug.LogWarning("The player couldn't be deleted: " + problem.Message);
            }
        }
    }
}
