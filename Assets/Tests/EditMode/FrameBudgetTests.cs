using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FruitTree.Tests
{
    /// <summary>The frame budget: a phone that cannot keep up gets a lighter picture, one notch at a time.</summary>
    public sealed class FrameBudgetTests
    {
        [Test]
        public void EachNotchLightensWhatShowsLeastFirst()
        {
            var shortSides = new int[FrameBudget.Steps + 1];
            for (int level = 0; level <= FrameBudget.Steps; level++)
                shortSides[level] = FrameBudget.ShortSide(960, level);
            Assert.AreEqual(new[] { 960, 960, 840, 840, 840, 720 }, shortSides,
                "a slightly smaller view second, the smallest last");
            for (int level = 0; level <= FrameBudget.Steps; level++)
            {
                string at = "notch " + level;
                Assert.AreEqual(level < 1, FrameBudget.ContactShade(level),
                    "the contact shade goes first: it draws the scene twice: " + at);
                Assert.AreEqual(level < 3 ? 1f : .5f, FrameBudget.GrassShare(level), "then half the grass: " + at);
                Assert.AreEqual(level < 4 ? FilmQuality.Full : FilmQuality.Colour,
                    FrameBudget.Cap(FilmQuality.Full, level), "then the HDR film light: " + at);
                Assert.AreEqual(FilmQuality.Colour, FrameBudget.Cap(FilmQuality.Colour, level), "never raises a level");
                Assert.AreEqual(FilmQuality.Off, FrameBudget.Cap(FilmQuality.Off, level));
                Assert.AreEqual(720, FrameBudget.ShortSide(720, level), "never draws bigger than the settings ask");
            }
        }

        [Test]
        public void OnlyASteadilySlowPhoneLosesANotch()
        {
            Assert.IsFalse(FrameBudget.Slow(1f / 60f, 60));
            Assert.IsFalse(FrameBudget.Slow(1f / 50f, 60), "50 fps is smooth enough");
            Assert.IsTrue(FrameBudget.Slow(1f / 40f, 60));
            Assert.IsFalse(FrameBudget.Slow(1f / 30f, 30), "a LOW phone aims at 30");
            Assert.IsTrue(FrameBudget.Slow(1f / 20f, 30));

            var watch = new FrameBudget.Watch(0f);
            Assert.IsFalse(Run(watch, 1f / 60f, 60, 120f), "smooth play never loses a notch");

            watch = new FrameBudget.Watch(0f);
            Assert.IsFalse(Run(watch, 1f / 35f, 60, FrameBudget.Watch.WindowSeconds + .1f));
            Assert.IsFalse(Run(watch, 1f / 60f, 60, 30f), "one slow window is a passing hitch, not a slow phone");

            watch = new FrameBudget.Watch(0f);
            Assert.IsTrue(Run(watch, 1f / 35f, 60, 2f * FrameBudget.Watch.WindowSeconds + .5f),
                "two slow windows in a row: one notch");
            Assert.IsFalse(Run(watch, 1f / 35f, 60, FrameBudget.Watch.SettleSeconds - .5f),
                "then it waits to see the lighter picture");

            watch = new FrameBudget.Watch(0f);
            Assert.IsFalse(Run(watch, .4f, 60, 60f), "long frames (loading, an ad closing) are not counted");
            Assert.IsFalse(Run(watch, 1f / 10f, 10, 120f), "nor the sleep timer's resting 10 fps");

            watch = new FrameBudget.Watch(10f);
            Assert.IsFalse(Run(watch, 1f / 35f, 60, 10f + 1.5f * FrameBudget.Watch.WindowSeconds),
                "the first seconds after a start are not judged");
        }

        private static bool Run(FrameBudget.Watch watch, float frame, int targetFps, float seconds)
        {
            bool stepped = false;
            for (float t = 0f; t < seconds; t += frame)
                stepped |= watch.Tick(frame, targetFps);
            return stepped;
        }

        [Test]
        public void TheNotchIsRememberedOnlyByTheVersionThatLearnedIt()
        {
            Assert.AreEqual(3, FrameBudget.Remembered(3, "1.0.2", "1.0.2"));
            Assert.AreEqual(0, FrameBudget.Remembered(3, "1.0.1", "1.0.2"), "a new version learns the phone again");
            Assert.AreEqual(0, FrameBudget.Remembered(4, "", "1.0.2"));
            Assert.AreEqual(FrameBudget.Steps, FrameBudget.Remembered(99, "1.0.2", "1.0.2"));
        }

        [Test]
        public void ComputersDrawTheFullPictureAndASlowPhoneDropsHdr()
        {
            int? was = FrameBudget.Override;
            FilmQuality? forced = CinematicLight.Override;
            bool high = GraphicsQuality.High;
            try
            {
                FrameBudget.Override = null;
                CinematicLight.Override = null;
                GraphicsQuality.Set(true);
                Assert.AreEqual(0, FrameBudget.Level, "the editor and computers never lighten the picture");
                Assert.AreEqual(CinematicLight.Choose(true, SystemInfo.systemMemorySize), CinematicLight.Wanted);
                FrameBudget.Override = 4;
                Assert.AreEqual(FilmQuality.Colour, CinematicLight.Wanted, "a slow phone drops HDR");
                CinematicLight.Override = FilmQuality.Full;
                Assert.AreEqual(FilmQuality.Full, CinematicLight.Wanted, "previews still choose the level");
            }
            finally
            {
                GraphicsQuality.Set(high);
                CinematicLight.Override = forced;
                FrameBudget.Override = was;
            }
        }

        [Test]
        public void ASlowPhoneCanSwitchTheContactShadeOff()
        {
            var data = Resources.Load<ScriptableRendererData>(RenderTier.High + "-Renderer");
            Assert.IsNotNull(data);
            ScriptableRendererFeature ssao = data.rendererFeatures.Find(f => f is ScreenSpaceAmbientOcclusion);
            Assert.IsNotNull(ssao, "the High renderer has the contact shade");
            try
            {
                RenderTier.SetContactShade(false);
                Assert.IsFalse(ssao.isActive);
                RenderTier.SetContactShade(true);
                Assert.IsTrue(ssao.isActive);
            }
            finally { ssao.SetActive(true); }
        }
    }
}
