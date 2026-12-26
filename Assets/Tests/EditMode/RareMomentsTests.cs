using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class RareMomentsTests
    {
        private static DayLook At(float hour) => DayCycle.LookAt(hour);

        [Test]
        public void EachMomentKeepsToItsHourAndWeather()
        {
            Assert.IsTrue(RareMoments.Fits(MomentKind.Rainbow, At(12f), WeatherKind.Clear));
            Assert.IsTrue(RareMoments.Fits(MomentKind.Rainbow, At(15f), WeatherKind.Cloudy));
            Assert.IsFalse(RareMoments.Fits(MomentKind.Rainbow, At(12f), WeatherKind.Rain), "Not while it pours");
            Assert.IsFalse(RareMoments.Fits(MomentKind.Rainbow, At(0f), WeatherKind.Clear), "No sun, no rainbow");

            Assert.IsTrue(RareMoments.Fits(MomentKind.Hedgehog, At(0f), WeatherKind.Clear));
            Assert.IsTrue(RareMoments.Fits(MomentKind.Hedgehog, At(20.5f), WeatherKind.Mist), "Dusk");
            Assert.IsTrue(RareMoments.Fits(MomentKind.Hedgehog, At(6.5f), WeatherKind.Cloudy), "First light");
            Assert.IsFalse(RareMoments.Fits(MomentKind.Hedgehog, At(12f), WeatherKind.Clear), "Hedgehogs sleep by day");
            Assert.IsFalse(RareMoments.Fits(MomentKind.Hedgehog, At(0f), WeatherKind.Rain));

            Assert.IsTrue(RareMoments.Fits(MomentKind.FallingStar, At(1f), WeatherKind.Clear));
            Assert.IsFalse(RareMoments.Fits(MomentKind.FallingStar, At(1f), WeatherKind.Cloudy), "Clouds hide the stars");
            Assert.IsFalse(RareMoments.Fits(MomentKind.FallingStar, At(20.5f), WeatherKind.Clear), "Dusk is too light");

            Assert.IsTrue(RareMoments.Fits(MomentKind.Owl, At(23f), WeatherKind.Mist));
            Assert.IsFalse(RareMoments.Fits(MomentKind.Owl, At(23f), WeatherKind.Storm));
            Assert.IsFalse(RareMoments.Fits(MomentKind.Owl, At(12f), WeatherKind.Clear));
        }

        [Test]
        public void ARainbowFollowsRainIntoSun()
        {
            Assert.IsTrue(RareMoments.RainbowAfter(WeatherKind.Rain, WeatherKind.Clear, At(12f)));
            Assert.IsTrue(RareMoments.RainbowAfter(WeatherKind.Storm, WeatherKind.Cloudy, At(16f)));
            Assert.IsFalse(RareMoments.RainbowAfter(WeatherKind.Cloudy, WeatherKind.Clear, At(12f)), "No rain before it");
            Assert.IsFalse(RareMoments.RainbowAfter(WeatherKind.Rain, WeatherKind.Mist, At(12f)), "Mist hides the sun");
            Assert.IsFalse(RareMoments.RainbowAfter(WeatherKind.Rain, WeatherKind.Clear, At(23f)), "Not at night");
        }

        [Test]
        public void RareMeansMinutesApart()
        {
            Assert.GreaterOrEqual(RareMoments.MinimumGap, 120f, "At least two quiet minutes after a moment");
            Assert.Greater(RareMoments.MaximumGap, RareMoments.MinimumGap);
            foreach (MomentKind kind in new[] { MomentKind.Hedgehog, MomentKind.FallingStar, MomentKind.Owl })
            {
                float chance = RareMoments.Chance(kind);
                Assert.Greater(chance, 0f);
                Assert.GreaterOrEqual(RareMoments.CheckSeconds / chance, 100f,
                    kind + " waits minutes on average once its time has come");
            }
            Assert.AreEqual(0f, RareMoments.Chance(MomentKind.Rainbow), "The rainbow only follows rain");
        }

        [Test]
        public void TheRainbowIsRedOutsideAndFadesBeforeTheHorizon()
        {
            const int rings = 12, segments = 56;
            Mesh mesh = RareMoments.BuildRainbow(9.3f, 11.3f, -2.6f, rings, segments);
            try
            {
                Color[] colors = mesh.colors;
                Vector3[] vertices = mesh.vertices;
                int Index(int ring, int segment) => ring * (segments + 1) + segment;
                int top = segments / 2;
                Color outer = colors[Index(rings - 1, top)], inner = colors[Index(1, top)];
                Assert.Greater(outer.r, outer.b + .3f, "Red on the outside");
                Assert.Greater(inner.b, inner.g, "Violet inside");
                Assert.AreEqual(0f, colors[Index(0, top)].a, 1e-4f, "Soft inner edge");
                Assert.AreEqual(0f, colors[Index(rings, top)].a, 1e-4f, "Soft outer edge");
                Assert.Greater(colors[Index(rings / 2, top)].a, .9f, "Full colour at the crown of the arc");
                Assert.Less(colors[Index(rings / 2, 0)].a, .05f, "The feet fade out before the horizon");
                foreach (Vector3 v in vertices) Assert.AreEqual(0f, v.z, 1e-5f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void TheRainbowEasesInHoldsAndFades()
        {
            Assert.AreEqual(0f, RareMoments.RainbowLevel(0f, 30f));
            Assert.AreEqual(1f, RareMoments.RainbowLevel(8f, 30f), 1e-4f);
            Assert.AreEqual(1f, RareMoments.RainbowLevel(30f, 30f));
            Assert.AreEqual(0f, RareMoments.RainbowLevel(48f, 30f), 1e-4f);
            float previous = 0f;
            for (float t = 0f; t <= 8f; t += .5f)
            {
                float level = RareMoments.RainbowLevel(t, 30f);
                Assert.GreaterOrEqual(level, previous);
                previous = level;
            }
        }

        [Test]
        public void AFallingStarIsBriefAndSoft()
        {
            Assert.Less(RareMoments.StarSeconds, 1.5f);
            Assert.AreEqual(0f, RareMoments.StarLevel(0f));
            Assert.AreEqual(0f, RareMoments.StarLevel(1f));
            Assert.Greater(RareMoments.StarLevel(.4f), .95f);
        }

        [Test]
        public void TheHedgehogCrossesTheGrassThePlayerCanSee()
        {
            Vector3 camera = OrbitPickingCamera.OrbitPosition(Vector3.zero, 5.8f, 180f, 13f, 2.65f);
            Vector3 lookAt = Vector3.up * 2.65f;
            Vector3 forward = -camera;
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 middle = forward * RareMoments.HedgehogDepth;
            Assert.IsTrue(OrbitPickingCamera.IsInsidePortraitView(camera, lookAt, middle + Vector3.up * .1f),
                "The middle of its walk, just beyond the trunk, is on screen under the crown");
            Vector3 start = middle + right * RareMoments.HedgehogReach;
            float length = RareMoments.HedgehogReach * 2f;
            for (float d = 0f; d <= length; d += .1f)
            {
                Vector3 p = RareMoments.HedgehogPath(start, -right, forward, d);
                Assert.Greater(new Vector2(p.x, p.z).magnitude, .8f, "Never walks into the trunk");
                Assert.Less(Mathf.Abs(Vector3.Dot(p - middle, forward)), .15f, "Weaves only a little");
            }
            float seconds = length / RareMoments.HedgehogSpeed;
            Assert.That(seconds, Is.InRange(12f, 30f), "Unhurried, but not a long wait");
        }

        [Test]
        public void TheHedgehogIsSmallAndSpiny()
        {
            Mesh mesh = Wildlife.BuildHedgehog();
            try
            {
                Bounds bounds = mesh.bounds;
                Assert.That(bounds.size.z, Is.InRange(.26f, .38f), "About a hand and a half long");
                Assert.Less(bounds.size.y, .2f, "A low dome");
                Assert.Greater(bounds.max.z, .18f, "The snout points forward (+z)");
                Assert.Greater(mesh.triangles.Length / 3, 150, "Spines, not a smooth egg");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void TheOwlCallIsSoftAndHasAPause()
        {
            AudioClip clip = RareMoments.CreateOwlCall();
            try
            {
                Assert.AreEqual(22050, clip.frequency);
                Assert.That(clip.length, Is.InRange(3f, 4f));
                var data = new float[clip.samples];
                clip.GetData(data, 0);
                float peak = 0f;
                foreach (float s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
                Assert.LessOrEqual(peak, .91f);
                Assert.Less(Mathf.Abs(data[0]), .01f, "Starts from silence, no click");
                float Rms(float from, float to)
                {
                    double sum = 0;
                    int a = (int)(from * 22050), b = (int)(to * 22050);
                    for (int i = a; i < b; i++) sum += data[i] * data[i];
                    return (float)Math.Sqrt(sum / (b - a));
                }
                Assert.Greater(Rms(.1f, .5f), .2f, "The first hoot");
                Assert.Less(Rms(.9f, 1.25f), .02f, "A quiet pause before the answer");
                Assert.Greater(Rms(2f, 2.7f), .2f, "The long wavering hoot");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clip);
            }
        }

        [Test]
        public void TheDiaryRemembersTheFirstDayAndHowOften()
        {
            const MomentKind kind = MomentKind.Hedgehog;
            int savedCount = PlayerPrefs.GetInt("FruitTree.Diary." + kind + ".Count", 0);
            string savedFirst = PlayerPrefs.GetString("FruitTree.Diary." + kind + ".First", "");
            try
            {
                MomentDiary.Forget(kind);
                Assert.IsNull(MomentDiary.FirstSeen(kind));
                Assert.AreEqual(0, MomentDiary.Count(kind));
                Assert.IsTrue(MomentDiary.Record(kind, new DateTime(2026, 12, 26, 22, 15, 0)), "First sighting");
                Assert.IsFalse(MomentDiary.Record(kind, new DateTime(2026, 12, 28, 1, 0, 0)));
                Assert.AreEqual(2, MomentDiary.Count(kind));
                Assert.AreEqual(new DateTime(2026, 12, 26), MomentDiary.FirstSeen(kind));
                Assert.AreEqual("First seen 26 Dec 2026  -  twice",
                    MomentDiary.SeenLine(MomentDiary.FirstSeen(kind).Value, MomentDiary.Count(kind)));
                Assert.AreEqual("First seen 3 Jan 2027  -  once", MomentDiary.SeenLine(new DateTime(2027, 1, 3), 1));
                Assert.AreEqual("First seen 3 Jan 2027  -  5 times", MomentDiary.SeenLine(new DateTime(2027, 1, 3), 5));
            }
            finally
            {
                MomentDiary.Forget(kind);
                if (savedCount > 0) PlayerPrefs.SetInt("FruitTree.Diary." + kind + ".Count", savedCount);
                if (savedFirst.Length > 0) PlayerPrefs.SetString("FruitTree.Diary." + kind + ".First", savedFirst);
            }
        }

        [Test]
        public void EveryDiaryPageHasWords()
        {
            var titles = new HashSet<string>();
            foreach (MomentKind kind in MomentDiary.All)
            {
                Assert.IsNotEmpty(MomentDiary.Title(kind));
                Assert.IsNotEmpty(MomentDiary.Story(kind));
                Assert.IsNotEmpty(MomentDiary.Hint(kind));
                Assert.IsTrue(titles.Add(MomentDiary.Title(kind)), "Each page is its own");
            }
            Assert.AreEqual(Enum.GetValues(typeof(MomentKind)).Length, MomentDiary.All.Length);
        }
    }
}
