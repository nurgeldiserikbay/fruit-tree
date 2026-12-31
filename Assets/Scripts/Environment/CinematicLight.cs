using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>How much of the film light a phone draws.</summary>
    public enum FilmQuality
    {
        /// <summary>No extra pass at all (GRAPHICS: LOW).</summary>
        Off,
        /// <summary>The colour grade alone, in one cheap pass (phones with less memory).</summary>
        Colour,
        /// <summary>The soft glow and the colour grade.</summary>
        Full
    }

    /// <summary>The film grade for one moment of the day and weather.</summary>
    public readonly struct FilmLook
    {
        /// <summary>How strongly bright sky and sun glow over what is in front of them.</summary>
        public readonly float Glow;
        /// <summary>0 keeps the glow tight around bright light, 1 spreads it wide.</summary>
        public readonly float Spread;
        public readonly float Saturation;
        /// <summary>How much saturated greens calm down.</summary>
        public readonly float GreenCalm;
        /// <summary>How much of the gentle S-curve is used.</summary>
        public readonly float Contrast;
        /// <summary>Multiplies the shade and the light: cool shade, warm light.</summary>
        public readonly Color Shade, Light;

        public FilmLook(float glow, float spread, float saturation, float greenCalm, float contrast,
            Color shade, Color light)
        {
            Glow = glow;
            Spread = spread;
            Saturation = saturation;
            GreenCalm = greenCalm;
            Contrast = contrast;
            Shade = shade;
            Light = light;
        }

        private static readonly Color DayShade = new Color(.98f, .995f, 1.025f), DayLight = new Color(1.02f, 1.005f, .97f);
        private static readonly Color GoldenShade = new Color(.94f, .95f, 1.06f), GoldenLight = new Color(1.06f, 1f, .9f);
        private static readonly Color NightShade = new Color(.93f, .97f, 1.07f), NightLight = new Color(.98f, 1f, 1.02f);
        private static readonly Color WetShade = new Color(.98f, .995f, 1.02f), WetLight = new Color(1f, 1f, .99f);

        /// <summary>
        /// The grade for an hour's look and the weather on screen. Day is near
        /// neutral; the golden hour is warmer, with a little more glow and depth
        /// and cool violet shade; night is cool and quiet; rain is greyer and
        /// flatter; mist spreads the glow wider.
        /// </summary>
        public static FilmLook For(DayLook day, WeatherLook weather)
        {
            float warm = Mathf.Clamp01((day.Tint.r - day.Tint.b) / .6f);
            float night = Mathf.Clamp01((day.Tint.b - day.Tint.r) / .38f);
            float daylight = Mathf.Clamp01(day.SunScale);
            float wet = Mathf.Clamp01(weather.Rain);
            float grey = Mathf.Clamp01(1f - weather.SunScale / 1.22f);
            float veil = Mathf.Clamp01(weather.Veil);

            float glow = .34f * (1f + .45f * warm) * Mathf.Lerp(.75f, 1f, daylight) *
                (1f - .5f * wet) * (1f - .3f * grey) * (1f + .3f * veil);
            glow = Mathf.Min(glow, .45f);
            float spread = .6f + .2f * veil;
            float saturation = Mathf.Max(.8f, 1.04f + .05f * warm - .08f * night - .22f * wet - .06f * grey);
            float greenCalm = .24f * (1f - .4f * night);
            float contrast = Mathf.Clamp(.17f + .06f * warm - .06f * night - .08f * wet - .08f * veil, .04f, .3f);

            Color shade = Color.Lerp(Color.Lerp(Color.Lerp(DayShade, GoldenShade, warm), NightShade, night), WetShade, wet);
            Color light = Color.Lerp(Color.Lerp(Color.Lerp(DayLight, GoldenLight, warm), NightLight, night), WetLight, wet);
            return new FilmLook(glow, spread, saturation, greenCalm, contrast, SameBrightness(shade), SameBrightness(light));
        }

        // The tints only shift colour: shade turns cooler without turning darker.
        private static Color SameBrightness(Color tint)
        {
            float luma = .299f * tint.r + .587f * tint.g + .114f * tint.b;
            return new Color(tint.r / luma, tint.g / luma, tint.b / luma, 1f);
        }
    }

    /// <summary>
    /// Film light over the finished picture, before the menus are drawn. Bright
    /// sky and a low sun softly glow over the leaves at their edges, as a
    /// soft-focus filter does on a film camera; shade turns a little cool and
    /// light a little warm; neon greens calm down; a gentle S-curve gives the
    /// picture depth. Natural, never sparkly: the glow is added with a screen
    /// blend, so nothing burns past white, and it is drawn from a quarter-size
    /// copy, so no single bright pixel flares or flickers.
    /// Full with GRAPHICS: HIGH on phones with plenty of memory; phones with
    /// less (Galaxy A51) get the colour alone in one cheap pass; LOW turns it off
    /// and costs nothing.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CinematicLight : MonoBehaviour
    {
        /// <summary>Phones with at least this much memory draw the glow too.</summary>
        public const int FullMemoryMb = 6000;
        /// <summary>The glow is drawn at a quarter of the view, then halved this many times in all.</summary>
        public const int GlowLevels = 4;
        /// <summary>Where glow starts, in linear light, and how softly it fades in.</summary>
        public const float Threshold = .45f, Knee = .25f;

        public const int PassBright = 0, PassDown = 1, PassUp = 2, PassFilm = 3, PassColour = 4;

        private static readonly int CurveId = Shader.PropertyToID("_Curve");
        private static readonly int LookId = Shader.PropertyToID("_Look");
        private static readonly int SpreadId = Shader.PropertyToID("_Spread");
        private static readonly int ShadeId = Shader.PropertyToID("_Shade");
        private static readonly int LightId = Shader.PropertyToID("_Light");
        private static readonly int BloomTexId = Shader.PropertyToID("_BloomTex");
        private static readonly int BloomBaseId = Shader.PropertyToID("_BloomBase");
        private static readonly List<RenderTexture> Scratch = new List<RenderTexture>();
        private static readonly Stack<RenderTexture> Sizes = new Stack<RenderTexture>();
        private static RenderTextureFormat? glowFormat;
        private static FilmQuality? forced;

        public static CinematicLight Instance { get; private set; }

        /// <summary>Previews choose the level without touching the settings.</summary>
        public static FilmQuality? Override
        {
            get => forced;
            set
            {
                forced = value;
                if (Instance != null) Instance.Refresh();
            }
        }

        /// <summary>The level for a phone: off on LOW, the glow only with plenty of memory.</summary>
        public static FilmQuality Choose(bool graphicsHigh, int systemMemoryMb)
        {
            if (!graphicsHigh) return FilmQuality.Off;
            return systemMemoryMb >= FullMemoryMb ? FilmQuality.Full : FilmQuality.Colour;
        }

        public static FilmQuality Wanted => forced ?? Choose(GraphicsQuality.High, SystemInfo.systemMemorySize);

        /// <summary>The level being drawn now.</summary>
        public FilmQuality Showing { get; private set; }

        private Material material;
        private WeatherController weather;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            if (FindFirstObjectByType<EnvironmentController>() == null) return;
            Camera view = Camera.main;
            if (view != null && view.GetComponent<CinematicLight>() == null)
                view.gameObject.AddComponent<CinematicLight>();
        }

        /// <summary>A private copy of the film material, or null if the phone cannot draw it.</summary>
        public static Material CreateMaterial()
        {
            var source = Resources.Load<Material>("CinematicMaterial");
            if (source == null || source.shader == null || !source.shader.isSupported) return null;
            return new Material(source) { name = "Cinematic Light", hideFlags = HideFlags.DontSave };
        }

        private void Awake()
        {
            Instance = this;
            material = CreateMaterial();
            weather = FindFirstObjectByType<WeatherController>();
            GraphicsQuality.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            GraphicsQuality.Changed -= Refresh;
            if (Instance == this) Instance = null;
            if (material == null) return;
            if (Application.isPlaying) Destroy(material); else DestroyImmediate(material);
        }

        /// <summary>
        /// Switching off disables the component, so the camera skips the extra
        /// picture copy entirely rather than passing it through.
        /// </summary>
        public void Refresh()
        {
            Showing = material != null ? Wanted : FilmQuality.Off;
            enabled = Showing != FilmQuality.Off;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (material == null || Showing == FilmQuality.Off)
            {
                Graphics.Blit(source, destination);
                return;
            }
            WeatherLook shown = weather != null ? weather.Shown : WeatherLook.For(WeatherKind.Clear);
            Draw(material, source, destination, Showing, FilmLook.For(DayCycle.Current, shown));
        }

        /// <summary>Sets the grade on the material.</summary>
        public static void Apply(Material material, FilmLook look)
        {
            material.SetVector(CurveId, new Vector4(Threshold - Knee, Knee * 2f, .25f / Knee, Threshold));
            material.SetVector(LookId, new Vector4(look.Glow, look.Saturation, look.Contrast, look.GreenCalm));
            material.SetVector(SpreadId, new Vector4(look.Spread, 0f, 0f, 0f));
            material.SetColor(ShadeId, look.Shade);
            material.SetColor(LightId, look.Light);
        }

        /// <summary>Draws <paramref name="source"/> into <paramref name="destination"/> with the film light.</summary>
        public static void Draw(Material material, RenderTexture source, RenderTexture destination,
            FilmQuality quality, FilmLook look)
        {
            Apply(material, look);
            if (quality != FilmQuality.Full)
            {
                Graphics.Blit(source, destination, material, PassColour);
                return;
            }

            RenderTextureFormat format = GlowFormat;
            int width = Mathf.Max(1, source.width / 4), height = Mathf.Max(1, source.height / 4);
            RenderTexture current = Temporary(width, height, format);
            source.filterMode = FilterMode.Bilinear;
            Graphics.Blit(source, current, material, PassBright);

            for (int i = 1; i < GlowLevels && width >= 4 && height >= 4; i++)
            {
                Sizes.Push(current);
                width /= 2;
                height /= 2;
                RenderTexture smaller = Temporary(width, height, format);
                Graphics.Blit(current, smaller, material, PassDown);
                current = smaller;
            }
            while (Sizes.Count > 0)
            {
                RenderTexture larger = Sizes.Pop();
                RenderTexture mixed = Temporary(larger.width, larger.height, format);
                material.SetTexture(BloomBaseId, larger);
                Graphics.Blit(current, mixed, material, PassUp);
                current = mixed;
            }

            material.SetTexture(BloomTexId, current);
            Graphics.Blit(source, destination, material, PassFilm);
            material.SetTexture(BloomTexId, null);
            material.SetTexture(BloomBaseId, null);
            foreach (RenderTexture texture in Scratch) RenderTexture.ReleaseTemporary(texture);
            Scratch.Clear();
        }

        private static RenderTexture Temporary(int width, int height, RenderTextureFormat format)
        {
            RenderTexture texture = RenderTexture.GetTemporary(width, height, 0, format, RenderTextureReadWrite.Linear);
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            Scratch.Add(texture);
            return texture;
        }

        // Soft glow tails are dim; 8-bit linear light would band them at night.
        private static RenderTextureFormat GlowFormat
        {
            get
            {
                if (glowFormat == null)
                {
                    if (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float))
                        glowFormat = RenderTextureFormat.RGB111110Float;
                    else if (SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
                        glowFormat = RenderTextureFormat.ARGBHalf;
                    else
                        glowFormat = RenderTextureFormat.ARGB32;
                }
                return glowFormat.Value;
            }
        }
    }
}
