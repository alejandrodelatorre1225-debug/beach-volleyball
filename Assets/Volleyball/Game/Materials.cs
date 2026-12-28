using UnityEngine;

namespace Volleyball.Game
{
    static class Materials
    {
        // A finished build only includes shaders that a saved material uses, so new materials are copies of saved ones.
        // The "Prepare for a build" menu item makes them. Until then, the Editor finds the shaders by name.
        public static Material Lit(Color color, float smoothness = 0.1f, bool bumps = false)
        {
            var material = Copy(bumps ? "LitBumps" : "Lit", "Universal Render Pipeline/Lit", "Standard");
            material.color = color;
            material.SetFloat(material.shader.name == "Standard" ? "_Glossiness" : "_Smoothness", smoothness);
            if (bumps) material.EnableKeyword("_NORMALMAP");
            return material;
        }

        /// <summary>For players: the picture's alpha is how shiny each spot is.</summary>
        /// <param name="body">True for a whole body with skin, false for hair, hats and glasses.</param>
        public static Material Skin(Texture picture, Texture bumps, bool body)
        {
            Material material = Own("Player");
            material.mainTexture = picture;
            material.SetTexture("_BumpMap", bumps);
            material.SetFloat("_Whole", body ? 1 : 0);
            return material;
        }

        public static Material Unlit(Color color)
        {
            Material material = Copy("Unlit", "Universal Render Pipeline/Unlit", "Unlit/Color");
            material.color = color;
            return material;
        }

        public static Material Sky(Texture picture)
        {
            Material material = Copy("Sky", "Skybox/Panoramic", "Skybox/Panoramic");
            material.mainTexture = picture;
            return material;
        }

        /// <summary>One of the game's own shaders, from Resources/Shaders.</summary>
        public static Material Own(string shader) => new Material(Resources.Load<Shader>("Shaders/" + shader));

        static Material Copy(string saved, string shader, string backup)
        {
            var original = Resources.Load<Material>("Materials/" + saved);
            if (original != null) return new Material(original);
            Shader found = Shader.Find(shader);
            return new Material(found != null ? found : Shader.Find(backup));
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
