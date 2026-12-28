using System;
using System.Collections.Generic;
using System.Numerics;

namespace Volleyball.Beach
{
    public struct PalmSpot
    {
        public Vector3 Position;
        public float Turn, Size;
        public int Shape;
    }

    /// <summary>
    /// Decides where the palm trees stand: down both sides of the court, leaving the sea in view.
    /// The side camera stands on the right, so the trees there are behind it.
    /// </summary>
    public static class Layout
    {
        public const int PalmShapes = 4;
        const int Framing = 22;

        public static List<PalmSpot> Palms()
        {
            var random = new Random(12);
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var spots = new List<PalmSpot>();
            for (int tries = 0; tries < 400 && spots.Count < Framing + 9; tries++)
            {
                // The last few only show from the side camera, behind the far sideline.
                bool extra = spots.Count >= Framing;
                float side = extra || random.Next(2) == 0 ? -1 : 1;
                float z = extra ? Range(-22, -4) : Range(-4, 22);
                var position = new Vector3(side * Range(side > 0 && z < 15 ? 24.5f : 11.5f, 34f), 0, z);
                if (spots.Exists(s => Vector3.Distance(new Vector3(s.Position.X, 0, s.Position.Z), position) < 3.6f)) continue;
                position.Y = Terrain.Height(position.X, position.Z) - 0.15f;
                spots.Add(new PalmSpot
                {
                    Position = position,
                    Turn = Range(0, 360),
                    Size = Range(0.8f, 1.15f),
                    Shape = random.Next(PalmShapes)
                });
            }
            return spots;
        }
    }
}
