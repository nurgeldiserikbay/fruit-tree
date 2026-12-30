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
        // Ragged crowns reach a little over their height, and a spire over its roof.
        public float Top => Visible ? Shape.x + Shape.y + Crowns.y * 1.1f + Extra.y * 1.25f : -1f;

        public static readonly LandLayer None = new LandLayer(Color.clear, Vector4.zero);
    }

    /// <summary>
    /// A hand-painted sky for each theme: a bank of far cumulus, soft clouds
    /// overhead and one to three layers of distant hills, tree lines, peaks,
    /// karst or roofs, drawn by the sky shader from a small tiling noise
    /// texture. Colours are the land's own; the shader adds the air between
    /// (aerial perspective), so the far hills take on the hour's sky. It matches
    /// the picture-book trees, has no seams or blur, follows weather and the
    /// hour, and replaces the 4K photo panoramas that clashed with the painted
    /// scene and filled the download. Where a theme has its realistic strip of
    /// far land (<see cref="HorizonPhoto"/>) the silhouettes give way to it and
    /// the clouds, mist and air stay.
    /// </summary>
    public readonly struct PaintedBackdrop
    {
        /// <summary>
        /// The fog the distance and the foot of every hill dissolve into: a soft
        /// mid-tone haze of far fields, so the fogged ground's edge meets the
        /// painted land without a pale band.
        /// </summary>
        public readonly Color Mist;
        public readonly Color CloudLit, CloudShade;
        /// <summary>Cover 0-1, edge softness, scale, drift per second.</summary>
        public readonly Vector4 Clouds;
        /// <summary>Far cumulus on the horizon: height, towers around the horizon (even), cover 0-1, base.</summary>
        public readonly Vector4 CloudBank;
        /// <summary>How much of the air's colour the far, middle and near land take on.</summary>
        public readonly Vector4 Aerial;
        public readonly LandLayer Far, Mid, Near;
        public readonly bool Lake;

        private PaintedBackdrop(Color mist, Color cloudLit, Color cloudShade, Vector4 clouds, Vector4 cloudBank,
            LandLayer far, LandLayer mid, LandLayer near, bool lake = false, Vector4 aerial = default)
        {
            Mist = mist;
            CloudLit = cloudLit;
            CloudShade = cloudShade;
            Clouds = clouds;
            CloudBank = cloudBank;
            Aerial = aerial == default ? DefaultAerial : aerial;
            Far = far;
            Mid = mid;
            Near = near;
            Lake = lake;
        }

        /// <summary>The highest point any silhouette can reach (the shader skips the sky above it).</summary>
        public float LandTop => Mathf.Max(0f, Mathf.Max(Far.Top, Mathf.Max(Mid.Top, Near.Top))) + .01f;

        private static readonly Color White = new Color(1f, 1f, 1f, 1f);
        private static readonly Color SoftShade = new Color(.74f, .80f, .91f, 1f);
        private static readonly Vector4 DefaultAerial = new Vector4(.42f, .18f, .05f, 0f);

        public static PaintedBackdrop For(EnvironmentTheme theme)
        {
            switch (theme)
            {
                case EnvironmentTheme.Park:
                    // Low far hills, then a long, uneven line of park trees.
                    return new PaintedBackdrop(new Color(.43f, .55f, .46f), White, SoftShade,
                        new Vector4(.42f, .06f, .48f, .004f), new Vector4(.14f, 20f, .5f, .004f),
                        new LandLayer(new Color(.42f, .58f, .70f, 1f), new Vector4(-.01f, .065f, 8f, .15f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.27f, .47f, .29f, 1f), new Vector4(-.012f, .03f, 13f, 0f),
                            new Vector4(140f, .045f, 1.1f, .15f), new Vector4(0f, 0f, 0f, .2f)),
                        LandLayer.None);
                case EnvironmentTheme.CityPark:
                    // A pale, varied skyline beyond the park trees.
                    return new PaintedBackdrop(new Color(.46f, .52f, .49f), White, new Color(.76f, .80f, .90f, 1f),
                        new Vector4(.38f, .06f, .48f, .004f), new Vector4(.12f, 18f, .45f, .004f),
                        new LandLayer(new Color(.62f, .67f, .76f, 1f), new Vector4(-.01f, .012f, 6f, 0f),
                            extra: new Vector4(180f, .075f, 0f, .3f)),
                        new LandLayer(new Color(.28f, .46f, .33f, 1f), new Vector4(-.012f, .022f, 12f, 0f),
                            new Vector4(150f, .042f, 1.1f, .25f), new Vector4(0f, 0f, 0f, .2f)),
                        LandLayer.None, aerial: new Vector4(.36f, .16f, .05f, 0f));
                case EnvironmentTheme.Mountains:
                    // Snow-capped peaks lit on one side, green foothills and a ragged line of firs.
                    return new PaintedBackdrop(new Color(.42f, .54f, .52f), White, new Color(.74f, .80f, .93f, 1f),
                        new Vector4(.36f, .06f, .45f, .004f), new Vector4(.13f, 16f, .45f, .004f),
                        new LandLayer(new Color(.42f, .52f, .72f, 1f), new Vector4(-.01f, .2f, 14f, .9f),
                            extra: new Vector4(0f, 0f, .5f, .3f)),
                        new LandLayer(new Color(.34f, .53f, .47f, 1f), new Vector4(-.012f, .09f, 13f, .55f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.17f, .33f, .26f, 1f), new Vector4(-.014f, .02f, 15f, 0f),
                            new Vector4(200f, .05f, .9f, .25f), new Vector4(0f, 0f, 0f, .2f),
                            new Vector4(1f, 0f, 0f, 0f)),
                        aerial: new Vector4(.28f, .14f, .05f, 0f));
                case EnvironmentTheme.JapaneseGarden:
                    // Misty mountains, soft hills and wide umbrella pines.
                    return new PaintedBackdrop(new Color(.47f, .55f, .50f), new Color(1f, .98f, .97f, 1f),
                        new Color(.82f, .79f, .90f, 1f), new Vector4(.34f, .07f, .45f, .003f),
                        new Vector4(.12f, 16f, .4f, .004f),
                        new LandLayer(new Color(.47f, .53f, .72f, 1f), new Vector4(-.01f, .21f, 9f, .8f),
                            extra: new Vector4(0f, 0f, .55f, .45f)),
                        new LandLayer(new Color(.38f, .54f, .49f, 1f), new Vector4(-.012f, .06f, 11f, .2f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.19f, .33f, .26f, 1f), new Vector4(-.014f, .012f, 14f, 0f),
                            new Vector4(64f, .035f, 1.1f, .45f), new Vector4(0f, 0f, 0f, .2f),
                            new Vector4(0f, .6f, 0f, 0f)));
                case EnvironmentTheme.ChineseGarden:
                    // Bell-shaped karst towers fading into warm mist, as in an ink painting.
                    return new PaintedBackdrop(new Color(.55f, .58f, .50f), new Color(1f, .97f, .92f, 1f),
                        new Color(.84f, .79f, .86f, 1f), new Vector4(.3f, .07f, .45f, .003f),
                        new Vector4(.1f, 14f, .35f, .004f),
                        new LandLayer(new Color(.33f, .45f, .42f, 1f), new Vector4(-.01f, .03f, 23f, .3f),
                            new Vector4(44f, .18f, .58f, .1f), new Vector4(0f, 0f, 0f, .42f),
                            new Vector4(0f, 1f, 0f, 0f)),
                        new LandLayer(new Color(.24f, .37f, .33f, 1f), new Vector4(-.012f, .02f, 27f, .3f),
                            new Vector4(52f, .13f, .62f, .3f), new Vector4(0f, 0f, 0f, .32f),
                            new Vector4(0f, 1f, 0f, 0f)),
                        new LandLayer(new Color(.27f, .40f, .33f, 1f), new Vector4(-.014f, .015f, 12f, 0f),
                            new Vector4(90f, .035f, 1.1f, .35f), new Vector4(0f, 0f, 0f, .2f)),
                        aerial: new Vector4(.3f, .15f, .05f, 0f));
                case EnvironmentTheme.Lakeside:
                    // A calm lake reaching to blue hills and a far wooded shore.
                    return new PaintedBackdrop(new Color(.50f, .64f, .62f), White, SoftShade,
                        new Vector4(.42f, .06f, .48f, .004f), new Vector4(.15f, 18f, .55f, .004f),
                        new LandLayer(new Color(.42f, .57f, .74f, 1f), new Vector4(-.004f, .085f, 6f, .35f),
                            extra: new Vector4(0f, 0f, 0f, .3f)),
                        new LandLayer(new Color(.25f, .43f, .36f, 1f), new Vector4(-.003f, .008f, 10f, 0f),
                            new Vector4(200f, .024f, 1f, .35f), new Vector4(0f, 0f, 0f, .15f)),
                        LandLayer.None, lake: true);
                case EnvironmentTheme.EveningGarden:
                    // Violet hills against a peach sunset, tall clouds lit warm.
                    return new PaintedBackdrop(new Color(.52f, .42f, .46f), new Color(1f, .80f, .64f, 1f),
                        new Color(.62f, .50f, .68f, 1f), new Vector4(.4f, .07f, .45f, .003f),
                        new Vector4(.16f, 16f, .55f, .004f),
                        new LandLayer(new Color(.50f, .36f, .54f, 1f), new Vector4(-.01f, .09f, 8f, .2f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.24f, .18f, .30f, 1f), new Vector4(-.012f, .02f, 12f, 0f),
                            new Vector4(130f, .04f, 1.1f, .25f), new Vector4(0f, 0f, 0f, .2f)),
                        LandLayer.None);
                default:
                    // Meadow: rolling blue hills, clumps of trees and a few nearer hedgerows.
                    return new PaintedBackdrop(new Color(.44f, .57f, .46f), White, SoftShade,
                        new Vector4(.42f, .06f, .48f, .004f), new Vector4(.15f, 18f, .55f, .004f),
                        new LandLayer(new Color(.42f, .58f, .72f, 1f), new Vector4(-.01f, .1f, 7f, .3f),
                            extra: new Vector4(0f, 0f, 0f, .35f)),
                        new LandLayer(new Color(.30f, .50f, .30f, 1f), new Vector4(-.012f, .05f, 11f, 0f),
                            new Vector4(110f, .03f, 1.1f, .4f), new Vector4(0f, 0f, 0f, .25f)),
                        new LandLayer(new Color(.22f, .40f, .22f, 1f), new Vector4(-.014f, .012f, 9f, 0f),
                            new Vector4(70f, .03f, 1.2f, .62f), new Vector4(0f, 0f, 0f, .2f)));
            }
        }
        private static readonly int PaintedId = Shader.PropertyToID("_Painted");
        private static readonly int NoiseId = Shader.PropertyToID("_PaintNoise");
        private static readonly int CloudLitId = Shader.PropertyToID("_CloudLit");
        private static readonly int CloudShadeId = Shader.PropertyToID("_CloudShade");
        private static readonly int CloudsId = Shader.PropertyToID("_Clouds");
        private static readonly int CloudBankId = Shader.PropertyToID("_CloudBank");
        private static readonly int AerialId = Shader.PropertyToID("_Aerial");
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
            sky.SetVector(CloudBankId, CloudBank);
            sky.SetVector(AerialId, Aerial);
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
