using UnityEngine;

namespace FruitTree
{
    /// <summary>The tiling photo ground of one theme, under its painted sky.</summary>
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
                    return new PhotoScene("Grass", new Color(.82f, .99f, .63f), true);
                case EnvironmentTheme.CityPark:
                    return new PhotoScene("Grass", new Color(.57f, .70f, .46f), true, .8f);
                case EnvironmentTheme.Mountains:
                    return new PhotoScene("Grass", new Color(.74f, .72f, .50f), true, .72f);
                case EnvironmentTheme.JapaneseGarden:
                    return new PhotoScene("Gravel", new Color(.73f, .79f, .83f), false);
                case EnvironmentTheme.ChineseGarden:
                    return new PhotoScene("Gravel", new Color(.78f, .78f, .78f), false);
                case EnvironmentTheme.Lakeside:
                    return new PhotoScene("Shore", new Color(1.1f, 1.05f, .95f), false);
                case EnvironmentTheme.EveningGarden:
                    return new PhotoScene("Grass", new Color(.39f, .49f, .41f), true, .48f);
                default:
                    return new PhotoScene("MeadowGrass", new Color(1.5f, 1.45f, 1.25f), true);
            }
        }
    }
}
