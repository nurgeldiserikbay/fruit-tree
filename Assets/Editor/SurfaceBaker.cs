using System.IO;
using UnityEditor;
using UnityEngine;

namespace FruitTree.Editor
{
    /// <summary>
    /// Bakes photographed surfaces (Poly Haven and ambientCG, CC0) into what
    /// the game's lit shader reads: the colour picture, and a "surface" map
    /// that holds the surface's relief and roughness in one picture: the
    /// normal's x and y in red and green (OpenGL convention, as Unity uses;
    /// the shader rebuilds z) and the perceptual roughness in blue.
    ///
    /// The sources are large and stay out of the repository: put the files
    /// named below in SurfaceSources/ at the project root, or point
    /// FRUITTREE_SURFACE_SOURCES at their folder, and run
    /// Fruit Tree/Surfaces/Bake Surface Maps. They download from
    /// https://polyhaven.com/a/bark_willow_02, https://polyhaven.com/a/sakura_bark
    /// (2k JPG: diff, nor_gl, rough) and https://ambientcg.com/a/Grass004 (1K-JPG).
    /// </summary>
    public static class SurfaceBaker
    {
        public const int Size = 1024;
        public const int JpegQuality = 95;

        private readonly struct Entry
        {
            public readonly string Output, Colour, Normal, Roughness;

            public Entry(string output, string colour, string normal, string roughness)
            {
                Output = output;
                Colour = colour;
                Normal = normal;
                Roughness = roughness;
            }
        }

        private static readonly Entry[] Entries =
        {
            // Old orchard bark: grey-brown scales in fissured plates (apple, pear, citrus, pomegranate).
            new Entry("Assets/Resources/TreeTextures/Bark", "bark_willow_02_diff_2k.jpg",
                "bark_willow_02_nor_gl_2k.jpg", "bark_willow_02_rough_2k.jpg"),
            // Smooth stone-fruit bark with its bands of lenticels (cherry, plum, peach, apricot).
            new Entry("Assets/Resources/TreeTextures/BarkSmooth", "sakura_bark_diff_2k.jpg",
                "sakura_bark_nor_gl_2k.jpg", "sakura_bark_rough_2k.jpg"),
            // The mown lawn's relief; its colour (Resources/Ground/Lawn.jpg) is already in the game.
            new Entry("Assets/Resources/Ground/Lawn", null,
                "Grass004_1K-JPG_NormalGL.jpg", "Grass004_1K-JPG_Roughness.jpg"),
        };

        public static string SourceFolder
        {
            get
            {
                string custom = System.Environment.GetEnvironmentVariable("FRUITTREE_SURFACE_SOURCES");
                if (!string.IsNullOrEmpty(custom)) return custom;
                return Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "SurfaceSources");
            }
        }

        [MenuItem("Fruit Tree/Surfaces/Bake Surface Maps")]
        public static void Bake()
        {
            string folder = SourceFolder;
            foreach (Entry entry in Entries)
            {
                if (entry.Colour != null)
                {
                    Color[] colour = Shrink(Load(folder, entry.Colour, out int cw), cw, true);
                    Write(entry.Output + ".jpg", colour, true);
                }
                Color[] normal = Shrink(Load(folder, entry.Normal, out int nw), nw, false);
                Color[] rough = Shrink(Load(folder, entry.Roughness, out int rw), rw, false);
                var surface = new Color[Size * Size];
                for (int i = 0; i < surface.Length; i++)
                {
                    // Re-normalise what the shrinking shortened, then keep x and y.
                    var n = new Vector3(normal[i].r * 2f - 1f, normal[i].g * 2f - 1f, normal[i].b * 2f - 1f);
                    n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.forward;
                    surface[i] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, rough[i].r, 1f);
                }
                Write(entry.Output + "_Surface.jpg", surface, false);
                Debug.Log($"SURFACEBAKE {entry.Output}: {Size}x{Size}, roughness {Average(rough):F2}" +
                    (entry.Colour != null ? "" : " (surface only)"));
            }
            AssetDatabase.Refresh();
            foreach (Entry entry in Entries)
            {
                if (entry.Colour != null) ConfigureImporter(entry.Output + ".jpg", true);
                ConfigureImporter(entry.Output + "_Surface.jpg", false);
            }
            Debug.Log("SURFACEBAKE done");
        }

        private static Color[] Load(string folder, string file, out int width)
        {
            string path = Path.Combine(folder, file);
            if (!File.Exists(path)) throw new FileNotFoundException("Surface source missing: " + path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            if (!texture.LoadImage(File.ReadAllBytes(path))) throw new InvalidDataException("Not a picture: " + path);
            if (texture.width != texture.height) throw new InvalidDataException("Surface sources must be square: " + path);
            width = texture.width;
            Color[] pixels = texture.GetPixels();
            Object.DestroyImmediate(texture);
            return pixels;
        }

        /// <summary>Halves the picture (box filter) until it is Size wide; colour is averaged in linear light.</summary>
        private static Color[] Shrink(Color[] pixels, int width, bool srgb)
        {
            if (srgb)
                for (int i = 0; i < pixels.Length; i++) pixels[i] = pixels[i].linear;
            while (width > Size)
            {
                int half = width / 2;
                var next = new Color[half * half];
                for (int y = 0; y < half; y++)
                    for (int x = 0; x < half; x++)
                    {
                        int a = y * 2 * width + x * 2;
                        next[y * half + x] = (pixels[a] + pixels[a + 1] + pixels[a + width] + pixels[a + width + 1]) * .25f;
                    }
                pixels = next;
                width = half;
            }
            if (width != Size) throw new InvalidDataException($"Surface sources must be {Size} or a power of two above it, not {width}");
            if (srgb)
                for (int i = 0; i < pixels.Length; i++) pixels[i] = pixels[i].gamma;
            return pixels;
        }

        private static float Average(Color[] pixels)
        {
            double sum = 0;
            foreach (Color c in pixels) sum += c.r;
            return (float)(sum / pixels.Length);
        }

        private static void Write(string path, Color[] pixels, bool srgb)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGB24, false, true);
            texture.SetPixels(pixels);
            texture.Apply(false);
            File.WriteAllBytes(path, texture.EncodeToJPG(JpegQuality));
            Object.DestroyImmediate(texture);
        }

        private static void ConfigureImporter(string path, bool colour)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Default;
            // The surface map is data, not colour: read as it is written.
            importer.sRGBTexture = colour;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.maxTextureSize = Size;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Standalone", overridden = true, maxTextureSize = Size, format = TextureImporterFormat.BC7,
            });
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = Size, format = TextureImporterFormat.ASTC_6x6,
            });
            importer.SaveAndReimport();
        }
    }
}
