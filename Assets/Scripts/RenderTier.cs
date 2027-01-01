using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FruitTree
{
    /// <summary>
    /// Which universal pipeline asset draws the game. It follows the film
    /// light's level, so one decision sets the shadows, HDR and the grade:
    /// <list type="bullet">
    /// <item>Full: High (HDR, soft two-cascade sun shadows, glow).</item>
    /// <item>Colour: Medium (one hard shadow cascade, no HDR; Galaxy A51).</item>
    /// <item>Off: Low (no shadow map, no HDR, no post).</item>
    /// </list>
    /// </summary>
    public static class RenderTier
    {
        public const string High = "Rendering/FruitTreeURP-High";
        public const string Medium = "Rendering/FruitTreeURP-Medium";
        public const string Low = "Rendering/FruitTreeURP-Low";

        public static string For(FilmQuality quality) =>
            quality == FilmQuality.Full ? High : quality == FilmQuality.Colour ? Medium : Low;

        public static RenderPipelineAsset Load(FilmQuality quality) =>
            Resources.Load<RenderPipelineAsset>(For(quality));

        /// <summary>
        /// Switches the pipeline for this run only. Edit mode never touches the
        /// project's quality levels, so a preview cannot rewrite them.
        /// </summary>
        public static void Apply(FilmQuality quality)
        {
            if (!Application.isPlaying) return;
            RenderPipelineAsset asset = Load(quality);
            if (asset != null && QualitySettings.renderPipeline != asset)
                QualitySettings.renderPipeline = asset;
            // A phone that cannot keep up loses the contact shade (FrameBudget).
            // Only in a built game: in the editor this would rewrite the
            // project's renderer asset.
            if (!Application.isEditor) SetContactShade(FrameBudget.ContactShadeAllowed);
        }

        /// <summary>Turns the High renderer's screen-space ambient occlusion on or off.</summary>
        public static void SetContactShade(bool on)
        {
            var data = Resources.Load<ScriptableRendererData>(High + "-Renderer");
            if (data == null) return;
            foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                if (feature is ScreenSpaceAmbientOcclusion && feature.isActive != on)
                    feature.SetActive(on);
        }
    }
}
