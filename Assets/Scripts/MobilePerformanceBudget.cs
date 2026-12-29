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
    /// Lightweight mobile frame-budget defaults. Never uses a continuous
    /// FPS polling loop and never changes fruit count or save identities.
    /// The platform limits remain targets until measured on actual phones.
    /// </summary>
    public sealed class MobilePerformanceBudget : MonoBehaviour
    {
        public Light sun;
        public MobilePerformanceTier ActiveTier { get; private set; }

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
            if (!Application.isMobilePlatform) return;
            ActiveTier = Recommend(SystemInfo.systemMemorySize,
                SystemInfo.graphicsMemorySize);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = ActiveTier == MobilePerformanceTier.Low ? 30 : 60;
            QualitySettings.antiAliasing = ActiveTier == MobilePerformanceTier.Low ? 0 : 2;
            // No real-time shadow map on phones. The leaves, wood and ground are
            // drawn by a shader that never reads it, so the whole crown was drawn
            // a second time every frame just to darken some fruit; the painted
            // crown shadow on the grass stays.
            QualitySettings.shadowDistance = 0f;
            if (sun != null) sun.shadows = LightShadows.None;
            ApplyRenderScale();
            GraphicsQuality.Changed += ApplyRenderScale;
            Debug.Log("Fruit Tree mobile visual tier: " + ActiveTier +
                " (RAM=" + SystemInfo.systemMemorySize +
                "MB, VRAM=" + SystemInfo.graphicsMemorySize + "MB), drawn at " +
                Screen.width + "x" + Screen.height);
        }

        private void OnDestroy() => GraphicsQuality.Changed -= ApplyRenderScale;

        // Modern phones have far more pixels than a soft, painted scene needs:
        // a 1220x2712 screen is 3.3 million pixels of leaves every frame. The
        // view is drawn smaller and the phone's display scaler stretches it.
        private void ApplyRenderScale()
        {
            int nativeWidth = Display.main.systemWidth, nativeHeight = Display.main.systemHeight;
            int shortSide = GraphicsQuality.High && ActiveTier != MobilePerformanceTier.Low ?
                HighShortSide : LowShortSide;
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
