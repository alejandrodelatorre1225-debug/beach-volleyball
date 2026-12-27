using UnityEngine;
using Volleyball.Beach;

namespace Volleyball.Game
{
    /// <summary>Puts the beach into the scene and keeps the waves and palm trees moving.</summary>
    public class BeachView
    {
        static readonly Vector3 SunDirection = new Vector3(0.38f, 0.74f, -0.55f);

        readonly Sea sea = new Sea();
        readonly Mesh seaMesh, foamMesh;
        readonly Vector3[] seaPoints, seaNormals, foamPoints;
        readonly Material water;
        readonly Transform[] palms;
        readonly Quaternion[] palmTurns;

        public BeachView(Transform parent)
        {
            Material sand = Materials.Lit(Color.white, 0f, true);
            sand.mainTexture = Texture(Painter.Sand(), Painter.SandSize, Painter.SandSize, true, true);
            sand.SetTexture("_BumpMap", Texture(Painter.SandNormals(), Painter.SandSize, Painter.SandSize, false, true));
            Show(parent, "Sand", Build(Volleyball.Beach.Terrain.Build()), sand, false);

            var (seaColors, ripples) = Painter.Sea();
            water = Materials.Lit(Color.white, 0.86f, true);
            water.mainTexture = SeaPicture(seaColors, true);
            water.SetTexture("_BumpMap", SeaPicture(ripples, false));
            seaMesh = Build(sea.Surface);
            foamMesh = Build(sea.Foam);
            Show(parent, "Sea", seaMesh, water, false);
            Show(parent, "Foam", foamMesh, Materials.Unlit(Color.white), false);
            seaPoints = new Vector3[sea.Points.Length];
            seaNormals = new Vector3[sea.Normals.Length];
            foamPoints = new Vector3[sea.FoamPoints.Length];
            // The waves move the points every frame, so give both shapes room to stay on screen.
            seaMesh.MarkDynamic();
            foamMesh.MarkDynamic();
            seaMesh.bounds = foamMesh.bounds = new Bounds(new Vector3(0, 0, 250), new Vector3(1000, 20, 600));

            var spots = Layout.Palms();
            palms = new Transform[spots.Count];
            palmTurns = new Quaternion[spots.Count];
            PlantPalms(parent, spots);
            BuildSkyAndSun(parent);
        }

        public void Update(float time)
        {
            // The sea is far away and slow, so updating it on every second frame looks the same.
            if (Time.frameCount % 2 == 0) MoveSea(time);
            // The ripples drift along the shore.
            water.mainTextureOffset = new Vector2(time * 0.012f % 1, 0);

            for (int i = 0; i < palms.Length; i++)
            {
                float gust = Mathf.Sin(time * 0.9f + i * 1.7f) + 0.4f * Mathf.Sin(time * 2.3f + i);
                palms[i].localRotation = Quaternion.Euler(gust * 0.5f, 0, gust * 0.8f) * palmTurns[i];
            }
        }

        void MoveSea(float time)
        {
            sea.Move(time);
            Copy(sea.Points, seaPoints);
            Copy(sea.Normals, seaNormals);
            Copy(sea.FoamPoints, foamPoints);
            seaMesh.SetVertices(seaPoints);
            seaMesh.SetNormals(seaNormals);
            foamMesh.SetVertices(foamPoints);
        }

        void PlantPalms(Transform parent, System.Collections.Generic.List<PalmSpot> spots)
        {
            Material bark = Materials.Lit(new Color(0.55f, 0.45f, 0.35f), 0.05f);
            Material leaf = Materials.Lit(Color.white, 0.35f);
            // Green for young leaves, turning yellow and dry as they hang down.
            leaf.mainTexture = Texture(new[]
            {
                new System.Numerics.Vector3(0.23f, 0.48f, 0.17f),
                new System.Numerics.Vector3(0.34f, 0.50f, 0.18f),
                new System.Numerics.Vector3(0.59f, 0.55f, 0.27f)
            }, 3, 1, true, false);
            leaf.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            leaf.doubleSidedGI = true;

            var trunks = new Mesh[Layout.PalmShapes];
            var crowns = new Mesh[Layout.PalmShapes];
            for (int i = 0; i < Layout.PalmShapes; i++)
            {
                var (trunk, leaves) = Palm.Grow(i + 1);
                trunks[i] = Build(trunk);
                crowns[i] = Build(leaves);
            }
            for (int i = 0; i < spots.Count; i++)
            {
                Transform palm = new GameObject("Palm tree").transform;
                palm.SetParent(parent, false);
                palm.localPosition = spots[i].Position.ToUnity();
                palm.localScale = Vector3.one * spots[i].Size;
                palmTurns[i] = Quaternion.Euler(0, spots[i].Turn, 0);
                Show(palm, "Trunk", trunks[spots[i].Shape], bark, true);
                Show(palm, "Leaves", crowns[spots[i].Shape], leaf, true);
                palms[i] = palm;
            }
        }

        static void BuildSkyAndSun(Transform parent)
        {
            var direction = new System.Numerics.Vector3(SunDirection.x, SunDirection.y, SunDirection.z);
            Texture2D picture = Texture(Painter.Sky(direction), Painter.SkyWidth, Painter.SkyHeight, true, false);
            picture.wrapModeU = TextureWrapMode.Repeat;
            RenderSettings.skybox = Materials.Sky(picture);

            var horizon = new Color(Painter.HorizonColor.X, Painter.HorizonColor.Y, Painter.HorizonColor.Z);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = horizon;
            RenderSettings.fogStartDistance = 50;
            RenderSettings.fogEndDistance = 390;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.68f, 0.85f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.58f, 0.54f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.39f, 0.29f);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(parent, false);
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.95f, 0.84f);
            sun.intensity = 1.4f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.LookRotation(-SunDirection);
            RenderSettings.sun = sun;
        }

        static void Show(Transform parent, string name, Mesh mesh, Material material, bool shadow)
        {
            var shape = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            shape.transform.SetParent(parent, false);
            shape.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = shape.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadow
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Mesh Build(MeshData data)
        {
            var points = new Vector3[data.Points.Count];
            var normals = new Vector3[points.Length];
            var uvs = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = data.Points[i].ToUnity();
                normals[i] = data.Normals[i].ToUnity();
                uvs[i] = new Vector2(data.Uvs[i].X, data.Uvs[i].Y);
            }
            var mesh = new Mesh { vertices = points, normals = normals, uv = uvs, triangles = data.Triangles.ToArray() };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Texture2D SeaPicture(System.Numerics.Vector3[] colors, bool isColor)
        {
            Texture2D picture = Texture(colors, Painter.SeaSize, Painter.SeaSize, isColor, true);
            picture.wrapModeV = TextureWrapMode.Clamp;
            return picture;
        }

        static Texture2D Texture(System.Numerics.Vector3[] colors, int width, int height, bool isColor, bool tiles)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, tiles, !isColor)
            {
                wrapMode = tiles ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                anisoLevel = tiles ? 8 : 1
            };
            var pixels = new Color32[colors.Length];
            for (int i = 0; i < colors.Length; i++)
                pixels[i] = new Color32((byte)(colors[i].X * 255), (byte)(colors[i].Y * 255), (byte)(colors[i].Z * 255), 255);
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        static void Copy(System.Numerics.Vector3[] from, Vector3[] to)
        {
            for (int i = 0; i < from.Length; i++) to[i] = from[i].ToUnity();
        }
    }
}
