using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Volleyball.Beach;

// Saves the beach's shapes and textures, so it can be looked at without Unity.
static class BeachDump
{
    static float[] Flat(System.Collections.Generic.IEnumerable<Vector3> v) => v.SelectMany(p => new[] { p.X, p.Y, p.Z }).ToArray();
    static object Mesh(MeshData m) => new { p = Flat(m.Points), n = Flat(m.Normals), uv = m.Uvs.SelectMany(u => new[] { u.X, u.Y }).ToArray(), t = m.Triangles };

    static void Raw(string path, Vector3[] pixels) =>
        File.WriteAllBytes(path, pixels.SelectMany(c => new[] { (byte)(c.X * 255), (byte)(c.Y * 255), (byte)(c.Z * 255), (byte)255 }).ToArray());

    public static void Save(string folder)
    {
        Directory.CreateDirectory(folder);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var sky = Painter.Sky(new Vector3(0.38f, 0.74f, -0.55f));
        Console.WriteLine($"sky {clock.ElapsedMilliseconds} ms"); clock.Restart();
        var sand = Painter.Sand(); var normals = Painter.SandNormals();
        Console.WriteLine($"sand {clock.ElapsedMilliseconds} ms"); clock.Restart();
        var terrain = Terrain.Build(); var sea = new Sea();
        for (int i = 0; i < 100; i++) sea.Move(4 + i * .01f);
        Console.WriteLine($"waves {clock.ElapsedMilliseconds / 100.0} ms each");
        Raw(folder + "/sky.raw", sky); Raw(folder + "/sand.raw", sand); Raw(folder + "/normal.raw", normals); var (seaColors, ripples) = Painter.Sea(); Console.WriteLine($"sea {clock.ElapsedMilliseconds} ms"); Raw(folder + "/sea.raw", seaColors); Raw(folder + "/ripples.raw", ripples);
        for (int i = 0; i < sea.Points.Length; i++) { sea.Surface.Points[i] = sea.Points[i]; sea.Surface.Normals[i] = sea.Normals[i]; }
        for (int i = 0; i < sea.FoamPoints.Length; i++) sea.Foam.Points[i] = sea.FoamPoints[i];
        var palms = Enumerable.Range(0, Layout.PalmShapes).Select(i => Palm.Grow(i + 1)).Select(p => new { trunk = Mesh(p.trunk), leaves = Mesh(p.leaves) });
        var spots = Layout.Palms();
        File.WriteAllText(folder + "/beach.json", JsonSerializer.Serialize(new
        {
            terrain = Mesh(terrain), sea = Mesh(sea.Surface), foam = Mesh(sea.Foam), palms,
            spots = spots.Select(s => new[] { s.Position.X, s.Position.Y, s.Position.Z, s.Turn, s.Size, s.Shape })
        }));
        Console.WriteLine($"triangles: sand {terrain.Triangles.Count / 3}, sea {sea.Surface.Triangles.Count / 3}, palms {spots.Sum(s => { var p = Palm.Grow(s.Shape + 1); return (p.trunk.Triangles.Count + p.leaves.Triangles.Count) / 3; })}, trees {spots.Count}");
    }
}
