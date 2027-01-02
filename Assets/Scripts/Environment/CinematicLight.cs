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
        /// <summary>White balance, as a colourist warms or cools a scene: below 0 blue, above 0 amber (the pipeline's -100..100).</summary>
        public readonly float Warmth;
        /// <summary>White balance tint: below 0 green, above 0 magenta (the pipeline's -100..100).</summary>
        public readonly float Magenta;
        /// <summary>How far black is lifted, in linear light: the haze of first light, moonlight in the shade.</summary>
        public readonly float Lift;
        /// <summary>A longer or shorter exposure for the hour, in stops: night and dusk are shot a little brighter.</summary>
        public readonly float Exposure;

        public FilmLook(float glow, float spread, float saturation, float greenCalm, float contrast,
            Color shade, Color light, float warmth = 0f, float magenta = 0f, float lift = 0f, float exposure = 0f)
        {
            Glow = glow;
            Spread = spread;
            Saturation = saturation;
            GreenCalm = greenCalm;
            Contrast = contrast;
            Shade = shade;
            Light = light;
            Warmth = warmth;
            Magenta = magenta;
            Lift = lift;
            Exposure = exposure;
        }

        private static readonly Color WetShade = new Color(.98f, .995f, 1.02f), WetLight = new Color(1f, 1f, .99f);

        // A colourist's grade for each photographed hour sky (SkyKey order,
        // PhotoSky.HourSkies of them). The hour's grade is their blend, with the
        // same weights and glide as the skies themselves, so the picture never
        // jumps from one mood to the next.
        private static readonly FilmLook[] Moods =
        {
            // Night: blue moonlight and quiet colour, shot much brighter so the tree and its fruit read.
            new FilmLook(.26f, .6f, .88f, .05f, .12f, new Color(.94f, .98f, 1.08f), new Color(.97f, 1f, 1.03f),
                -16f, 3f, .001f, .8f),
            // First light: the blue hour in mist, lilac and soft.
            new FilmLook(.30f, .65f, .96f, .07f, .1f, new Color(.95f, .96f, 1.07f), new Color(1.04f, .99f, .98f),
                -9f, 6f, .0015f, .5f),
            // Sunrise: peach light, lavender shade, the sun glowing through the crown.
            new FilmLook(.44f, .62f, 1.11f, .08f, .16f, new Color(.95f, .96f, 1.07f), new Color(1.07f, 1f, .9f),
                12f, 5f, .0005f, .15f),
            // Morning: fresh and clear, a little warm.
            new FilmLook(.36f, .6f, 1.1f, .08f, .17f, new Color(.97f, .99f, 1.04f), new Color(1.03f, 1.005f, .96f),
                4f, 0f, 0f, 0f),
            // Day: near neutral, the clearest picture, fresh greens.
            new FilmLook(.34f, .6f, 1.1f, .08f, .18f, new Color(.98f, .995f, 1.025f), new Color(1.02f, 1.005f, .97f)),
            // Golden hour: amber light, teal shade, more glow and depth; a longer exposure for the backlit crown.
            new FilmLook(.45f, .62f, 1.14f, .08f, .22f, new Color(.93f, .98f, 1.07f), new Color(1.07f, .99f, .89f),
                18f, 2f, 0f, .2f),
            // Dusk: mauve and hushed, yet bright enough to play in.
            new FilmLook(.30f, .62f, .98f, .06f, .13f, new Color(.98f, .95f, 1.08f), new Color(1.05f, .97f, 1f),
                -2f, 10f, .001f, .6f),
        };

        /// <summary>The grade at a fixed hour and weather (previews and tests).</summary>
        public static FilmLook At(float hour, WeatherLook weather)
        {
            var skies = new float[PhotoSky.HourSkies];
            DayCycle.SkyWeightsAt(hour, skies);
            return For(skies, weather);
        }

        /// <summary>
        /// The grade for the hour skies on screen (weights in SkyKey order) and
        /// the weather. Each hour has its own mood: blue moonlight, lilac first
        /// light, a peach sunrise, a fresh morning, a neutral day, an amber
        /// golden hour with teal shade, a mauve dusk. Weather then takes over:
        /// rain is greyer and flatter (grey, not teal), cloud takes the low
        /// sun's colour away, and mist lifts the black and spreads the glow.
        /// </summary>
        public static FilmLook For(float[] hourSkies, WeatherLook weather)
        {
            float total = 0f, glow = 0f, spread = 0f, saturation = 0f, calm = 0f, contrast = 0f;
            float warmth = 0f, magenta = 0f, lift = 0f, exposure = 0f;
            Color shade = Color.clear, light = Color.clear;
            int count = hourSkies != null ? Mathf.Min(hourSkies.Length, Moods.Length) : 0;
            for (int i = 0; i < count; i++)
            {
                float w = Mathf.Max(0f, hourSkies[i]);
                if (w <= 0f) continue;
                FilmLook mood = Moods[i];
                total += w;
                glow += w * mood.Glow;
                spread += w * mood.Spread;
                saturation += w * mood.Saturation;
                calm += w * mood.GreenCalm;
                contrast += w * mood.Contrast;
                warmth += w * mood.Warmth;
                magenta += w * mood.Magenta;
                lift += w * mood.Lift;
                exposure += w * mood.Exposure;
                shade += w * mood.Shade;
                light += w * mood.Light;
            }
            if (total < 1e-4f)
            {
                FilmLook day = Moods[(int)SkyKey.Day];
                total = 1f;
                glow = day.Glow; spread = day.Spread; saturation = day.Saturation; calm = day.GreenCalm;
                contrast = day.Contrast; shade = day.Shade; light = day.Light;
            }
            float k = 1f / total;
            glow *= k; spread *= k; saturation *= k; calm *= k; contrast *= k;
            warmth *= k; magenta *= k; lift *= k; exposure *= k;
            shade *= k; light *= k;

            float wet = Mathf.Clamp01(weather.Rain);
            float grey = Mathf.Clamp01(1f - weather.SunScale / 1.22f);
            float veil = Mathf.Clamp01(weather.Veil);
            glow = Mathf.Clamp(glow * (1f - .5f * wet) * (1f - .3f * grey) * (1f + .3f * veil), .12f, .45f);
            spread += .2f * veil;
            saturation = Mathf.Max(.8f, saturation - .22f * wet - .06f * grey - .04f * veil);
            contrast = Mathf.Clamp(contrast - .08f * wet - .08f * veil - .03f * grey, .04f, .3f);
            warmth = warmth * (1f - .6f * grey) - 6f * wet;
            magenta += 3f * wet;
            lift += .001f * wet + .002f * veil;
            shade = Color.Lerp(shade, WetShade, wet);
            light = Color.Lerp(light, WetLight, wet);
            return new FilmLook(glow, spread, saturation, calm, contrast, SameBrightness(shade), SameBrightness(light),
                warmth, magenta, lift, exposure);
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
        public const float ContrastScale = 55f;
        /// <summary>
        /// A little over the camera's exposure, in stops: a bright, airy picture. The
        /// neutral film curve keeps the mid-tones and colours (ACES darkened and
        /// muddied the crown), so far less is needed than ACES took.
        /// </summary>
        public const float FilmExposure = .3f;
        /// <summary>Share of an hour's exposure an LDR picture takes; with no film curve, it would wash out.</summary>
        public const float LdrExposure = .5f;
        /// <summary>LDR pictures have no film curve's S, so the grade's contrast is stronger there.</summary>
        public const float LdrContrast = 1.4f;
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

        /// <summary>The level to draw: the previews' choice, else the phone's, lightened by the frame budget.</summary>
        public static FilmQuality Wanted =>
            forced ?? FrameBudget.Cap(Choose(GraphicsQuality.High, SystemInfo.systemMemorySize));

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
            film.mode.value = TonemappingMode.Neutral;
            created.Add<ColorAdjustments>(true);
            created.Add<WhiteBalance>(true);
            created.Add<ShadowsMidtonesHighlights>(true);
            created.Add<LiftGammaGain>(true);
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
                // Without the film curve an LDR picture (Galaxy A51) is flatter and
                // its exposure is not rolled off: more contrast, half the exposure.
                colour.postExposure.value = hdr ? FilmExposure + look.Exposure : LdrExposure * look.Exposure;
                colour.contrast.value = look.Contrast * ContrastScale * (hdr ? 1f : LdrContrast);
                colour.saturation.value = (look.Saturation - 1f) * 100f;
            }
            if (target.TryGet(out WhiteBalance balance))
            {
                balance.temperature.value = look.Warmth;
                balance.tint.value = look.Magenta;
            }
            if (target.TryGet(out ShadowsMidtonesHighlights tints))
            {
                tints.shadows.value = new Vector4(look.Shade.r, look.Shade.g, look.Shade.b, 0f);
                tints.highlights.value = new Vector4(look.Light.r, look.Light.g, look.Light.b, 0f);
            }
            if (target.TryGet(out LiftGammaGain levels))
            {
                levels.lift.value = new Vector4(1f, 1f, 1f, LiftOffset(look.Lift, hdr));
                levels.gamma.value = new Vector4(1f, 1f, 1f, 0f);
            }
            if (target.TryGet(out ColorCurves curves))
                SetGreenCalm(curves, look.GreenCalm);
        }

        /// <summary>
        /// The lift control's offset for a black lift in linear light. The
        /// pipeline adds the offset to every colour before the film curve,
        /// whose toe swallows about half of it, so HDR asks for twice as much.
        /// </summary>
        public static float LiftOffset(float lift, bool hdr) => hdr ? 2f * lift : lift;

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
            GraphicsQuality.Changed += Refresh;
            FrameBudget.Changed += Refresh;
            Refresh();
        }

        // The weather is made by another after-load step that may run after
        // this one, so it is looked up once everything has woken. (Looked up
        // in Awake, it was often missing, and rain and mist were graded as a
        // clear day.)
        private void Start() => weather = FindFirstObjectByType<WeatherController>();

        private void OnDestroy()
        {
            GraphicsQuality.Changed -= Refresh;
            FrameBudget.Changed -= Refresh;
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
            Apply(profile, Showing, FilmLook.For(DayCycle.CurrentSkies, shown));
        }
    }
}
