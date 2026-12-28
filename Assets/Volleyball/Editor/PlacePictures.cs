using UnityEditor;
using UnityEngine;

namespace Volleyball.Editor
{
    /// <summary>Tells Unity what each picture in Resources/Places is for, going by its name.</summary>
    class PlacePictures : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Resources/Places/")) return;
            var picture = (TextureImporter)assetImporter;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool sky = name.StartsWith("sky_"), data = name == "prints" || name == "ripples" || name == "foam";
            picture.textureType = name.EndsWith("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            picture.sRGBTexture = !data && !name.EndsWith("_normal");
            picture.maxTextureSize = sky ? 4096 : 2048;
            picture.npotScale = TextureImporterNPOTScale.None;
            picture.mipmapEnabled = !sky;
            picture.anisoLevel = sky ? 1 : 8;
            picture.filterMode = FilterMode.Trilinear;
            picture.wrapMode = TextureWrapMode.Repeat;
            if (sky || name == "prints") picture.wrapModeV = TextureWrapMode.Clamp;
            // Smooth changes, like a sky, show up as steps in the smaller formats.
            picture.textureCompression = sky || data ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
            if (!assetPath.EndsWith(".png")) return;
            picture.alphaSource = TextureImporterAlphaSource.FromInput;
            picture.alphaIsTransparency = true;
            picture.wrapMode = name == "waterfall" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            // Without this, leaves get thinner the further away they are.
            picture.mipMapsPreserveCoverage = name != "waterfall" && name != "shaft" && name != "spray";
            picture.alphaTestReferenceValue = 0.42f;
        }
    }
}
