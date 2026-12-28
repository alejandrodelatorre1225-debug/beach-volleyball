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
        check(palms.Count == 31 && palms.All(p => Math.Abs(p.Position.X) > 11 && (p.Position.X < 24 || p.Position.Z > -5) && !(p.Position.X is > 0 and < 24 && p.Position.Z < 15)), "palm trees stay clear of the court and of both cameras");
        var sand = Painter.Sand();
        float seam = Enumerable.Range(0, Painter.SandSize).Average(y => Math.Abs(sand[y * Painter.SandSize].X - sand[y * Painter.SandSize + Painter.SandSize - 1].X));
        float inside = Enumerable.Range(0, Painter.SandSize).Average(y => Math.Abs(sand[y * Painter.SandSize + 200].X - sand[y * Painter.SandSize + 201].X));
        check(seam < inside * 1.5f, "the sand texture repeats without a visible seam");
        var sea = new Sea();
        for (float t = 0; t < 60; t += .5f) sea.Move(t);
        var (seaColors, ripples) = Painter.Sea();
        int side = Painter.SeaSize;
        check(seaColors.Concat(ripples).All(c => c.X >= 0 && c.X <= 1 && c.Y >= 0 && c.Y <= 1 && c.Z >= 0 && c.Z <= 1), "the sea's colours are all real colours");
        check(Enumerable.Range(0, side).Average(y => Math.Abs(seaColors[y * side].X - seaColors[y * side + side - 1].X)) < 0.03f, "the sea's picture repeats without a visible seam");
        check(sea.Points.Concat(sea.FoamPoints).All(p => !float.IsNaN(p.Y) && p.Y < 1), "waves and foam stay well-behaved");
    }
}
