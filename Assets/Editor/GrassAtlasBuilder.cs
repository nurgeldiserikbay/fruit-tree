using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace FruitTree.Editor
{
    /// <summary>
    /// Paints the meadow's grass tufts (Resources/Vegetation/Grass/GrassAtlas,
    /// a 4x3 grid of 256 px cells, one per tuft variant) as real grass: dozens
    /// of thin blades per tuft, each tapering to a fine tip and leaning out,
    /// dark and shaded at the root, lighter towards the tip, the blades behind
    /// darker than those in front, a few dry straws among them. One tuft is
    /// dry summer grass, one is low and dense, two carry small wild flowers.
    /// Replaces the old illustrated tufts, which looked drawn next to the
    /// realistic landscapes and lawn. Painted once in the editor, so the game
    /// loads a plain texture and pays nothing at run time.
    /// </summary>
    public static class GrassAtlasBuilder
    {
        private const string Atlas = "Assets/Resources/Vegetation/Grass/GrassAtlas.png";
        private const int Cell = 256, Width = 1024, Height = 768;

        private static readonly Color RootGreen = new Color(.17f, .27f, .09f);
        private static readonly Color MidGreen = new Color(.39f, .57f, .19f);
        private static readonly Color TipGreen = new Color(.63f, .73f, .33f);
        private static readonly Color RootStraw = new Color(.42f, .35f, .18f);
        private static readonly Color MidStraw = new Color(.70f, .61f, .35f);
        private static readonly Color TipStraw = new Color(.85f, .77f, .52f);
        private static readonly Color Fill = new Color(.38f, .54f, .19f, 0f);

        private struct Blade
        {
            public float X, Y, Height, Lean, Bend, Width, Depth, Bright, Warm;
            public bool Dry;
        }

        [MenuItem("FruitTree/Vegetation/Paint Grass Atlas")]
        public static void Build()
        {
            var pixels = new Color[Width * Height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Fill;
            for (int variant = 0; variant < 10; variant++) PaintTuft(pixels, variant);
            var atlas = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            atlas.SetPixels(pixels);
            atlas.Apply();
            File.WriteAllBytes(Atlas, atlas.EncodeToPNG());
            Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(Atlas, ImportAssetOptions.ForceUpdate);
            Debug.Log("FruitTree: painted the realistic grass atlas.");
        }

        private static float Normal(System.Random random)
        {
            double u = 1.0 - random.NextDouble(), v = random.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u)) * System.Math.Cos(2.0 * System.Math.PI * v));
        }

        private static void PaintTuft(Color[] pixels, int variant)
        {
            var random = new System.Random(7100 + variant * 97);
            float Range(float low, float high) => low + (float)random.NextDouble() * (high - low);
            int originX = (variant % 4) * Cell, originY = (2 - variant / 4) * Cell;
            bool dry = variant == 4, low = variant == 8;
            Color? flower = variant == 7 ? new Color(.62f, .48f, .86f) : variant == 9 ? new Color(1f, .84f, .26f) : (Color?)null;
            int count = low ? 120 : 75 + random.Next(30);
            float tallest = low ? 115f : variant % 3 == 0 ? 238f : 214f;

            var blades = new List<Blade>(count);
            for (int i = 0; i < count; i++)
            {
                float spread = Mathf.Clamp(Normal(random) * (low ? 38f : 27f), -78f, 78f);
                float centre = 1f - .38f * Mathf.Abs(spread) / 70f;
                blades.Add(new Blade
                {
                    X = 128f + spread,
                    Y = Range(1f, 7f),
                    Height = tallest * Mathf.Lerp(.42f, 1f, Mathf.Pow((float)random.NextDouble(), .7f)) * centre,
                    Lean = spread / 70f * .42f + Normal(random) * .16f,
                    Bend = (spread >= 0f ? 1f : -1f) * Range(.05f, .48f) + Normal(random) * .08f,
                    Width = Range(2.2f, 4.6f) * (low ? .9f : 1f),
                    Depth = Range(0f, 1f),
                    Bright = Range(.84f, 1.16f),
                    Warm = Range(-.03f, .04f),
                    Dry = dry ? Range(0f, 1f) < .8f : Range(0f, 1f) < .08f
                });
            }
            // Keep every blade inside its own cell: one leaning out of it would be cut off.
            for (int i = 0; i < blades.Count; i++)
            {
                Blade blade = blades[i];
                float start = Mathf.Abs(blade.X - 128f), widest = start;
                for (float t = .1f; t <= 1.001f; t += .1f)
                    widest = Mathf.Max(widest, Mathf.Abs(blade.X + blade.Height * (blade.Lean * t + blade.Bend * t * t) - 128f));
                if (widest > 118f)
                {
                    float squeeze = Mathf.Max(0f, (118f - start) / (widest - start));
                    blade.Lean *= squeeze;
                    blade.Bend *= squeeze;
                    blades[i] = blade;
                }
            }
            blades.Sort((a, b) => a.Depth.CompareTo(b.Depth));

            var cover = new float[Cell * Cell];
            var colour = new Color[Cell * Cell];
            var touched = new List<int>(4096);
            foreach (Blade blade in blades)
            {
                touched.Clear();
                int steps = Mathf.CeilToInt(blade.Height * 1.6f);
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float x = blade.X + blade.Height * (blade.Lean * t + blade.Bend * t * t);
                    float y = blade.Y + blade.Height * t * (1f - .1f * blade.Bend * blade.Bend * t);
                    float dx = blade.Height * (blade.Lean + 2f * blade.Bend * t), dy = blade.Height;
                    float length = Mathf.Sqrt(dx * dx + dy * dy);
                    float nx = -dy / length, ny = dx / length;
                    float radius = (blade.Width * Mathf.Pow(1f - t, .85f) + .35f) * .5f;
                    Color body = BladeColour(blade, t);
                    int x0 = Mathf.FloorToInt(x - radius - 1f), x1 = Mathf.CeilToInt(x + radius + 1f);
                    int y0 = Mathf.FloorToInt(y - radius - 1f), y1 = Mathf.CeilToInt(y + radius + 1f);
                    for (int py = Mathf.Max(0, y0); py <= Mathf.Min(Cell - 1, y1); py++)
                        for (int px = Mathf.Max(0, x0); px <= Mathf.Min(Cell - 1, x1); px++)
                        {
                            float ox = px + .5f - x, oy = py + .5f - y;
                            float distance = Mathf.Sqrt(ox * ox + oy * oy);
                            float c = Mathf.Clamp01(radius - distance + .5f);
                            int index = py * Cell + px;
                            if (c <= cover[index]) continue;
                            if (cover[index] <= 0f) touched.Add(index);
                            // Folded blade: the side facing up-left catches the light.
                            float side = (ox * nx + oy * ny) / Mathf.Max(radius, .5f);
                            cover[index] = c;
                            colour[index] = body * (side > 0f ? 1.08f : .9f);
                        }
                }
                foreach (int index in touched)
                {
                    int px = index % Cell, py = index / Cell;
                    int target = (originY + py) * Width + originX + px;
                    float c = cover[index];
                    Color under = pixels[target];
                    Color mixed = under.a > 0f ? Color.Lerp(under, colour[index], c) : colour[index];
                    mixed.a = c + under.a * (1f - c);
                    pixels[target] = mixed;
                    cover[index] = 0f;
                }
            }

            if (flower.HasValue)
            {
                int flowers = 7;
                for (int i = 0; i < flowers; i++)
                {
                    float fx = 128f + Normal(random) * 40f, fy = Range(.55f, .92f) * tallest;
                    PaintStem(pixels, originX, originY, fx, fy);
                    PaintFlower(pixels, originX, originY, fx, fy, Range(3.2f, 4.6f), flower.Value * Range(.88f, 1.08f));
                }
            }
        }

        private static Color BladeColour(Blade blade, float t)
        {
            Color root = blade.Dry ? RootStraw : RootGreen;
            Color mid = blade.Dry ? MidStraw : MidGreen;
            Color tip = blade.Dry ? TipStraw : TipGreen;
            Color c = t < .35f ? Color.Lerp(root, mid, Mathf.SmoothStep(0f, 1f, t / .35f)) :
                Color.Lerp(mid, tip, Mathf.SmoothStep(0f, 1f, (t - .35f) / .65f));
            c = c * blade.Bright + new Color(blade.Warm, blade.Warm * .6f, -blade.Warm * .3f);
            // Blades behind are in the tuft's own shade; the root is darkest.
            c *= Mathf.Lerp(.8f, 1.08f, blade.Depth) * Mathf.Lerp(.7f, 1f, Mathf.SmoothStep(0f, .22f, t));
            c.a = 1f;
            return c;
        }

        private static void PaintStem(Color[] pixels, int originX, int originY, float x, float top)
        {
            for (float y = 2f; y < top; y += .5f)
            {
                float sway = (y / top) * (y / top) * 4f;
                Plot(pixels, originX, originY, x + sway, y, .7f, new Color(.18f, .30f, .10f) * Mathf.Lerp(.6f, 1f, y / top));
            }
        }

        private static void PaintFlower(Color[] pixels, int originX, int originY, float x, float y, float radius, Color petal)
        {
            x += 4f;
            for (int k = 0; k < 5; k++)
            {
                float a = k * Mathf.PI * 2f / 5f;
                Plot(pixels, originX, originY, x + Mathf.Cos(a) * radius * .7f, y + Mathf.Sin(a) * radius * .7f,
                    radius * .55f, petal * (k % 2 == 0 ? 1.05f : .92f));
            }
            Plot(pixels, originX, originY, x, y, radius * .35f, new Color(.95f, .78f, .25f));
        }

        private static void Plot(Color[] pixels, int originX, int originY, float x, float y, float radius, Color colour)
        {
            for (int py = Mathf.FloorToInt(y - radius - 1f); py <= Mathf.CeilToInt(y + radius + 1f); py++)
                for (int px = Mathf.FloorToInt(x - radius - 1f); px <= Mathf.CeilToInt(x + radius + 1f); px++)
                {
                    if (px < 0 || py < 0 || px >= Cell || py >= Cell) continue;
                    float distance = Mathf.Sqrt((px + .5f - x) * (px + .5f - x) + (py + .5f - y) * (py + .5f - y));
                    float c = Mathf.Clamp01(radius - distance + .5f);
                    if (c <= 0f) continue;
                    int target = (originY + py) * Width + originX + px;
                    Color under = pixels[target];
                    Color mixed = under.a > 0f ? Color.Lerp(under, colour, c) : colour;
                    mixed.a = c + under.a * (1f - c);
                    pixels[target] = mixed;
                }
        }
    }
}
