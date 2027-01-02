using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// A realistic strip of the far distance for each theme (rolling orchard
    /// country, park woods, a town, snowy peaks, cedar hills, karst, a lake
    /// shore, a Tuscan garden), wrapped round the horizon by the sky shader in
    /// place of the drawn silhouettes. Only the land is in the picture: the sky,
    /// its clouds, the hour and the weather stay live, the strip takes on the
    /// light and the air of the hour, and its foot dissolves into the mist the
    /// fogged ground ends in. One 2048x256 image per theme, loaded only while
    /// its theme is on show.
    /// </summary>
    public readonly struct HorizonPhoto
    {
        /// <summary>Copies round the horizon: each spans a quarter of the view, wide enough that the tree hides the repeat.</summary>
        public const int Copies = 4;
        public const int Width = 2048, Height = 256;

        public readonly EnvironmentTheme Theme;
        /// <summary>The strip's foot, as view direction y: a little under the horizon, where the fogged ground ends.</summary>
        public readonly float Bottom;
        /// <summary>How tall the strip stands (view direction y), from the source picture's own proportions.</summary>
        public readonly float Span;
        /// <summary>Turn round the horizon, in copies, so a good stretch stands behind the tree.</summary>
        public readonly float Turn;
        /// <summary>Copies alternate with mirror images (a formal garden's symmetry) instead of repeating.</summary>
        public readonly bool Mirrored;
        public readonly Color Tint;
        /// <summary>Air over the far top and the near foot, and how much of the strip's foot fades into mist.</summary>
        public readonly Vector3 Look;

        private HorizonPhoto(EnvironmentTheme theme, int sourceRows, int sourceWidth, float bottom = -.05f,
            float turn = 0f, bool mirrored = false, Color tint = default, Vector3 look = default)
        {
            Theme = theme;
            Bottom = bottom;
            // Square pixels: a copy spans 2pi/Copies round the horizon, so its height
            // in radians (close to view y this near the horizon) keeps the picture's shape.
            Span = 2f * Mathf.PI / Copies * sourceRows / sourceWidth;
            Turn = turn;
            Mirrored = mirrored;
            Tint = tint == default ? Color.white : tint;
            Look = look == default ? DefaultLook : look;
        }

        private static readonly Vector3 DefaultLook = new Vector3(.22f, .06f, .2f);

        public float Top => Bottom + Span;

        /// <summary>The meadow's height, how far out its edge lies, and the eye (world y) the feet were set for.</summary>
        public const float GroundY = -.055f, GroundEdge = 35f, TunedEye = 1.7f;

        /// <summary>
        /// Where the strip's foot sits, looking out from a camera this high with
        /// the meadow's edge this far off in that direction. The feet were set
        /// for an eye 1.7 m up beside the trunk, the edge 35 m out; the game
        /// camera is higher and off to one side and sees the square meadow's
        /// edge lower, nearer or further by direction, so the foot follows the
        /// edge and the far land stands on the meadow instead of floating over a
        /// band of bare mist. The sky shader (SoftSky StripFoot) does the same sum.
        /// </summary>
        public static float FootFor(float bottom, float cameraY, float edgeDistance = GroundEdge) =>
            bottom + EdgeDrop(TunedEye, GroundEdge) - EdgeDrop(cameraY, edgeDistance);

        /// <summary>How far under the horizon (view y) the meadow's edge lies from this height and distance.</summary>
        public static float EdgeDrop(float cameraY, float edgeDistance)
        {
            float eye = Mathf.Max(cameraY - GroundY, .1f);
            float reach = Mathf.Max(edgeDistance, 1f);
            return eye / Mathf.Sqrt(eye * eye + reach * reach);
        }

        /// <summary>How far the square meadow's edge lies from a camera (xz) looking out along a flat direction.</summary>
        public static float EdgeDistance(Vector2 camera, Vector2 direction)
        {
            Vector2 look = (direction + new Vector2(1e-5f, 0f)).normalized;
            float x = (GroundEdge - camera.x * Mathf.Sign(look.x)) / Mathf.Max(Mathf.Abs(look.x), 1e-4f);
            float z = (GroundEdge - camera.y * Mathf.Sign(look.y)) / Mathf.Max(Mathf.Abs(look.y), 1e-4f);
            return Mathf.Max(Mathf.Min(x, z), 1f);
        }
        public string ResourcePath => "Backdrops/" + Theme;

        public static HorizonPhoto For(EnvironmentTheme theme)
        {
            // Rows and width of the land cropped out of each source picture.
            switch (theme)
            {
                case EnvironmentTheme.Park: return new HorizonPhoto(theme, 160, 2172, look: new Vector3(.22f, .06f, .26f));
                case EnvironmentTheme.CityPark: return new HorizonPhoto(theme, 224, 1972);
                case EnvironmentTheme.Mountains: return new HorizonPhoto(theme, 235, 2172, look: new Vector3(.16f, .05f, .18f));
                case EnvironmentTheme.JapaneseGarden: return new HorizonPhoto(theme, 192, 2172);
                case EnvironmentTheme.ChineseGarden: return new HorizonPhoto(theme, 240, 2172);
                // The far shore sits on the horizon, the lake below it.
                case EnvironmentTheme.Lakeside: return new HorizonPhoto(theme, 246, 2172, -.046f);
                // Cypress walks and terraces: mirrored copies keep the garden formal and seamless.
                case EnvironmentTheme.EveningGarden:
                    return new HorizonPhoto(theme, 300, 2172, mirrored: true, tint: new Color(1f, .9f, .84f, 1f));
                default: return new HorizonPhoto(theme, 244, 2052);
            }
        }

        public Texture2D Load() => Resources.Load<Texture2D>(ResourcePath);

        private static readonly int OnId = Shader.PropertyToID("_BackdropOn");
        private static readonly int TextureId = Shader.PropertyToID("_Backdrop");
        private static readonly int BandId = Shader.PropertyToID("_BackdropBand");
        private static readonly int LookId = Shader.PropertyToID("_BackdropLook");
        private static readonly int TintId = Shader.PropertyToID("_BackdropTint");

        /// <summary>Shows the strip on the sky, or (no strip) leaves the drawn silhouettes.</summary>
        public void ApplyTo(Material sky, Texture2D strip)
        {
            if (sky == null || !sky.HasProperty(OnId)) return;
            bool shown = strip != null;
            sky.SetFloat(OnId, shown ? 1f : 0f);
            sky.SetTexture(TextureId, shown ? strip : Texture2D.blackTexture);
            sky.SetVector(BandId, new Vector4(Bottom, Span, Copies, Turn));
            sky.SetVector(LookId, new Vector4(Look.x, Look.y, Look.z, 0f));
            sky.SetColor(TintId, Tint);
        }
    }
}
