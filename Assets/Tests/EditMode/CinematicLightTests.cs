using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
        public void TheProfileCarriesTheGlowTheFilmCurveAndTheGrade()
        {
            VolumeProfile profile = CinematicLight.CreateProfile();
            try
            {
                Assert.IsTrue(profile.TryGet(out Bloom bloom));
                Assert.IsTrue(profile.TryGet(out Tonemapping film));
                Assert.AreEqual(TonemappingMode.ACES, film.mode.value, "a film curve rolls the bright sky off");
                Assert.IsTrue(profile.Has<ColorAdjustments>());
                Assert.IsTrue(profile.Has<ShadowsMidtonesHighlights>());
                Assert.IsTrue(profile.Has<ColorCurves>());
                Assert.GreaterOrEqual(bloom.threshold.value, 1f, "only real HDR light glows");
                Assert.LessOrEqual(bloom.clamp.value, 10f, "one bright speck can never flare");
                Assert.IsFalse(bloom.highQualityFiltering.value, "phones keep the cheap filter");
            }
            finally { Object.DestroyImmediate(profile); }
        }

        [Test]
        public void FullGlowsInHdrWhileColourOnlyGrades()
        {
            VolumeProfile profile = CinematicLight.CreateProfile();
            try
            {
                FilmLook noon = FilmLook.For(DayCycle.LookAt(12f), WeatherLook.For(WeatherKind.Clear));
                CinematicLight.Apply(profile, FilmQuality.Full, noon);
                profile.TryGet(out Bloom bloom);
                profile.TryGet(out Tonemapping film);
                profile.TryGet(out ColorAdjustments colour);
                Assert.IsTrue(bloom.active);
                Assert.IsTrue(film.active);
                Assert.That(bloom.intensity.value, Is.InRange(.2f, .8f), "a soft glow, never blinding");
                Assert.That(colour.postExposure.value, Is.InRange(0f, 1f));

                CinematicLight.Apply(profile, FilmQuality.Colour, noon);
                Assert.IsFalse(bloom.active, "no glow without HDR (Galaxy A51)");
                Assert.IsFalse(film.active, "no film curve on an LDR picture");
                Assert.AreEqual(0f, colour.postExposure.value);
                Assert.That(colour.contrast.value, Is.InRange(0f, 20f), "a gentle curve");
                Assert.That(colour.saturation.value, Is.InRange(-25f, 15f), "no neon, no grey mush");
            }
            finally { Object.DestroyImmediate(profile); }
        }

        [Test]
        public void TheGradeCalmsNeonGreenAndLeavesRedAndBlueAlone()
        {
            VolumeProfile profile = CinematicLight.CreateProfile();
            try
            {
                FilmLook noon = FilmLook.For(DayCycle.LookAt(12f), WeatherLook.For(WeatherKind.Clear));
                CinematicLight.Apply(profile, FilmQuality.Full, noon);
                float green = CinematicLight.SaturationAt(profile, CinematicLight.GreenHue);
                Assert.Less(green, .9f, "neon green calms down");
                Assert.Greater(green, .6f, "and is still clearly green");
                Assert.AreEqual(1f, CinematicLight.SaturationAt(profile, 0f), .02f, "red apples keep their colour");
                Assert.AreEqual(1f, CinematicLight.SaturationAt(profile, .62f), .02f, "blue sky keeps its colour");

                profile.TryGet(out ShadowsMidtonesHighlights tints);
                FilmLook golden = FilmLook.For(DayCycle.LookAt(19f), WeatherLook.For(WeatherKind.Clear));
                CinematicLight.Apply(profile, FilmQuality.Full, golden);
                Assert.Greater(tints.highlights.value.x, tints.highlights.value.z, "evening light is warm");
                Assert.Greater(tints.shadows.value.z, tints.shadows.value.x, "evening shade is cool");
            }
            finally { Object.DestroyImmediate(profile); }
        }

        [Test]
        public void EachFilmLevelHasItsOwnPipelineTier()
        {
            Assert.AreEqual(RenderTier.High, RenderTier.For(FilmQuality.Full));
            Assert.AreEqual(RenderTier.Medium, RenderTier.For(FilmQuality.Colour));
            Assert.AreEqual(RenderTier.Low, RenderTier.For(FilmQuality.Off));
            var high = RenderTier.Load(FilmQuality.Full) as UniversalRenderPipelineAsset;
            var medium = RenderTier.Load(FilmQuality.Colour) as UniversalRenderPipelineAsset;
            var low = RenderTier.Load(FilmQuality.Off) as UniversalRenderPipelineAsset;
            Assert.IsNotNull(high);
            Assert.IsNotNull(medium);
            Assert.IsNotNull(low);
            Assert.IsTrue(high.supportsHDR, "High glows in HDR");
            Assert.IsTrue(high.supportsMainLightShadows);
            Assert.IsTrue(high.supportsSoftShadows, "soft sun shadows on computers and big phones");
            Assert.IsFalse(medium.supportsHDR, "the A51 grades in LDR");
            Assert.IsTrue(medium.supportsMainLightShadows, "the A51 still gets the crown's shadow");
            Assert.IsFalse(medium.supportsSoftShadows, "but hard and cheap");
            Assert.LessOrEqual(medium.mainLightShadowmapResolution, 1024);
            Assert.IsFalse(low.supportsMainLightShadows, "LOW draws no shadow map");
            Assert.IsFalse(low.supportsHDR);
            Assert.AreSame(high, GraphicsSettings.defaultRenderPipeline, "computers start on High");
        }
    }
}
