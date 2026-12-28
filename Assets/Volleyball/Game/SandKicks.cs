using UnityEngine;
using UnityEngine.Rendering;
using Volleyball.Core;

namespace Volleyball.Game
{
    /// <summary>Sand thrown up by feet, dives, landings and the ball.</summary>
    public class SandKicks
    {
        class Feet
        {
            public bool Up, Diving;
            public float Walked;
            public System.Numerics.Vector3 Last;
        }

        readonly ParticleSystem grains, puffs;
        readonly Feet[] feet = { new Feet(), new Feet(), new Feet(), new Feet() };
        bool ballDown;
        /// <summary>The color of the sand in sunlight.</summary>
        public Color Color = new Color(0.93f, 0.84f, 0.66f);

        public SandKicks(Transform parent)
        {
            grains = Make(parent, "Sand grains", 900, 1, 1);
            puffs = Make(parent, "Sand puffs", 160, 0.06f, 2.4f);
        }

        static ParticleSystem Make(Transform parent, string name, int most, float gravity, float grow)
        {
            var system = new GameObject(name).AddComponent<ParticleSystem>();
            system.transform.SetParent(parent, false);
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.maxParticles = most;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = grow > 1;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1 / grow, 1, 1));
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0, 1) });
            color.color = fade;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Materials.Own("Dust");
            // Grains are solid lumps, and puffs are soft.
            renderer.sharedMaterial.SetFloat("_Hard", grow > 1 ? 1.4f : 5);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        /// <summary>Call after each step of the match, before drawing.</summary>
        public void Update(Match match)
        {
            foreach (Player p in match.Players)
            {
                Feet f = feet[p.Id];
                Vector3 at = p.Position.ToUnity(), way = new Vector3(p.Velocity.X, 0, p.Velocity.Y);
                at.y = 0.02f;
                bool up = p.Airborne;
                if (f.Up && !up) Kick(at, way * 0.25f, 30, 1.9f, 0.6f);        // landing
                if (!f.Up && up) Kick(at, -way * 0.2f, 14, 1.5f, 0.4f);         // taking off
                if (p.IsDiving != f.Diving) Kick(at + way.normalized * (f.Diving ? 0.7f : 0), way * 0.4f, f.Diving ? 80 : 24, 2.8f, 0.9f);
                float moved = System.Numerics.Vector3.Distance(p.Position, f.Last);
                f.Walked = up || moved > 1 ? 0 : f.Walked + moved;
                if (f.Walked > 0.85f && way.magnitude > 1.6f)
                {
                    f.Walked = 0;
                    Kick(at, -way * 0.22f, 7, 1.2f, 0.26f);
                }
                f.Up = up;
                f.Diving = p.IsDiving;
                f.Last = p.Position;
            }
            bool down = match.Ball.Position.Y < Ball.Radius + 0.05f;
            if (down && !ballDown) Kick(match.Ball.Position.ToUnity(), match.Ball.Velocity.ToUnity() * 0.06f, 30, 2.0f, 0.5f);
            ballDown = down;
        }

        void Kick(Vector3 at, Vector3 way, int count, float up, float dust)
        {
            var bit = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector2 side = Random.insideUnitCircle;
                bit.position = at + new Vector3(side.x, 0, side.y) * 0.12f;
                bit.velocity = way + new Vector3(side.x * 1.1f, Random.Range(0.35f, 1f) * up, side.y * 1.1f);
                bit.startLifetime = Random.Range(0.35f, 0.70f);
                bit.startSize = Random.Range(0.03f, 0.10f);
                // Grains look dark against the lit sand, with a few that catch the sun.
                bit.startColor = Color * (i % 3 == 0 ? 1.05f : Random.Range(0.42f, 0.68f)) + new Color(0, 0, 0, 1);
                grains.Emit(bit, 1);
            }
            for (int i = 0; i < count / 4; i++)
            {
                Vector2 side = Random.insideUnitCircle;
                bit.position = at + new Vector3(side.x * 0.15f, 0.05f, side.y * 0.15f);
                bit.velocity = way * 0.5f + new Vector3(side.x, Random.Range(0.2f, 0.6f), side.y) * 0.6f;
                bit.startLifetime = Random.Range(0.45f, 0.9f);
                bit.startSize = dust * Random.Range(0.7f, 1.2f);
                // A cloud of sand is in its own shade, so it's darker than the ground behind it.
                Color color = Color * 0.80f;
                color.a = 0.50f;
                bit.startColor = color;
                puffs.Emit(bit, 1);
            }
        }
    }
}
