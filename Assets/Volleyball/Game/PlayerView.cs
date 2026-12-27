using UnityEngine;
using Volleyball.Core;
using Joint = Volleyball.Core.Joint;

namespace Volleyball.Game
{
    /// <summary>Draws a plain stand-in player. A real character model replaces this in step 4.</summary>
    public class PlayerView
    {
        struct Bone
        {
            public Transform Shape;
            public Joint From, To;
            public float Thickness;
        }

        readonly Player player;
        readonly Skeleton skeleton = new Skeleton();
        readonly Bone[] bones;
        readonly GameObject body;
        readonly Transform head;
        readonly Transform marker;

        public PlayerView(Player player, Transform parent, Color shirt, Color skin)
        {
            this.player = player;
            var root = new GameObject(player.Stats.Name).transform;
            root.SetParent(parent, false);
            body = root.gameObject;
            Material shirtMaterial = Materials.Lit(shirt), skinMaterial = Materials.Lit(skin, 0.25f);
            Material shorts = Materials.Lit(shirt * 0.45f);

            bones = new[]
            {
                Make(root, Joint.Pelvis, Joint.Neck, 0.32f, shirtMaterial),
                Make(root, Joint.ShoulderL, Joint.ShoulderR, 0.17f, shirtMaterial),
                Make(root, Joint.HipL, Joint.HipR, 0.22f, shorts),
                Make(root, Joint.ShoulderL, Joint.ElbowL, 0.11f, skinMaterial),
                Make(root, Joint.ElbowL, Joint.HandL, 0.09f, skinMaterial),
                Make(root, Joint.ShoulderR, Joint.ElbowR, 0.11f, skinMaterial),
                Make(root, Joint.ElbowR, Joint.HandR, 0.09f, skinMaterial),
                Make(root, Joint.HipL, Joint.KneeL, 0.18f, shorts),
                Make(root, Joint.KneeL, Joint.FootL, 0.12f, skinMaterial),
                Make(root, Joint.HipR, Joint.KneeR, 0.18f, shorts),
                Make(root, Joint.KneeR, Joint.FootR, 0.12f, skinMaterial),
            };
            head = Materials.Shape(PrimitiveType.Sphere, root, skinMaterial, "Head").transform;
            head.localScale = new Vector3(0.21f, 0.27f, 0.23f);

            GameObject disc = Materials.Shape(PrimitiveType.Cylinder, root, Materials.Unlit(new Color(1f, 0.85f, 0.1f)), "Marker");
            disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            marker = disc.transform;
            marker.localScale = new Vector3(0.75f, 0.006f, 0.75f);
        }

        public void Update(Ball ball, bool active, float dt)
        {
            skeleton.Update(player, ball.Position, dt);
            foreach (Bone bone in bones)
            {
                Vector3 a = At(bone.From), b = At(bone.To);
                Vector3 along = b - a;
                float length = along.magnitude;
                bone.Shape.position = (a + b) / 2;
                if (length > 0.001f) bone.Shape.rotation = Quaternion.FromToRotation(Vector3.up, along);
                // Unity's capsule is 2 units tall and 1 wide.
                bone.Shape.localScale = new Vector3(bone.Thickness, (length + bone.Thickness) / 2, bone.Thickness);
            }
            head.position = At(Joint.Head);
            head.rotation = Quaternion.LookRotation(new Vector3(skeleton.Facing.X, 0, skeleton.Facing.Y));
            marker.gameObject.SetActive(active);
            marker.position = new Vector3(player.Position.X, 0.012f, player.Position.Z);
        }

        public void Remove() => Object.Destroy(body);

        Vector3 At(Joint joint) => skeleton.Joints[(int)joint].ToUnity();

        static Bone Make(Transform root, Joint from, Joint to, float thickness, Material material) => new Bone
        {
            Shape = Materials.Shape(PrimitiveType.Capsule, root, material, from + " to " + to).transform,
            From = from,
            To = to,
            Thickness = thickness
        };
    }
}
