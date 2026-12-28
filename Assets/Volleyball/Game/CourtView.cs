using UnityEngine;
using Volleyball.Core;
using Volleyball.Places;

namespace Volleyball.Game
{
    /// <summary>The court lines, net, posts and antennas. Their colors change with the place.</summary>
    class CourtView
    {
        readonly Material line = Materials.Lit(Color.white), tape = Materials.Lit(Color.white), post = Materials.Lit(Color.white, 0.4f);

        public void Paint(Scenery place)
        {
            line.color = PlaceView.Of(place.Lines);
            tape.color = PlaceView.Of(place.Tape);
            post.color = PlaceView.Of(place.Posts);
        }

        public CourtView(Transform parent)
        {
            const float w = 0.06f, x = Court.HalfWidth, z = Court.HalfLength;
            Box(parent, "Left line", new Vector3(-x, 0.005f, 0), new Vector3(w, 0.02f, 2 * z), line);
            Box(parent, "Right line", new Vector3(x, 0.005f, 0), new Vector3(w, 0.02f, 2 * z), line);
            Box(parent, "Near line", new Vector3(0, 0.005f, -z), new Vector3(2 * x, 0.02f, w), line);
            Box(parent, "Far line", new Vector3(0, 0.005f, z), new Vector3(2 * x, 0.02f, w), line);

            BuildNet(parent);
        }

        void BuildNet(Transform parent)
        {
            Material cord = Materials.Lit(new Color(0.1f, 0.1f, 0.12f));
            const float width = 8.5f, top = Court.NetTop, bottom = Court.NetBottom;

            Box(parent, "Top tape", new Vector3(0, top - 0.035f, 0), new Vector3(width, 0.07f, 0.03f), tape);
            Box(parent, "Bottom tape", new Vector3(0, bottom + 0.035f, 0), new Vector3(width, 0.07f, 0.03f), tape);

            // All the cords go in one mesh so the net is a single draw.
            var parts = new System.Collections.Generic.List<CombineInstance>();
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Mesh mesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(cube);
            for (float x = -width / 2; x <= width / 2 + 0.01f; x += 0.125f)
                parts.Add(Part(mesh, new Vector3(x, (top + bottom) / 2, 0), new Vector3(0.008f, top - bottom, 0.008f)));
            for (float y = bottom; y <= top; y += 0.125f)
                parts.Add(Part(mesh, new Vector3(0, y, 0), new Vector3(width, 0.008f, 0.008f)));
            var cords = new GameObject("Net cords", typeof(MeshFilter), typeof(MeshRenderer));
            cords.transform.SetParent(parent, false);
            var combined = new Mesh();
            combined.CombineMeshes(parts.ToArray());
            cords.GetComponent<MeshFilter>().sharedMesh = combined;
            cords.GetComponent<MeshRenderer>().sharedMaterial = cord;

            Material antenna = Materials.Lit(new Color(0.9f, 0.15f, 0.15f));
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject pole = Materials.Shape(PrimitiveType.Cylinder, parent, post, "Post");
                pole.transform.localPosition = new Vector3(side * 5f, 1.3f, 0);
                pole.transform.localScale = new Vector3(0.07f, 1.3f, 0.07f);     // slim, so the near one hides little from the side camera
                Box(parent, "Rope", new Vector3(side * 4.62f, top - 0.04f, 0), new Vector3(0.75f, 0.015f, 0.015f), cord);
                Box(parent, "Antenna", new Vector3(side * Court.HalfWidth, bottom + 0.9f, 0), new Vector3(0.02f, 1.8f, 0.02f), antenna);
            }
        }

        static CombineInstance Part(Mesh mesh, Vector3 position, Vector3 scale) =>
            new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(position, Quaternion.identity, scale) };

        static void Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject box = Materials.Shape(PrimitiveType.Cube, parent, material, name);
            box.transform.localPosition = position;
            box.transform.localScale = scale;
        }
    }
}
