using System.IO;
using UnityEditor;
using UnityEngine;

namespace FruitTree.Editor
{
    /// <summary>
    /// Saves the sparrows' plumage (Resources/Wildlife/Sparrow) painted by
    /// <see cref="SparrowPainter"/>. Painted once in the editor, so the game
    /// loads a plain texture and pays nothing at run time.
    /// </summary>
    public static class SparrowTextureBuilder
    {
        private const string Texture = "Assets/Resources/Wildlife/Sparrow.png";

        [MenuItem("FruitTree/Wildlife/Paint Sparrow Plumage")]
        public static void Build()
        {
            float[] rgba = SparrowPainter.Paint();
            var pixels = new Color[SparrowPainter.Width * SparrowPainter.Height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color(rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], 1f);
            var plumage = new Texture2D(SparrowPainter.Width, SparrowPainter.Height, TextureFormat.RGB24, false);
            plumage.SetPixels(pixels);
            plumage.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(Texture));
            File.WriteAllBytes(Texture, plumage.EncodeToPNG());
            Object.DestroyImmediate(plumage);
            AssetDatabase.ImportAsset(Texture, ImportAssetOptions.ForceUpdate);
            Debug.Log("FruitTree: painted the sparrow plumage.");
        }
    }
}
