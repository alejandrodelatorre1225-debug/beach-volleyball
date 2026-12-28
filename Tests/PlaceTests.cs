using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Volleyball.Core;
using Volleyball.Places;

// Every place has to leave the court clear, keep both cameras' view open, and stay light enough to run fast.
static class PlaceTests
{
    public static void Run(Action<bool, string> check)
    {
        string pictures = Path.Combine(AppContext.BaseDirectory, "../../../../Assets/Volleyball/Resources/Places");
        foreach (Place kind in Enum.GetValues<Place>())
        {
            Scenery place = Scenery.Of(kind);
            string name = MatchSetup.PlaceNames[(int)kind];
            bool flat = true, open = true, real = true;
            string blocked = "", messy = "";
            foreach (Piece piece in place.Pieces)
            {
                MeshData m = piece.Shape;
                real &= m.Points.Count == m.Normals.Count && m.Points.Count == m.Colors.Count && m.Triangles.All(t => t >= 0 && t < m.Points.Count);
                foreach (Vector3 p in m.Points)
                {
                    real &= !float.IsNaN(p.X + p.Y + p.Z);
                    if (p.Y < -1) continue;     // deep under the sand, where nobody sees it or steps on it
                    if (Math.Abs(p.X) < 8 && Math.Abs(p.Z) < 12 && p.Y < 8) { if (Math.Abs(p.Y) >= 0.05f) (flat, messy) = (false, $", but {piece.Name} is at {p}"); }
                    // The camera at the side stands up to 19.5 m to the right, and the one behind up to 17.8 m back, 8.4 m up.
                    bool side = p.X > 4.5f && p.X < 21 && Math.Abs(p.Z) < 4 + (19.5f - p.X) * 0.72f && p.Y > 0.6f && p.Y < 7.5f;
                    bool behind = p.Z < -8.5f && p.Z > -19 && Math.Abs(p.X) < 1 + (p.Z + 19) * 0.72f && p.Y > 1 + (-p.Z - 8) * 0.35f && p.Y < 11;
                    if (!side && !behind) continue;
                    open = false;
                    blocked = $", but {piece.Name} is at {p}";
                }
                foreach (string file in new[] { piece.Paint.Picture, piece.Paint.Bumps > 0 ? piece.Paint.Picture + "_normal" : null })
                    real &= file == null || File.Exists($"{pictures}/{file}.jpg") || File.Exists($"{pictures}/{file}.png");
            }
            int triangles = place.Pieces.Sum(p => p.Shape.Triangles.Count) / 3;
            check(real && File.Exists($"{pictures}/{place.Sky}.jpg"), $"{name}: every shape and picture is there");
            check(flat, $"{name}: the ground is flat and clear everywhere players can run" + messy);
            check(open, $"{name}: nothing blocks either camera" + blocked);
            float[] sound = Ambience.Of(kind);
            const int ears = Ambience.Ears;
            float loudest = sound.Max(Math.Abs), jump = Math.Abs(sound[0] - sound[^ears]), usual = sound.Zip(sound.Skip(ears)).Max(p => Math.Abs(p.First - p.Second));
            check(loudest > 0.1f && loudest < 1 && jump <= usual, $"{name}: its sound repeats without a click");
            // Static jumps a lot from one moment to the next. Far-off water and wind hardly do. A quarter of the seconds have no birds in them.
            double Rough(int second)
            {
                var part = sound.Skip(second * Ambience.Rate * ears).Take(Ambience.Rate * ears).ToArray();
                return Math.Sqrt(part.Zip(part.Skip(ears)).Sum(p => Math.Pow(p.First - p.Second, 2)) / part.Sum(x => x * x));
            }
            double rough = Enumerable.Range(0, Ambience.Seconds).Select(Rough).OrderBy(r => r).ElementAt(Ambience.Seconds / 4);
            check(rough < 0.25, $"{name}: the water and wind are soft, not static ({rough:0.00}, and static is 1.41)");
            check(triangles < 420000 && place.Pieces.Count < 170, $"{name}: light enough to run fast ({triangles / 1000} thousand triangles in {place.Pieces.Count} pieces)");
        }
    }
}
