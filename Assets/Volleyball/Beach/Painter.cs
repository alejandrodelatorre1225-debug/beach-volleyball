using System;
using System.Numerics;
using System.Threading.Tasks;

namespace Volleyball.Beach
{
    /// <summary>Paints the textures in code. Each is a row-by-row list of colors from 0 to 1, bottom row first.</summary>
    public static class Painter
    {
        public const int SandSize = 512, SkyWidth = 2048, SkyHeight = 1024;

        /// <summary>Height of the sand's surface detail, for ripples and pits. It repeats at the edges.</summary>
        static float SandHeight(float u, float v)
        {
            float bend = Noise.Layered(u * 4, v * 4, 3, 5, 4);
            float ripples = 0.5f + 0.5f * MathF.Sin((v * 22 + bend * 3.2f) * 2 * MathF.PI);
            float strength = Terrain.Step(0.35f, 0.7f, Noise.Smooth(u * 3, v * 3, 9, 3));
            float pits = Noise.Layered(u * 14, v * 14, 3, 21, 14);
            return ripples * strength * 0.22f + pits * 0.9f;
        }

        public static Vector3[] Sand()
        {
            var pixels = new Vector3[SandSize * SandSize];
            Parallel.For(0, SandSize, y =>
            {
                var random = new Random(y);
                for (int x = 0; x < SandSize; x++)
                {
                    float u = x / (float)SandSize, v = y / (float)SandSize;
                    float broad = Noise.Layered(u * 3, v * 3, 4, 3, 3);
                    float shade = 0.80f + broad * 0.22f + SandHeight(u, v) * 0.10f + ((float)random.NextDouble() - 0.5f) * 0.07f;
                    var color = Vector3.Lerp(new Vector3(0.88f, 0.75f, 0.55f), new Vector3(0.95f, 0.86f, 0.69f), broad);
                    if (random.NextDouble() < 0.004) shade *= 0.75f;    // bits of shell
                    pixels[y * SandSize + x] = Vector3.Clamp(color * shade, Vector3.Zero, Vector3.One);
                }
            });
            return pixels;
        }

        /// <summary>Surface directions for the sand, packed as a normal map.</summary>
        public static Vector3[] SandNormals()
        {
            var pixels = new Vector3[SandSize * SandSize];
            const float e = 1f / SandSize;
            Parallel.For(0, SandSize, y =>
            {
                for (int x = 0; x < SandSize; x++)
                {
                    float u = x * e, v = y * e;
                    float dx = SandHeight(u - e, v) - SandHeight(u + e, v);
                    float dy = SandHeight(u, v - e) - SandHeight(u, v + e);
                    var normal = Vector3.Normalize(new Vector3(dx * 5, dy * 5, 1));
                    pixels[y * SandSize + x] = normal * 0.5f + new Vector3(0.5f);
                }
            });
            return pixels;
        }

        /// <summary>A full wrap-around sky with the sun in the given direction, laid out for Unity's panoramic skybox.</summary>
        public static Vector3[] Sky(Vector3 sun)
        {
            sun = Vector3.Normalize(sun);
            var pixels = new Vector3[SkyWidth * SkyHeight];
            Parallel.For(0, SkyHeight, y =>
            {
                float pitch = ((y + 0.5f) / SkyHeight - 0.5f) * MathF.PI;
                for (int x = 0; x < SkyWidth; x++)
                {
                    float turn = (0.5f - (x + 0.5f) / SkyWidth) * 2 * MathF.PI;
                    var direction = new Vector3(MathF.Cos(turn) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Sin(turn) * MathF.Cos(pitch));
                    pixels[y * SkyWidth + x] = SkyColor(direction, sun);
                }
            });
            return pixels;
        }

        public static readonly Vector3 HorizonColor = new Vector3(0.76f, 0.87f, 0.94f);

        static Vector3 SkyColor(Vector3 direction, Vector3 sun)
        {
            float up = Math.Max(0, direction.Y);
            Vector3 color = Vector3.Lerp(HorizonColor, new Vector3(0.36f, 0.64f, 0.90f), Terrain.Step(0, 0.35f, up));
            color = Vector3.Lerp(color, new Vector3(0.14f, 0.38f, 0.74f), Terrain.Step(0.25f, 1f, up));

            float toSun = Math.Max(0, Vector3.Dot(direction, sun));
            color += new Vector3(1f, 0.93f, 0.78f) * (MathF.Pow(toSun, 12) * 0.16f + MathF.Pow(toSun, 300) * 0.5f);

            if (direction.Y > 0.015f)
            {
                // Clouds lie on a flat layer overhead, so they shrink toward the horizon like real ones.
                float scale = 0.55f / (direction.Y + 0.09f);
                float cx = direction.X * scale + 7.3f, cz = direction.Z * scale + 3.1f;
                float density = CloudDensity(cx, cz);
                if (density > 0)
                {
                    // Compare with a point nearer the sun to find which side is in shadow.
                    float shadow = CloudDensity(cx + sun.X * 0.12f, cz + sun.Z * 0.12f);
                    float light = Math.Clamp(1.02f - shadow * 0.28f - density * 0.10f, 0.7f, 1f);
                    var cloud = new Vector3(1f, 0.985f, 0.96f) * light + new Vector3(0, 0.005f, 0.02f);
                    float cover = Terrain.Step(0, 0.55f, density) * Terrain.Step(0.015f, 0.10f, direction.Y) * 0.94f;
                    color = Vector3.Lerp(color, cloud, cover);
                }
            }
            return Vector3.Clamp(color, Vector3.Zero, Vector3.One);
        }

        static float CloudDensity(float x, float z)
        {
            float bend = Noise.Smooth(x * 0.8f, z * 0.8f, 77) * 0.8f;
            float shape = Noise.Layered(x * 0.9f + bend, z * 0.9f, 6, 31);
            return Math.Clamp((shape - 0.52f) * 5f, 0, 1);
        }

        /// <summary>Colors from the shallows at the shore to deep water, as a strip one pixel wide.</summary>
        public const int SeaSize = 512;

        /// <summary>
        /// The sea's colour, and which way its small ripples face. Across, the picture repeats every Sea.RippleWidth metres.
        /// Up the picture is out to sea, where the ripples get longer so they don't shimmer.
        /// </summary>
        public static (Vector3[] colors, Vector3[] ripples) Sea()
        {
            const int Across = 14;
            var height = new float[SeaSize * SeaSize];
            var colors = new Vector3[height.Length];
            var ripples = new Vector3[height.Length];
            for (int y = 0; y < SeaSize; y++)
            {
                float z = Beach.Sea.DistanceAt(y / (SeaSize - 1f)), row = MathF.Log(z + 40) * 34;
                for (int x = 0; x < SeaSize; x++)
                    height[y * SeaSize + x] = Noise.Layered(x * (float)Across / SeaSize, row, 3, 900, Across);
            }
            for (int y = 0; y < SeaSize; y++)
            {
                float t = y / (SeaSize - 1f), z = Beach.Sea.DistanceAt(t);
                Vector3 deep = Vector3.Lerp(new Vector3(0.52f, 0.80f, 0.74f), new Vector3(0.10f, 0.58f, 0.66f), Terrain.Step(0, 0.25f, t));
                deep = Vector3.Lerp(deep, new Vector3(0.03f, 0.27f, 0.46f), Terrain.Step(0.2f, 0.7f, t));
                float calm = 1 - 0.8f * Terrain.Step(30, 260, z);
                for (int x = 0; x < SeaSize; x++)
                {
                    int i = y * SeaSize + x;
                    float across = height[y * SeaSize + (x + 1) % SeaSize] - height[y * SeaSize + (x + SeaSize - 1) % SeaSize];
                    float outward = height[Math.Min(y + 1, SeaSize - 1) * SeaSize + x] - height[Math.Max(y - 1, 0) * SeaSize + x];
                    ripples[i] = Vector3.Normalize(new Vector3(-across * 2.2f * calm, -outward * 2.2f * calm, 1)) * 0.5f + new Vector3(0.5f);
                    // Crests are lighter, and a few of the highest break white.
                    float crest = (height[i] - 0.5f) * calm;
                    float white = Terrain.Step(0.71f, 0.8f, height[i]) * Terrain.Step(12, 30, z) * calm * 0.6f;
                    colors[i] = Vector3.Clamp(Vector3.Lerp(deep * (1 + crest * 0.7f), new Vector3(0.93f, 0.97f, 0.98f), white), Vector3.Zero, Vector3.One);
                }
            }
            return (colors, ripples);
        }
    }
}
