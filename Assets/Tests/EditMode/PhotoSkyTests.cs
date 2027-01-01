using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace FruitTree.Tests
{
    public sealed class PhotoSkyTests
    {
        [Test]
        public void EverySkyIsBakedWithItsPictureAndMeasurements()
        {
            Assert.IsTrue(PhotoSky.Available, "all nine skies are in Resources/Skies");
            for (int i = 0; i < PhotoSky.Count; i++)
            {
                var key = (SkyKey)i;
                PhotoSkyInfo info = PhotoSky.Get(key);
                Assert.IsNotNull(info, key.ToString());
                StringAssert.EndsWith("puresky", info.source, key + " comes from a Poly Haven pure sky");
                Assert.AreEqual(27, info.sh.Length, key.ToString());
                Assert.Greater(info.scale, 0f, key.ToString());
                Assert.Greater(PhotoSkyInfo.Luminance(info.skyUp), 0f, key + " gives light");
                Assert.Greater(PhotoSkyInfo.Luminance(info.horizon), 0f, key.ToString());
                Texture2D picture = PhotoSky.Texture(key);
                Assert.IsNotNull(picture, key + " panorama");
                Assert.AreEqual(info.width, picture.width, key.ToString());
                float span = 90f - PhotoSky.LowestElevation;
                Assert.AreEqual(Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(picture.width * span / 360f)), picture.height,
                    key + " holds the upper sky only");
                // Unity leaves a mipmapped picture uncompressed unless both sides are powers of two.
                Assert.IsTrue(Mathf.IsPowerOfTwo(picture.width) && Mathf.IsPowerOfTwo(picture.height), key + " power-of-two sides");
                Assert.IsTrue(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(picture.format),
                    key + " is GPU-compressed, not " + picture.format);
                Assert.AreEqual(TextureWrapMode.Repeat, picture.wrapModeU, key + " wraps all the way round");
                Assert.AreEqual(TextureWrapMode.Clamp, picture.wrapModeV, key.ToString());
            }
        }

        [Test]
        public void TheSunAndTheMoonShowWhereTheLightComesFrom()
        {
            // Skies with a clear disc: the light's height matches the photograph's sun.
            foreach (SkyKey key in new[] { SkyKey.Night, SkyKey.Morning, SkyKey.Day })
            {
                PhotoSkyInfo info = PhotoSky.Get(key);
                Assert.Greater(PhotoSkyInfo.Luminance(info.sun), 0f, key + " shows its disc");
                float pitch = DayCycle.SunAt(PhotoSky.HourOf(key)).x;
                Assert.AreEqual(info.sunElevation, pitch, 3f, key + ": the light stands at the photographed sun");
            }
            // Overcast and mist hide the sun.
            Assert.AreEqual(0f, PhotoSkyInfo.Luminance(PhotoSky.Get(SkyKey.Overcast).sun));
            Assert.AreEqual(0f, PhotoSkyInfo.Luminance(PhotoSky.Get(SkyKey.Mist).sun));
        }

        [Test]
        public void HourSkiesBlendSmoothlyThroughTheDay()
        {
            var weights = new float[PhotoSky.HourSkies];
            for (float hour = 0f; hour < 24f; hour += .25f)
            {
                DayCycle.SkyWeightsAt(hour, weights);
                float sum = 0f;
                int shown = 0;
                foreach (float w in weights)
                {
                    Assert.GreaterOrEqual(w, 0f);
                    sum += w;
                    if (w > 0f) shown++;
                }
                Assert.AreEqual(1f, sum, 1e-4f, "at " + hour);
                Assert.LessOrEqual(shown, 2, "at most two hour skies blend at " + hour);
            }
            DayCycle.SkyWeightsAt(12f, weights);
            Assert.AreEqual(1f, weights[(int)SkyKey.Day], 1e-4f);
            DayCycle.SkyWeightsAt(19f, weights);
            Assert.AreEqual(1f, weights[(int)SkyKey.Golden], 1e-4f);
            DayCycle.SkyWeightsAt(2f, weights);
            Assert.AreEqual(1f, weights[(int)SkyKey.Night], 1e-4f);
            DayCycle.SkyWeightsAt(18.25f, weights);
            Assert.Greater(weights[(int)SkyKey.Day], 0f, "late afternoon dissolves from day");
            Assert.Greater(weights[(int)SkyKey.Golden], 0f, "into the golden hour");
        }

        [Test]
        public void AUniformSkyLightsLikeAFlatAmbientColour()
        {
            SphericalHarmonicsL2 sphere = PhotoSky.Add(PhotoSky.Hemisphere(true), PhotoSky.Hemisphere(false), Color.white);
            var result = new Color[3];
            sphere.Evaluate(new[] { Vector3.up, Vector3.right, Vector3.down }, result);
            foreach (Color c in result) Assert.AreEqual(1f, c.g, .02f);
            // The ground's bounce lights from below only.
            var ground = new Color[2];
            PhotoSky.GroundUnit.Evaluate(new[] { Vector3.up, Vector3.down }, ground);
            Assert.Less(ground[0].g, .1f, "nothing from the ground reaches a surface facing up");
            Assert.Greater(ground[1].g, .9f, "a surface facing down sees the whole ground");
        }

        [Test]
        public void TheBakedSkyLightIsBrightestFromAbove()
        {
            var result = new Color[2];
            foreach (SkyKey key in new[] { SkyKey.Day, SkyKey.Overcast })
            {
                SphericalHarmonicsL2 sh = PhotoSky.Harmonics(PhotoSky.Get(key), Color.white);
                sh.Evaluate(new[] { Vector3.up, Vector3.down }, result);
                Assert.Greater(result[0].g, result[1].g * 4f, key + ": the sky lights from above");
                // Facing up, the harmonics give the sky's light on flat ground over pi.
                float expected = PhotoSky.Get(key).skyUp.y / Mathf.PI;
                Assert.AreEqual(expected, result[0].g, expected * .12f, key.ToString());
            }
        }

        [Test]
        public void TheTwoStrongestHourSkiesAreBlended()
        {
            var weights = new float[PhotoSky.HourSkies];
            weights[(int)SkyKey.Day] = .7f;
            weights[(int)SkyKey.Golden] = .3f;
            EnvironmentController.StrongestTwo(weights, out int first, out int second, out float blend);
            Assert.AreEqual((int)SkyKey.Day, first);
            Assert.AreEqual((int)SkyKey.Golden, second);
            Assert.AreEqual(.3f, blend, 1e-4f);
            System.Array.Clear(weights, 0, weights.Length);
            EnvironmentController.StrongestTwo(weights, out first, out second, out blend);
            Assert.AreEqual((int)SkyKey.Day, first, "no weights fall back to the day sky");
            Assert.AreEqual(0f, blend);
        }

        [Test]
        public void OnlyRealMistTurnsTheSkyToTheMistyPhotograph()
        {
            Assert.AreEqual(1f, EnvironmentController.PhotoMist(WeatherLook.For(WeatherKind.Mist).Veil), 1e-3f);
            Assert.AreEqual(0f, EnvironmentController.PhotoMist(WeatherLook.For(WeatherKind.Rain).Veil), 1e-3f);
            Assert.AreEqual(0f, EnvironmentController.PhotoMist(WeatherLook.For(WeatherKind.Clear).Veil), 1e-3f);
            Assert.AreEqual(0f, EnvironmentController.PhotoOvercast(WeatherLook.For(WeatherKind.Clear).SunScale), 1e-3f);
            Assert.AreEqual(1f, EnvironmentController.PhotoOvercast(WeatherLook.For(WeatherKind.Rain).SunScale), 1e-3f);
        }

        [Test]
        public void SoftSkyCanShowThePhotographedSky()
        {
            var material = new Material(Shader.Find("FruitTree/SoftSky"));
            try
            {
                Assert.AreEqual(0f, material.GetFloat("_PhotoOn"), "a bare material keeps the painted sky");
                foreach (string name in new[] { "_PhotoA", "_PhotoB", "_PhotoO", "_PhotoM", "_PhotoMix", "_PhotoTurn",
                             "_PhotoTintA", "_PhotoTintB", "_PhotoTintO", "_PhotoTintM", "_PhotoHorizon", "_PhotoSun" })
                    Assert.IsTrue(material.HasProperty(name), name);
                Assert.AreEqual(PhotoSky.LowestElevation, material.GetVector("_PhotoMix").w, 1e-4f);
            }
            finally { Object.DestroyImmediate(material); }
        }
    }
}
