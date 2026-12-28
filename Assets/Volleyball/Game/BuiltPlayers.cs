using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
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

        /// <summary>One part with its shape and colours worked out, ready to give to Unity.</summary>
        public class Part
        {
            public string File;
            public PlayerModel Model;
            public byte[] Pixels;
            public int Width, Height;
        }

        // What was worked out last, so a new shirt colour doesn't have to shape the body again.
        static readonly Dictionary<string, PlayerModel> shaped = new Dictionary<string, PlayerModel>();
        static readonly Dictionary<string, byte[]> painted = new Dictionary<string, byte[]>();
        const int MostKept = 12;

        static readonly Dictionary<string, PlayerModel> models = new Dictionary<string, PlayerModel>();
        static readonly Dictionary<string, Picture> pictures = new Dictionary<string, Picture>();
        static readonly Dictionary<string, Texture2D> bumps = new Dictionary<string, Texture2D>();
        static byte[] digits;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget()
        {
            models.Clear();
            pictures.Clear();
            bumps.Clear();
            digits = null;
            shaped.Clear();
            painted.Clear();
        }

        /// <summary>
        /// Starts working out a player on another thread, so the menus stay smooth. The body comes first, then what goes on it.
        /// Call from the main thread, because only that can read the files.
        /// </summary>
        public static Task<List<Part>> Prepare(CustomPlayer player, Color team)
        {
            // A copy, because the person can keep changing the player.
            player = CustomPlayer.Load(player.Save());
            var color = new System.Numerics.Vector3(team.r, team.g, team.b);
            byte[] numbers = Digits;
            var sources = new List<(string file, PlayerModel model, Picture picture)>();
            foreach (string file in PlayerPaint.Files(player)) sources.Add((file, Model(file), PictureOf(file)));
            return Task.Run(() =>
            {
                var parts = new List<Part>();
                string body = $"{player.HeightCm} {player.Build} {player.Face} {player.HeadShape}";
                float[] shape = PlayerPaint.Shape(player);
                foreach ((string file, PlayerModel model, Picture from) in sources)
                {
                    bool isBody = parts.Count == 0;
                    parts.Add(new Part
                    {
                        File = file, Width = from.Width, Height = from.Height,
                        Model = Kept(shaped, file + body, () => model.Shaped(shape, player.HeightCm / 100f)),
                        Pixels = Kept(painted, $"{file} {color} {player.Colors}", () =>
                        {
                            var to = new byte[from.Pixels.Length];
                            if (isBody) PlayerPaint.Body(player, color, numbers, from.Pixels, to, from.Width, from.Height);
                            else if (PlayerPaint.HasColours(file)) PlayerPaint.Hat(player, from.Pixels, to);
                            else PlayerPaint.Part(player, from.Pixels, to);
                            return to;
                        })
                    });
                }
                return parts;
            });
        }

        static T Kept<T>(Dictionary<string, T> kept, string key, Func<T> make)
        {
            lock (kept)
                if (kept.TryGetValue(key, out T before)) return before;
            T made = make();
            lock (kept)
            {
                if (kept.Count >= MostKept) kept.Clear();
                kept[key] = made;
            }
            return made;
        }

        /// <summary>The caller destroys the mesh, the material and its texture.</summary>
        public static (Mesh mesh, Material material) Finish(Part part)
        {
            var texture = new Texture2D(part.Width, part.Height, TextureFormat.RGBA32, true) { name = part.File, anisoLevel = 4 };
            texture.SetPixelData(part.Pixels, 0);
            texture.Apply(true, true);
            if (!bumps.TryGetValue(part.File, out Texture2D bump)) bumps[part.File] = bump = PlayerView.Bumps("Parts/" + part.File);
            return (PlayerView.ToMesh(part.Model, part.File), Materials.Skin(texture, bump, part.Model.Moves.Length > 0));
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

        public static void Save(CustomPlayer player) => Write(FileOf(player), player.Save());

        static string CareerFile => Path.Combine(Folder, "career.txt");
        public static void SaveCareer(string text) => Write(CareerFile, text);

        /// <summary>The saved career, or nothing if there isn't one.</summary>
        public static string LoadCareer()
        {
            try
            {
                return File.Exists(CareerFile) ? File.ReadAllText(CareerFile) : null;
            }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException)
            {
                Debug.LogWarning("The career couldn't be read: " + problem.Message);
                return null;
            }
        }

        static void Write(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                // Written beside the old save first, so a crash can't leave half a player.
                string fresh = path + ".new";
                File.WriteAllText(fresh, text);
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
