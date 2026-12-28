using System;
using System.Collections.Generic;
using System.Numerics;

namespace Volleyball.Places
{
    /// <summary>A 3D shape as plain lists. Triangles are clockwise from the front, as Unity expects.</summary>
    public class MeshData
    {
        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        /// <summary>A tint for each point, which also darkens places little light reaches. W is how much the point moves in the wind.</summary>
        public readonly List<Vector4> Colors = new List<Vector4>();
        public readonly List<int> Triangles = new List<int>();

        public int Add(Vector3 point, Vector3 normal, Vector2 uv) => Add(point, normal, uv, Vector3.One, 0);

        public int Add(Vector3 point, Vector3 normal, Vector2 uv, Vector3 tint, float sway = 0)
        {
            Points.Add(point);
            Normals.Add(normal);
            Uvs.Add(uv);
            Colors.Add(new Vector4(tint, sway));
            return Points.Count - 1;
        }

        /// <summary>Adds a triangle and turns it to face the way its normals point.</summary>
        public void Triangle(int a, int b, int c)
        {
            Vector3 face = Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]);
            bool flip = Vector3.Dot(face, Normals[a] + Normals[b] + Normals[c]) < 0;
            Triangles.Add(a);
            Triangles.Add(flip ? c : b);
            Triangles.Add(flip ? b : c);
        }

        public void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        /// <summary>Joins neighbouring rows of points into a sheet.</summary>
        public void Sheet(int first, int columns, int rows)
        {
            for (int r = 0; r < rows - 1; r++)
            for (int c = 0; c < columns - 1; c++)
            {
                int i = first + r * columns + c;
                Quad(i, i + columns, i + columns + 1, i + 1);
            }
        }

        /// <summary>Copies another shape into this one, turned, sized and moved.</summary>
        public void Append(MeshData other, Vector3 at, float turn = 0, Vector3? size = null, Vector3? tint = null, float tilt = 0)
        {
            Vector3 scale = size ?? Vector3.One, color = tint ?? Vector3.One;
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, tilt);
            int first = Points.Count;
            for (int i = 0; i < other.Points.Count; i++)
            {
                Points.Add(at + Vector3.Transform(other.Points[i] * scale, spin));
                Normals.Add(Vector3.Normalize(Vector3.Transform(other.Normals[i] / scale, spin)));
                Uvs.Add(other.Uvs[i]);
                Vector4 c = other.Colors[i];
                Colors.Add(new Vector4(c.X * color.X, c.Y * color.Y, c.Z * color.Z, c.W));
            }
            foreach (int t in other.Triangles) Triangles.Add(first + t);
        }
    }
}
