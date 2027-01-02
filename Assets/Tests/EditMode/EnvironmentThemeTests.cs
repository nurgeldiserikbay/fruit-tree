using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class EnvironmentThemeTests
    {
        [Test]
        public void SoftSkyPaintsItsBackdropWithoutAnyPhoto()
        {
            var shader = Shader.Find("FruitTree/SoftSky");
            Assert.IsNotNull(shader);
            var material = new Material(shader);
            try
            {
                Assert.IsFalse(material.HasProperty("_Panorama"), "photo panoramas are gone");
                Assert.IsTrue(material.HasProperty("_Painted"));
                Assert.IsTrue(material.HasProperty("_PaintNoise"));
                Assert.That(material.GetFloat("_Painted"), Is.EqualTo(0f), "a bare material shows the plain gradient");
                PaintedBackdrop.For(EnvironmentTheme.Mountains).ApplyTo(material);
                Assert.That(material.GetFloat("_Painted"), Is.EqualTo(1f));
                Assert.AreSame(PaintNoise.Texture, material.GetTexture("_PaintNoise"));
                Assert.Greater(material.GetVector("_FarShape").y, .1f, "mountains rise high");
                Assert.Greater(material.GetVector("_FarExtra").z, 0f, "and wear snow");
            }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void EveryThemePaintsLowSeamlessSilhouettesUnderSoftClouds()
        {
            for (int i = 0; i < EnvironmentThemes.Count; i++)
            {
                var theme = (EnvironmentTheme)i;
                PaintedBackdrop backdrop = PaintedBackdrop.For(theme);
                LandLayer[] layers = { backdrop.Far, backdrop.Mid, backdrop.Near };
                int visible = 0;
                foreach (LandLayer layer in layers)
                {
                    if (!layer.Visible) continue;
                    visible++;
                    // Whole numbers of waves, crowns and roofs join at 360 degrees.
                    Assert.AreEqual(Mathf.Round(layer.Shape.z), layer.Shape.z, theme.ToString());
                    Assert.Greater(layer.Shape.z, 0f, theme.ToString());
                    Assert.AreEqual(Mathf.Round(layer.Crowns.x), layer.Crowns.x, theme.ToString());
                    Assert.AreEqual(Mathf.Round(layer.Extra.x), layer.Extra.x, theme.ToString());
                    // Each foot sinks just below the horizon into the mist, no floating hills.
                    Assert.LessOrEqual(layer.Shape.x, 0f, theme.ToString());
                    Assert.Greater(layer.Shape.x, -.03f, theme.ToString());
                }
                Assert.GreaterOrEqual(visible, 2, theme.ToString());
                // The tree keeps the open sky behind it: nothing climbs past ~20 degrees.
                Assert.Less(backdrop.LandTop, .35f, theme.ToString());
                Assert.That(backdrop.Clouds.x, Is.InRange(.15f, .5f), theme + " leaves blue sky between clouds");
                Assert.Greater(backdrop.Mist.grayscale, .4f, theme + " mist is a haze of far fields, not murk");
                // Far cumulus: a whole, even number of towers joins at 360 degrees,
                // low on the horizon so the sky over the tree stays open.
                Assert.AreEqual(Mathf.Round(backdrop.CloudBank.y), backdrop.CloudBank.y, theme.ToString());
                Assert.AreEqual(0f, backdrop.CloudBank.y % 2f, theme.ToString());
                Assert.That(backdrop.CloudBank.x, Is.InRange(.05f, .2f), theme + " cloud bank height");
                Assert.Less(backdrop.Mist.grayscale, .7f, theme + " mist is a soft haze, not a white band at the horizon");
            }
            Assert.IsTrue(PaintedBackdrop.For(EnvironmentTheme.Lakeside).Lake);
            Assert.IsFalse(PaintedBackdrop.For(EnvironmentTheme.Meadow).Lake);
        }

        [Test]
        public void PaintNoiseTilesWithoutASeam()
        {
            float[] noise = PaintNoise.Fractal(11);
            int size = PaintNoise.Size;
            float lowest = 1f, highest = 0f, seam = 0f, inside = 0f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    lowest = Mathf.Min(lowest, noise[y * size + x]);
                    highest = Mathf.Max(highest, noise[y * size + x]);
                }
                seam = Mathf.Max(seam, Mathf.Abs(noise[y * size] - noise[y * size + size - 1]));
                inside = Mathf.Max(inside, Mathf.Abs(noise[y * size + size / 2] - noise[y * size + size / 2 - 1]));
                // Rows wrap as well as columns.
                seam = Mathf.Max(seam, Mathf.Abs(noise[y] - noise[(size - 1) * size + y]));
            }
            Assert.AreEqual(0f, lowest, .001f);
            Assert.AreEqual(1f, highest, .001f);
            Assert.Less(seam, inside * 2f + .02f, "the edges join like any two neighbours");
        }

        [Test]
        public void DullerWeatherBringsMoreCloud()
        {
            Assert.AreEqual(0f, EnvironmentController.Overcast(WeatherLook.For(WeatherKind.Clear).SunScale));
            Assert.AreEqual(1f, EnvironmentController.Overcast(WeatherLook.For(WeatherKind.Rain).SunScale));
            Assert.Greater(EnvironmentController.Overcast(WeatherLook.For(WeatherKind.Cloudy).SunScale),
                EnvironmentController.Overcast(WeatherLook.For(WeatherKind.Mist).SunScale));
        }

        [Test]
        public void PhotoPanoramasNoLongerShip()
        {
            foreach (string name in new[] { "Meadow", "Park", "Mountains", "Lakeside", "EveningGarden" })
                Assert.IsNull(Resources.Load<Texture2D>("Panoramas/" + name), name);
        }

        [Test]
        public void EveryThemeHasARealisticStripOfFarLand()
        {
            for (int i = 0; i < EnvironmentThemes.Count; i++)
            {
                var theme = (EnvironmentTheme)i;
                HorizonPhoto photo = HorizonPhoto.For(theme);
                Texture2D strip = photo.Load();
                Assert.IsNotNull(strip, theme.ToString());
                // A small strip of land, not a 4K sky: one is in memory at a time.
                Assert.AreEqual(HorizonPhoto.Width, strip.width, theme.ToString());
                Assert.AreEqual(HorizonPhoto.Height, strip.height, theme.ToString());
                Assert.AreEqual(1, strip.mipmapCount, theme + ": seen near 1:1, so no mipmaps and no seam behind the view");
                Assert.AreEqual(photo.Mirrored ? TextureWrapMode.Mirror : TextureWrapMode.Repeat, strip.wrapModeU,
                    theme + " wraps round the horizon");
                Assert.AreEqual(TextureWrapMode.Clamp, strip.wrapModeV, theme.ToString());
                if (photo.Mirrored) Assert.AreEqual(0, HorizonPhoto.Copies % 2, "mirrored copies pair up at 360 degrees");
                // Its foot sinks into the mist just under the horizon; the sky over the tree stays open.
                Assert.That(photo.Bottom, Is.InRange(-.08f, -.02f), theme.ToString());
                Assert.That(photo.Top, Is.InRange(.05f, .25f), theme.ToString());
                Assert.That(photo.Look.z, Is.InRange(.1f, .35f), theme + " fades into the ground mist");
            }
        }

        [Test]
        public void SoftSkyShowsTheStripInPlaceOfTheDrawnHills()
        {
            var material = new Material(Shader.Find("FruitTree/SoftSky"));
            try
            {
                Assert.AreEqual(0f, material.GetFloat("_BackdropOn"), "a bare material shows the drawn hills");
                HorizonPhoto photo = HorizonPhoto.For(EnvironmentTheme.Mountains);
                Texture2D strip = photo.Load();
                photo.ApplyTo(material, strip);
                Assert.AreEqual(1f, material.GetFloat("_BackdropOn"));
                Assert.AreSame(strip, material.GetTexture("_Backdrop"));
                Vector4 band = material.GetVector("_BackdropBand");
                Assert.AreEqual(photo.Bottom, band.x, 1e-5f);
                Assert.AreEqual(photo.Span, band.y, 1e-5f);
                Assert.AreEqual(HorizonPhoto.Copies, band.z);
                photo.ApplyTo(material, null);
                Assert.AreEqual(0f, material.GetFloat("_BackdropOn"), "without its picture the drawn hills come back");
            }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void TheFarLandStandsOnTheMeadowFromTheGameCamera()
        {
            // The sum uses the meadow the game really lays out.
            Mesh meadow = GroundGenerator.CreateTerrainMesh();
            try { Assert.AreEqual(meadow.bounds.extents.x, HorizonPhoto.GroundEdge, .01f, "the meadow's far edge"); }
            finally { Object.DestroyImmediate(meadow); }
            HorizonPhoto photo = HorizonPhoto.For(EnvironmentTheme.Meadow);
            Assert.AreEqual(photo.Bottom, HorizonPhoto.FootFor(photo.Bottom, HorizonPhoto.TunedEye), 1e-6f,
                "where it was set, for an eye beside the trunk");
            float previous = photo.Bottom;
            for (float eye = 2f; eye <= 9f; eye += .5f)
            {
                float foot = HorizonPhoto.FootFor(photo.Bottom, eye);
                Assert.Less(foot, previous, "a higher camera sees the meadow's edge, and the strip's foot, lower");
                previous = foot;
            }
            // From the game camera, about 4 m up, the foot sits well under where it was
            // set: that gap showed as a flat band of mist between the meadow and the land.
            Assert.Less(HorizonPhoto.FootFor(photo.Bottom, 4f), photo.Bottom - .05f);
            // The meadow is square and the camera stands off its middle: the edge is
            // nearer or further by direction, and the foot follows it.
            Assert.AreEqual(35f, HorizonPhoto.EdgeDistance(Vector2.zero, Vector2.up), .01f);
            Assert.AreEqual(43f, HorizonPhoto.EdgeDistance(new Vector2(0f, -8f), Vector2.up), .01f, "past the tree");
            Assert.AreEqual(27f, HorizonPhoto.EdgeDistance(new Vector2(0f, 8f), Vector2.up), .01f);
            Assert.AreEqual(35f * Mathf.Sqrt(2f), HorizonPhoto.EdgeDistance(Vector2.zero, new Vector2(1f, 1f)), .01f, "a corner");
            Assert.AreEqual(35f, HorizonPhoto.EdgeDistance(Vector2.zero, Vector2.left), .01f);
            Assert.Greater(HorizonPhoto.FootFor(photo.Bottom, 4f, 57f), HorizonPhoto.FootFor(photo.Bottom, 4f, 43f),
                "a further edge lies nearer the horizon");
        }

        [Test]
        public void SoftSkySupportsAtmosphericHazeWithoutPanoramaTexture()
        {
            Shader shader = Shader.Find("FruitTree/SoftSky");
            Assert.IsNotNull(shader);
            var material = new Material(shader);
            try
            {
                Assert.IsTrue(material.HasProperty("_HazeStrength"));
                material.SetFloat("_HazeStrength", .35f);
                Assert.That(material.GetFloat("_HazeStrength"),
                    Is.EqualTo(.35f).Within(.001f));
            }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void AllEightThemesHaveFiniteSmallStaticGeometry()
        {
            for (int i = 0; i < EnvironmentThemes.Count; i++)
            {
                var theme = (EnvironmentTheme)i;
                Mesh mesh = EnvironmentController.CreateSceneryMesh(theme);
                try
                {
                    Assert.Greater(mesh.vertexCount, 100, theme.ToString());
                    // Meadow (shrubs + wildflowers) is the largest merged static mesh.
                    Assert.Less(mesh.vertexCount, 14000, theme.ToString());
                    Assert.Less(mesh.triangles.Length / 3, 4700, theme.ToString());
                    Assert.Greater(mesh.bounds.size.x, 20f, theme.ToString());
                    Assert.Greater(mesh.bounds.size.z, 20f, theme.ToString());
                    foreach (Vector3 vertex in mesh.vertices)
                    {
                        Assert.IsFalse(float.IsNaN(vertex.x) || float.IsNaN(vertex.y) ||
                            float.IsNaN(vertex.z), theme.ToString());
                        Assert.IsFalse(float.IsInfinity(vertex.x) || float.IsInfinity(vertex.y) ||
                            float.IsInfinity(vertex.z), theme.ToString());
                        // 360-degree camera and fruit interaction near the central tree stay clear.
                        float radial = new Vector2(vertex.x, vertex.z).magnitude;
                        Assert.Greater(radial, 5.1f, theme.ToString());
                    }
                }
                finally { Object.DestroyImmediate(mesh); }
            }
        }

        [Test]
        public void ThemesUseStableNamesAndDefaultTreeProgression()
        {
            Assert.AreEqual(8, EnvironmentThemes.Count);
            Assert.AreEqual("MEADOW", EnvironmentThemes.DisplayName(EnvironmentTheme.Meadow));
            Assert.AreEqual("CITY PARK", EnvironmentThemes.DisplayName(EnvironmentTheme.CityPark));
            Assert.AreEqual("JAPANESE GARDEN", EnvironmentThemes.DisplayName(EnvironmentTheme.JapaneseGarden));
            Assert.AreEqual("CHINESE GARDEN", EnvironmentThemes.DisplayName(EnvironmentTheme.ChineseGarden));
            Assert.AreEqual("LAKESIDE", EnvironmentThemes.DisplayName(EnvironmentTheme.Lakeside));
            Assert.AreEqual("EVENING GARDEN", EnvironmentThemes.DisplayName(EnvironmentTheme.EveningGarden));
            Assert.AreEqual(EnvironmentTheme.Meadow, EnvironmentThemes.DefaultForTree(0));
            Assert.AreEqual(EnvironmentTheme.Park, EnvironmentThemes.DefaultForTree(1));
            Assert.AreEqual(EnvironmentTheme.Mountains, EnvironmentThemes.DefaultForTree(2));
            Assert.AreEqual(EnvironmentTheme.CityPark, EnvironmentThemes.DefaultForTree(3));
            Assert.AreEqual(EnvironmentTheme.JapaneseGarden, EnvironmentThemes.DefaultForTree(4));
            Assert.AreEqual(EnvironmentTheme.ChineseGarden, EnvironmentThemes.DefaultForTree(5));
            Assert.AreEqual(EnvironmentTheme.Lakeside, EnvironmentThemes.DefaultForTree(6));
            Assert.AreEqual(EnvironmentTheme.EveningGarden, EnvironmentThemes.DefaultForTree(7));
            Assert.IsFalse(EnvironmentThemes.IsValid(-1));
            Assert.IsFalse(EnvironmentThemes.IsValid(8));
        }

        [Test]
        public void SceneColorTransitionEasesSmoothlyWithoutOvershoot()
        {
            Assert.AreEqual(0f, EnvironmentController.TransitionWeight(-2f));
            Assert.AreEqual(0f, EnvironmentController.TransitionWeight(0f));
            Assert.AreEqual(1f, EnvironmentController.TransitionWeight(1f));
            Assert.AreEqual(1f, EnvironmentController.TransitionWeight(4f));
            Assert.Less(EnvironmentController.TransitionWeight(.15f), .15f);
            Assert.Greater(EnvironmentController.TransitionWeight(.85f), .85f);
            float previous = 0f;
            for (int step = 1; step <= 20; step++)
            {
                float weight = EnvironmentController.TransitionWeight(step / 20f);
                Assert.GreaterOrEqual(weight, previous);
                Assert.LessOrEqual(weight, 1f);
                previous = weight;
            }
        }

        [Test]
        public void EveryThemeDefinesValidSkyAndTerrainPalette()
        {
            for (int i = 0; i < EnvironmentThemes.Count; i++)
            {
                var t = (EnvironmentTheme)i;
                Assert.Greater(EnvironmentThemes.GroundTint(t).g, 0f);
                Assert.Greater(EnvironmentThemes.GrassTint(t).g, 0f);
                Assert.Greater(EnvironmentThemes.Horizon(t).b, 0f);
                Assert.Greater(EnvironmentThemes.Zenith(t).b, 0f);
            }
        }
    }
}
