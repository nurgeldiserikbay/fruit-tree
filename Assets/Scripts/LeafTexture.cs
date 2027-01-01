using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// The leaves of each species, drawn once at start-up instead of shipped
    /// as a photo. Every leaf card carries a small spray: a thin twig with
    /// seven to eleven life-size leaves in the species' own outline (round
    /// apple, slim pointed cherry, long peach, glossy citrus, narrow
    /// pomegranate), each a slightly different green, folded along a pale
    /// midrib, darker at the stalk and the rim, with a soft sheen, and the odd
    /// one turned to show its pale underside. Behind the twig sit a few leaves
    /// of the next spray in the crown's own shade, so the leaf mass has depth
    /// and few gaps. Leaves that overlap cast a soft shadow on the ones
    /// beneath. So the crown reads as thousands of real leaves, like the
    /// realistic landscapes behind it, with the same cards and vertices.
    /// Laid out on the same diagonal as the old photo leaf (stem lower left,
    /// tip upper right) and kept inside the card's outline, so the leaf
    /// cards' UVs, the wind and the tap test still fit. Readable on the CPU:
    /// a tap between the leaves passes through.
    /// </summary>
    public static class LeafTexture
    {
        public const int Size = 256;
        /// <summary>The shader's alpha cutoff; the smaller copies keep this much leaf.</summary>
        public const float Cutoff = .45f;
        // A card's frame is this much wider than long (ProceduralMesh.Leaf).
        private const float Aspect = 1.2f;
        // Real leaves are narrower than the old one-leaf card.
        private const float Slim = .7f;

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

        /// <summary>How a species' leaves sit on their twig.</summary>
        private readonly struct Spray
        {
            public readonly int Leaves;
            public readonly float Length, Gloss, Tilt;
            public readonly Color Twig;

            public Spray(int leaves, float length, float gloss, float tilt, Color twig)
            {
                Leaves = leaves;
                Length = length;
                Gloss = gloss;
                Tilt = tilt;
                Twig = twig;
            }
        }

        private struct Placed
        {
            public Vector2 Root, Along, Across;
            public float Length, Light;
            public Color Colour;
            public bool Back, Under;
        }

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Texture2D> SurfaceCache = new Dictionary<string, Texture2D>();

        /// <summary>The species' leaves (made on first use and kept).</summary>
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

        private static Spray SprayFor(string species)
        {
            var brown = new Color(.33f, .26f, .17f);
            var greenTwig = new Color(.27f, .35f, .16f);
            switch (species)
            {
                case "pear": return new Spray(9, .40f, .35f, 50f, brown);
                case "cherry": return new Spray(9, .42f, .3f, 44f, new Color(.38f, .22f, .17f));
                case "peach": return new Spray(11, .46f, .25f, 38f, new Color(.40f, .24f, .17f));
                case "apricot": return new Spray(8, .38f, .3f, 54f, new Color(.38f, .24f, .16f));
                case "plum": return new Spray(9, .38f, .25f, 48f, brown);
                case "orange":
                case "lemon":
                case "mandarin": return new Spray(7, .46f, .7f, 46f, greenTwig);
                case "pomegranate": return new Spray(11, .35f, .4f, 42f, new Color(.36f, .27f, .17f));
                default: return new Spray(9, .40f, .35f, 52f, brown);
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

        /// <summary>
        /// How far from the middle (in card widths) the card's own outline
        /// reaches at <paramref name="along"/>: the leaf mesh is a hexagon,
        /// narrow at the stem, full width from 0.19 to its widest point,
        /// 0.3 at 0.81 and closed at the tip.
        /// </summary>
        public static float CardHalfWidth(float along)
        {
            if (along <= 0f || along >= 1f) return 0f;
            if (along < .19f) return .5f * along / .19f;
            if (along < .41f) return .5f;
            if (along < .81f) return Mathf.Lerp(.5f, .3f, (along - .41f) / .4f);
            return .3f * (1f - along) / .19f;
        }

        // In card units: x across (times Aspect, so shapes are not squashed), y along.
        private static Vector2 ToCard(float a, float b)
        {
            float along = (a + b) / 1.4f + .5f;
            float across = (a - b) / 1.4f / .74f;
            return new Vector2(across * Aspect, along);
        }

        private static bool InsideCard(Vector2 p, float margin)
        {
            return Mathf.Abs(p.x / Aspect) < CardHalfWidth(p.y) - margin;
        }

        private static float TwigX(float along) => .02f * Mathf.Sin(2f * Mathf.PI * along);

        private static uint Hash(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text) hash = (hash ^ c) * 16777619;
            return hash;
        }

        // Shrinks the leaf until all of it sits inside the card's outline.
        private static float Fit(Shape shape, Vector2 root, Vector2 along, Vector2 across, float length)
        {
            for (int tries = 0; tries < 14; tries++)
            {
                bool fits = true;
                for (float u = .3f; u <= 1.001f && fits; u += .1f)
                {
                    float half = HalfWidth(shape, u) * Slim * length;
                    Vector2 mid = root + along * (u * length);
                    fits = InsideCard(mid + across * half, .025f) && InsideCard(mid - across * half, .025f);
                }
                if (fits) return length;
                length *= .92f;
            }
            return length;
        }

        private static List<Placed> Arrange(string species, Shape shape, Spray spray)
        {
            var random = new System.Random((int)(Hash(species) & 0x7fffffff));
            float Range(float low, float high) => low + (float)random.NextDouble() * (high - low);
            var leaves = new List<Placed>();

            // Behind the twig, a few leaves of the next spray in the crown's
            // own shade: they close the gaps and give the leaf mass its depth.
            float[] backRows = { .24f, .44f, .62f };
            foreach (float row in backRows)
                for (int s = -1; s <= 1; s += 2)
                {
                    float y = row + Range(-.04f, .04f);
                    var root = new Vector2(s * Range(.42f, .6f) * CardHalfWidth(y) * Aspect, y);
                    float degrees = s * Range(10f, 42f);
                    float radians = degrees * Mathf.Deg2Rad;
                    var along = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
                    var across = new Vector2(along.y, -along.x);
                    root -= along * (spray.Length * .35f);
                    float length = Fit(shape, root, along, across, spray.Length * Range(.85f, 1f));
                    float deep = Range(.6f, .74f);
                    Color colour = shape.Green * deep;
                    float grey = colour.grayscale;
                    colour = Color.Lerp(colour, new Color(grey * .9f, grey, grey * 1.08f), .18f);
                    leaves.Add(new Placed
                    {
                        Root = root, Along = along, Across = across, Length = length,
                        Light = Range(0f, 1f) < .5f ? 1f : -1f, Colour = colour, Back = true
                    });
                }
            int sides = spray.Leaves - 1;
            int underside = 1 + random.Next(Mathf.Max(1, sides - 1));
            for (int i = 0; i <= sides; i++)
            {
                bool tip = i == sides;
                float t = sides > 1 ? i / (float)(sides - 1) : 0f;
                float y = tip ? .6f : .13f + t * .6f;
                var root = new Vector2(TwigX(y), y);
                float side = i % 2 == 0 ? 1f : -1f;
                float degrees = tip ? Range(-5f, 5f) : side * (spray.Tilt * (1f - .4f * t) + Range(-6f, 6f));
                float radians = degrees * Mathf.Deg2Rad;
                var along = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
                var across = new Vector2(along.y, -along.x);
                float length = spray.Length * Range(.9f, 1.05f) *
                    (tip ? .95f : Mathf.Lerp(.82f, 1f, Mathf.SmoothStep(0f, .35f, t)) * (1f - .15f * t));
                length = Fit(shape, root, along, across, length);
                // Each leaf its own green: a little lighter or darker, a touch yellower or bluer.
                float bright = Range(.86f, 1.14f);
                float warm = Range(-.03f, .045f);
                Color colour = shape.Green * bright + new Color(warm, warm * .5f, -warm * .4f);
                if (i == underside)
                    colour = Color.Lerp(colour, new Color(.47f, .55f, .42f), .55f);
                leaves.Add(new Placed
                {
                    Root = root, Along = along, Across = across, Length = length,
                    Light = Range(0f, 1f) < .5f ? 1f : -1f, Colour = colour, Under = i == underside
                });
            }
            return leaves;
        }

        // How much of the leaf covers p (0-1, soft over about a texel), with its local u and v.
        private static float Cover(Shape shape, Placed leaf, Vector2 p, float texel, out float u, out float v, out float half)
        {
            Vector2 d = p - leaf.Root;
            u = Vector2.Dot(d, leaf.Along) / leaf.Length;
            float side = Vector2.Dot(d, leaf.Across);
            half = HalfWidth(shape, u) * Slim * leaf.Length;
            v = half > 0f ? side / half : 0f;
            if (half <= 0f) return 0f;
            return Mathf.Clamp01((half - Mathf.Abs(side)) / texel + .5f);
        }

        public static Texture2D Create(string species)
        {
            Shape shape = ShapeFor(species);
            Spray spray = SprayFor(species);
            List<Placed> leaves = Arrange(species, shape, spray);
            const int count = Size * Size;
            var colour = new Color[count];
            var alpha = new float[count];
            var where = new Vector2[count];
            float texel = Aspect * 1.4f / Size;
            for (int py = 0; py < Size; py++)
                for (int px = 0; px < Size; px++)
                    where[py * Size + px] = ToCard((px + .5f) / Size - .5f, (py + .5f) / Size - .5f);

            // The shaded leaves behind, then the twig, then its own leaves.
            foreach (Placed leaf in leaves)
                if (leaf.Back) PaintLeaf(shape, spray, leaf, where, colour, alpha, texel);
            PaintTwig(spray, where, colour, alpha, texel);
            foreach (Placed leaf in leaves)
                if (!leaf.Back) PaintLeaf(shape, spray, leaf, where, colour, alpha, texel);

            // Clear texels take the average green, so smaller copies keep no dark fringe.
            Color fill = shape.Green * .9f;
            var pixels = new Color[count];
            for (int i = 0; i < count; i++)
            {
                Color c = alpha[i] > 0f ? colour[i] : fill;
                c.a = alpha[i];
                pixels[i] = c;
            }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true)
            {
                name = "Leaves " + species,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2
            };
            texture.SetPixels(pixels, 0);
            WriteSmallerCopies(texture, pixels, fill);
            texture.Apply(false);
            return texture;
        }

        /// <summary>
        /// The relief of the species' leaves, texel for texel over
        /// <see cref="For"/>: red and green hold the surface normal's lean
        /// along the texture's u and v, blue the roughness (made on first use
        /// and kept; linear, for FruitTree/VertexLit's surface map). Each leaf
        /// is folded into a shallow trough along its midrib with the rim
        /// curling down, arched from stalk to tip and pressed with side veins;
        /// the odd leaf showing its underside bulges the other way and is
        /// matte, the twig is round and rough. So the sun catches one half of
        /// a leaf and the sky glances off its ridge, as on a real tree.
        /// </summary>
        public static Texture2D SurfaceFor(string species)
        {
            string key = species ?? "apple";
            if (SurfaceCache.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
            Texture2D texture = CreateSurface(key);
            SurfaceCache[key] = texture;
            return texture;
        }

        public static Texture2D CreateSurface(string species)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
            {
                name = "Leaf Relief " + species,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2
            };
            texture.SetPixels(SurfacePixels(species), 0);
            // Plain averaging suits relief: in the distance the folds and veins
            // even out and the leaf mass turns smoothly matte. Nothing reads it
            // back, so the CPU copy is let go.
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>The full-size relief texels of <see cref="SurfaceFor"/>, row by row from the bottom.</summary>
        public static Color[] SurfacePixels(string species)
        {
            Shape shape = ShapeFor(species);
            Spray spray = SprayFor(species);
            List<Placed> leaves = Arrange(species, shape, spray);
            const int count = Size * Size;
            var lean = new Vector2[count];
            var rough = new float[count];
            var where = new Vector2[count];
            float texel = Aspect * 1.4f / Size;
            for (int py = 0; py < Size; py++)
                for (int px = 0; px < Size; px++)
                {
                    int i = py * Size + px;
                    where[i] = ToCard((px + .5f) / Size - .5f, (py + .5f) / Size - .5f);
                    rough[i] = .6f;
                }

            // Painted in the same order as the colours, so overlaps agree.
            float glossy = Mathf.Lerp(.62f, .38f, spray.Gloss);
            foreach (Placed leaf in leaves)
                if (leaf.Back) ReliefLeaf(shape, leaf, where, lean, rough, texel, .6f);
            ReliefTwig(where, lean, rough, texel);
            foreach (Placed leaf in leaves)
                if (!leaf.Back) ReliefLeaf(shape, leaf, where, lean, rough, texel, leaf.Under ? .75f : glossy);

            var pixels = new Color[count];
            for (int i = 0; i < count; i++)
                pixels[i] = new Color(lean[i].x * .5f + .5f, lean[i].y * .5f + .5f, rough[i], 1f);
            return pixels;
        }

        // A lean of the surface in card space (x across, y along, in leaf
        // lengths per leaf length) as the normal map's lean along the texture's
        // u and v. The card's UVs run diagonally (see ToCard), so both card
        // directions feed both texture directions.
        private static Vector2 CardLeanToTexture(Vector2 lean)
        {
            const float acrossPerU = Aspect / (1.4f * .74f);
            const float alongPerU = 1f / 1.4f;
            // One texture unit spans about 1.36 leaf lengths on the card.
            const float toSlope = 1f / 1.36f;
            return new Vector2(lean.x * acrossPerU + lean.y * alongPerU,
                -lean.x * acrossPerU + lean.y * alongPerU) * toSlope;
        }

        private static void ReliefLeaf(Shape shape, Placed leaf, Vector2[] where, Vector2[] lean,
            float[] rough, float texel, float roughness)
        {
            Vector2 centre = leaf.Root + leaf.Along * (leaf.Length * .5f);
            float reach = leaf.Length * .62f + .05f;
            const float veinWidth = .18f;
            for (int i = 0; i < where.Length; i++)
            {
                Vector2 p = where[i];
                if ((p - centre).sqrMagnitude > reach * reach) continue;
                float cover = Cover(shape, leaf, p, texel, out float u, out float v, out float half);
                if (cover <= 0f) continue;
                float side = v < 0f ? -1f : 1f;
                float off = Mathf.Abs(v);
                // A shallow trough along the midrib, the rim curling down; an
                // upturned leaf bulges instead, a leaf behind folds less.
                float fold = (.45f - .9f * off) * (leaf.Under ? -1f : 1f) * (leaf.Back ? .7f : 1f);
                Vector2 tilt = -leaf.Across * (fold * side);
                // Arched from the stalk to the tip.
                tilt -= leaf.Along * (.24f * Mathf.Cos(Mathf.PI * Mathf.Clamp01(u)));
                // Side veins pressed in as soft grooves, as painted in the colour.
                float vein = u * 8f - off * 2.2f;
                float d = vein - Mathf.Round(vein);
                float groove = Mathf.Exp(-d * d / (veinWidth * veinWidth));
                float slope = -2f * d / (veinWidth * veinWidth) * groove;
                float depth = .0035f * (1f - off * off) * Mathf.SmoothStep(.1f, .3f, u);
                Vector2 acrossVein = leaf.Along * (8f / leaf.Length) -
                    leaf.Across * (2.2f * side / Mathf.Max(half, texel));
                tilt += acrossVein * (depth * slope);
                if (tilt.sqrMagnitude > 1f) tilt.Normalize();
                lean[i] = Vector2.Lerp(lean[i], CardLeanToTexture(tilt), cover);
                rough[i] = Mathf.Lerp(rough[i], roughness, cover);
            }
        }

        // The twig: round, so its sides turn away, and rough bark.
        private static void ReliefTwig(Vector2[] where, Vector2[] lean, float[] rough, float texel)
        {
            for (int i = 0; i < where.Length; i++)
            {
                Vector2 p = where[i];
                if (p.y < 0f || p.y > .9f) continue;
                float thick = Mathf.Lerp(.016f, .008f, p.y / .9f);
                float off = p.x - TwigX(p.y);
                float cover = Mathf.Clamp01((thick - Mathf.Abs(off)) / texel + .5f) * Mathf.Clamp01((.9f - p.y) / .03f);
                if (cover <= 0f) continue;
                var tilt = new Vector2(Mathf.Clamp(off / thick, -1f, 1f) * .85f, 0f);
                lean[i] = Vector2.Lerp(lean[i], CardLeanToTexture(tilt), cover);
                rough[i] = Mathf.Lerp(rough[i], .85f, cover);
            }
        }

        // The twig, thinning towards the tip.
        private static void PaintTwig(Spray spray, Vector2[] where, Color[] colour, float[] alpha, float texel)
        {
            for (int i = 0; i < where.Length; i++)
            {
                Vector2 p = where[i];
                if (p.y < 0f || p.y > .9f) continue;
                float thick = Mathf.Lerp(.016f, .008f, p.y / .9f);
                float off = Mathf.Abs(p.x - TwigX(p.y));
                float cover = Mathf.Clamp01((thick - off) / texel + .5f) * Mathf.Clamp01((.9f - p.y) / .03f);
                if (cover <= 0f) continue;
                float round = 1f - off / thick;
                Color bark = spray.Twig * Mathf.Lerp(.75f, 1.15f, Mathf.Clamp01(round));
                colour[i] = Color.Lerp(colour[i], bark, cover);
                alpha[i] = cover + alpha[i] * (1f - cover);
            }
        }

        private static void PaintLeaf(Shape shape, Spray spray, Placed leaf, Vector2[] where, Color[] colour, float[] alpha, float texel)
        {
            int count = where.Length;
            var shadowShift = new Vector2(.018f, -.026f);
            {
                Vector2 centre = leaf.Root + leaf.Along * (leaf.Length * .5f);
                float reach = leaf.Length * .62f + .05f;
                // A soft shadow on whatever already lies beneath.
                for (int i = 0; i < count; i++)
                {
                    if (alpha[i] <= 0f || (where[i] - centre).sqrMagnitude > reach * reach) continue;
                    float shade = Cover(shape, leaf, where[i] - shadowShift, texel * 6f, out _, out _, out _);
                    colour[i] *= 1f - .32f * shade;
                }
                for (int i = 0; i < count; i++)
                {
                    Vector2 p = where[i];
                    if ((p - centre).sqrMagnitude > reach * reach) continue;
                    float cover = Cover(shape, leaf, p, texel, out float u, out float v, out float half);
                    if (cover <= 0f) continue;
                    Color c = leaf.Colour;
                    float edge = v * v;
                    // Folded along the midrib: one half turned to the light. The
                    // relief map folds the leaf for the sun as well, so the
                    // painted hint stays faint.
                    c *= v * leaf.Light > 0f ? 1.04f : .93f;
                    // Deeper at the rim and at the stalk, fullest towards the tip.
                    c *= Mathf.Lerp(1.06f, .8f, edge) * Mathf.Lerp(.82f, 1.04f, Mathf.SmoothStep(0f, .45f, u));
                    // A soft sheen across the lit half; strongest on glossy citrus.
                    // Faint: the shader adds the sky's real reflection on top.
                    float band = (v * leaf.Light - .35f) / .32f;
                    float sheen = spray.Gloss * (leaf.Back ? .04f : .1f) * Mathf.Exp(-band * band) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u));
                    c += new Color(.85f, .95f, .75f) * sheen;
                    // Faint side veins running out and up from the midrib.
                    float vein = u * 8f - Mathf.Abs(v) * 2.2f;
                    float line = 1f - Mathf.Clamp01(Mathf.Abs(vein - Mathf.Round(vein)) / .1f);
                    c = Color.Lerp(c, c * 1.15f, line * .35f * (1f - edge) * Mathf.SmoothStep(.1f, .3f, u));
                    // A pale midrib and stalk, fading towards the tip.
                    float rib = 1f - Mathf.Clamp01(Mathf.Abs(v * half) / (.006f * (1f - u * .6f) + texel * .5f));
                    c = Color.Lerp(c, c * 1.4f + new Color(.05f, .05f, 0f), rib * .7f);
                    // A little grain so no two texels are quite alike.
                    float grain = Mathf.Sin(i * 12.9898f) * 43758.5453f;
                    grain -= Mathf.Floor(grain);
                    c *= .96f + .08f * grain;
                    colour[i] = Color.Lerp(colour[i], c, cover);
                    alpha[i] = cover + alpha[i] * (1f - cover);
                }
            }
        }

        /// <summary>
        /// Builds the mipmaps by hand: plain averaging would thin the small
        /// leaves away in the distance (their edges fall under the cutoff), so
        /// each smaller copy keeps as much solid leaf as the full one.
        /// </summary>
        private static void WriteSmallerCopies(Texture2D texture, Color[] full, Color fill)
        {
            float target = Solid(full, 1f);
            Color[] previous = full;
            int size = Size;
            for (int level = 1; level < texture.mipmapCount; level++)
            {
                int half = Mathf.Max(1, size / 2);
                var next = new Color[half * half];
                for (int y = 0; y < half; y++)
                    for (int x = 0; x < half; x++)
                    {
                        Color sum = Color.clear;
                        float a = 0f;
                        for (int dy = 0; dy < 2; dy++)
                            for (int dx = 0; dx < 2; dx++)
                            {
                                Color c = previous[Mathf.Min(size - 1, y * 2 + dy) * size + Mathf.Min(size - 1, x * 2 + dx)];
                                sum += c * c.a;
                                a += c.a;
                            }
                        Color mixed = a > 0f ? sum / a : fill;
                        mixed.a = a / 4f;
                        next[y * half + x] = mixed;
                    }
                // Find the alpha scale that keeps the same share above the cutoff.
                float low = 1f, high = 4f;
                for (int step = 0; step < 12; step++)
                {
                    float mid = (low + high) * .5f;
                    if (Solid(next, mid) < target) low = mid; else high = mid;
                }
                var scaled = new Color[next.Length];
                for (int i = 0; i < next.Length; i++)
                {
                    Color c = next[i];
                    c.a = Mathf.Min(1f, c.a * high);
                    scaled[i] = c;
                }
                texture.SetPixels(scaled, level);
                previous = next;
                size = half;
            }
        }

        private static float Solid(Color[] pixels, float scale)
        {
            int solid = 0;
            foreach (Color c in pixels)
                if (c.a * scale > Cutoff) solid++;
            return solid / (float)pixels.Length;
        }
    }
}
