using System;

namespace Volleyball.Core
{
    /// <summary>
    /// How real people walk and run, made by Tools/Motion/steps.py from recordings. Don't change the numbers by hand.
    /// The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217.
    /// Sizes are for a 1.92 m player. Curves that go round start as a foot lands: Out and Sway are toward that foot's side, turns
    /// bring that side forward and drops lift it. Along, Lift and Pitch go from the foot leaving the sand (0) to landing (1),
    /// and Roll is the heel coming up while it's on the sand.
    /// </summary>
    public static class Strides
    {
        public class Curve
        {
            readonly bool round;
            readonly float[] walk, run;
            public Curve(bool round, float[] walk, float[] run) => (this.round, this.walk, this.run) = (round, walk, run);

            /// <param name="t">From 0 to 1. Curves that go round take any number.</param>
            /// <param name="running">0 for a walk and 1 for a run.</param>
            public float At(float t, float running) => Read(walk, t) * (1 - running) + Read(run, t) * running;

            float Read(float[] points, float t)
            {
                int n = points.Length, last = n - 1;
                t = round ? (t - MathF.Floor(t)) * n : Math.Clamp(t, 0, 1) * last;
                int i = Math.Min((int)t, last);
                float u = t - i;
                float P(int k) => points[round ? (k + n) % n : Math.Clamp(k, 0, last)];
                float a = P(i - 1), b = P(i), c = P(i + 1), d = P(i + 2);
                return b + 0.5f * u * (c - a + u * (2 * a - 5 * b + 4 * c - d + u * (3 * (b - c) + d - a)));
            }
        }

        public static readonly Curve HandOut = new Curve(true,
            new[] { 0.239f, 0.244f, 0.255f, 0.266f, 0.273f, 0.276f, 0.276f, 0.274f, 0.272f, 0.271f, 0.27f, 0.269f, 0.265f, 0.264f, 0.264f, 0.263f, 0.259f, 0.254f, 0.247f, 0.239f },
            new[] { 0.244f, 0.247f, 0.234f, 0.214f, 0.191f, 0.169f, 0.152f, 0.141f, 0.137f, 0.144f, 0.163f, 0.191f, 0.219f, 0.236f, 0.244f, 0.246f, 0.244f, 0.239f, 0.234f, 0.231f });
        public static readonly Curve ElbowOut = new Curve(true,
            new[] { -0.553f, -0.605f, -0.568f, -0.455f, -0.235f, -0.029f, 0.102f, 0.175f, 0.208f, 0.216f, 0.2f, 0.171f, 0.133f, 0.07f, -0.006f, -0.1f, -0.215f, -0.329f, -0.418f, -0.478f },
            new[] { -0.145f, -0.085f, 0.004f, 0.098f, 0.187f, 0.279f, 0.368f, 0.435f, 0.465f, 0.449f, 0.391f, 0.293f, 0.184f, 0.102f, 0.039f, -0.029f, -0.098f, -0.151f, -0.179f, -0.175f });
        public static readonly Curve HandUp = new Curve(true,
            new[] { -0.76f, -0.768f, -0.782f, -0.792f, -0.787f, -0.762f, -0.721f, -0.675f, -0.635f, -0.615f, -0.622f, -0.651f, -0.691f, -0.734f, -0.765f, -0.782f, -0.784f, -0.776f, -0.766f, -0.761f },
            new[] { -0.583f, -0.583f, -0.564f, -0.518f, -0.455f, -0.398f, -0.364f, -0.36f, -0.389f, -0.447f, -0.519f, -0.586f, -0.623f, -0.625f, -0.608f, -0.589f, -0.575f, -0.567f, -0.568f, -0.575f });
        public static readonly Curve ElbowUp = new Curve(true,
            new[] { 0.189f, 0.15f, 0.104f, 0.035f, -0.064f, -0.186f, -0.301f, -0.393f, -0.455f, -0.476f, -0.455f, -0.4f, -0.329f, -0.243f, -0.144f, -0.041f, 0.054f, 0.131f, 0.181f, 0.205f },
            new[] { 0.307f, 0.215f, 0.041f, -0.133f, -0.269f, -0.35f, -0.375f, -0.36f, -0.313f, -0.235f, -0.136f, -0.018f, 0.109f, 0.219f, 0.301f, 0.365f, 0.409f, 0.424f, 0.399f, 0.332f });
        public static readonly Curve HandFront = new Curve(true,
            new[] { -0.183f, -0.16f, -0.109f, -0.033f, 0.063f, 0.162f, 0.25f, 0.317f, 0.357f, 0.369f, 0.351f, 0.315f, 0.268f, 0.207f, 0.135f, 0.055f, -0.024f, -0.095f, -0.148f, -0.177f },
            new[] { -0.068f, -0.022f, 0.072f, 0.156f, 0.209f, 0.229f, 0.227f, 0.22f, 0.211f, 0.194f, 0.163f, 0.108f, 0.036f, -0.026f, -0.068f, -0.096f, -0.116f, -0.12f, -0.104f, -0.068f });
        public static readonly Curve ElbowFront = new Curve(true,
            new[] { -0.722f, -0.698f, -0.748f, -0.84f, -0.946f, -0.961f, -0.92f, -0.867f, -0.825f, -0.811f, -0.829f, -0.866f, -0.905f, -0.941f, -0.964f, -0.962f, -0.924f, -0.871f, -0.814f, -0.773f },
            new[] { -0.91f, -0.929f, -0.955f, -0.948f, -0.917f, -0.877f, -0.841f, -0.82f, -0.824f, -0.858f, -0.905f, -0.948f, -0.967f, -0.955f, -0.93f, -0.904f, -0.881f, -0.871f, -0.883f, -0.915f });
        public static readonly Curve Sway = new Curve(true,
            new[] { -0.008f, 0.005f, 0.016f, 0.021f, 0.024f, 0.027f, 0.027f, 0.027f, 0.025f, 0.019f, 0.008f, -0.005f, -0.016f, -0.021f, -0.024f, -0.027f, -0.027f, -0.027f, -0.025f, -0.019f },
            new[] { -0.014f, -0.004f, 0.005f, 0.01f, 0.013f, 0.013f, 0.013f, 0.015f, 0.019f, 0.019f, 0.014f, 0.004f, -0.005f, -0.01f, -0.013f, -0.013f, -0.013f, -0.015f, -0.019f, -0.019f });
        public static readonly Curve Bob = new Curve(true,
            new[] { -0.019f, -0.016f, -0.003f, 0.01f, 0.015f, 0.012f, 0.009f, 0.005f, -0.002f, -0.011f, -0.019f, -0.016f, -0.003f, 0.01f, 0.015f, 0.012f, 0.009f, 0.005f, -0.002f, -0.011f },
            new[] { 0f, -0.021f, -0.032f, -0.033f, -0.021f, -0.001f, 0.019f, 0.031f, 0.033f, 0.024f, 0f, -0.021f, -0.032f, -0.033f, -0.021f, -0.001f, 0.019f, 0.031f, 0.033f, 0.024f });
        public static readonly Curve Surge = new Curve(true,
            new[] { 0.006f, 0.016f, 0.017f, 0.012f, 0.005f, -0.004f, -0.011f, -0.016f, -0.016f, -0.008f, 0.006f, 0.016f, 0.017f, 0.012f, 0.005f, -0.004f, -0.011f, -0.016f, -0.016f, -0.008f },
            new[] { 0.02f, 0.009f, -0.006f, -0.019f, -0.024f, -0.018f, -0.005f, 0.007f, 0.015f, 0.021f, 0.02f, 0.009f, -0.006f, -0.019f, -0.024f, -0.018f, -0.005f, 0.007f, 0.015f, 0.021f });
        public static readonly Curve HipTurn = new Curve(true,
            new[] { 0.087f, 0.079f, 0.084f, 0.067f, 0.035f, -0.002f, -0.038f, -0.073f, -0.1f, -0.099f, -0.087f, -0.079f, -0.084f, -0.067f, -0.035f, 0.002f, 0.038f, 0.073f, 0.1f, 0.099f },
            new[] { -0.066f, -0.076f, -0.066f, -0.047f, -0.051f, -0.033f, -0.01f, 0.02f, 0.042f, 0.055f, 0.066f, 0.076f, 0.066f, 0.047f, 0.051f, 0.033f, 0.01f, -0.02f, -0.042f, -0.055f });
        public static readonly Curve HipDrop = new Curve(true,
            new[] { -0.06f, -0.015f, 0.032f, 0.039f, 0.046f, 0.06f, 0.075f, 0.088f, 0.099f, 0.095f, 0.06f, 0.015f, -0.032f, -0.039f, -0.046f, -0.06f, -0.075f, -0.088f, -0.099f, -0.095f },
            new[] { -0.057f, 0f, 0.056f, 0.078f, 0.091f, 0.086f, 0.08f, 0.089f, 0.107f, 0.098f, 0.057f, 0f, -0.056f, -0.078f, -0.091f, -0.086f, -0.08f, -0.089f, -0.107f, -0.098f });
        public static readonly Curve ChestTurn = new Curve(true,
            new[] { -0.059f, -0.062f, -0.035f, -0.003f, 0.021f, 0.034f, 0.036f, 0.034f, 0.035f, 0.044f, 0.059f, 0.062f, 0.035f, 0.003f, -0.021f, -0.034f, -0.036f, -0.034f, -0.035f, -0.044f },
            new[] { -0.154f, -0.138f, -0.12f, -0.076f, -0.005f, 0.062f, 0.113f, 0.147f, 0.159f, 0.159f, 0.154f, 0.138f, 0.12f, 0.076f, 0.005f, -0.062f, -0.113f, -0.147f, -0.159f, -0.159f });
        public static readonly Curve ChestDrop = new Curve(true,
            new[] { -0.036f, -0.045f, -0.042f, -0.034f, -0.02f, -0.009f, -0.001f, 0.003f, 0.01f, 0.022f, 0.036f, 0.045f, 0.042f, 0.034f, 0.02f, 0.009f, 0.001f, -0.003f, -0.01f, -0.022f },
            new[] { -0.016f, -0.024f, -0.03f, -0.035f, -0.034f, -0.029f, -0.022f, -0.013f, -0.006f, 0.005f, 0.016f, 0.024f, 0.03f, 0.035f, 0.034f, 0.029f, 0.022f, 0.013f, 0.006f, -0.005f });
        public static readonly Curve NeckSway = new Curve(true,
            new[] { 0.016f, 0.014f, 0.008f, 0.004f, 0.001f, -0.002f, -0.005f, -0.007f, -0.011f, -0.014f, -0.016f, -0.014f, -0.008f, -0.004f, -0.001f, 0.002f, 0.005f, 0.007f, 0.011f, 0.014f },
            new[] { 0.025f, 0.023f, 0.018f, 0.012f, 0.006f, 0.002f, -0.003f, -0.01f, -0.017f, -0.022f, -0.025f, -0.023f, -0.018f, -0.012f, -0.006f, -0.002f, 0.003f, 0.01f, 0.017f, 0.022f });
        public static readonly Curve NeckNod = new Curve(true,
            new[] { 0.001f, -0.001f, -0.002f, -0.004f, -0.006f, -0.004f, 0.001f, 0.005f, 0.006f, 0.004f, 0.001f, -0.001f, -0.002f, -0.004f, -0.006f, -0.004f, 0.001f, 0.005f, 0.006f, 0.004f },
            new[] { -0.003f, 0.011f, 0.014f, 0.016f, 0.013f, 0.006f, -0.005f, -0.013f, -0.017f, -0.021f, -0.003f, 0.011f, 0.014f, 0.016f, 0.013f, 0.006f, -0.005f, -0.013f, -0.017f, -0.021f });
        public static readonly Curve Along = new Curve(false,
            new[] { 0f, 0.078f, 0.173f, 0.278f, 0.391f, 0.511f, 0.635f, 0.757f, 0.869f, 0.948f, 0.981f, 0.988f, 1f },
            new[] { 0f, 0.023f, 0.063f, 0.128f, 0.216f, 0.32f, 0.435f, 0.561f, 0.696f, 0.827f, 0.931f, 0.99f, 1f });
        public static readonly Curve Lift = new Curve(false,
            new[] { 0f, 0.031f, 0.04f, 0.032f, 0.017f, 0.003f, 0f, 0f, 0f, 0.001f, 0.002f, 0.006f, 0f },
            new[] { 0f, 0.087f, 0.191f, 0.285f, 0.326f, 0.3f, 0.223f, 0.139f, 0.083f, 0.054f, 0.037f, 0.019f, 0f });
        public static readonly Curve Pitch = new Curve(false,
            new[] { 1.267f, 1.205f, 1.037f, 0.829f, 0.593f, 0.335f, 0.073f, -0.179f, -0.405f, -0.537f, -0.49f, -0.294f, -0.143f },
            new[] { 0.973f, 1.271f, 1.512f, 1.721f, 1.777f, 1.639f, 1.299f, 0.859f, 0.388f, -0.028f, -0.289f, -0.306f, -0.138f });
        public static readonly Curve Roll = new Curve(false,
            new[] { -0.143f, -0.043f, -0.021f, -0.01f, 0.006f, 0.029f, 0.067f, 0.12f, 0.2f, 0.347f, 0.613f, 1.013f, 1.267f },
            new[] { -0.138f, -0.104f, -0.069f, -0.034f, -0.001f, 0.035f, 0.083f, 0.153f, 0.252f, 0.387f, 0.567f, 0.774f, 0.973f });
    }
}
