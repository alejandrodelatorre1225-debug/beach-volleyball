using System;
using System.Linq;
using Volleyball.Beach;

static class BeachTests
{
    public static void Run(Action<bool, string> check)
    {
        bool flat = true;
        for (float x = -9.4f; x <= 9.4f; x += .4f)
        for (float z = -13.4f; z <= 13.4f; z += .4f) flat &= Math.Abs(Terrain.Height(x, z)) < .001f;
        check(flat, "the sand is flat everywhere players can run");
        var palms = Layout.Palms();
        check(palms.Count == 22 && palms.All(p => Math.Abs(p.Position.X) > 11), "palm trees stay clear of the court");
        var sand = Painter.Sand();
        float seam = Enumerable.Range(0, Painter.SandSize).Average(y => Math.Abs(sand[y * Painter.SandSize].X - sand[y * Painter.SandSize + Painter.SandSize - 1].X));
        float inside = Enumerable.Range(0, Painter.SandSize).Average(y => Math.Abs(sand[y * Painter.SandSize + 200].X - sand[y * Painter.SandSize + 201].X));
        check(seam < inside * 1.5f, "the sand texture repeats without a visible seam");
        var sea = new Sea();
        for (float t = 0; t < 60; t += .5f) sea.Move(t);
        check(sea.Points.Concat(sea.FoamPoints).All(p => !float.IsNaN(p.Y) && p.Y < 1), "waves and foam stay well-behaved");
    }
}
