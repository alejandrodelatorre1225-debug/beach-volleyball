using UnityEngine;

namespace Volleyball.Game
{
    static class Materials
    {
        public static Material Lit(Color color, float smoothness = 0.1f)
        {
            Shader lit = Find("Universal Render Pipeline/Lit", "Standard");
            var material = new Material(lit) { color = color };
            material.SetFloat(lit.name == "Standard" ? "_Glossiness" : "_Smoothness", smoothness);
            return material;
        }

        public static Material Unlit(Color color)
        {
            return new Material(Find("Universal Render Pipeline/Unlit", "Unlit/Color")) { color = color };
        }

        static Shader Find(string first, string second)
        {
            Shader shader = Shader.Find(first);
            return shader != null ? shader : Shader.Find(second);
        }

        public static GameObject Shape(PrimitiveType type, Transform parent, Material material, string name)
        {
            GameObject shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            Object.Destroy(shape.GetComponent<Collider>());   // the match rules do their own physics
            shape.transform.SetParent(parent, false);
            shape.GetComponent<Renderer>().sharedMaterial = material;
            return shape;
        }
    }
}
