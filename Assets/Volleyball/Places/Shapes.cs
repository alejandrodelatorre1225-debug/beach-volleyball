using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace Volleyball.Places
{
    /// <summary>Simple building blocks: tubes, boxes, cones, balls, flat pictures and land.</summary>
    static class Shapes
    {
        internal static float Step(float from, float to, float value)
        {
            float t = Math.Clamp((value - from) / (to - from), 0, 1);
            return t * t * (3 - 2 * t);
        }

        internal static float Mix(float a, float b, float t) => a + (b - a) * t;

        internal static Vector3 Gray(float light) => new Vector3(light);

        /// <summary>A round shape along a line of points. The picture goes once around and repeats every tall metres along it.</summary>
        public static void Tube(MeshData mesh, IList<Vector3> spine, Func<float, float> radius, int sides, float tall, Func<float, Vector3> tint = null, Func<float, float> sway = null, Func<float, float, float> bulge = null)
        {
            int first = mesh.Points.Count;
            float along = 0;
            Vector3 side = Vector3.UnitX;
            for (int r = 0; r < spine.Count; r++)
            {
                float t = r / (float)(spine.Count - 1);
                Vector3 ahead = Vector3.Normalize(spine[Math.Min(r + 1, spine.Count - 1)] - spine[Math.Max(r - 1, 0)]);
                if (r > 0) along += Vector3.Distance(spine[r], spine[r - 1]);
                else if (Math.Abs(ahead.X) > 0.9f) side = Vector3.UnitZ;
                side = Vector3.Normalize(side - ahead * Vector3.Dot(side, ahead));
                Vector3 up = Vector3.Cross(ahead, side);
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * 2 * MathF.PI / sides;
                    Vector3 outward = side * MathF.Cos(angle) + up * MathF.Sin(angle);
                    float size = radius(t) * (bulge == null ? 1 : bulge(t, angle));
                    mesh.Add(spine[r] + outward * size, outward, new Vector2(s / (float)sides, along / tall), tint == null ? Vector3.One : tint(t), sway == null ? 0 : sway(t));
                }
            }
            mesh.Sheet(first, sides + 1, spine.Count);
        }

        public static void Tube(MeshData mesh, Vector3 from, Vector3 to, float radius, int sides = 8, float tall = 1, Vector3? tint = null) =>
            Tube(mesh, new[] { from, to }, _ => radius, sides, tall, _ => tint ?? Vector3.One);

        /// <summary>A box with its picture sized in metres, so bricks stay the same size on every wall. The bottom is left out.</summary>
        public static void Box(MeshData mesh, Vector3 middle, Vector3 size, float metres, Vector3? tint = null, float turn = 0, float tilt = 0, bool bottom = false)
        {
            Vector3 h = size / 2, color = tint ?? Vector3.One;
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, tilt);
            void Face(Vector3 normal, Vector3 right, Vector3 up, float wide, float high)
            {
                int first = mesh.Points.Count;
                for (int i = 0; i < 4; i++)
                {
                    float a = i == 1 || i == 2 ? 1 : -1, b = i > 1 ? 1 : -1;
                    Vector3 point = normal * h + right * a * h + up * b * h;
                    mesh.Add(middle + Vector3.Transform(point, spin), Vector3.Transform(normal, spin), new Vector2(a * wide / 2, b * high / 2) / metres, color);
                }
                mesh.Quad(first, first + 1, first + 2, first + 3);
            }
            Face(Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY, size.Z, size.Y);
            Face(-Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY, size.Z, size.Y);
            Face(Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, size.X, size.Y);
            Face(-Vector3.UnitZ, Vector3.UnitX, Vector3.UnitY, size.X, size.Y);
            Face(Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, size.X, size.Z);
            if (bottom) Face(-Vector3.UnitY, Vector3.UnitX, Vector3.UnitZ, size.X, size.Z);
        }

        /// <summary>A flat picture standing in the scene, from its bottom left corner.</summary>
        public static void Card(MeshData mesh, Vector3 corner, Vector3 right, Vector3 up, Vector3? tint = null, Vector2? repeat = null, Vector3? facing = null)
        {
            Vector3 normal = facing ?? Vector3.Normalize(Vector3.Cross(right, up)), color = tint ?? Vector3.One;
            Vector2 uv = repeat ?? Vector2.One;
            int a = mesh.Add(corner, normal, Vector2.Zero, color);
            mesh.Add(corner + right, normal, new Vector2(uv.X, 0), color);
            mesh.Add(corner + right + up, normal, uv, color);
            mesh.Add(corner + up, normal, new Vector2(0, uv.Y), color);
            mesh.Quad(a, a + 1, a + 2, a + 3);
        }

        /// <summary>A roof or umbrella: a cone with a wavy edge. With 4 sides it's a hip roof.</summary>
        public static void Cone(MeshData mesh, Vector3 top, float radius, float high, int sides, float metres, float turn = 0, Vector3? tint = null, float ragged = 0)
        {
            Vector3 color = tint ?? Vector3.One;
            float slope = MathF.Sqrt(radius * radius + high * high);
            for (int s = 0; s < sides; s++)
            {
                float a = turn + s * 2 * MathF.PI / sides, b = turn + (s + 1) * 2 * MathF.PI / sides, m = (a + b) / 2;
                Vector3 Edge(float angle) => top + new Vector3(MathF.Cos(angle) * radius, -high * (1 + ragged * MathF.Sin(angle * 9)), MathF.Sin(angle) * radius);
                Vector3 Lean(float angle) => Vector3.Normalize(new Vector3(MathF.Cos(angle) * high, radius, MathF.Sin(angle) * high));
                float wide = Vector3.Distance(Edge(a), Edge(b)) / metres;
                bool round = sides > 6;
                int first = mesh.Add(top, Lean(m), new Vector2((s + 0.5f) * wide, slope / metres), color);
                mesh.Add(Edge(a), Lean(round ? a : m), new Vector2(s * wide, 0), color);
                mesh.Add(Edge(b), Lean(round ? b : m), new Vector2((s + 1) * wide, 0), color);
                mesh.Triangle(first, first + 1, first + 2);
            }
        }

        /// <summary>
        /// A broken rock: a ball with flat faces cut into it. It's built as six squares bent around the ball, so its picture isn't squeezed at the ends.
        /// </summary>
        static void Rock(MeshData mesh, Vector3 middle, Vector3 size, int detail, float metres, Vector3 tint, float lumps, int seed, float turn, bool dark)
        {
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
            var random = new Random(seed);
            var cuts = new (Vector3 way, float depth)[11];
            for (int i = 0; i < cuts.Length; i++)
                cuts[i] = (Vector3.Normalize(new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.4f, (float)random.NextDouble() - 0.5f)), 1 - lumps * (0.25f + 0.75f * (float)random.NextDouble()));
            Vector3 Place(Vector3 d)
            {
                d = Vector3.Normalize(d);
                float k = 1;
                foreach ((Vector3 way, float depth) in cuts)
                {
                    float facing = Vector3.Dot(d, way);
                    if (facing > 0.01f) k = Math.Min(k, depth / facing);
                }
                k += (Noise.Layered(d.X * 2 + seed, d.Y * 2 + d.Z * 2, 3, seed) - 0.5f) * lumps * 0.5f;
                return Vector3.Transform(d * k * size, spin);
            }
            int cells = Math.Max(3, detail * 2 / 3);
            foreach (Vector3 face in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ })
            {
                Vector3 right = Math.Abs(face.Y) > 0.5f ? Vector3.UnitX : new Vector3(-face.Z, 0, face.X), up = Vector3.Cross(face, right);
                int first = mesh.Points.Count;
                for (int r = 0; r <= cells; r++)
                for (int c = 0; c <= cells; c++)
                {
                    float u = c * 2f / cells - 1, v = r * 2f / cells - 1;
                    const float e = 0.12f;
                    Vector3 p = Place(face + right * u + up * v);
                    Vector3 normal = Vector3.Cross(Place(face + right * (u + e) + up * v) - Place(face + right * (u - e) + up * v), Place(face + right * u + up * (v + e)) - Place(face + right * u + up * (v - e)));
                    normal = Vector3.Normalize(normal);
                    if (Vector3.Dot(normal, p) < 0) normal = -normal;
                    float light = dark ? 0.55f + 0.45f * Step(-1, 0.4f, p.Y / size.Y) : 1;
                    mesh.Add(middle + p, normal, new Vector2(u * Vector3.Dot(Vector3.Abs(right), size) + seed * 0.37f, v * Vector3.Dot(Vector3.Abs(up), size) + seed * 0.71f) * 0.85f / metres, tint * light);
                }
                mesh.Sheet(first, cells + 1, cells + 1);
            }
        }

        /// <summary>Cuts away the part of a shape where the rule is below 0, along a clean line.</summary>
        public static MeshData Trim(MeshData from, Func<Vector3, float> rule)
        {
            var mesh = new MeshData();
            int count = from.Points.Count;
            var value = new float[count];
            var index = new int[count];
            for (int i = 0; i < count; i++)
            {
                value[i] = rule(from.Points[i]);
                index[i] = -1;
            }
            var between = new Dictionary<(int, int), int>();
            int Keep(int i)
            {
                if (index[i] >= 0) return index[i];
                index[i] = mesh.Points.Count;
                mesh.Points.Add(from.Points[i]);
                mesh.Normals.Add(from.Normals[i]);
                mesh.Uvs.Add(from.Uvs[i]);
                mesh.Colors.Add(from.Colors[i]);
                return index[i];
            }
            int Cut(int a, int b)
            {
                (int, int) key = a < b ? (a, b) : (b, a);
                if (between.TryGetValue(key, out int found)) return found;
                float t = value[a] / (value[a] - value[b]);
                mesh.Points.Add(Vector3.Lerp(from.Points[a], from.Points[b], t));
                mesh.Normals.Add(Vector3.Normalize(Vector3.Lerp(from.Normals[a], from.Normals[b], t)));
                mesh.Uvs.Add(Vector2.Lerp(from.Uvs[a], from.Uvs[b], t));
                mesh.Colors.Add(Vector4.Lerp(from.Colors[a], from.Colors[b], t));
                return between[key] = mesh.Points.Count - 1;
            }
            var corners = new List<int>();
            for (int i = 0; i < from.Triangles.Count; i += 3)
            {
                corners.Clear();
                for (int k = 0; k < 3; k++)
                {
                    int a = from.Triangles[i + k], b = from.Triangles[i + (k + 1) % 3];
                    if (value[a] >= 0) corners.Add(Keep(a));
                    if (value[a] >= 0 != value[b] >= 0) corners.Add(Cut(a, b));
                }
                for (int k = 2; k < corners.Count; k++)
                {
                    mesh.Triangles.Add(corners[0]);
                    mesh.Triangles.Add(corners[k - 1]);
                    mesh.Triangles.Add(corners[k]);
                }
            }
            return mesh;
        }

        /// <summary>A ball, or a lumpy rock if it's given bumps.</summary>
        public static void Ball(MeshData mesh, Vector3 middle, Vector3 size, int detail, float metres, Vector3? tint = null, float lumps = 0, int seed = 0, float turn = 0, bool dark = true)
        {
            if (lumps > 0)
            {
                Rock(mesh, middle, size, detail, metres, tint ?? Vector3.One, lumps, seed, turn, dark);
                return;
            }
            int first = mesh.Points.Count, columns = detail * 2 + 1, rows = detail + 1;
            Quaternion spin = Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn);
            Vector3 Place(float row, float column)
            {
                float a = row / detail * MathF.PI - MathF.PI / 2, b = column / (detail * 2) * 2 * MathF.PI;
                return Vector3.Transform(new Vector3(MathF.Cos(a) * MathF.Cos(b), MathF.Sin(a), MathF.Cos(a) * MathF.Sin(b)) * size, spin);
            }
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                Vector3 p = Place(r, c), dc = Place(r, c + 0.1f) - Place(r, c - 0.1f), dr = Place(Math.Min(r + 0.1f, detail), c) - Place(Math.Max(r - 0.1f, 0), c);
                Vector3 normal = Vector3.Cross(dr, dc);
                normal = normal.Length() < 1e-7f ? new Vector3(0, r == 0 ? -1 : 1, 0) : Vector3.Normalize(normal);
                if (Vector3.Dot(normal, p) < 0) normal = -normal;
                float light = dark ? 0.55f + 0.45f * Step(-1, 0.4f, p.Y / size.Y) : 1;
                mesh.Add(middle + p, normal, new Vector2(c / (float)(columns - 1) * 6.28f * size.X, p.Y + size.Y) / metres, (tint ?? Vector3.One) * light);
            }
            mesh.Sheet(first, columns, rows);
        }

        /// <summary>
        /// Land, from a rule for its height. Points can be packed closer together near the middle. Squares where keep says no are left out.
        /// The rules are asked about several spots at once, so they can't use a Random.
        /// </summary>
        public static MeshData Land(Func<float, float, float> height, Vector2 from, Vector2 to, int columns, int rows, float metres, Func<float, float, Vector3> tint = null, Func<float, float, bool> keep = null, float lift = 0)
        {
            var mesh = new MeshData();
            // The rows are worked out at the same time, because the rules can take a while.
            var points = new (Vector3 at, Vector3 normal, Vector3 tint)[(rows + 1) * (columns + 1)];
            Parallel.For(0, rows + 1, r =>
            {
                for (int c = 0; c <= columns; c++)
                {
                    float x = Mix(from.X, to.X, c / (float)columns), z = Mix(from.Y, to.Y, r / (float)rows);
                    float e = Math.Max(0.3f, (to.X - from.X) / columns * 0.5f);
                    var normal = new Vector3(height(x - e, z) - height(x + e, z), 2 * e, height(x, z - e) - height(x, z + e));
                    points[r * (columns + 1) + c] = (new Vector3(x, height(x, z) + lift, z), Vector3.Normalize(normal), tint == null ? Vector3.One : tint(x, z));
                }
            });
            foreach ((Vector3 at, Vector3 normal, Vector3 color) in points) mesh.Add(at, normal, new Vector2(at.X, at.Z) / metres, color);
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                float x = Mix(from.X, to.X, (c + 0.5f) / columns), z = Mix(from.Y, to.Y, (r + 0.5f) / rows);
                if (keep != null && !keep(x, z)) continue;
                int i = r * (columns + 1) + c;
                mesh.Quad(i, i + columns + 1, i + columns + 2, i + 1);
            }
            // Leave out the points that nothing uses.
            return keep == null ? mesh : Trim(mesh, _ => 1);
        }
    }
}
