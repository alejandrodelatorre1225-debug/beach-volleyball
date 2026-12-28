using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Volleyball.Core;

// Saves built players as finished models and colours, so they can be looked at outside Unity.
static class LookDump
{
    /// <param name="parts">The files from build_parts.py.</param>
    /// <param name="raw">Their textures as plain pixels, named part.WIDTHxHEIGHT.</param>
    public static void Save(string parts, string raw, string players, string folder)
    {
        byte[] digits = File.ReadAllBytes(parts + "/digits.bytes");
        int n = 0;
        foreach (string text in File.ReadAllText(players).Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var p = CustomPlayer.Load(text);
            int k = 0;
            foreach (string file in PlayerPaint.Files(p))
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var model = PlayerModel.Read(File.ReadAllBytes($"{parts}/{file}-model.bytes")).Shaped(PlayerPaint.Shape(p), p.HeightCm / 100f);
                long shaped = clock.ElapsedMilliseconds;
                string picture = Directory.GetFiles(raw, file + ".*").Single();
                int[] size = picture.Split('.').Last().Split('x').Select(int.Parse).ToArray();
                byte[] from = File.ReadAllBytes(picture), to = new byte[from.Length];
                clock.Restart();
                if (k == 0) PlayerPaint.Body(p, new Vector3(0.12f, 0.45f, 0.95f), digits, from, to, size[0], size[1]);
                else if (PlayerPaint.HasColours(file)) PlayerPaint.Hat(p, from, to);
                else PlayerPaint.Part(p, from, to);
                if (n == 0) Console.WriteLine($"{file}: shaped in {shaped} ms, painted in {clock.ElapsedMilliseconds} ms");
                File.WriteAllBytes($"{folder}/look{n}-{k}.{size[0]}x{size[1]}", to);
                if (File.Exists($"{parts}/{file}-bumps.bytes")) File.Copy($"{parts}/{file}-bumps.bytes", $"{folder}/look{n}-{k}-bumps.bytes", true);
                using var o = new BinaryWriter(File.Create($"{folder}/look{n}-{k}-model.bytes"));
                o.Write("VBPM".Select(c => (byte)c).ToArray()); o.Write(model.Points.Length); o.Write(model.Triangles.Length / 3); o.Write(model.Rest.Length);
                foreach (var list in new[] { model.Rest, model.Points, model.Normals }) foreach (var v in list) { o.Write(v.X); o.Write(v.Y); o.Write(v.Z); }
                foreach (var v in model.TexturePoints) { o.Write(v.X); o.Write(v.Y); }
                o.Write(model.Bones); o.Write(model.Pull); foreach (ushort t in model.Triangles) o.Write(t);
                o.Write(0);
                o.Write(model.Moves.Length);
                foreach (var m in model.Moves)
                {
                    float scale = Math.Max(m.By.Select(v => Math.Max(Math.Abs(v.X), Math.Max(Math.Abs(v.Y), Math.Abs(v.Z)))).DefaultIfEmpty(0).Max(), 1e-6f) / 32767;
                    o.Write(scale); o.Write(m.Ids.Length);
                    foreach (ushort i in m.Ids) o.Write(i);
                    foreach (var v in m.By) { o.Write((short)(v.X / scale)); o.Write((short)(v.Y / scale)); o.Write((short)(v.Z / scale)); }
                    foreach (var v in m.Turn) { o.Write((sbyte)(v.X * 64)); o.Write((sbyte)(v.Y * 64)); o.Write((sbyte)(v.Z * 64)); }
                }
                k++;
            }
            n++;
        }
    }
}
