using System;
using System.IO;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>A player's body as saved by Tools/Players/build_players.py.</summary>
    public class PlayerModel
    {
        /// <summary>One way the body can change: what moves, how it turns, and where the bones go.</summary>
        class Change
        {
            public Vector3[] Rest;
            public float Scale;
            public short[] Move;
            public sbyte[] Turn;
        }

        /// <summary>One thing the face or an arm can do while the game runs. Only the points that move are listed.</summary>
        public class Move
        {
            public ushort[] Ids;
            public Vector3[] By, Turn;
        }

        Change[] changes = Array.Empty<Change>();
        /// <summary>In the order of FaceMove. Empty for things that don't move by themselves, like hats.</summary>
        public Move[] Moves = Array.Empty<Move>();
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
            if (file.BaseStream.Position == file.BaseStream.Length) return model;

            model.changes = new Change[file.ReadInt32()];
            for (int c = 0; c < model.changes.Length; c++)
            {
                var change = model.changes[c] = new Change
                {
                    Rest = ReadPoints(file, bones), Scale = file.ReadSingle(), Move = new short[points * 3], Turn = new sbyte[points * 3]
                };
                Buffer.BlockCopy(file.ReadBytes(points * 6), 0, change.Move, 0, points * 6);
                Buffer.BlockCopy(file.ReadBytes(points * 3), 0, change.Turn, 0, points * 3);
            }
            if (file.BaseStream.Position == file.BaseStream.Length) return model;

            model.Moves = new Move[file.ReadInt32()];
            for (int m = 0; m < model.Moves.Length; m++)
            {
                float scale = file.ReadSingle();
                int count = file.ReadInt32();
                var move = model.Moves[m] = new Move { Ids = new ushort[count], By = new Vector3[count], Turn = new Vector3[count] };
                for (int i = 0; i < count; i++) move.Ids[i] = file.ReadUInt16();
                for (int i = 0; i < count; i++) move.By[i] = new Vector3(file.ReadInt16(), file.ReadInt16(), file.ReadInt16()) * scale;
                for (int i = 0; i < count; i++) move.Turn[i] = new Vector3(file.ReadSByte(), file.ReadSByte(), file.ReadSByte()) / 64f;
            }
            return model;
        }

        /// <summary>How far hips and thighs, clothes included, reach out from the leg bone: X to the side and Y to the front or back, in metres.</summary>
        public Vector2 Hips()
        {
            var most = new Vector2(0.05f, 0.05f);
            for (int i = 0; i < Points.Length; i++)
            {
                var bone = (Bone)Bones[i * 4];
                if (bone != Bone.Pelvis && bone != Bone.ThighL && bone != Bone.ThighR) continue;
                Vector3 p = Points[i], hip = Rest[(int)(p.X < 0 ? Bone.ThighL : Bone.ThighR)], knee = Rest[(int)(p.X < 0 ? Bone.ShinL : Bone.ShinR)];
                float down = (hip.Y - p.Y) / (hip.Y - knee.Y);
                if (down < -0.25f || down > 0.6f) continue;
                Vector3 leg = hip + (knee - hip) * down;
                most = Vector2.Max(most, new Vector2((p.X - leg.X) * Math.Sign(p.X), Math.Abs(p.Z - leg.Z)));
            }
            return most;
        }

        public int ShapeCount => changes.Length;

        /// <summary>A copy with some of each shape mixed in, scaled to a height in metres.</summary>
        public PlayerModel Shaped(float[] amounts, float height)
        {
            var shaped = new PlayerModel
            {
                Rest = (Vector3[])Rest.Clone(), Points = (Vector3[])Points.Clone(), Normals = (Vector3[])Normals.Clone(),
                TexturePoints = TexturePoints, Bones = Bones, Pull = Pull, Triangles = Triangles
            };
            for (int c = 0; c < changes.Length; c++)
            {
                float amount = amounts[c], move = amount * changes[c].Scale, turn = amount / 64f;
                if (amount == 0) continue;
                short[] m = changes[c].Move;
                sbyte[] t = changes[c].Turn;
                for (int i = 0; i < Points.Length; i++)
                {
                    shaped.Points[i] += new Vector3(m[i * 3], m[i * 3 + 1], m[i * 3 + 2]) * move;
                    shaped.Normals[i] += new Vector3(t[i * 3], t[i * 3 + 1], t[i * 3 + 2]) * turn;
                }
                for (int i = 0; i < Rest.Length; i++) shaped.Rest[i] += changes[c].Rest[i] * amount;
            }
            for (int i = 0; i < Points.Length; i++)
            {
                shaped.Points[i] *= height;
                shaped.Normals[i] = Vector3.Normalize(shaped.Normals[i]);
            }
            for (int i = 0; i < Rest.Length; i++) shaped.Rest[i] *= height;
            shaped.Moves = Array.ConvertAll(Moves, m => new Move { Ids = m.Ids, By = Array.ConvertAll(m.By, v => v * height), Turn = m.Turn });
            return shaped;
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
        public const float OutfitLeft = 0.5f, OutfitBottom = 0.625f;
    }
}
