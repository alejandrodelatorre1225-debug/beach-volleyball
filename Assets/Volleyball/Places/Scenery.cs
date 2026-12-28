using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Volleyball.Core;

namespace Volleyball.Places
{
    /// <summary>What a surface looks like. The pictures are in Resources/Places.</summary>
    public class Paint
    {
        /// <summary>The picture, or nothing for a plain color. If Bumps is above 0, there is a second picture with "_normal" in its name.</summary>
        public string Picture;
        public Vector3 Tint = Vector3.One;
        public float Bumps, Shine;
        /// <summary>For leaves: the clear parts of the picture are cut away, both sides show, and sunlight comes through.</summary>
        public bool Cut;
        public float Glow;
        /// <summary>How far the wind moves it, in metres.</summary>
        public float Wind;
        /// <summary>True for the sand people play on, which is covered in footprints.</summary>
        public bool Prints;
        /// <summary>How fast the picture runs, for falling water.</summary>
        public float Flow;
        /// <summary>How solid falling water and beams of light look.</summary>
        public float Solid = 1;
        /// <summary>How brightly it shines by itself, for lava and fire.</summary>
        public float Hot;
    }

    /// <summary>One shape in the scene, already standing where it belongs.</summary>
    public class Piece
    {
        public string Name;
        public Paint Paint;
        public MeshData Shape;
        public bool Shadow;
    }

    /// <summary>The colors and depths of water. The picture covers a square of the world, and its edges carry on outward.</summary>
    public class Water
    {
        public const int Size = 512;
        public MeshData Surface;
        /// <summary>Color, and in W how far the water covers what's under it. The first row is nearest.</summary>
        public Vector4[] Picture;
        public Vector2 From;
        public float Width;
        public float Waves = 1, Shore = 1;
    }

    /// <summary>Everything the game needs to show a place: shapes, sky, light and colors. It holds no Unity code.</summary>
    public class Scenery
    {
        public readonly List<Piece> Pieces = new List<Piece>();
        public Water Water;
        public string Sky;
        public Vector3 Sun, SunColor = Vector3.One;
        public float SunPower = 1.5f;
        /// <summary>Soft light from above, from the sides and back up from the ground.</summary>
        public Vector3 Above, Around, Below;
        /// <summary>The color of the air far away, and of the sky that water mirrors when you look down into it.</summary>
        public Vector3 Fog, High = new Vector3(0.05f, 0.20f, 0.55f);
        /// <summary>What water mirrors when you look across it. Left out, it mirrors the air far away.</summary>
        public Vector3? Mirror;
        /// <summary>How hard the wind blows. 1 is a sea breeze.</summary>
        public float Wind = 1;
        public float FogFrom = 60, FogTo = 420;
        /// <summary>Glowing sparks that rise around the court.</summary>
        public bool Embers;
        /// <summary>Sand in the air.</summary>
        public Vector3 Dust = new Vector3(0.93f, 0.85f, 0.68f);
        public float Exposure = 0.3f, Contrast = 8, Saturation = 16;
        public Vector3 Lines = new Vector3(0.08f, 0.22f, 0.65f), Tape = new Vector3(0.95f, 0.8f, 0.1f), Posts = new Vector3(0.85f, 0.85f, 0.88f);

        public static Scenery Of(Place place)
        {
            switch (place)
            {
                case Place.Campus: return Campus.Build();
                case Place.Jungle: return Jungle.Build();
                case Place.Volcano: return Volcano.Build();
                default: return Fiji.Build();
            }
        }
    }

    /// <summary>Collects shapes that share a surface and stand near each other, so the graphics card gets a few big ones instead of thousands of small ones.</summary>
    public class Builder
    {
        const float Block = 46, ShadowReach = 34;
        readonly Dictionary<(Paint, bool, int, int), Piece> pieces = new Dictionary<(Paint, bool, int, int), Piece>();
        public readonly Random Random;

        public Builder(int seed) => Random = new Random(seed);

        public float Range(float a, float b) => a + (float)Random.NextDouble() * (b - a);

        public MeshData At(Paint paint, Vector3 spot, bool shadow = true)
        {
            // Shadows too far away to notice would only cost time.
            shadow &= spot.X * spot.X + spot.Z * spot.Z < ShadowReach * ShadowReach;
            var key = (paint, shadow, (int)MathF.Floor(spot.X / Block + 0.5f), (int)MathF.Floor(spot.Z / Block + 0.5f));
            if (!pieces.TryGetValue(key, out Piece piece))
                pieces[key] = piece = new Piece { Name = paint.Picture ?? "plain", Paint = paint, Shape = new MeshData(), Shadow = shadow };
            return piece.Shape;
        }

        public void Finish(Scenery scenery) => scenery.Pieces.AddRange(pieces.Values.Where(p => p.Shape.Triangles.Count > 0));
    }
}
