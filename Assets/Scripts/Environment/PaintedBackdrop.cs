using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// One distant silhouette in the painted backdrop, heights in units of the
    /// view direction's y (0.1 is about six degrees above the horizon).
    /// </summary>
    public readonly struct LandLayer
    {
        public readonly Color Color;
        /// <summary>Base height, wave height, waves around the horizon (whole number), peakiness 0-1.</summary>
        public readonly Vector4 Shape;
        /// <summary>Tree crowns around the horizon (whole number), crown height, width 0-1.5, gaps 0-1.</summary>
        public readonly Vector4 Crowns;
        /// <summary>Roof blocks around the horizon (whole number), roof height, snow line 0-1 (0 none), how high the mist reaches 0-1.</summary>
        public readonly Vector4 Extra;
        /// <summary>Crown form: pointed 0-1 (firs), pillar 0-1 (steep sides and flat tops: karst, pines).</summary>
        public readonly Vector4 Form;

        public LandLayer(Color color, Vector4 shape, Vector4 crowns = default, Vector4 extra = default,
            Vector4 form = default)
        {
            Color = color;
            Shape = shape;
            Crowns = crowns;
            Extra = extra;
            Form = form;
        }

        public bool Visible => Color.a > 0f;
        public float Top => Visible ? Shape.x + Shape.y + Crowns.y + Extra.y : -1f;

        public static readonly LandLayer None = new LandLayer(Color.clear, Vector4.zero);
    }

    /// <summary>
    /// A hand-painted sky for each theme: soft clouds over one to three layers of
    /// distant hills, tree lines, peaks or roofs, drawn by the sky shader from a
    /// small tiling noise texture. It matches the picture-book trees, has no
    /// seams or blur, follows weather and the hour, and replaces the 4K photo
    /// panoramas that clashed with the painted scene and filled the download.
    /// </summary>
    public readonly struct PaintedBackdrop
    {
        /// <summary>The fog the distance and the foot of every hill dissolve into.</summary>
        public readonly Color Mist;
        public readonly Color CloudLit, CloudShade;
        /// <summary>Cover 0-1, edge softness, scale, drift per second.</summary>
        public readonly Vector4 Clouds;
        public readonly LandLayer Far, Mid, Near;
        public readonly bool Lake;

        private PaintedBackdrop(Color mist, Color cloudLit, Color cloudShade, Vector4 clouds,
            LandLayer far, LandLayer mid, LandLayer near, bool lake = false)
        {
            Mist = mist;
            CloudLit = cloudLit;
            CloudShade = cloudShade;
            Clouds = clouds;
            Far = far;
            Mid = mid;
            Near = near;
            Lake = lake;
        }

        /// <summary>The highest point any silhouette can reach (the shader skips the sky above it).</summary>
        public float LandTop => Mathf.Max(0f, Mathf.Max(Far.Top, Mathf.Max(Mid.Top, Near.Top))) + .01f;

        private static readonly Color White = new Color(1f, 1f, 1f, 1f);
        private static readonly Color SoftShade = new Color(.72f, .80f, .93f, 1f);

        public static PaintedBackdrop For(EnvironmentTheme theme)
        {
            switch (theme)
            {
                case EnvironmentTheme.Park:
                    // Low far hills, then a long line of rounded park trees.
                    return new PaintedBackdrop(new Color(.80f, .89f, .86f), White, SoftShade,
                        new Vector4(.46f, .08f, .48f, .004f),
                        new LandLayer(new Color(.52f, .67f, .72f, 1f), new Vector4(-.01f, .07f, 8f, .1f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.32f, .52f, .37f, 1f), new Vector4(-.012f, .03f, 13f, 0f),
                            new Vector4(140f, .045f, 1.25f, .15f), new Vector4(0f, 0f, 0f, .2f)),
                        LandLayer.None);
                case EnvironmentTheme.CityPark:
                    // A pale skyline beyond the park trees.
                    return new PaintedBackdrop(new Color(.85f, .85f, .84f), White, new Color(.76f, .80f, .90f, 1f),
                        new Vector4(.40f, .08f, .48f, .004f),
                        new LandLayer(new Color(.60f, .66f, .75f, 1f), new Vector4(-.01f, .015f, 6f, 0f),
                            extra: new Vector4(150f, .11f, 0f, .3f)),
                        new LandLayer(new Color(.33f, .52f, .40f, 1f), new Vector4(-.012f, .022f, 12f, 0f),
                            new Vector4(150f, .04f, 1.2f, .25f), new Vector4(0f, 0f, 0f, .2f)),
                        LandLayer.None);
                case EnvironmentTheme.Mountains:
                    // Snow-capped peaks over green foothills and a dark line of firs.
                    return new PaintedBackdrop(new Color(.80f, .88f, .92f), White, new Color(.74f, .80f, .93f, 1f),
                        new Vector4(.38f, .08f, .45f, .004f),
                        new LandLayer(new Color(.50f, .60f, .76f, 1f), new Vector4(-.01f, .2f, 9f, .85f),
                            extra: new Vector4(0f, 0f, .72f, .45f)),
                        new LandLayer(new Color(.40f, .58f, .55f, 1f), new Vector4(-.012f, .09f, 13f, .5f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.22f, .40f, .33f, 1f), new Vector4(-.014f, .02f, 15f, 0f),
                            new Vector4(220f, .04f, 1.3f, .2f), new Vector4(0f, 0f, 0f, .2f),
                            new Vector4(1f, 0f, 0f, 0f)));
                case EnvironmentTheme.JapaneseGarden:
                    // Misty mountains, soft hills and wide, flat-topped pines.
                    return new PaintedBackdrop(new Color(.90f, .90f, .88f), new Color(1f, .98f, .97f, 1f),
                        new Color(.82f, .79f, .90f, 1f), new Vector4(.36f, .09f, .45f, .003f),
                        new LandLayer(new Color(.52f, .58f, .74f, 1f), new Vector4(-.01f, .17f, 6f, .65f),
                            extra: new Vector4(0f, 0f, .8f, .55f)),
                        new LandLayer(new Color(.44f, .58f, .56f, 1f), new Vector4(-.012f, .06f, 11f, .2f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.22f, .36f, .30f, 1f), new Vector4(-.014f, .012f, 14f, 0f),
                            new Vector4(64f, .035f, 1.45f, .45f), new Vector4(0f, 0f, 0f, .2f),
                            new Vector4(0f, .6f, 0f, 0f)));
                case EnvironmentTheme.ChineseGarden:
                    // Steep karst towers fading into warm mist, as in an ink painting.
                    return new PaintedBackdrop(new Color(.93f, .89f, .83f), new Color(1f, .97f, .92f, 1f),
                        new Color(.84f, .79f, .86f, 1f), new Vector4(.32f, .09f, .45f, .003f),
                        new LandLayer(new Color(.55f, .61f, .68f, 1f), new Vector4(-.01f, .05f, 23f, .3f),
                            new Vector4(96f, .17f, .5f, .1f), new Vector4(0f, 0f, 0f, .6f),
                            new Vector4(0f, .3f, 0f, 0f)),
                        new LandLayer(new Color(.40f, .51f, .54f, 1f), new Vector4(-.012f, .035f, 27f, .3f),
                            new Vector4(110f, .11f, .5f, .25f), new Vector4(0f, 0f, 0f, .45f),
                            new Vector4(0f, .3f, 0f, 0f)),
                        new LandLayer(new Color(.30f, .43f, .38f, 1f), new Vector4(-.014f, .015f, 12f, 0f),
                            new Vector4(90f, .035f, 1.2f, .35f), new Vector4(0f, 0f, 0f, .2f)));
                case EnvironmentTheme.Lakeside:
                    // A calm lake reaching to blue hills and a far wooded shore.
                    return new PaintedBackdrop(new Color(.82f, .91f, .93f), White, SoftShade,
                        new Vector4(.46f, .08f, .48f, .004f),
                        new LandLayer(new Color(.48f, .62f, .76f, 1f), new Vector4(-.004f, .085f, 6f, .3f),
                            extra: new Vector4(0f, 0f, 0f, .3f)),
                        new LandLayer(new Color(.30f, .48f, .42f, 1f), new Vector4(-.003f, .008f, 10f, 0f),
                            new Vector4(200f, .024f, 1.2f, .35f), new Vector4(0f, 0f, 0f, .15f)),
                        LandLayer.None, lake: true);
                case EnvironmentTheme.EveningGarden:
                    // Violet hills against a peach sunset, clouds lit from below.
                    return new PaintedBackdrop(new Color(.86f, .66f, .66f), new Color(1f, .80f, .64f, 1f),
                        new Color(.62f, .50f, .68f, 1f), new Vector4(.42f, .09f, .45f, .003f),
                        new LandLayer(new Color(.56f, .42f, .56f, 1f), new Vector4(-.01f, .09f, 8f, .2f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.28f, .22f, .34f, 1f), new Vector4(-.012f, .02f, 12f, 0f),
                            new Vector4(130f, .04f, 1.25f, .25f), new Vector4(0f, 0f, 0f, .2f)),
                        LandLayer.None);
                default:
                    // Meadow: rolling blue-green hills with clumps of trees.
                    return new PaintedBackdrop(new Color(.83f, .92f, .90f), White, SoftShade,
                        new Vector4(.48f, .08f, .48f, .004f),
                        new LandLayer(new Color(.50f, .66f, .74f, 1f), new Vector4(-.01f, .11f, 7f, .2f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.38f, .58f, .40f, 1f), new Vector4(-.012f, .055f, 11f, 0f),
                            new Vector4(110f, .026f, 1.2f, .45f), new Vector4(0f, 0f, 0f, .25f)),
                        LandLayer.None);
            }
        }
        private static readonly int PaintedId = Shader.PropertyToID("_Painted");
        private static readonly int NoiseId = Shader.PropertyToID("_PaintNoise");
        private static readonly int CloudLitId = Shader.PropertyToID("_CloudLit");
        private static readonly int CloudShadeId = Shader.PropertyToID("_CloudShade");
        private static readonly int CloudsId = Shader.PropertyToID("_Clouds");
        private static readonly int LandTopId = Shader.PropertyToID("_LandTop");
        private static readonly int WaterId = Shader.PropertyToID("_Water");

        /// <summary>Sets every backdrop value on the sky material.</summary>
        public void ApplyTo(Material sky)
        {
            if (sky == null || !sky.HasProperty(PaintedId)) return;
            sky.SetFloat(PaintedId, 1f);
            sky.SetTexture(NoiseId, PaintNoise.Texture);
            sky.SetColor(CloudLitId, CloudLit);
            sky.SetColor(CloudShadeId, CloudShade);
            sky.SetVector(CloudsId, Clouds);
            sky.SetFloat(LandTopId, LandTop);
            sky.SetFloat(WaterId, Lake ? 1f : 0f);
            SetLayer(sky, "_Far", Far);
            SetLayer(sky, "_Mid", Mid);
            SetLayer(sky, "_Near", Near);
        }

        private static void SetLayer(Material sky, string prefix, LandLayer layer)
        {
            sky.SetColor(prefix + "Color", layer.Color);
            sky.SetVector(prefix + "Shape", layer.Shape);
            sky.SetVector(prefix + "Crowns", layer.Crowns);
            sky.SetVector(prefix + "Extra", layer.Extra);
            sky.SetVector(prefix + "Form", layer.Form);
        }
    }

    /// <summary>
    /// A small seamless cloud noise (two fractal channels), made once at
    /// start-up instead of shipped as an image.
    /// </summary>
    public static class PaintNoise
    {
        public const int Size = 256;
        private static Texture2D texture;

        public static Texture2D Texture
        {
            get
            {
                if (texture == null) texture = Create();
                return texture;
            }
        }

        public static Texture2D Create()
        {
            float[] first = Fractal(11), second = Fractal(29);
            var pixels = new Color32[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32((byte)(first[i] * 255f + .5f), (byte)(second[i] * 255f + .5f), 0, 255);
            var created = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true)
            {
                name = "Paint Noise",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                hideFlags = HideFlags.DontSave
            };
            created.SetPixels32(pixels);
            created.Apply(true, true);
            return created;
        }

        /// <summary>Five octaves of value noise whose lattices wrap at the texture edge, stretched to 0-1.</summary>
        public static float[] Fractal(int seed)
        {
            var values = new float[Size * Size];
            var random = new System.Random(seed);
            float amplitude = .5f;
            for (int octave = 0; octave < 5; octave++)
            {
                int period = 4 << octave;
                var lattice = new float[period * period];
                for (int i = 0; i < lattice.Length; i++) lattice[i] = (float)random.NextDouble();
                float cell = (float)Size / period;
                for (int y = 0; y < Size; y++)
                {
                    float fy = y / cell;
                    int y0 = (int)fy;
                    float ty = Smooth(fy - y0);
                    int row0 = y0 % period * period, row1 = (y0 + 1) % period * period;
                    for (int x = 0; x < Size; x++)
                    {
                        float fx = x / cell;
                        int x0 = (int)fx;
                        float tx = Smooth(fx - x0);
                        int x1 = (x0 + 1) % period;
                        x0 %= period;
                        float top = Mathf.Lerp(lattice[row0 + x0], lattice[row0 + x1], tx);
                        float bottom = Mathf.Lerp(lattice[row1 + x0], lattice[row1 + x1], tx);
                        values[y * Size + x] += amplitude * Mathf.Lerp(top, bottom, ty);
                    }
                }
                amplitude *= .5f;
            }
            float min = float.MaxValue, max = float.MinValue;
            foreach (float value in values)
            {
                if (value < min) min = value;
                if (value > max) max = value;
            }
            float range = Mathf.Max(1e-5f, max - min);
            for (int i = 0; i < values.Length; i++) values[i] = (values[i] - min) / range;
            return values;
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
