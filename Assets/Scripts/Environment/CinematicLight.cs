using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FruitTree
{
    /// <summary>How much of the film light a phone draws.</summary>
    public enum FilmQuality
    {
        /// <summary>No post-processing at all (GRAPHICS: LOW).</summary>
        Off,
        /// <summary>The colour grade alone, in LDR (phones with less memory).</summary>
        Colour,
        /// <summary>HDR: the soft glow, the film curve and the colour grade.</summary>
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
    /// Film light over the finished picture, drawn by the universal pipeline's
    /// own post-processing from one global volume the game steers. Bright sky
    /// and a low sun softly glow over the leaves at their edges, as a
    /// soft-focus filter does on a film camera; the ACES film curve rolls the
    /// bright sky off gently instead of clipping it; shade turns a little cool
    /// and light a little warm; neon greens calm down; a gentle contrast gives
    /// the picture depth. Natural, never sparkly: only real HDR light above
    /// the threshold glows, and the glow source is clamped, so no single
    /// bright pixel flares or flickers.
    /// Full (HDR) with GRAPHICS: HIGH on computers and phones with plenty of
    /// memory; phones with less (Galaxy A51) get the colour grade alone; LOW
    /// turns post-processing off and costs nothing.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CinematicLight : MonoBehaviour
    {
        /// <summary>Phones with at least this much memory draw the glow too.</summary>
        public const int FullMemoryMb = 6000;
        /// <summary>Where the glow starts, in linear HDR light: the sky near the sun, sunlit skins.</summary>
        public const float Threshold = 1f;
        /// <summary>The glow never takes more than this from one pixel, so specks never flare.</summary>
        public const float GlowClamp = 6f;
        /// <summary>FilmLook.Glow 0..0.45 to the pipeline's bloom intensity.</summary>
        public const float GlowScale = 1.5f;
        /// <summary>FilmLook.Contrast 0..0.3 to the pipeline's contrast, -100..100.</summary>
        public const float ContrastScale = 45f;
        /// <summary>ACES darkens the mid-tones; this brings them back, in stops.</summary>
        public const float FilmExposure = .45f;
        /// <summary>Hue of the greens the grade calms, on the pipeline's 0..1 hue wheel.</summary>
        public const float GreenHue = .3f;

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

        /// <summary>The grade this camera's volume carries.</summary>
        public VolumeProfile Profile => profile;

        private Camera view;
        private Volume volume;
        private VolumeProfile profile;
        private WeatherController weather;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            if (FindFirstObjectByType<EnvironmentController>() == null) return;
            Camera main = Camera.main;
            if (main != null && main.GetComponent<CinematicLight>() == null)
                main.gameObject.AddComponent<CinematicLight>();
        }

        /// <summary>A fresh profile with every part of the grade the game uses.</summary>
        public static VolumeProfile CreateProfile()
        {
            var created = ScriptableObject.CreateInstance<VolumeProfile>();
            created.name = "Film Light";
            created.hideFlags = HideFlags.DontSave;
            Bloom bloom = created.Add<Bloom>(true);
            bloom.threshold.value = Threshold;
            bloom.clamp.value = GlowClamp;
            bloom.highQualityFiltering.value = false;
            bloom.downscale.value = BloomDownscaleMode.Quarter;
            bloom.maxIterations.value = 5;
            Tonemapping film = created.Add<Tonemapping>(true);
            film.mode.value = TonemappingMode.ACES;
            created.Add<ColorAdjustments>(true);
            created.Add<ShadowsMidtonesHighlights>(true);
            ColorCurves curves = created.Add<ColorCurves>();
            curves.hueVsSat.overrideState = true;
            return created;
        }

        /// <summary>Sets the grade for one moment on the profile.</summary>
        public static void Apply(VolumeProfile target, FilmQuality quality, FilmLook look)
        {
            bool hdr = quality == FilmQuality.Full;
            if (target.TryGet(out Bloom bloom))
            {
                bloom.active = hdr;
                bloom.intensity.value = look.Glow * GlowScale;
                bloom.scatter.value = Mathf.Lerp(.5f, .85f, look.Spread);
            }
            if (target.TryGet(out Tonemapping film))
                film.active = hdr;
            if (target.TryGet(out ColorAdjustments colour))
            {
                colour.postExposure.value = hdr ? FilmExposure : 0f;
                colour.contrast.value = look.Contrast * ContrastScale;
                colour.saturation.value = (look.Saturation - 1f) * 100f;
            }
            if (target.TryGet(out ShadowsMidtonesHighlights tints))
            {
                tints.shadows.value = new Vector4(look.Shade.r, look.Shade.g, look.Shade.b, 0f);
                tints.highlights.value = new Vector4(look.Light.r, look.Light.g, look.Light.b, 0f);
            }
            if (target.TryGet(out ColorCurves curves))
                SetGreenCalm(curves, look.GreenCalm);
        }

        /// <summary>How the grade scales the saturation of one hue (1 = unchanged).</summary>
        public static float SaturationAt(VolumeProfile target, float hue)
        {
            if (!target.TryGet(out ColorCurves curves)) return 1f;
            return curves.hueVsSat.value.Evaluate(Mathf.Repeat(hue, 1f)) * 2f;
        }

        // The curve is rebuilt only when the calm changes noticeably, so the
        // grade's lookup texture is not rebuilt every frame for nothing.
        private static void SetGreenCalm(ColorCurves curves, float calm)
        {
            TextureCurve curve = curves.hueVsSat.value;
            float wanted = .5f * (1f - Mathf.Clamp01(calm));
            if (curve.length == 5 && Mathf.Abs(curve[2].value - wanted) < .01f) return;
            curves.hueVsSat.value = new TextureCurve(new[]
            {
                new Keyframe(GreenHue - .16f, .5f),
                new Keyframe(GreenHue - .07f, Mathf.Lerp(.5f, wanted, .6f)),
                new Keyframe(GreenHue, wanted),
                new Keyframe(GreenHue + .08f, Mathf.Lerp(.5f, wanted, .6f)),
                new Keyframe(GreenHue + .18f, .5f)
            }, .5f, true, new Vector2(0f, 1f));
        }

        private void Awake()
        {
            Instance = this;
            view = GetComponent<Camera>();
            profile = CreateProfile();
            var holder = new GameObject("Film Light Volume");
            holder.transform.SetParent(transform, false);
            volume = holder.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
            weather = FindFirstObjectByType<WeatherController>();
            GraphicsQuality.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            GraphicsQuality.Changed -= Refresh;
            if (Instance == this) Instance = null;
            if (volume != null) Dispose(volume.gameObject);
            if (profile != null) Dispose(profile);
        }

        private static void Dispose(Object thing)
        {
            if (Application.isPlaying) Destroy(thing); else DestroyImmediate(thing);
        }

        /// <summary>
        /// Picks the pipeline tier and turns the camera's post-processing on or
        /// off, so LOW skips the whole post stack rather than passing it through.
        /// </summary>
        public void Refresh()
        {
            Showing = Wanted;
            RenderTier.Apply(Showing);
            if (view == null) view = GetComponent<Camera>();
            UniversalAdditionalCameraData data = view.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = Showing != FilmQuality.Off;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = true;
            // A whisper of noise on the final image, so the photographed
            // sky's soft gradients show no bands.
            data.dithering = Showing != FilmQuality.Off;
            view.allowHDR = Showing == FilmQuality.Full;
            if (volume != null) volume.enabled = Showing != FilmQuality.Off;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (Showing == FilmQuality.Off || profile == null) return;
            WeatherLook shown = weather != null ? weather.Shown : WeatherLook.For(WeatherKind.Clear);
            Apply(profile, Showing, FilmLook.For(DayCycle.Current, shown));
        }
    }
}
