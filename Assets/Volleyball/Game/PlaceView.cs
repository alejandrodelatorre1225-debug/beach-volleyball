using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Volleyball.Core;
using Volleyball.Places;

namespace Volleyball.Game
{
    /// <summary>
    /// Shows the scenery around the court. The shapes are worked out in the background, so the game keeps running
    /// while another court gets ready, and the old one stays until then.
    /// </summary>
    public class PlaceView
    {
        /// <summary>A shape, ready to hand to Unity.</summary>
        class Ready
        {
            public Vector3[] Points, Normals;
            public Vector2[] Uvs;
            public Vector4[] Colors;
            public int[] Triangles;
        }

        class Plan
        {
            public Place Kind;
            public Scenery Scenery;
            public Ready[] Shapes;
            public Ready Water;
            public Color32[] WaterColors;
        }

        readonly Transform parent;
        readonly Light sun;
        readonly List<Object> owned = new List<Object>();
        Transform shown;
        Task<Plan> working;
        Place wanted;
        // While a new place is being put together: its pieces so far, and the pictures still loading.
        Plan plan;
        Transform next;
        readonly List<Object> nextOwned = new List<Object>();
        readonly Dictionary<string, ResourceRequest> loading = new Dictionary<string, ResourceRequest>();
        readonly Dictionary<Paint, Material> paints = new Dictionary<Paint, Material>();
        int piece;
        int tidyIn;      // frames until the old pictures are cleared from memory

        /// <summary>The place on screen.</summary>
        public Scenery Scenery { get; private set; }
        public Place Kind { get; private set; }
        /// <summary>Called when another place appears.</summary>
        public event System.Action Changed;

        public PlaceView(Transform parent)
        {
            this.parent = parent;
            sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(parent, false);
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
        }

        /// <summary>Starts changing to another place. It appears after about a second.</summary>
        public void Show(Place kind)
        {
            wanted = kind;
            if (working == null && plan == null && (Scenery == null || Kind != kind)) working = Task.Run(() => Prepare(kind));
        }

        /// <summary>Waits until the right place is showing. For the start of a match, when it can't come in later.</summary>
        public void Finish()
        {
            while (working != null || plan != null) Step(true);
        }

        /// <summary>Call every frame. Does a little of the work each time.</summary>
        public void Update()
        {
            if (working != null || plan != null) Step(false);
            else if (tidyIn > 0 && --tidyIn == 0) Resources.UnloadUnusedAssets();
        }

        void Step(bool wait)
        {
            if (working != null)
            {
                if (!wait && !working.IsCompleted) return;
                plan = working.Result;
                working = null;
                Begin();
            }
            if (plan.Kind != wanted)
            {
                // Someone changed their mind while this one was on its way.
                Drop();
                Show(wanted);
                return;
            }
            if (!wait)
                foreach (ResourceRequest request in loading.Values)
                    if (!request.isDone) return;
            // A few thousandths of a second each frame, so nobody notices.
            float started = Time.realtimeSinceStartup;
            while (piece < plan.Shapes.Length)
            {
                Piece data = plan.Scenery.Pieces[piece];
                Add(data.Name, plan.Shapes[piece], PaintOf(data.Paint), data.Shadow);
                plan.Shapes[piece++] = null;
                if (!wait && Time.realtimeSinceStartup - started > 0.003f) return;
            }
            // The water and the change itself each get a frame of their own.
            if (plan.Water != null)
            {
                Add("Water", plan.Water, WaterPaint(plan.Scenery), false);
                plan.Water = null;
                if (!wait) return;
            }
            Swap();
        }

        // ---------------------------------------------------------------- away from the main thread

        static Plan Prepare(Place kind)
        {
            var plan = new Plan { Kind = kind, Scenery = Scenery.Of(kind) };
            plan.Shapes = new Ready[plan.Scenery.Pieces.Count];
            Parallel.For(0, plan.Shapes.Length, i => plan.Shapes[i] = Pack(plan.Scenery.Pieces[i].Shape, plan.Scenery.Pieces[i].Paint.Picture == null));
            if (plan.Scenery.Water == null) return plan;
            plan.Water = Pack(plan.Scenery.Water.Surface, false);
            plan.WaterColors = System.Array.ConvertAll(plan.Scenery.Water.Picture, c => (Color32)new Color(c.X, c.Y, c.Z, c.W));
            return plan;
        }

        static Ready Pack(MeshData data, bool plain)
        {
            int count = data.Points.Count;
            var ready = new Ready { Points = new Vector3[count], Normals = new Vector3[count], Uvs = new Vector2[count], Colors = new Vector4[count], Triangles = data.Triangles.ToArray() };
            for (int i = 0; i < count; i++)
            {
                ready.Points[i] = data.Points[i].ToUnity();
                ready.Normals[i] = data.Normals[i].ToUnity();
                ready.Uvs[i] = new Vector2(data.Uvs[i].X, data.Uvs[i].Y);
                System.Numerics.Vector4 c = data.Colors[i];
                // Plain colors are chosen by eye. Tints over a picture are how much brighter or darker it gets.
                ready.Colors[i] = plain ? new Vector4(Linear(c.X), Linear(c.Y), Linear(c.Z), c.W) : new Vector4(c.X, c.Y, c.Z, c.W);
            }
            return ready;
        }

        static float Linear(float c) => c <= 0.04045f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);

        // ---------------------------------------------------------------- putting it together

        void Begin()
        {
            next = new GameObject(MatchSetup.PlaceNames[(int)plan.Kind]).transform;
            next.SetParent(parent, false);
            next.gameObject.SetActive(false);
            piece = 0;
            foreach (Piece data in plan.Scenery.Pieces)
            {
                Load(data.Paint.Picture);
                if (data.Paint.Bumps > 0) Load(data.Paint.Picture + "_normal");
                if (data.Paint.Prints) Load("prints");
            }
            Load(plan.Scenery.Sky);
            if (plan.Water == null) return;
            Load("ripples");
            Load("foam");
        }

        void Load(string picture)
        {
            if (picture != null && !loading.ContainsKey(picture)) loading[picture] = Resources.LoadAsync<Texture2D>("Places/" + picture);
        }

        Texture2D Picture(string name) => (Texture2D)loading[name].asset;

        Material PaintOf(Paint paint)
        {
            if (paints.TryGetValue(paint, out Material material)) return material;
            material = paints[paint] = Materials.Own("Scenery");
            nextOwned.Add(material);
            System.Numerics.Vector3 tint = paint.Tint;
            if (paint.Picture != null) material.SetTexture("_Picture", Picture(paint.Picture));
            else tint = new System.Numerics.Vector3(Linear(tint.X), Linear(tint.Y), Linear(tint.Z));
            material.SetVector("_Tint", new Vector4(tint.X, tint.Y, tint.Z, paint.Solid));
            material.SetFloat("_Shine", paint.Shine);
            material.SetFloat("_Glow", paint.Glow);
            material.SetFloat("_Wind", paint.Wind);
            material.SetFloat("_Hot", paint.Hot);
            if (paint.Bumps > 0)
            {
                material.SetTexture("_Bumps", Picture(paint.Picture + "_normal"));
                material.SetFloat("_BumpSize", paint.Bumps);
                material.EnableKeyword("_BUMPS");
            }
            if (paint.Cut)
            {
                material.EnableKeyword("_CUT");
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.SetFloat("_Smooth", 1);
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            if (paint.Prints)
            {
                material.EnableKeyword("_PRINTS");
                material.SetTexture("_Prints", Picture("prints"));
            }
            if (paint.Flow != 0)
            {
                material.EnableKeyword("_FLOW");
                material.SetFloat("_Flow", paint.Flow);
                // Lava can't be seen through.
                if (paint.Hot > 0) return material;
                material.SetFloat("_From", (float)BlendMode.SrcAlpha);
                material.SetFloat("_To", (float)(paint.Solid < 1 ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
                material.SetFloat("_Depth", 0);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.renderQueue = (int)RenderQueue.Transparent;
            }
            return material;
        }

        void Add(string name, Ready ready, Material material, bool shadow)
        {
            var mesh = new Mesh { name = name };
            if (ready.Points.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(ready.Points);
            mesh.SetNormals(ready.Normals);
            mesh.SetUVs(0, ready.Uvs);
            mesh.SetUVs(1, ready.Colors);
            mesh.SetTriangles(ready.Triangles, 0);
            mesh.UploadMeshData(true);
            nextOwned.Add(mesh);
            var shape = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            shape.transform.SetParent(next, false);
            shape.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = shape.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void Swap()
        {
            Scenery look = plan.Scenery;
            Texture2D sky = Picture(look.Sky);
            Material skyPaint = Materials.Sky(sky);
            nextOwned.Add(skyPaint);

            if (shown != null) Object.Destroy(shown.gameObject);
            foreach (Object old in owned) Object.Destroy(old);
            owned.Clear();
            owned.AddRange(nextOwned);
            nextOwned.Clear();
            shown = next;
            next = null;
            shown.gameObject.SetActive(true);

            Scenery = look;
            Kind = plan.Kind;
            Forget();
            SetLight(look, skyPaint);
            if (look.Embers) Embers.Make(shown);
            tidyIn = 30;
            Changed?.Invoke();
        }

        void Drop()
        {
            if (next != null) Object.Destroy(next.gameObject);
            foreach (Object old in nextOwned) Object.Destroy(old);
            nextOwned.Clear();
            next = null;
            Forget();
        }

        void Forget()
        {
            plan = null;
            loading.Clear();
            paints.Clear();
        }

        Material WaterPaint(Scenery look)
        {
            Water water = look.Water;
            var picture = new Texture2D(Water.Size, Water.Size, TextureFormat.RGBA32, true, false) { wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            picture.SetPixels32(plan.WaterColors);
            picture.Apply(true, true);
            nextOwned.Add(picture);
            Material material = Materials.Own("Sea");
            nextOwned.Add(material);
            material.SetTexture("_Colors", picture);
            material.SetTexture("_Ripples", Picture("ripples"));
            material.SetTexture("_Foam", Picture("foam"));
            material.SetVector("_Area", new Vector4(water.From.X, water.From.Y, water.Width, 0));
            material.SetVector("_Horizon", Of(look.Mirror ?? look.Fog).linear);
            material.SetVector("_High", Of(look.High).linear);
            material.SetFloat("_Waves", water.Waves);
            material.SetFloat("_Shore", water.Shore);
            return material;
        }

        void SetLight(Scenery look, Material sky)
        {
            RenderSettings.skybox = sky;
            // The players and the net use Unity's own fog, and the scenery uses the same colors in its shader.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Of(look.Fog);
            RenderSettings.fogStartDistance = look.FogFrom;
            RenderSettings.fogEndDistance = look.FogTo;
            Vector4 fog = Of(look.Fog).linear;
            fog.w = 1;
            Shader.SetGlobalVector("_PlaceFog", fog);
            Shader.SetGlobalVector("_PlaceFogRange", new Vector4(look.FogFrom, look.FogTo, 0, 0));
            Shader.SetGlobalVector("_PlaceGust", new Vector4(-0.8f, 0, 0.35f, look.Wind));

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Of(look.Above);
            RenderSettings.ambientEquatorColor = Of(look.Around);
            RenderSettings.ambientGroundColor = Of(look.Below);
            sun.color = Of(look.SunColor);
            sun.intensity = look.SunPower;
            sun.transform.rotation = Quaternion.LookRotation(-look.Sun.ToUnity());
        }

        public static Color Of(System.Numerics.Vector3 c) => new Color(c.X, c.Y, c.Z);
    }
}
