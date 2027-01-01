using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// Photographed relief and roughness for the FruitTree/VertexLit surfaces.
    /// A surface map holds the normal's x and y in red and green and the
    /// roughness in blue; the shader rebuilds the normal's z and lights the
    /// surface with a soft sun highlight and the sky's reflection.
    /// </summary>
    public static class SurfaceMaps
    {
        /// <summary>Resources path of the surface map that belongs to a colour photo.</summary>
        public static string For(string colourPath) => colourPath + "_Surface";

        /// <summary>
        /// Gives the material its relief. <paramref name="roughness"/> maps the
        /// map's blue from 0..1 to this range; a higher low end keeps wet-looking
        /// gloss off bark and grass. Returns false when the map is missing, and
        /// the material stays matte as before.
        /// </summary>
        public static bool Apply(Material material, Texture2D surface, float relief,
            Vector2 roughness, float specular = 1f)
        {
            if (material == null || surface == null || !material.HasProperty("_SurfaceMap"))
                return false;
            material.SetTexture("_SurfaceMap", surface);
            material.SetFloat("_NormalStrength", relief);
            material.SetVector("_RoughnessRange", new Vector4(roughness.x, roughness.y, 0f, 0f));
            material.SetFloat("_Specular", specular);
            return true;
        }

        /// <summary>Back to the plain matte surface, without relief or highlight.</summary>
        public static void Clear(Material material)
        {
            if (material == null || !material.HasProperty("_SurfaceMap")) return;
            material.SetTexture("_SurfaceMap", null);
            material.SetFloat("_NormalStrength", 0f);
            material.SetFloat("_Specular", 0f);
        }

        /// <summary>Loads the colour photo's surface map and applies it.</summary>
        public static bool Apply(Material material, string colourPath, float relief,
            Vector2 roughness, float specular = 1f) =>
            Apply(material, Resources.Load<Texture2D>(For(colourPath)), relief, roughness, specular);
    }
}
