using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Volleyball.Editor
{
    /// <summary>
    /// Makes the Windows game. Use the Volleyball menu, or run Unity with
    /// "-batchmode -quit -executeMethod Volleyball.Editor.GameBuilder.BuildWindows".
    /// </summary>
    public static class GameBuilder
    {
        const string Folder = "Assets/Volleyball/Resources/Materials";
        const string Output = "Build/BeachVolleyball/BeachVolleyball.exe";

        /// <summary>The game makes its materials while it runs, so save one of each kind for the build to include.</summary>
        [MenuItem("Volleyball/Prepare for a build")]
        public static void Prepare()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            Save("Lit", "Universal Render Pipeline/Lit", false);
            Save("LitBumps", "Universal Render Pipeline/Lit", true);
            Save("Skin", "Universal Render Pipeline/Lit", true, true);
            Save("Unlit", "Universal Render Pipeline/Unlit", false);
            Save("Sky", "Skybox/Panoramic", false);

            // The starter scene has no fog, so without this Unity would leave the fog out.
            var graphics = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            graphics.FindProperty("m_FogStripping").intValue = 1;
            graphics.FindProperty("m_FogKeepLinear").boolValue = true;
            graphics.FindProperty("m_FogKeepExp").boolValue = false;
            graphics.FindProperty("m_FogKeepExp2").boolValue = false;
            graphics.ApplyModifiedPropertiesWithoutUndo();

            PlayerSettings.productName = "Beach Volleyball";
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets();
        }

        static void Save(string name, string shaderName, bool bumps, bool shine = false)
        {
            string path = $"{Folder}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("Can't find the shader " + shaderName);
            var material = new Material(shader);
            if (bumps)
            {
                // Unity drops the keyword from a saved material with no bump texture, so give it a flat one.
                var flat = new Texture2D(4, 4, TextureFormat.RGBA32, false, true) { name = "Flat" };
                var pixels = new Color32[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(128, 128, 255, 255);
                flat.SetPixels32(pixels);
                flat.Apply();
                AssetDatabase.CreateAsset(material, path);
                AssetDatabase.AddObjectToAsset(flat, path);
                material.SetTexture("_BumpMap", flat);
                material.EnableKeyword("_NORMALMAP");
                if (shine)
                {
                    material.SetFloat("_SmoothnessTextureChannel", 1);
                    material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                }
                EditorUtility.SetDirty(material);
                return;
            }
            AssetDatabase.CreateAsset(material, path);
        }

        [MenuItem("Volleyball/Build the Windows game")]
        public static void BuildWindows()
        {
            Prepare();
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = Output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC
            });
            Debug.Log($"Build {report.summary.result}: {report.summary.totalErrors} errors, {report.summary.totalSize / 1048576} MB, at {Path.GetFullPath(Output)}");
            if (Application.isBatchMode) EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
