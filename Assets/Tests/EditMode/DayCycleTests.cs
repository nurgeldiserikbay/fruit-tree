using System;
using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class DayCycleTests
    {
        private static float Luminance(Color c) => c.r * .3f + c.g * .59f + c.b * .11f;

        [Test]
        public void MiddayIsTheOrchardAsItAlwaysLooked()
        {
            foreach (float hour in new[] { 10.5f, 12f, 15f, 17f })
            {
                DayLook look = DayCycle.LookAt(hour);
                Assert.AreEqual(Color.white, look.Tint, "Day leaves the approved colours alone at " + hour);
                Assert.AreEqual(1f, look.SunScale, 1e-4f);
                Assert.AreEqual(1f, look.FogScale, 1e-4f);
                Assert.AreEqual(0f, look.Fireflies, 1e-4f);
            }
        }

        [Test]
        public void NightIsSoftBlueWithFirefliesAndNoBirds()
        {
            foreach (float hour in new[] { 22.5f, 0f, 2f, 4f })
            {
                DayLook look = DayCycle.LookAt(hour);
                Assert.Less(Luminance(look.Tint), .55f, "Night is darker at " + hour);
                Assert.Greater(Luminance(look.Tint), .35f, "but fruit can still be found at " + hour);
                Assert.Greater(look.Tint.b, look.Tint.r, "Moonlight is blue, not grey.");
                Assert.AreEqual(1f, look.Fireflies, 1e-4f);
                Assert.AreEqual(1f, look.Crickets, 1e-4f);
                Assert.AreEqual(0f, look.BirdRate, 1e-4f, "Birds sleep at night.");
                Assert.AreEqual(0f, look.Butterflies, 1e-4f);
            }
        }

        [Test]
        public void DawnIsMistyWithABirdChorusAndEveningIsGolden()
        {
            DayLook sunrise = DayCycle.LookAt(6.5f);
            Assert.AreEqual(0f, sunrise.Fireflies, 1e-4f, "Fireflies are gone by sunrise.");
            Assert.Less(sunrise.FogScale, .6f, "Morning mist brings the fog in.");
            Assert.Greater(sunrise.BirdRate, 1.5f, "More birdsong at sunrise than at noon.");
            Assert.Greater(sunrise.Tint.r, sunrise.Tint.b, "Sunrise is warm.");

            DayLook golden = DayCycle.LookAt(19f);
            Assert.Greater(golden.Tint.r, 1f);
            Assert.Less(golden.Tint.b, .85f, "The golden hour is warm.");
            Assert.AreEqual(1f, golden.FogScale, .06f, "No mist in the evening.");
        }

        [Test]
        public void TheDayChangesSmoothlyRoundTheClock()
        {
            DayLook previous = DayCycle.LookAt(0f);
            for (int minute = 1; minute <= 24 * 60; minute++)
            {
                DayLook look = DayCycle.LookAt(minute / 60f);
                string at = (minute / 60) + ":" + (minute % 60).ToString("00");
                Assert.Less(Mathf.Abs(look.Tint.r - previous.Tint.r) + Mathf.Abs(look.Tint.g - previous.Tint.g) +
                    Mathf.Abs(look.Tint.b - previous.Tint.b), .03f, "Light jumps at " + at);
                Assert.Less(Mathf.Abs(look.SunScale - previous.SunScale), .03f, "Sun jumps at " + at);
                Assert.Less(Mathf.Abs(look.Fireflies - previous.Fireflies), .03f, "Fireflies jump at " + at);
                Assert.Less(Mathf.Abs(look.FogScale - previous.FogScale), .03f, "Fog jumps at " + at);
                previous = look;
            }
            Assert.AreEqual(DayCycle.LookAt(0f).Tint, DayCycle.LookAt(24f).Tint, "Midnight meets itself.");
        }

        [Test]
        public void ClockHourIncludesMinutes()
        {
            Assert.AreEqual(21.5f, DayCycle.HourOf(new DateTime(2026, 12, 25, 21, 30, 0)), 1e-4f);
            Assert.AreEqual(0f, DayCycle.HourOf(new DateTime(2026, 12, 25, 0, 0, 0)), 1e-4f);
        }

        [Test]
        public void StormAtNightStaysBrightEnoughToPlay()
        {
            Color storm = WeatherLook.For(WeatherKind.Storm).Tint;
            Color light = EnvironmentController.CombineLight(storm, DayCycle.LookAt(1f).Tint);
            Assert.GreaterOrEqual(Luminance(light), .239f, "Fruit stays findable in a night storm.");
            Assert.Greater(light.b, light.r, "Still a night colour after lifting.");

            Assert.AreEqual(Color.white, EnvironmentController.CombineLight(Color.white, Color.white),
                "A clear noon changes nothing.");
            Color cloudy = WeatherLook.For(WeatherKind.Cloudy).Tint;
            Color dayCloudy = EnvironmentController.CombineLight(cloudy, Color.white);
            Assert.AreEqual(cloudy.r, dayCloudy.r, 1e-4f, "Daytime weather looks exactly as before.");
        }

        [Test]
        public void FirefliesGatherWhereThePortraitCameraSeesThem()
        {
            // The swarm turns so its +z faces the camera: home view from +z.
            Vector3 focus = new Vector3(0f, 2.65f, 0f);
            Vector3 camera = OrbitPickingCamera.OrbitPosition(Vector3.zero, 5.8f, 180f, 13f, 2.65f);
            Assert.Greater(camera.z, 5f, "Test setup: the camera stands on the swarm's +z side.");

            Vector3[] homes = DayCycle.FireflyHomes(DayCycle.FireflyCount, 6271);
            int seen = 0, low = 0;
            foreach (Vector3 home in homes)
            {
                if (OrbitPickingCamera.IsInsidePortraitView(camera, focus, home)) seen++;
                if (home.y < 1.1f) low++;
                Assert.Greater(Vector3.Distance(home, camera), 1.5f, "None drift into the lens.");
                Assert.That(home.y, Is.InRange(.2f, 4.5f), "Over the grass, never under it.");
            }
            Assert.GreaterOrEqual(seen, homes.Length * 2 / 5, "Most of the swarm is in the narrow portrait view.");
            Assert.GreaterOrEqual(low, homes.Length / 5, "Some hover low over the grass by the trunk.");
        }

        [Test]
        public void FireflyMeshLetsDuskShowAFewAndNightAll()
        {
            Mesh mesh = DayCycle.BuildGlowMesh(DayCycle.FireflyHomes(DayCycle.FireflyCount, 6271), 6271);
            try
            {
                Assert.AreEqual(DayCycle.FireflyCount * 4, mesh.vertexCount);
                Color[] colors = mesh.colors;
                for (int i = 0; i < DayCycle.FireflyCount; i++)
                    Assert.AreEqual((i + .5f) / DayCycle.FireflyCount, colors[i * 4].g, 1e-4f,
                        "Each light has its own share, so intensity turns them on one by one.");
                Assert.Greater(mesh.bounds.extents.x, 4.5f, "The shader moves them; the mesh must not be culled.");
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void CricketsAreQuietAndLoop()
        {
            AudioClip clip = DayCycle.CreateCrickets();
            try
            {
                Assert.AreEqual(8f, clip.length, .01f);
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                float peak = 0f, energy = 0f;
                foreach (float s in data) { peak = Mathf.Max(peak, Mathf.Abs(s)); energy += s * s; }
                Assert.LessOrEqual(peak, 1f, "No clipping when chirps overlap.");
                Assert.Greater(energy, 1f, "There are crickets in it.");
                Assert.Less(Mathf.Abs(data[0]) + Mathf.Abs(data[data.Length - 1]), .01f, "Loops without a click.");
            }
            finally { UnityEngine.Object.DestroyImmediate(clip); }
        }
    }
}
