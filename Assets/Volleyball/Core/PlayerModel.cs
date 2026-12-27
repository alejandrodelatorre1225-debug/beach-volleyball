using System;
using System.IO;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>A player's body as saved by Tools/Players/build_players.py.</summary>
    public class PlayerModel
    {
        /// <summary>Where each bone starts, in metres.</summary>
        public Vector3[] Rest;
        public Vector3[] Points, Normals;
        public Vector2[] TexturePoints;
        /// <summary>Four bones for each point, and how much each one pulls, out of 255.</summary>
        public byte[] Bones, Pull;
        public ushort[] Triangles;

        public static PlayerModel Read(byte[] data)
        {
            using var file = new BinaryReader(new MemoryStream(data));
            if (new string(file.ReadChars(4)) != "VBPM") throw new InvalidDataException("This isn't a player model.");
            int points = file.ReadInt32(), triangles = file.ReadInt32(), bones = file.ReadInt32();
            if (bones != Skeleton.Count) throw new InvalidDataException($"The model has {bones} bones instead of {Skeleton.Count}.");
            var model = new PlayerModel
            {
                Rest = ReadPoints(file, bones),
                Points = ReadPoints(file, points),
                Normals = ReadPoints(file, points),
                TexturePoints = new Vector2[points]
            };
            for (int i = 0; i < points; i++) model.TexturePoints[i] = new Vector2(file.ReadSingle(), file.ReadSingle());
            model.Bones = file.ReadBytes(points * 4);
            model.Pull = file.ReadBytes(points * 4);
            model.Triangles = new ushort[triangles * 3];
            for (int i = 0; i < model.Triangles.Length; i++) model.Triangles[i] = file.ReadUInt16();
            return model;
        }

        static Vector3[] ReadPoints(BinaryReader file, int count)
        {
            var points = new Vector3[count];
            for (int i = 0; i < count; i++) points[i] = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
            return points;
        }

        /// <summary>
        /// Outfit pixels are stored as amounts instead of colours: red is team colour, green is trim, and blue is brightness.
        /// The rest is the dark base colour. This turns one into a real colour. All values are 0 to 1.
        /// </summary>
        public static Vector3 OutfitColor(Vector3 stored, Vector3 team, Vector3 trim, Vector3 dark) =>
            stored.Z * (team * stored.X + trim * stored.Y + dark * Math.Max(0, 1 - stored.X - stored.Y));

        /// <summary>The part of the texture that holds the outfit, as fractions of its width and height from the bottom left.</summary>
        public const float OutfitLeft = 0.5f, OutfitBottom = 0.25f;
    }
}
