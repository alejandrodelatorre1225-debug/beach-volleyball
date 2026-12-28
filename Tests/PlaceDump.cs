using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Volleyball.Core;
using Volleyball.Places;

// Saves a place's shapes, so it can be looked at without Unity.
static class PlaceDump
{
    /// <summary>Writes a place's sound as loose 32-bit numbers, to listen to or measure with other tools.</summary>
    public static void SaveSound(string name, string path)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        float[] sound = Volleyball.Places.Ambience.Of(Enum.Parse<Place>(name));
        Console.WriteLine($"{name}: made in {clock.ElapsedMilliseconds} ms");
        using var data = new BinaryWriter(File.Create(path));
        foreach (float f in sound) data.Write(f);
    }

    public static void Save(string name, string folder)
    {
        Directory.CreateDirectory(folder);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Scenery s = Scenery.Of(Enum.Parse<Place>(name));
        Console.WriteLine($"{name}: built in {clock.ElapsedMilliseconds} ms, {s.Pieces.Count} pieces, {s.Pieces.Sum(p => p.Shape.Triangles.Count) / 3} triangles, {s.Pieces.Where(p => p.Shadow).Sum(p => p.Shape.Triangles.Count) / 3} with shadows");
        foreach (var g in s.Pieces.GroupBy(p => p.Name).OrderByDescending(g => g.Sum(p => p.Shape.Triangles.Count))) Console.WriteLine($"   {g.Key,-16} {g.Count(),3} pieces {g.Sum(p => p.Shape.Triangles.Count) / 3,8} triangles");
        using var data = new BinaryWriter(File.Create($"{folder}/{name}.bin"));
        long at = 0;
        object Shape(MeshData m)
        {
            long start = at;
            for (int i = 0; i < m.Points.Count; i++)
            {
                Vector3 p = m.Points[i], n = m.Normals[i]; Vector2 u = m.Uvs[i]; Vector4 c = m.Colors[i];
                foreach (float f in new[] { p.X, p.Y, p.Z, n.X, n.Y, n.Z, u.X, u.Y, c.X, c.Y, c.Z, c.W }) data.Write(f);
            }
            foreach (int t in m.Triangles) data.Write(t);
            at += m.Points.Count * 48L + m.Triangles.Count * 4L;
            return new { at = start, points = m.Points.Count, corners = m.Triangles.Count };
        }
        float[] V(Vector3 v) => new[] { v.X, v.Y, v.Z };
        var pieces = s.Pieces.Select(p => new
        {
            name = p.Name, shape = Shape(p.Shape), shadow = p.Shadow,
            picture = p.Paint.Picture, tint = V(p.Paint.Tint), bumps = p.Paint.Bumps, shine = p.Paint.Shine, cut = p.Paint.Cut, glow = p.Paint.Glow, prints = p.Paint.Prints, flow = p.Paint.Flow, solid = p.Paint.Solid, hot = p.Paint.Hot
        }).ToArray();
        object water = s.Water == null ? null : new { shape = Shape(s.Water.Surface), from = new[] { s.Water.From.X, s.Water.From.Y }, width = s.Water.Width, size = Water.Size };
        if (s.Water != null) File.WriteAllBytes($"{folder}/{name}-water.raw", s.Water.Picture.SelectMany(c => new[] { c.X, c.Y, c.Z, c.W }).Select(f => (byte)(Math.Clamp(f, 0, 1) * 255)).ToArray());
        File.WriteAllText($"{folder}/{name}.json", JsonSerializer.Serialize(new
        {
            pieces, water, sky = s.Sky, sun = V(s.Sun), sunColor = V(s.SunColor), sunPower = s.SunPower, above = V(s.Above), around = V(s.Around), below = V(s.Below),
            fog = V(s.Fog), fogFrom = s.FogFrom, fogTo = s.FogTo, exposure = s.Exposure, contrast = s.Contrast, saturation = s.Saturation, lines = V(s.Lines), tape = V(s.Tape), posts = V(s.Posts)
        }));
    }
}
