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

    /// <summary>Decides where the palm trees stand: down both sides of the court, leaving the sea in view.</summary>
    public static class Layout
    {
        public const int PalmShapes = 4;

        public static List<PalmSpot> Palms()
        {
            var random = new Random(12);
            float Range(float a, float b) => a + (float)random.NextDouble() * (b - a);
            var spots = new List<PalmSpot>();
            for (int tries = 0; tries < 400 && spots.Count < 22; tries++)
            {
                float side = random.Next(2) == 0 ? -1 : 1;
                float z = Range(-4, 22);
                var position = new Vector3(side * Range(11.5f, 32f), 0, z);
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
