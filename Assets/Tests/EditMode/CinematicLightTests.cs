using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    /// <summary>The film light: soft glow and a natural colour grade over the picture.</summary>
    public sealed class CinematicLightTests
    {
        private static readonly float[] Hours = { 0f, 4.5f, 5.5f, 6.5f, 8.5f, 10f, 12f, 17.5f, 19f, 20.5f, 21.5f, 23f };

        [Test]
        public void FullGlowOnlyOnHighWithPlentyOfMemoryAndNothingOnLow()
        {
            Assert.AreEqual(FilmQuality.Off, CinematicLight.Choose(false, 12000), "LOW draws no extra pass");
            Assert.AreEqual(FilmQuality.Off, CinematicLight.Choose(false, 3600));
            Assert.AreEqual(FilmQuality.Colour, CinematicLight.Choose(true, 3600), "Galaxy A51 (4 GB): colour alone");
            Assert.AreEqual(FilmQuality.Colour, CinematicLight.Choose(true, 0), "unknown memory stays cheap");
            Assert.AreEqual(FilmQuality.Full, CinematicLight.Choose(true, 7600), "Redmi Note 13 Pro (8 GB): full");
            Assert.AreEqual(FilmQuality.Full, CinematicLight.Choose(true, CinematicLight.FullMemoryMb));
        }

        [Test]
        public void LowGraphicsTurnsTheFilmLightOff()
        {
            bool wasHigh = GraphicsQuality.High;
            FilmQuality? wasOverride = CinematicLight.Override;
            try
            {
                CinematicLight.Override = null;
                GraphicsQuality.Set(false);
                Assert.AreEqual(FilmQuality.Off, CinematicLight.Wanted);
                GraphicsQuality.Set(true);
                Assert.AreNotEqual(FilmQuality.Off, CinematicLight.Wanted);
                CinematicLight.Override = FilmQuality.Full;
                Assert.AreEqual(FilmQuality.Full, CinematicLight.Wanted, "previews choose the level");
            }
            finally
            {
                GraphicsQuality.Set(wasHigh);
                CinematicLight.Override = wasOverride;
            }
        }

        [Test]
        public void TheGradeStaysNaturalAtEveryHourAndInEveryWeather()
        {
            foreach (WeatherKind kind in (WeatherKind[])System.Enum.GetValues(typeof(WeatherKind)))
            foreach (float hour in Hours)
            {
                FilmLook look = FilmLook.For(DayCycle.LookAt(hour), WeatherLook.For(kind));
                string at = $"{kind} {hour}";
                Assert.That(look.Glow, Is.InRange(.1f, .5f), "a soft glow, never blinding: " + at);
                Assert.That(look.Spread, Is.InRange(.4f, .9f), at);
                Assert.That(look.Saturation, Is.InRange(.75f, 1.15f), "no neon, no grey mush: " + at);
                Assert.That(look.GreenCalm, Is.InRange(0f, .3f), at);
                Assert.That(look.Contrast, Is.InRange(.04f, .3f), "gentle curve: " + at);
                foreach (Color tint in new[] { look.Shade, look.Light })
                    for (int c = 0; c < 3; c++)
                        Assert.That(tint[c], Is.InRange(.88f, 1.12f), "tints stay close to white: " + at);
            }
        }

        [Test]
        public void GoldenHourIsWarmNightIsCoolRainIsGreyMistSpreads()
        {
            WeatherLook clear = WeatherLook.For(WeatherKind.Clear);
            FilmLook noon = FilmLook.For(DayCycle.LookAt(12f), clear);
            FilmLook golden = FilmLook.For(DayCycle.LookAt(19f), clear);
            FilmLook night = FilmLook.For(DayCycle.LookAt(0f), clear);
            FilmLook rain = FilmLook.For(DayCycle.LookAt(12f), WeatherLook.For(WeatherKind.Rain));
            FilmLook mist = FilmLook.For(DayCycle.LookAt(12f), WeatherLook.For(WeatherKind.Mist));

            Assert.Greater(golden.Light.r - golden.Light.b, noon.Light.r - noon.Light.b, "warmer evening light");
            Assert.Greater(golden.Shade.b - golden.Shade.r, noon.Shade.b - noon.Shade.r, "cooler evening shade");
            Assert.Greater(golden.Glow, noon.Glow, "a low sun glows more");
            Assert.GreaterOrEqual(golden.Contrast, noon.Contrast);
            Assert.Greater(night.Shade.b, night.Shade.r, "blue night shade");
            Assert.Less(night.Saturation, noon.Saturation);
            Assert.Less(rain.Saturation, noon.Saturation, "rain is greyer");
            Assert.Less(rain.Glow, noon.Glow);
            Assert.Less(rain.Contrast, noon.Contrast, "rain is flatter");
            Assert.Greater(mist.Spread, noon.Spread, "mist spreads the glow");
            for (int c = 0; c < 3; c++)
            {
                Assert.AreEqual(1f, noon.Shade[c], .04f, "day is near neutral");
                Assert.AreEqual(1f, noon.Light[c], .04f, "day is near neutral");
            }
        }

        [Test]
        public void TheFilmShaderShipsWithItsFivePasses()
        {
            var material = Resources.Load<Material>("CinematicMaterial");
            Assert.IsNotNull(material, "a material in Resources keeps the shader in the build");
            Assert.IsNotNull(material.shader);
            Assert.AreEqual("Hidden/FruitTree/Cinematic", material.shader.name);
            Assert.AreEqual(5, material.shader.passCount);
        }

        [Test]
        public void TheGradeKeepsBlackGreyAndWhiteAndCalmsNeonGreen()
        {
            FilmLook noon = FilmLook.For(DayCycle.LookAt(12f), WeatherLook.For(WeatherKind.Clear));
            Color black = Centre(Draw(Solid(Color.black), FilmQuality.Colour, noon));
            Color grey = Centre(Draw(Solid(new Color(.5f, .5f, .5f)), FilmQuality.Colour, noon));
            Color white = Centre(Draw(Solid(Color.white), FilmQuality.Colour, noon));
            var neon = new Color(.2f, .85f, .2f);
            Color green = Centre(Draw(Solid(neon), FilmQuality.Colour, noon));
            for (int c = 0; c < 3; c++)
            {
                Assert.Less(black[c], .03f, "black stays black");
                Assert.AreEqual(.5f, grey[c], .04f, "mid grey stays put");
                Assert.Greater(white[c], .93f, "white is not dulled");
            }
            Assert.Less(green.g - green.r, neon.g - neon.r - .03f, "neon green calms down");
            Assert.Greater(green.g, Mathf.Max(green.r, green.b) + .3f, "and is still clearly green");

            FilmLook golden = FilmLook.For(DayCycle.LookAt(19f), WeatherLook.For(WeatherKind.Clear));
            Color warm = Centre(Draw(Solid(new Color(.85f, .85f, .85f)), FilmQuality.Colour, golden));
            Assert.Greater(warm.r, warm.b + .05f, "evening light is warm");
        }

        [Test]
        public void GlowSpreadsAroundBrightLightButSingleSpecksNeverFlare()
        {
            FilmLook noon = FilmLook.For(DayCycle.LookAt(12f), WeatherLook.For(WeatherKind.Clear));
            const int size = 128;
            var square = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
            var speck = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
            var pixels = new Color[size * size];
            for (int y = 56; y < 72; y++)
                for (int x = 56; x < 72; x++)
                    pixels[y * size + x] = Color.white;
            square.SetPixels(pixels);
            square.Apply();
            pixels = new Color[size * size];
            pixels[30 * size + 30] = Color.white;
            speck.SetPixels(pixels);
            speck.Apply();
            try
            {
                Color[] full = Draw(square, FilmQuality.Full, noon);
                Color[] plain = Draw(square, FilmQuality.Colour, noon);
                Color near = full[80 * size + 64];
                Assert.Greater(near.g, plain[80 * size + 64].g + .02f, "light spreads past the bright edge");
                Assert.Less(full[4 * size + 4].g, .05f, "the far corner stays dark");
                Assert.Greater(full[64 * size + 64].g, .93f);

                Color[] one = Draw(speck, FilmQuality.Full, noon);
                for (int i = 0; i < one.Length; i++)
                {
                    if (i == 30 * size + 30) continue;
                    Assert.Less(one[i].g, .03f, "one bright pixel makes no halo");
                }
            }
            finally
            {
                Object.DestroyImmediate(square);
                Object.DestroyImmediate(speck);
            }
        }

        private static Texture2D Solid(Color colour)
        {
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point };
            var pixels = new Color[16 * 16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = colour;
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }

        private static Color Centre(Color[] pixels) => pixels[pixels.Length / 2 + 8];

        private static Color[] Draw(Texture2D picture, FilmQuality quality, FilmLook look)
        {
            Material material = CinematicLight.CreateMaterial();
            if (material == null) Assert.Ignore("no GPU here to draw the film light");
            int width = picture.width, height = picture.height;
            var source = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var read = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            try
            {
                Graphics.Blit(picture, source);
                CinematicLight.Draw(material, source, target, quality, look);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                read.Apply();
                return read.GetPixels();
            }
            finally
            {
                RenderTexture.active = null;
                source.Release();
                target.Release();
                Object.DestroyImmediate(source);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(read);
                Object.DestroyImmediate(material);
                if (picture.width == 16) Object.DestroyImmediate(picture);
            }
        }
    }
}
