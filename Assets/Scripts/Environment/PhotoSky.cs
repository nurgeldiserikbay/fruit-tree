using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FruitTree
{
    /// <summary>The real skies the game shows: one per part of the day, plus overcast and mist.</summary>
    public enum SkyKey { Night, FirstLight, Sunrise, Morning, Day, Golden, Dusk, Overcast, Mist }

    /// <summary>
    /// What the sky baker measured in one photographed sky (HDR units of the source file).
    /// </summary>
    [Serializable]
    public sealed class PhotoSkyInfo
    {
        public string key;
        /// <summary>The Poly Haven asset it was baked from (CC0).</summary>
        public string source;
        public int width, height;
        /// <summary>The HDR radiance that a texture value of 1 stands for.</summary>
        public float scale;
        /// <summary>The sun's (or the moon's) irradiance, RGB; zero when no disc shows.</summary>
        public Vector3 sun;
        /// <summary>Where the sun stands in the picture, in degrees (azimuth clockwise from the picture's middle).</summary>
        public float sunAzimuth, sunElevation;
        /// <summary>Light from the sky alone (no sun) on flat ground, RGB.</summary>
        public Vector3 skyUp;
        /// <summary>The air just above the horizon, and the sky overhead, RGB radiance.</summary>
        public Vector3 horizon, zenith;
        /// <summary>The sky's light as Unity spherical harmonics (27 values, RGB by nine terms), sun excluded.</summary>
        public float[] sh;

        public static float Luminance(Vector3 c) => .2126f * c.x + .7152f * c.y + .0722f * c.z;
    }

    [Serializable]
    public sealed class PhotoSkySet
    {
        public PhotoSkyInfo[] skies;
    }

    /// <summary>
    /// The photographed skies (Poly Haven "pure sky" HDRIs, CC0), baked by the
    /// editor's sky baker into small sRGB panoramas plus measurements. Each
    /// panorama holds the upper sky from a little below the horizon to the
    /// zenith; the game turns it so its sun stands where the scene's sun is,
    /// and lights the tree and the grass from the same sky.
    /// </summary>
    public static class PhotoSky
    {
        public const string Folder = "Skies";
        public const string DataName = "PhotoSkies";
        /// <summary>How far below the horizon the panoramas reach, in degrees.</summary>
        public const float LowestElevation = -11.25f;
        /// <summary>The skies that follow the hour (the first seven keys).</summary>
        public const int HourSkies = 7;
        public const int Count = 9;

        private static PhotoSkySet data;
        private static bool loaded;
        private static readonly PhotoSkyInfo[] byKey = new PhotoSkyInfo[Count];
        private static readonly Texture2D[] textures = new Texture2D[Count];
        private static readonly float[] lastUsed = new float[Count];

        /// <summary>Every sky's measurements and picture are in the build.</summary>
        public static bool Available
        {
            get
            {
                Load();
                for (int i = 0; i < Count; i++) if (byKey[i] == null) return false;
                return true;
            }
        }

        public static PhotoSkyInfo Get(SkyKey key)
        {
            Load();
            return byKey[(int)key];
        }

        private static void Load()
        {
            if (loaded) return;
            loaded = true;
            var asset = Resources.Load<TextAsset>(Folder + "/" + DataName);
            if (asset == null) return;
            data = JsonUtility.FromJson<PhotoSkySet>(asset.text);
            Resources.UnloadAsset(asset);
            if (data?.skies == null) return;
            foreach (PhotoSkyInfo info in data.skies)
            {
                if (info == null || info.sh == null || info.sh.Length != 27) continue;
                if (Enum.TryParse(info.key, out SkyKey key)) byKey[(int)key] = info;
            }
        }

        /// <summary>The panorama, loaded on first use and let go after a while unused.</summary>
        public static Texture2D Texture(SkyKey key)
        {
            int i = (int)key;
            lastUsed[i] = Time.realtimeSinceStartup;
            if (textures[i] == null) textures[i] = Resources.Load<Texture2D>(Folder + "/" + key);
            return textures[i];
        }

        /// <summary>Unloads panoramas not shown for a while, keeping the listed ones.</summary>
        public static void ReleaseUnused(float idleSeconds, params SkyKey[] keep)
        {
            float now = Time.realtimeSinceStartup;
            for (int i = 0; i < Count; i++)
            {
                if (textures[i] == null || now - lastUsed[i] < idleSeconds) continue;
                if (Array.IndexOf(keep, (SkyKey)i) >= 0) continue;
                Resources.UnloadAsset(textures[i]);
                textures[i] = null;
            }
        }

        /// <summary>The hour (on the day cycle) each hour sky stands for.</summary>
        public static float HourOf(SkyKey key)
        {
            switch (key)
            {
                case SkyKey.Night: return 0f;
                case SkyKey.FirstLight: return 5.5f;
                case SkyKey.Sunrise: return 6.5f;
                case SkyKey.Morning: return 8.5f;
                case SkyKey.Golden: return 19f;
                case SkyKey.Dusk: return 20.5f;
                default: return 12f;
            }
        }

        /// <summary>The sky's light (sun excluded) scaled into game units.</summary>
        public static SphericalHarmonicsL2 Harmonics(PhotoSkyInfo info, Color gain)
        {
            var sh = new SphericalHarmonicsL2();
            for (int c = 0; c < 3; c++)
            {
                float g = c == 0 ? gain.r : c == 1 ? gain.g : gain.b;
                for (int k = 0; k < 9; k++) sh[c, k] = info.sh[c * 9 + k] * g;
            }
            return sh;
        }

        private static SphericalHarmonicsL2? groundUnit;

        /// <summary>
        /// Light of radiance 1 rising from the whole ground below the horizon,
        /// as spherical harmonics: times the meadow's lit colour it is the
        /// green bounce that lights a crown from underneath.
        /// </summary>
        public static SphericalHarmonicsL2 GroundUnit
        {
            get
            {
                if (groundUnit.HasValue) return groundUnit.Value;
                groundUnit = Hemisphere(false);
                return groundUnit.Value;
            }
        }

        private static float? unitResponse;

        /// <summary>
        /// What Unity's AddDirectionalLight gives, facing up, for a whole sphere of
        /// lights of radiance 1 (each its solid angle over pi): about 2 x 16/17,
        /// not 1. Sky light is divided by it, so a uniform sky of radiance L
        /// lights a white surface with L, as a flat ambient colour L would.
        /// </summary>
        public static float UnitResponse
        {
            get
            {
                if (unitResponse.HasValue) return unitResponse.Value;
                SphericalHarmonicsL2 sphere = Add(RawHemisphere(true), RawHemisphere(false), Color.white);
                var result = new Color[1];
                sphere.Evaluate(new[] { Vector3.up }, result);
                unitResponse = result[0].g;
                return unitResponse.Value;
            }
        }

        /// <summary>Uniform radiance 1 over the lower (or upper) half of the sphere.</summary>
        public static SphericalHarmonicsL2 Hemisphere(bool upper) => RawHemisphere(upper) * (1f / UnitResponse);

        private static SphericalHarmonicsL2 RawHemisphere(bool upper)
        {
            var sh = new SphericalHarmonicsL2();
            const int rows = 16, columns = 32;
            for (int r = 0; r < rows; r++)
            {
                float elevation = (r + .5f) / rows * 90f * Mathf.Deg2Rad;
                float solid = (2f * Mathf.PI / columns) * (.5f * Mathf.PI / rows) * Mathf.Cos(elevation);
                float y = Mathf.Sin(elevation) * (upper ? 1f : -1f);
                for (int c = 0; c < columns; c++)
                {
                    float azimuth = (c + .5f) / columns * 2f * Mathf.PI;
                    float flat = Mathf.Cos(elevation);
                    var direction = new Vector3(flat * Mathf.Sin(azimuth), y, flat * Mathf.Cos(azimuth));
                    sh.AddDirectionalLight(direction, Color.white, solid / Mathf.PI);
                }
            }
            return sh;
        }

        public static SphericalHarmonicsL2 Add(SphericalHarmonicsL2 a, SphericalHarmonicsL2 b, Color weight)
        {
            for (int c = 0; c < 3; c++)
            {
                float w = c == 0 ? weight.r : c == 1 ? weight.g : weight.b;
                for (int k = 0; k < 9; k++) a[c, k] += b[c, k] * w;
            }
            return a;
        }
    }
}
