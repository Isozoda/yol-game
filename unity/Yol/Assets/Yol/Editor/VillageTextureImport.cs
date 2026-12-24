using UnityEditor;
using UnityEngine;

namespace Yol.EditorTools
{
    // The village aerial photo is taller than the default 2048 limit; keep it sharp.
    public sealed class VillageTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.EndsWith("Resources/yol_village.jpg")) return;
            var ti = (TextureImporter)assetImporter;
            ti.maxTextureSize = 4096; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.npotScale = TextureImporterNPOTScale.None;
            ti.sRGBTexture = true;
        }
    }
}
