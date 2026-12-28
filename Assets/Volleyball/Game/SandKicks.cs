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
            public float Slid;
            public float Walked;
            public System.Numerics.Vector3 Last;
        }

        readonly ParticleSystem grains, clouds;
        readonly Feet[] feet = { new Feet(), new Feet(), new Feet(), new Feet() };
        bool ballDown;
        /// <summary>The color of the sand in sunlight.</summary>
        public Color Color = new Color(0.93f, 0.84f, 0.66f);

        public SandKicks(Transform parent)
        {
            grains = Make(parent, "Sand grains", 1500, 1, false);
            clouds = Make(parent, "Clouds of sand", 160, 0.45f, true);
        }

        static ParticleSystem Make(Transform parent, string name, int most, float gravity, bool cloud)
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
            size.enabled = cloud;
            size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0.4f, 0, 1.2f), new Keyframe(1, 1, 0, 0)));
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.35f), new GradientAlphaKey(0, 1) });
            color.color = fade;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Materials.Own("Dust");
            if (cloud)
            {
                renderer.sharedMaterial.SetFloat("_Painted", 1);
                renderer.sharedMaterial.SetTexture("_Cloud", Resources.Load<Texture2D>("Places/spray"));
                // The picture holds four clouds. Each one in the air is any of them, turned any way.
                ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = sheet.numTilesY = 2;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0);
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0, 0.999f);
            }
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
                if (f.Up && !up) Kick(at, way * 0.25f, 45, 2.3f, 0.75f);        // landing
                if (!f.Up && up) Kick(at, -way * 0.2f, 24, 1.8f, 0.55f);         // taking off
                if (p.IsDiving && !f.Diving) Kick(at, -way * 0.12f, 22, 2.0f, 0.55f);      // pushing off
                if (p.IsDiving)
                {
                    // The chest and arms plough through the sand once they're down.
                    f.Slid = f.Diving ? f.Slid + System.Numerics.Vector3.Distance(p.Position, f.Last) : 0;
                    if (f.Slid > 0.5f)
                    {
                        f.Slid -= 0.12f;
                        Kick(at + way.normalized * 0.45f, way * 0.28f, 10, 1.7f, 0.5f);
                    }
                }
                float moved = System.Numerics.Vector3.Distance(p.Position, f.Last);
                f.Walked = up || moved > 1 ? 0 : f.Walked + moved;
                if (f.Walked > 0.85f && way.magnitude > 1.6f)
                {
                    f.Walked = 0;
                    Kick(at, -way * 0.22f, 9, 1.4f, 0.34f);
                }
                f.Up = up;
                f.Diving = p.IsDiving;
                f.Last = p.Position;
            }
            bool down = match.Ball.Position.Y < Ball.Radius + 0.05f;
            if (down && !ballDown) Kick(match.Ball.Position.ToUnity(), match.Ball.Velocity.ToUnity() * 0.06f, 40, 2.4f, 0.7f);
            ballDown = down;
        }

        void Kick(Vector3 at, Vector3 way, int count, float up, float dust)
        {
            // Thrown sand is a little darker and warmer than the sunlit ground, which is mostly glare.
            Color shade = Color * new Color(1.03f, 0.93f, 0.79f);
            var bit = new ParticleSystem.EmitParams();
            for (int i = 0; i < count * 3; i++)
            {
                Vector2 side = Random.insideUnitCircle;
                bit.position = at + new Vector3(side.x, 0, side.y) * 0.14f;
                bit.velocity = way + new Vector3(side.x, Random.Range(0.3f, 1f) * up, side.y);
                bit.startLifetime = Random.Range(0.35f, 0.75f);
                bit.startSize = Random.Range(0.010f, 0.026f);
                Color color = shade * Random.Range(0.45f, 0.95f);
                color.a = 1;
                bit.startColor = color;
                grains.Emit(bit, 1);
            }
            for (int i = 0; i < Mathf.Max(1, count / 5); i++)
            {
                Vector2 side = Random.insideUnitCircle;
                bit.position = at + new Vector3(side.x * 0.12f, 0.06f, side.y * 0.12f);
                bit.velocity = way * 0.7f + new Vector3(side.x * 0.5f, Random.Range(0.25f, 0.6f) * up, side.y * 0.5f);
                bit.startLifetime = Random.Range(0.4f, 0.75f);
                bit.startSize = dust * Random.Range(0.7f, 1.2f);
                bit.rotation = Random.Range(0, 360f);
                bit.angularVelocity = Random.Range(-90f, 90f);
                Color color = shade * Random.Range(0.7f, 1f);
                color.a = 0.8f;
                bit.startColor = color;
                clouds.Emit(bit, 1);
            }
        }
    }
}
