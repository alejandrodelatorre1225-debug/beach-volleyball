using System;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace Volleyball.Core
{
    /// <summary>The colours and faces to choose from when building a player.</summary>
    public static class Palette
    {
        public static readonly Vector3[] Skin = Colors("#f2cdb2", "#e3b594", "#d6a17c", "#c58d66", "#b07a52", "#976241", "#7b4f36", "#68432f", "#523324", "#3d271c");

        public static readonly (string name, Vector3 color)[] Hair = Named(
            "Black", "#15100e", "Dark brown", "#2a1a12", "Brown", "#4a2e1c", "Auburn", "#6b3420", "Ginger", "#a3522b", "Dark blond", "#94713f",
            "Blond", "#c7a262", "Platinum", "#e2d2ae", "Gray", "#8b8b8b", "White", "#dededb", "Blue", "#2f62c9", "Pink", "#cf5a90", "Green", "#2f8f5b");

        public static readonly (string name, Vector3 color)[] Eyes = Named(
            "Dark brown", "#3d2817", "Brown", "#5d4326", "Hazel", "#7a6535", "Green", "#4d7a4f", "Blue", "#4f7fa6", "Gray", "#7c8a94");

        public static readonly (string name, Vector3 color)[] Cloth = Named(
            "White", "#f4f2ec", "Black", "#17181c", "Gold", "#f2c230", "Silver", "#a9b2ba", "Sky", "#6cc5ee", "Green", "#2fa866",
            "Lime", "#b5e03a", "Orange", "#f28a2c", "Purple", "#7a4fc4", "Pink", "#ee6fa8");

        /// <summary>The first two follow the team, so they change between blue and red.</summary>
        public static readonly string[] Shorts = { "Dark", "Team color", "Black", "White", "Gray", "Sand", "Accent" };

        /// <summary>What makes each face: African, Asian and European features, a big nose, sharp features and soft ones.</summary>
        public static readonly float[][] Faces =
        {
            new[] { 0f, 0f, 0.8f, 0f, 0f, 0f },
            new[] { 0f, 0f, 0.7f, 0.3f, 0.6f, 0f },
            new[] { 0f, 0.9f, 0f, 0f, 0f, 0f },
            new[] { 0f, 0.8f, 0f, 0.2f, 0f, 0.6f },
            new[] { 0.9f, 0f, 0f, 0f, 0f, 0f },
            new[] { 0.8f, 0f, 0f, 0f, 0.7f, 0f },
            new[] { 0.6f, 0f, 0f, 0f, 0f, 0.7f },
            new[] { 0f, 0f, 0.6f, 0.5f, 0f, 0.3f },
            new[] { 0f, 0f, 0f, 0f, 0f, 0f },
            new[] { 0f, 0.3f, 0.3f, 0f, 0.8f, 0f },
        };

        /// <summary>Faces used to come with a head shape of their own. Players saved back then keep it.</summary>
        public static readonly HeadShape[] OldHeads =
        {
            HeadShape.Classic, HeadShape.Square, HeadShape.Classic, HeadShape.Square, HeadShape.Classic, HeadShape.Square, HeadShape.Oval, HeadShape.Oval, HeadShape.Classic, HeadShape.Oval
        };

        static Vector3 Color(string hex)
        {
            int Part(int at) => int.Parse(hex.Substring(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new Vector3(Part(1), Part(3), Part(5)) / 255f;
        }

        static Vector3[] Colors(params string[] hex) => hex.Select(Color).ToArray();
        static (string, Vector3)[] Named(params string[] pairs) =>
            Enumerable.Range(0, pairs.Length / 2).Select(i => (pairs[i * 2], Color(pairs[i * 2 + 1]))).ToArray();
    }
}
