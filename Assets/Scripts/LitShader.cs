using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// The physically based shader for fruit, soil, water drops and stems:
    /// the universal pipeline's Lit, with the built-in Standard as a fallback
    /// so edit-mode tools without the pipeline still get a working material.
    /// Both take the colour through Material.color; only smoothness and
    /// emission need their own property names.
    /// </summary>
    public static class LitShader
    {
        public const string Universal = "Universal Render Pipeline/Lit";
        public const string Legacy = "Standard";

        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public static Shader Find()
        {
            Shader shader = Shader.Find(Universal);
            return shader != null ? shader : Shader.Find(Legacy);
        }

        public static Material Create(string name, Color color, float smoothness)
        {
            var material = new Material(Find()) { name = name, color = color };
            SetSmoothness(material, smoothness);
            return material;
        }

        public static bool HasSmoothness(Material material) =>
            material != null && (material.HasProperty(SmoothnessId) || material.HasProperty(GlossinessId));

        public static float GetSmoothness(Material material)
        {
            if (material == null) return 0f;
            if (material.HasProperty(SmoothnessId)) return material.GetFloat(SmoothnessId);
            return material.HasProperty(GlossinessId) ? material.GetFloat(GlossinessId) : 0f;
        }

        public static void SetSmoothness(Material material, float smoothness)
        {
            if (material == null) return;
            if (material.HasProperty(SmoothnessId)) material.SetFloat(SmoothnessId, smoothness);
            if (material.HasProperty(GlossinessId)) material.SetFloat(GlossinessId, smoothness);
        }

        public static void SetEmission(Material material, Color emission)
        {
            if (material == null || !material.HasProperty(EmissionId)) return;
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetColor(EmissionId, emission);
        }
    }
}
