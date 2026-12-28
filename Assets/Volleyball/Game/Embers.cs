using UnityEngine;
using UnityEngine.Rendering;

namespace Volleyball.Game
{
    /// <summary>Sparks that drift up from the lava around the court.</summary>
    static class Embers
    {
        public static void Make(Transform parent)
        {
            var system = new GameObject("Embers").AddComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            system.transform.position = new Vector3(0, -1.2f, 4);
            ParticleSystem.MainModule main = system.main;
            main.maxParticles = 420;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4, 8);
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 0.45f, 0.08f), new Color(1, 0.80f, 0.30f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.prewarm = true;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 60;
            // They start in a ring over the lava, and the wind carries some across the court.
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.rotation = new Vector3(90, 0, 0);
            shape.radius = 24;
            shape.donutRadius = 8;
            ParticleSystem.VelocityOverLifetimeModule drift = system.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(-1.6f, 0.8f);
            drift.y = new ParticleSystem.MinMaxCurve(0.7f, 2.2f);
            drift.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.25f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1, 0.4f, 0.3f), 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
            color.color = fade;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Materials.Own("Dust");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play();
        }
    }
}
