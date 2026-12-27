using System.Collections.Generic;
using System.Numerics;

namespace Volleyball.Beach
{
    /// <summary>A 3D shape as plain lists. Triangles are clockwise from the front, as Unity expects.</summary>
    public class MeshData
    {
        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        public int Add(Vector3 point, Vector3 normal, Vector2 uv)
        {
            Points.Add(point);
            Normals.Add(normal);
            Uvs.Add(uv);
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
    }
}
