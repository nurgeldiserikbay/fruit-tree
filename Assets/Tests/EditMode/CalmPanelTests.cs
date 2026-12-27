using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class CalmPanelTests
    {
        [Test]
        public void WeatherChoiceIsRememberedAsAutoOrOneKind()
        {
            Assert.IsNull(WeatherController.ChoiceFromPref(-1), "-1 lets the weather wander");
            Assert.IsNull(WeatherController.ChoiceFromPref(17), "An unknown saved value falls back to auto");
            Assert.AreEqual(-1, WeatherController.PrefFromChoice(null));
            foreach (WeatherKind kind in System.Enum.GetValues(typeof(WeatherKind)))
                Assert.AreEqual(kind, WeatherController.ChoiceFromPref(WeatherController.PrefFromChoice(kind)));
        }

        [Test]
        public void ClearWeatherClearsTheAir()
        {
            float clear = WeatherLook.For(WeatherKind.Clear).FogScale;
            float mist = WeatherLook.For(WeatherKind.Mist).FogScale;
            float morning = DayCycle.LookAt(DayCycle.HourFor(DayCycle.TimeChoice.Morning).Value).FogScale;
            float night = DayCycle.LookAt(DayCycle.HourFor(DayCycle.TimeChoice.Night).Value).FogScale;
            Assert.AreEqual(1f, EnvironmentController.ClearAir(clear), 1e-4f);
            Assert.Greater(EnvironmentController.FogFactor(clear, 1f), EnvironmentController.FogFactor(mist, 1f) * 1.8f,
                "CLEAR pushes the fog far back compared with MIST");
            Assert.Greater(EnvironmentController.FogFactor(clear, morning), 1.4f, "a clear morning lifts most of the dawn mist");
            Assert.Greater(EnvironmentController.FogFactor(clear, night), 1.5f, "and the night haze");
            foreach (WeatherKind kind in new[] { WeatherKind.Mist, WeatherKind.Cloudy, WeatherKind.Rain, WeatherKind.Storm })
            {
                float fog = WeatherLook.For(kind).FogScale;
                Assert.AreEqual(0f, EnvironmentController.ClearAir(fog), 1e-4f, kind.ToString());
                Assert.AreEqual(fog * morning, EnvironmentController.FogFactor(fog, morning), 1e-4f,
                    kind + " keeps its own fog and the morning mist");
            }
        }

        [Test]
        public void MistIsVisiblyMisty()
        {
            WeatherLook clear = WeatherLook.For(WeatherKind.Clear);
            WeatherLook mist = WeatherLook.For(WeatherKind.Mist);
            WeatherLook cloudy = WeatherLook.For(WeatherKind.Cloudy);
            Assert.AreEqual(0f, clear.Veil, 1e-4f, "CLEAR has no veil");
            Assert.Greater(mist.Veil, .6f, "MIST hides the far distance in pale air");
            Assert.Greater(mist.Veil, cloudy.Veil * 3f, "much more than a cloudy day");
            Assert.Less(EnvironmentController.FogFactor(mist.FogScale, 1f),
                EnvironmentController.FogFactor(cloudy.FogScale, 1f) * .75f, "and its fog comes in closer");
            Assert.Greater(mist.Tint.grayscale, cloudy.Tint.grayscale + .15f, "yet it stays bright, not gloomy");

            var forest = new Color(.30f, .40f, .30f);
            Color veiled = EnvironmentController.VeiledFog(forest, Color.white, mist.Veil);
            Assert.Greater(veiled.grayscale, forest.grayscale + .15f, "a misty fog is pale, not murky green");
            Assert.AreEqual(forest, EnvironmentController.VeiledFog(forest, Color.white, 0f), "no veil, same fog");
            Color night = EnvironmentController.VeiledFog(forest, new Color(.4f, .47f, .7f), mist.Veil);
            Assert.Less(night.grayscale, veiled.grayscale, "the veil follows the light of the hour");
        }

        [Test]
        public void KeptTimesOfDayShowTheirOwnLook()
        {
            Assert.IsNull(DayCycle.HourFor(DayCycle.TimeChoice.Clock), "CLOCK follows the phone");
            DayLook morning = DayCycle.LookAt(DayCycle.HourFor(DayCycle.TimeChoice.Morning).Value);
            DayLook day = DayCycle.LookAt(DayCycle.HourFor(DayCycle.TimeChoice.Day).Value);
            DayLook evening = DayCycle.LookAt(DayCycle.HourFor(DayCycle.TimeChoice.Evening).Value);
            DayLook night = DayCycle.LookAt(DayCycle.HourFor(DayCycle.TimeChoice.Night).Value);
            Assert.Greater(morning.BirdRate, 1.5f, "Morning is the bird chorus");
            Assert.Less(morning.FogScale, .7f, "Morning keeps its mist");
            Assert.AreEqual(Color.white, day.Tint, "DAY is the orchard as it always looked");
            Assert.Greater(evening.Tint.r, evening.Tint.b + .4f, "Evening is clearly golden");
            Assert.Less(evening.Tint.b, .7f, "with the blue taken out of the light");
            Assert.AreEqual(1f, night.Fireflies, 1e-4f, "Night has all its fireflies");
            Assert.AreEqual(0f, night.BirdRate, 1e-4f);
        }

        [Test]
        public void TimeChoiceIsKeptAndOverridesTheClock()
        {
            int saved = PlayerPrefs.GetInt(DayCycle.TimeChoicePref, 0);
            float? savedOverride = DayCycle.OverrideHour;
            try
            {
                DayCycle.OverrideHour = null;
                DayCycle.Choose(DayCycle.TimeChoice.Evening);
                Assert.AreEqual(DayCycle.TimeChoice.Evening, DayCycle.Chosen);
                Assert.AreEqual((int)DayCycle.TimeChoice.Evening, PlayerPrefs.GetInt(DayCycle.TimeChoicePref));
                Assert.AreEqual(19f, DayCycle.NowHour, 1e-4f);
                // Previews and store art still win over the player's choice.
                DayCycle.OverrideHour = 12f;
                Assert.AreEqual(12f, DayCycle.NowHour, 1e-4f);
            }
            finally
            {
                DayCycle.OverrideHour = savedOverride;
                DayCycle.Choose((DayCycle.TimeChoice)saved);
            }
        }

        [Test]
        public void SleepTimerFadesOnlyInTheLastMinute()
        {
            Assert.AreEqual(0f, SleepTimer.FadeAt(30 * 60f));
            Assert.AreEqual(0f, SleepTimer.FadeAt(SleepTimer.FadeSeconds));
            Assert.AreEqual(.5f, SleepTimer.FadeAt(SleepTimer.FadeSeconds * .5f), 1e-4f);
            Assert.AreEqual(1f, SleepTimer.FadeAt(0f));
            Assert.AreEqual(1f, SleepTimer.FadeAt(-3f));
            float previous = 0f;
            for (float left = SleepTimer.FadeSeconds; left >= 0f; left -= 1f)
            {
                float fade = SleepTimer.FadeAt(left);
                Assert.GreaterOrEqual(fade, previous, "Never brightens while falling asleep");
                Assert.Less(fade - previous, .04f, "No visible step in a one-second frame");
                previous = fade;
            }
            CollectionAssert.AreEqual(new[] { 0, 15, 30, 60 }, SleepTimer.Choices);
            Assert.Less(SleepTimer.AsleepDarkness, 1f, "The sleeping screen is very dim, not a black hole");
        }

        [Test]
        public void SleepCountdownReadsAsMinutesAndSeconds()
        {
            Assert.AreEqual("25:04", SleepTimer.Format(1504f));
            Assert.AreEqual("1:00", SleepTimer.Format(59.2f));
            Assert.AreEqual("60:00", SleepTimer.Format(3600f));
            Assert.AreEqual("0:00", SleepTimer.Format(-1f));
        }

        [Test]
        public void SlowViewWaitsForRestThenStartsGently()
        {
            Assert.AreEqual(0f, OrbitPickingCamera.DriftStep(0f, 1f));
            Assert.AreEqual(0f, OrbitPickingCamera.DriftStep(OrbitPickingCamera.DriftIdleSeconds, 1f),
                "Nothing moves until the player has rested a while");
            float starting = OrbitPickingCamera.DriftStep(OrbitPickingCamera.DriftIdleSeconds + .5f, 1f);
            Assert.Greater(starting, 0f);
            Assert.Less(starting, OrbitPickingCamera.DriftDegreesPerSecond * .25f, "The drift eases in");
            float steady = OrbitPickingCamera.DriftStep(120f, 1f);
            Assert.AreEqual(OrbitPickingCamera.DriftDegreesPerSecond, steady, 1e-4f);
            Assert.Greater(360f / steady, 120f, "A full lap takes minutes, like a slow walk round the tree");
            Assert.AreEqual(0f, OrbitPickingCamera.DriftStep(120f, -1f), "A clock hiccup never turns back");
        }

        [Test]
        public void MoonIconIsACrescent()
        {
            Texture2D moon = CalmPanel.MoonTexture(64);
            try
            {
                Assert.Greater(moon.GetPixelBilinear(.2f, .45f).a, .9f, "The lit edge is solid");
                Assert.Less(moon.GetPixelBilinear(.66f, .62f).a, .1f, "The bite is clear");
                Assert.Less(moon.GetPixelBilinear(.02f, .98f).a, .01f, "Corners are clear");
            }
            finally
            {
                Object.DestroyImmediate(moon);
            }
        }
    }
}
