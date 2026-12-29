using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// A clean painted leaf for each species, drawn once at start-up instead of
    /// shipped as a photo: its own outline (round apple, slim pointed cherry,
    /// long peach, glossy citrus, narrow pomegranate), a deep green that is
    /// darker towards the edge, a pale midrib and faint side veins. Laid out on
    /// the same diagonal as the old photo leaf (stem lower left, tip upper
    /// right), so the leaf cards' UVs, the wind and the tap test still fit.
    /// Readable on the CPU: a tap on a leaf's empty corner passes through.
    /// </summary>
    public static class LeafTexture
    {
        public const int Size = 256;

        private readonly struct Shape
        {
            public readonly float WidestAt, HalfWidth, BaseRound, TipPoint, Teeth, ToothDepth;
            public readonly Color Green;

            public Shape(float widestAt, float halfWidth, float baseRound, float tipPoint,
                float teeth, float toothDepth, Color green)
            {
                WidestAt = widestAt;
                HalfWidth = halfWidth;
                BaseRound = baseRound;
                TipPoint = tipPoint;
                Teeth = teeth;
                ToothDepth = toothDepth;
                Green = green;
            }
        }

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();

        /// <summary>The species' leaf (made on first use and kept).</summary>
        public static Texture2D For(string species)
        {
            string key = species ?? "apple";
            if (Cache.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
            Texture2D texture = Create(key);
            Cache[key] = texture;
            return texture;
        }

        private static Shape ShapeFor(string species)
        {
            switch (species)
            {
                case "pear": return new Shape(.42f, .42f, .7f, 1f, 26f, .03f, new Color(.30f, .48f, .18f));
                case "cherry": return new Shape(.56f, .33f, .9f, 1.5f, 28f, .07f, new Color(.28f, .47f, .16f));
                case "peach": return new Shape(.40f, .25f, 1f, 1.6f, 36f, .035f, new Color(.31f, .51f, .20f));
                case "apricot": return new Shape(.36f, .44f, .55f, 1.3f, 24f, .05f, new Color(.33f, .52f, .19f));
                case "plum": return new Shape(.55f, .37f, .85f, 1.2f, 24f, .05f, new Color(.27f, .45f, .18f));
                case "orange": return new Shape(.45f, .33f, .9f, 1.15f, 0f, 0f, new Color(.19f, .38f, .14f));
                case "lemon": return new Shape(.45f, .32f, .9f, 1.3f, 0f, 0f, new Color(.21f, .40f, .14f));
                case "mandarin": return new Shape(.45f, .31f, .9f, 1.2f, 0f, 0f, new Color(.20f, .40f, .14f));
                case "pomegranate": return new Shape(.50f, .23f, 1f, 1.1f, 0f, 0f, new Color(.25f, .45f, .15f));
                default: return new Shape(.45f, .38f, .75f, 1.1f, 22f, .06f, new Color(.31f, .50f, .17f));
            }
        }

        /// <summary>
        /// Half the leaf's width (0-0.5 of the card) at <paramref name="along"/>
        /// (0 stem, 1 tip), teeth included.
        /// </summary>
        private static float HalfWidth(Shape shape, float along)
        {
            const float stalk = .07f;
            if (along < 0f || along > 1f) return -1f;
            if (along < stalk) return .016f;
            float t = (along - stalk) / (1f - stalk);
            // Widest at WidestAt: bend t so the sine's crest falls there.
            float bent = Mathf.Pow(t, Mathf.Log(.5f) / Mathf.Log(shape.WidestAt));
            float curve = Mathf.Sin(Mathf.PI * bent);
            curve = Mathf.Pow(Mathf.Max(curve, 0f), bent < .5f ? shape.BaseRound : shape.TipPoint);
            float half = shape.HalfWidth * curve;
            if (shape.Teeth > 0f)
            {
                // Small saw teeth pointing to the tip, none at the very base.
                float tooth = t * shape.Teeth - Mathf.Floor(t * shape.Teeth);
                half *= 1f - shape.ToothDepth * (1f - tooth) * Mathf.SmoothStep(0f, 1f, t * 4f);
            }
            return Mathf.Max(half, .016f * (1f - Mathf.SmoothStep(0f, .1f, t)));
        }

        public static Texture2D Create(string species)
        {
            Shape shape = ShapeFor(species);
            var pixels = new Color32[Size * Size];
            // One texel across the leaf in card units, for a soft one-texel edge.
            const float texel = 1f / Size / 1.4f / .74f;
            Color green = shape.Green;
            for (int py = 0; py < Size; py++)
                for (int px = 0; px < Size; px++)
                {
                    float a = (px + .5f) / Size - .5f, b = (py + .5f) / Size - .5f;
                    // Undo the diagonal layout (ProceduralMesh.LeafArtUV).
                    float along = (a + b) / 1.4f + .5f;
                    float across = (a - b) / 1.4f / .74f;
                    float half = HalfWidth(shape, along);
                    float inside = half > 0f ? Mathf.Clamp01((half - Mathf.Abs(across)) / texel + .5f) : 0f;
                    Color color = green;
                    if (inside > 0f)
                    {
                        float t = Mathf.Clamp01(along);
                        float toEdge = Mathf.Clamp01(Mathf.Abs(across) / Mathf.Max(half, .001f));
                        // Fuller green in the middle, deeper at the rim.
                        color *= Mathf.Lerp(1.1f, .78f, toEdge * toEdge);
                        // The two halves fold slightly along the midrib.
                        color *= across > 0f ? 1.04f : .96f;
                        // Faint side veins running out and up from the midrib.
                        float vein = t * 9f - Mathf.Abs(across) * 11f;
                        float line = 1f - Mathf.Clamp01(Mathf.Abs(vein - Mathf.Round(vein)) / .09f);
                        color = Color.Lerp(color, color * 1.18f + new Color(.02f, .03f, 0f),
                            line * .45f * (1f - toEdge) * Mathf.SmoothStep(.08f, .25f, t));
                        // A pale midrib and stalk, fading towards the tip.
                        float rib = 1f - Mathf.Clamp01(Mathf.Abs(across) / (.012f * (1f - t * .7f) + texel));
                        color = Color.Lerp(color, color * 1.45f + new Color(.06f, .06f, 0f), rib * .8f);
                        // A little grain so no two texels are quite alike.
                        float grain = Mathf.Sin(px * 12.9898f + py * 78.233f) * 43758.5453f;
                        grain -= Mathf.Floor(grain);
                        color *= .97f + .06f * grain;
                    }
                    color.a = inside;
                    pixels[py * Size + px] = color;
                }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "Leaf " + species,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2
            };
            texture.SetPixels32(pixels);
            texture.Apply(true);
            return texture;
        }
    }
}
