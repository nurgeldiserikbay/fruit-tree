using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// The tiling photo ground of one theme, under its painted sky. The green
    /// places share one real lawn (ambientCG Grass004, CC0) in near-natural
    /// tints, so the ground matches the realistic landscapes behind it.
    /// </summary>
    public readonly struct PhotoScene
    {
        public readonly string Ground;
        public readonly Color GroundTint;
        public readonly float GrassLight;
        public readonly bool ShowGrass;

        /// <summary>A small stream runs past the tree in these natural places.</summary>
        public static bool HasBrook(EnvironmentTheme theme)
        {
            return theme == EnvironmentTheme.Meadow || theme == EnvironmentTheme.Park ||
                theme == EnvironmentTheme.Mountains || theme == EnvironmentTheme.JapaneseGarden;
        }

        private PhotoScene(string ground, Color groundTint, bool showGrass, float grassLight = 1f)
        {
            Ground = ground;
            GroundTint = groundTint;
            ShowGrass = showGrass;
            GrassLight = grassLight;
        }

        public static PhotoScene For(EnvironmentTheme theme)
        {
            switch (theme)
            {
                case EnvironmentTheme.Park:
                    return new PhotoScene("Lawn", new Color(1.22f, 1.3f, 1.02f), true);
                case EnvironmentTheme.CityPark:
                    return new PhotoScene("Lawn", new Color(1.12f, 1.16f, .98f), true, .8f);
                case EnvironmentTheme.Mountains:
                    return new PhotoScene("Lawn", new Color(1.26f, 1.15f, .96f), true, .72f);
                case EnvironmentTheme.JapaneseGarden:
                    return new PhotoScene("Gravel", new Color(.73f, .79f, .83f), false);
                case EnvironmentTheme.ChineseGarden:
                    return new PhotoScene("Gravel", new Color(.78f, .78f, .78f), false);
                case EnvironmentTheme.Lakeside:
                    return new PhotoScene("Shore", new Color(1.1f, 1.05f, .95f), false);
                case EnvironmentTheme.EveningGarden:
                    return new PhotoScene("Lawn", new Color(.66f, .66f, .8f), true, .48f);
                default:
                    return new PhotoScene("Lawn", new Color(1.32f, 1.36f, 1.08f), true);
            }
        }
    }
}
