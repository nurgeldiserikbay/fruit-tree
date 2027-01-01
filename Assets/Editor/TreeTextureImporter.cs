using UnityEditor;
using UnityEngine;

namespace FruitTree.Editor
{
    /// <summary>Keep optional generated textures mobile-friendly and preserve alpha
    /// readability for foliage-aware touch picking.</summary>
    public sealed class TreeTextureImporter : AssetPostprocessor
    {
        private const string Root = "Assets/Resources/TreeTextures/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.OrdinalIgnoreCase))
                return;

            var importer = (TextureImporter)assetImporter;
            bool leaf = assetPath.StartsWith(Root + "Leaves/",
                System.StringComparison.OrdinalIgnoreCase);
            // The photographed bark and its surface map (normal x, y and
            // roughness, see SurfaceBaker): the trunk fills the screen up
            // close, so they keep 1024 texels in a sharp compressed format.
            string file = System.IO.Path.GetFileName(assetPath);
            bool barkPhoto = !leaf && file.StartsWith("Bark", System.StringComparison.OrdinalIgnoreCase);
            bool surface = file.EndsWith("_Surface.jpg", System.StringComparison.OrdinalIgnoreCase);
            int size = barkPhoto ? 1024 : 512;
            importer.textureType = TextureImporterType.Default;
            // A surface map is data, read as it is written.
            importer.sRGBTexture = !surface;
            importer.mipmapEnabled = true;
            // Single leaf cutouts must not repeat their opposite edge into the
            // transparent silhouette. Bark and fruit skins still tile.
            importer.wrapMode = leaf ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = barkPhoto ? FilterMode.Trilinear : FilterMode.Bilinear;
            if (barkPhoto) importer.anisoLevel = 4;
            importer.maxTextureSize = size;
            importer.alphaSource = leaf
                ? TextureImporterAlphaSource.FromInput
                : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = leaf;
            // Picking checks the alpha texel to avoid collecting fruits hidden
            // behind a visible leaf. Other textures can discard CPU copies.
            importer.isReadable = leaf;
            importer.textureCompression = barkPhoto
                ? TextureImporterCompression.CompressedHQ
                : TextureImporterCompression.Compressed;

            var android = importer.GetPlatformTextureSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = size;
            android.format = barkPhoto ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.Automatic;
            android.compressionQuality = 50;
            importer.SetPlatformTextureSettings(android);
            if (barkPhoto)
            {
                var standalone = importer.GetPlatformTextureSettings("Standalone");
                standalone.name = "Standalone";
                standalone.overridden = true;
                standalone.maxTextureSize = size;
                standalone.format = TextureImporterFormat.BC7;
                importer.SetPlatformTextureSettings(standalone);
            }
        }
    }
}
