using System.IO;
using UnityEditor;
using UnityEngine;

namespace FruitTree.Editor
{
    /// <summary>
    /// Saves the meadow flowers' atlas (Resources/Vegetation/Flowers/FlowerAtlas)
    /// painted by <see cref="FlowerAtlasPainter"/>. Painted once in the editor,
    /// so the game loads a plain texture and pays nothing at run time.
    /// </summary>
    public static class FlowerAtlasBuilder
    {
        private const string Atlas = "Assets/Resources/Vegetation/Flowers/FlowerAtlas.png";

        [MenuItem("FruitTree/Vegetation/Paint Flower Atlas")]
        public static void Build()
        {
            float[] rgba = FlowerAtlasPainter.Paint();
            var pixels = new Color[FlowerAtlasPainter.Width * FlowerAtlasPainter.Height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color(rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]);
            var atlas = new Texture2D(FlowerAtlasPainter.Width, FlowerAtlasPainter.Height, TextureFormat.RGBA32, false);
            atlas.SetPixels(pixels);
            atlas.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Atlas));
            File.WriteAllBytes(Atlas, atlas.EncodeToPNG());
            Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(Atlas, ImportAssetOptions.ForceUpdate);
            Debug.Log("FruitTree: painted the meadow flower atlas.");
        }
    }
}
