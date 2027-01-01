using UnityEngine;

namespace FruitTree
{
    public enum MobilePerformanceTier
    {
        Low,
        Balanced,
        High
    }

    /// <summary>
    /// Mobile frame-budget defaults, and the watch that lightens the picture
    /// on a phone that cannot keep up (FrameBudget). Watching costs a few
    /// additions a frame; it never changes fruit count or save identities.
    /// </summary>
    public sealed class MobilePerformanceBudget : MonoBehaviour
    {
        public Light sun;
        public MobilePerformanceTier ActiveTier { get; private set; }

        private FrameBudget.Watch watch;

        public static MobilePerformanceTier Recommend(int systemRamMb, int graphicsRamMb)
        {
            // Never ignore a known low-memory signal just because the
            // other metric is unavailable (Android often reports VRAM as 0).
            if ((systemRamMb > 0 && systemRamMb < 3000) ||
                (graphicsRamMb > 0 && graphicsRamMb < 512))
                return MobilePerformanceTier.Low;
            // An unknown metric cannot safely justify the highest tier.
            if (systemRamMb <= 0 || graphicsRamMb <= 0)
                return MobilePerformanceTier.Balanced;
            if ((systemRamMb > 0 && systemRamMb < 6000) ||
                (graphicsRamMb > 0 && graphicsRamMb < 1500))
                return MobilePerformanceTier.Balanced;
            return MobilePerformanceTier.High;
        }

        /// <summary>Shortest side the 3D view is drawn at with GRAPHICS: HIGH, in pixels.</summary>
        public const int HighShortSide = 960;
        /// <summary>Shortest side with GRAPHICS: LOW or on a phone with little memory.</summary>
        public const int LowShortSide = 720;

        private void Start()
        {
            if (!Application.isMobilePlatform) { enabled = false; return; }
            ActiveTier = Recommend(SystemInfo.systemMemorySize,
                SystemInfo.graphicsMemorySize);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = ActiveTier == MobilePerformanceTier.Low ? 30 : 60;
            // The pipeline tier (RenderTier) sets MSAA and the sun's shadow map;
            // a phone with little memory draws no extra samples at all.
            Camera view = Camera.main;
            if (view != null) view.allowMSAA = ActiveTier != MobilePerformanceTier.Low;
            if (sun != null) sun.shadows = LightShadows.Soft;
            ApplyRenderScale();
            GraphicsQuality.Changed += ApplyRenderScale;
            GraphicsQuality.Changed += StartOver;
            FrameBudget.Changed += ApplyRenderScale;
            watch = new FrameBudget.Watch();
            Debug.Log("Fruit Tree mobile visual tier: " + ActiveTier +
                " (RAM=" + SystemInfo.systemMemorySize +
                "MB, VRAM=" + SystemInfo.graphicsMemorySize + "MB), film " + CinematicLight.Wanted +
                ", frame budget notch " + FrameBudget.Level + ", drawn at " + Screen.width + "x" + Screen.height);
        }

        private void OnDestroy()
        {
            GraphicsQuality.Changed -= ApplyRenderScale;
            GraphicsQuality.Changed -= StartOver;
            FrameBudget.Changed -= ApplyRenderScale;
        }

        // The player chose a new GRAPHICS level: learn the phone again from the full picture.
        private void StartOver()
        {
            FrameBudget.StartOver();
            watch?.Restart();
        }

        private void Update()
        {
            if (watch == null) return;
            if (!watch.Tick(Time.unscaledDeltaTime, Application.targetFrameRate)) return;
            FrameBudget.StepDown();
        }

        // Back from the background (or an ad): the first seconds are not typical.
        private void OnApplicationPause(bool paused)
        {
            if (!paused) watch?.Restart();
        }

        // Modern phones have far more pixels than a soft, painted scene needs:
        // a 1220x2712 screen is 3.3 million pixels of leaves every frame. The
        // view is drawn smaller and the phone's display scaler stretches it.
        private void ApplyRenderScale()
        {
            int nativeWidth = Display.main.systemWidth, nativeHeight = Display.main.systemHeight;
            int shortSide = FrameBudget.ShortSide(GraphicsQuality.High && ActiveTier != MobilePerformanceTier.Low ?
                HighShortSide : LowShortSide);
            Vector2Int size = RenderSize(nativeWidth, nativeHeight, shortSide);
            if (size.x != Screen.width || size.y != Screen.height)
                Screen.SetResolution(size.x, size.y, FullScreenMode.FullScreenWindow);
        }

        /// <summary>
        /// The screen size scaled down so its shorter side is at most
        /// <paramref name="maxShortSide"/>, keeping the shape; never larger than the screen.
        /// </summary>
        public static Vector2Int RenderSize(int nativeWidth, int nativeHeight, int maxShortSide)
        {
            if (nativeWidth <= 0 || nativeHeight <= 0) return new Vector2Int(Mathf.Max(0, nativeWidth), Mathf.Max(0, nativeHeight));
            float scale = Mathf.Min(1f, maxShortSide / (float)Mathf.Min(nativeWidth, nativeHeight));
            return new Vector2Int(Mathf.RoundToInt(nativeWidth * scale), Mathf.RoundToInt(nativeHeight * scale));
        }
    }
}
