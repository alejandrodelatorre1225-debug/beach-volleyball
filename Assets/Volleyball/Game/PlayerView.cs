using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Volleyball.Core;
using Bone = Volleyball.Core.Bone;

namespace Volleyball.Game
{
    /// <summary>Draws one player: their 3D model in team colours, moved by the skeleton.</summary>
    class PlayerView
    {
        readonly Player player;
        readonly Skeleton skeleton;
        readonly List<SkinnedMeshRenderer> faces = new List<SkinnedMeshRenderer>();
        readonly float[] shown = new float[Expression.Count];
        readonly Transform[] bones = new Transform[Skeleton.Count];
        readonly GameObject body;
        readonly Transform marker;
        readonly Material markerMaterial;
        /// <summary>Meshes and materials that only this player uses.</summary>
        readonly List<Object> own = new List<Object>();

        /// <summary>Degrees to turn the whole player, to show every side.</summary>
        public float Turn;
        public int FirstCelebration { set => skeleton.FirstCelebration = value; }
        /// <summary>Stops the breathing and swaying, for a close look.</summary>
        public bool Still { set => skeleton.Still = value; }

        /// <param name="built">From BuiltPlayers.Prepare, for a player that someone built.</param>
        public PlayerView(Player player, Transform parent, Color team, List<BuiltPlayers.Part> built = null)
        {
            this.player = player;
            body = new GameObject(player.Stats.Name);
            Transform root = body.transform;
            root.SetParent(parent, false);

            PlayerModel shape;
            List<(Mesh, Material)> parts;
            if (built != null)
            {
                shape = built[0].Model;
                parts = new List<(Mesh, Material)>();
                foreach (BuiltPlayers.Part part in built)
                {
                    (Mesh mesh, Material material) = BuiltPlayers.Finish(part);
                    parts.Add((mesh, material));
                    own.Add(mesh);
                    own.Add(material.mainTexture);
                    own.Add(material);
                }
            }
            else
            {
                shape = Models.Get(player.Stats.Name);
                parts = new List<(Mesh, Material)> { (Models.MeshOf(player.Stats.Name), Models.MaterialOf(player.Stats.Name, team)) };
            }
            skeleton = new Skeleton(player.Stats.HeightMeters, shape.Rest) { Hips = shape.Hips() };
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = new GameObject(((Bone)i).ToString()).transform;
                bones[i].SetParent(root, false);
            }
            foreach ((Mesh mesh, Material material) in parts)
            {
                var part = new GameObject(mesh.name);
                part.transform.SetParent(root, false);
                var skin = part.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = mesh;
                skin.bones = bones;
                skin.rootBone = bones[(int)Bone.Pelvis];
                skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 3.2f);
                skin.quality = SkinQuality.Bone4;
                skin.sharedMaterial = material;
                if (mesh.blendShapeCount == Expression.Count) faces.Add(skin);
            }

            markerMaterial = Materials.Unlit(Color.white);
            GameObject disc = Materials.Shape(PrimitiveType.Cylinder, root, markerMaterial, "Marker");
            disc.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            marker = disc.transform;
            marker.localScale = new Vector3(0.75f, 0.006f, 0.75f);
        }

        /// <param name="mark">The colour of the circle under the player, or nothing for no circle.</param>
        /// <param name="behind">How long ago the moment being drawn was, to fill in between the match's steps.</param>
        public void Update(System.Numerics.Vector3 ball, Color? mark, float dt, Mood mood = Mood.Playing, float behind = 0)
        {
            skeleton.Update(player, ball, dt, mood, behind);
            System.Numerics.Vector3 place = player.At(behind);
            Quaternion turn = Quaternion.AngleAxis(Turn, Vector3.up);
            var middle = new Vector3(place.X, 0, place.Z);
            for (int i = 0; i < bones.Length; i++)
            {
                System.Numerics.Quaternion q = skeleton.Rotations[i];
                bones[i].SetPositionAndRotation(middle + turn * (skeleton.Positions[i].ToUnity() - middle), turn * new Quaternion(q.X, q.Y, q.Z, q.W));
            }
            for (int i = 0; i < shown.Length; i++)
            {
                float amount = skeleton.Face.Amounts[i];
                if (Mathf.Abs(amount - shown[i]) < 0.004f) continue;
                shown[i] = amount;
                foreach (SkinnedMeshRenderer face in faces) face.SetBlendShapeWeight(i, amount * 100);
            }
            marker.gameObject.SetActive(mark.HasValue);
            if (mark.HasValue) markerMaterial.color = mark.Value;
            marker.position = new Vector3(place.X, 0.012f, place.Z);
        }

        public Vector3 Head => bones[(int)Bone.Head].position;
        public Vector3 HeadFaces => bones[(int)Bone.Head].forward;
        public Vector3 Hips => bones[(int)Bone.Pelvis].position;

        public bool Visible { set => body.SetActive(value); }

        public void Remove()
        {
            Object.Destroy(markerMaterial);
            Object.Destroy(body);
            foreach (Object thing in own) Object.Destroy(thing);
        }

        public static Mesh ToMesh(PlayerModel model, string name)
        {
            int count = model.Points.Length;
            Vector3[] points = new Vector3[count], normals = new Vector3[count];
            var texture = new Vector2[count];
            var pulls = new BoneWeight[count];
            for (int i = 0; i < count; i++)
            {
                points[i] = model.Points[i].ToUnity();
                normals[i] = model.Normals[i].ToUnity();
                texture[i] = new Vector2(model.TexturePoints[i].X, model.TexturePoints[i].Y);
                int k = i * 4;
                pulls[i] = new BoneWeight
                {
                    boneIndex0 = model.Bones[k], boneIndex1 = model.Bones[k + 1], boneIndex2 = model.Bones[k + 2], boneIndex3 = model.Bones[k + 3],
                    weight0 = model.Pull[k] / 255f, weight1 = model.Pull[k + 1] / 255f, weight2 = model.Pull[k + 2] / 255f, weight3 = model.Pull[k + 3] / 255f
                };
            }
            var unposed = new Matrix4x4[Skeleton.Count];
            for (int i = 0; i < unposed.Length; i++) unposed[i] = Matrix4x4.Translate(-model.Rest[i].ToUnity());
            var mesh = new Mesh { name = name, vertices = points, normals = normals, uv = texture, boneWeights = pulls, bindposes = unposed };
            mesh.SetTriangles(model.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();     // for the bumps
            for (int m = 0; m < model.Moves.Length; m++)
            {
                PlayerModel.Move move = model.Moves[m];
                Vector3[] by = new Vector3[count], turn = new Vector3[count];
                for (int i = 0; i < move.Ids.Length; i++)
                {
                    by[move.Ids[i]] = move.By[i].ToUnity();
                    turn[move.Ids[i]] = move.Turn[i].ToUnity();
                }
                mesh.AddBlendShapeFrame(((FaceMove)m).ToString(), 100, by, turn, null);
            }
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>The creases, strands and pores that go with a model file.</summary>
        public static Texture2D Bumps(string file)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { name = file, anisoLevel = 2 };
            texture.LoadImage(Resources.Load<TextAsset>(file + "-bumps").bytes, true);
            return texture;
        }

        /// <summary>Loads each model and texture once, however many matches are played.</summary>
        static class Models
        {
            static readonly Dictionary<string, PlayerModel> models = new Dictionary<string, PlayerModel>();
            static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
            static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

            // The Editor can keep these between plays, when what they point at is gone.
            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
            static void Forget()
            {
                models.Clear();
                meshes.Clear();
                materials.Clear();
            }

            public static PlayerModel Get(string id)
            {
                if (!models.TryGetValue(id, out PlayerModel model))
                    models[id] = model = PlayerModel.Read(Resources.Load<TextAsset>("Players/" + id + "-model").bytes);
                return model;
            }

            public static Mesh MeshOf(string id)
            {
                if (meshes.TryGetValue(id, out Mesh mesh)) return mesh;
                return meshes[id] = ToMesh(Get(id), id);
            }

            public static Material MaterialOf(string id, Color team)
            {
                string key = id + ColorUtility.ToHtmlStringRGB(team);
                if (materials.TryGetValue(key, out Material material)) return material;
                return materials[key] = Materials.Skin(Dressed(id, team), Bumps("Players/" + id), true);
            }

            /// <summary>The player's texture with the outfit coloured for their team.</summary>
            static Texture2D Dressed(string id, Color team)
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = id };
                texture.LoadImage(Resources.Load<TextAsset>("Players/" + id + "-texture").bytes);
                Color32[] pixels = texture.GetPixels32();
                int width = texture.width, height = texture.height;
                var colour = new System.Numerics.Vector3(team.r, team.g, team.b);
                System.Numerics.Vector3 trim = System.Numerics.Vector3.One, dark = colour * 0.12f + new System.Numerics.Vector3(0.05f, 0.05f, 0.07f);
                for (int y = (int)(PlayerModel.OutfitBottom * height); y < height; y++)
                    for (int x = (int)(PlayerModel.OutfitLeft * width); x < width; x++)
                    {
                        Color32 p = pixels[y * width + x];
                        System.Numerics.Vector3 c = PlayerModel.OutfitColor(new System.Numerics.Vector3(p.r, p.g, p.b) / 255, colour, trim, dark);
                        pixels[y * width + x] = new Color(c.X, c.Y, c.Z, p.a / 255f);    // alpha is how shiny it is
                    }
                texture.SetPixels32(pixels);
                texture.Apply(true);
                texture.Compress(true);
                texture.Apply(false, true);
                texture.anisoLevel = 4;
                return texture;
            }
        }
    }
}
