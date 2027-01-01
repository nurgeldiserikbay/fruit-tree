using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FruitTree.Editor
{
    /// <summary>
    /// Bakes photographed skies (Poly Haven "pure sky" HDRIs, CC0) into what
    /// the game's sky needs: an sRGB panorama of the upper sky per sky, and
    /// its measurements (where the sun stands and how bright it is, the sky's
    /// light as spherical harmonics, the colour of the air at the horizon).
    ///
    /// The HDR sources are large and stay out of the repository: put the
    /// files named below (any resolution, e.g. 4k) in SkySources/ at the
    /// project root, or point FRUITTREE_SKY_SOURCES at their folder, and run
    /// Fruit Tree/Sky/Bake Photo Skies. They download from
    /// https://dl.polyhaven.org/file/ph-assets/HDRIs/hdr/4k/&lt;name&gt;_4k.hdr
    /// </summary>
    public static class SkyBaker
    {
        public const string OutputFolder = "Assets/Resources/" + PhotoSky.Folder;
        public const int MaxWidth = 4096;
        public const int JpegQuality = 95;

        /// <summary>Which Poly Haven sky each of the game's skies comes from.</summary>
        public static readonly string[] Sources =
        {
            "qwantani_moon_noon_puresky",          // Night: the moon high in a clear sky
            "qwantani_dusk_2_puresky",             // FirstLight: pink twilight before the sun
            "citrus_orchard_puresky",              // Sunrise: low sun through scattered cloud
            "kloofendal_38d_partly_cloudy_puresky",// Morning
            "kloofendal_48d_partly_cloudy_puresky",// Day: fair-weather cumulus
            "kloppenheim_06_puresky",              // Golden: low sun under gilded cloud
            "belfast_sunset_puresky",              // Dusk
            "overcast_soil_puresky",               // Overcast: rain and storm
            "kloofendal_misty_morning_puresky",    // Mist
        };

        public static string SourceFolder
        {
            get
            {
                string custom = System.Environment.GetEnvironmentVariable("FRUITTREE_SKY_SOURCES");
                if (!string.IsNullOrEmpty(custom)) return custom;
                return Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "SkySources");
            }
        }

        [MenuItem("Fruit Tree/Sky/Bake Photo Skies")]
        public static void Bake()
        {
            string folder = SourceFolder;
            Directory.CreateDirectory(OutputFolder);
            var infos = new List<PhotoSkyInfo>();
            for (int i = 0; i < PhotoSky.Count; i++)
            {
                var key = (SkyKey)i;
                string path = FindSource(folder, Sources[i]);
                if (path == null) throw new FileNotFoundException($"{Sources[i]} (.hdr) not found in {folder}");
                Hdr hdr = ReadHdr(path);
                PhotoSkyInfo info = Analyze(hdr, key, Sources[i], out float[] skyOnly);
                byte[] jpg = EncodePanorama(hdr, skyOnly, info, out int width, out int height);
                info.width = width;
                info.height = height;
                string file = Path.Combine(OutputFolder, key + ".jpg");
                File.WriteAllBytes(file, jpg);
                infos.Add(info);
                Debug.Log($"SKYBAKE {key}: {Sources[i]} {hdr.Width}x{hdr.Height} -> {width}x{height}, " +
                    $"{jpg.Length / 1024} KB, sun el {info.sunElevation:0.0} az {info.sunAzimuth:0.0}, " +
                    $"sun {PhotoSkyInfo.Luminance(info.sun):0.###} sky {PhotoSkyInfo.Luminance(info.skyUp):0.###} " +
                    $"ratio {PhotoSkyInfo.Luminance(info.skyUp) / Mathf.Max(1e-6f, PhotoSkyInfo.Luminance(info.sun)):0.###}, " +
                    $"scale {info.scale:0.###}, horizon {Fmt(info.horizon)}, zenith {Fmt(info.zenith)}");
            }
            string json = JsonUtility.ToJson(new PhotoSkySet { skies = infos.ToArray() }, true);
            File.WriteAllText(Path.Combine(OutputFolder, PhotoSky.DataName + ".json"), json);
            AssetDatabase.Refresh();
            for (int i = 0; i < PhotoSky.Count; i++) ConfigureImporter(Path.Combine(OutputFolder, (SkyKey)i + ".jpg"));
            AssetDatabase.SaveAssets();
            Debug.Log("SKYBAKE done: " + infos.Count + " skies, uniform-sky check " + UniformCheck().ToString("0.000"));
        }

        /// <summary>Measures every .hdr in the source folder (for choosing skies).</summary>
        public static void Report()
        {
            foreach (string path in Directory.GetFiles(SourceFolder, "*.hdr"))
            {
                Hdr hdr = ReadHdr(path);
                PhotoSkyInfo info = Analyze(hdr, SkyKey.Day, Path.GetFileNameWithoutExtension(path), out _);
                Debug.Log($"SKYREPORT {info.source}: sun el {info.sunElevation:0.0} az {info.sunAzimuth:0.0} " +
                    $"sun {PhotoSkyInfo.Luminance(info.sun):0.###} sky {PhotoSkyInfo.Luminance(info.skyUp):0.###} " +
                    $"ratio {PhotoSkyInfo.Luminance(info.skyUp) / Mathf.Max(1e-6f, PhotoSkyInfo.Luminance(info.sun)):0.###} " +
                    $"sunRGB {Fmt(Norm(info.sun))} horizon {Fmt(info.horizon)} zenith {Fmt(info.zenith)}");
            }
        }

        /// <summary>A uniform sky of radiance 1 must light a surface with 1 (checks the SH convention).</summary>
        public static float UniformCheck()
        {
            SphericalHarmonicsL2 sh = PhotoSky.Hemisphere(true);
            sh = PhotoSky.Add(sh, PhotoSky.Hemisphere(false), Color.white);
            var result = new Color[1];
            sh.Evaluate(new[] { Vector3.up }, result);
            return result[0].g;
        }

        private static string FindSource(string folder, string name)
        {
            if (!Directory.Exists(folder)) return null;
            foreach (string path in Directory.GetFiles(folder, name + "*.hdr")) return path;
            return null;
        }

        private static string Fmt(Vector3 c) => $"({c.x:0.###},{c.y:0.###},{c.z:0.###})";

        private static Vector3 Norm(Vector3 c)
        {
            float l = PhotoSkyInfo.Luminance(c);
            return l > 0f ? c / l : Vector3.zero;
        }

        // ---------------------------------------------------------------- HDR file

        public sealed class Hdr
        {
            public int Width, Height;
            /// <summary>RGB radiance, top row (the zenith) first.</summary>
            public float[] Rgb;
        }

        /// <summary>Reads a Radiance .hdr (RGBE, flat or new run-length scanlines).</summary>
        public static Hdr ReadHdr(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            int pos = 0;
            string ReadLine()
            {
                int start = pos;
                while (pos < data.Length && data[pos] != (byte)'\n') pos++;
                string line = Encoding.ASCII.GetString(data, start, pos - start);
                pos++;
                return line;
            }

            if (!ReadLine().StartsWith("#?")) throw new InvalidDataException(path + " is not a Radiance HDR file");
            while (true)
            {
                if (pos >= data.Length) throw new InvalidDataException(path + ": no header end");
                string line = ReadLine();
                if (line.Length == 0) break;
                if (line.StartsWith("FORMAT=") && !line.Contains("32-bit_rle_rgbe"))
                    throw new InvalidDataException(path + ": unsupported " + line);
            }
            string[] size = ReadLine().Split(' ');
            if (size.Length != 4 || size[0] != "-Y" || size[2] != "+X")
                throw new InvalidDataException(path + ": unsupported orientation");
            int height = int.Parse(size[1]), width = int.Parse(size[3]);
            if (width < 8 || height < 4 || width > 32768 || height > 32768)
                throw new InvalidDataException(path + ": bad size");

            var exponent = new float[256];
            for (int e = 1; e < 256; e++) exponent[e] = (float)Math.Pow(2.0, e - 136);
            var rgb = new float[width * height * 3];
            var scan = new byte[width * 4];
            for (int y = 0; y < height; y++)
            {
                if (pos + 4 > data.Length) throw new InvalidDataException(path + ": truncated");
                if (data[pos] == 2 && data[pos + 1] == 2 && (data[pos + 2] & 0x80) == 0)
                {
                    if (((data[pos + 2] << 8) | data[pos + 3]) != width)
                        throw new InvalidDataException(path + ": scanline width mismatch");
                    pos += 4;
                    for (int c = 0; c < 4; c++)
                    {
                        int x = 0;
                        while (x < width)
                        {
                            int count = data[pos++];
                            if (count > 128)
                            {
                                count -= 128;
                                if (x + count > width) throw new InvalidDataException(path + ": bad run");
                                byte value = data[pos++];
                                for (int k = 0; k < count; k++) scan[(x++) * 4 + c] = value;
                            }
                            else
                            {
                                if (count == 0 || x + count > width) throw new InvalidDataException(path + ": bad run");
                                for (int k = 0; k < count; k++) scan[(x++) * 4 + c] = data[pos++];
                            }
                        }
                    }
                }
                else
                {
                    if (pos + width * 4 > data.Length) throw new InvalidDataException(path + ": truncated");
                    Buffer.BlockCopy(data, pos, scan, 0, width * 4);
                    pos += width * 4;
                }
                int row = y * width * 3;
                for (int x = 0; x < width; x++)
                {
                    float f = exponent[scan[x * 4 + 3]];
                    int o = row + x * 3;
                    rgb[o] = scan[x * 4] * f;
                    rgb[o + 1] = scan[x * 4 + 1] * f;
                    rgb[o + 2] = scan[x * 4 + 2] * f;
                }
            }
            return new Hdr { Width = width, Height = height, Rgb = rgb };
        }

        // ---------------------------------------------------------------- measuring

        /// <summary>The direction of a pixel: azimuth clockwise from the picture's middle, elevation up.</summary>
        public static Vector3 Direction(int x, int y, int width, int height)
        {
            float azimuth = ((x + .5f) / width - .5f) * 2f * Mathf.PI;
            float elevation = (.5f - (y + .5f) / height) * Mathf.PI;
            float flat = Mathf.Cos(elevation);
            return new Vector3(flat * Mathf.Sin(azimuth), Mathf.Sin(elevation), flat * Mathf.Cos(azimuth));
        }

        private static float Lum(float[] rgb, int o) => .2126f * rgb[o] + .7152f * rgb[o + 1] + .0722f * rgb[o + 2];

        /// <summary>
        /// Finds the sun (or the moon) and measures the sky. skyOnly is the
        /// picture with the sun's disc taken out, the light the sky alone gives.
        /// </summary>
        public static PhotoSkyInfo Analyze(Hdr hdr, SkyKey key, string source, out float[] skyOnly)
        {
            int w = hdr.Width, h = hdr.Height;
            float[] rgb = hdr.Rgb;
            float pixelAngle = Mathf.PI / h;

            // The brightest 3x3 patch above the horizon is the sun.
            int bestX = 0, bestY = 0;
            float best = -1f;
            int lowestRow = Mathf.Min(h - 2, Mathf.CeilToInt(h * .5f + h / 180f));
            for (int y = 1; y < lowestRow; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            sum += Lum(rgb, ((y + dy) * w + (x + dx + w) % w) * 3);
                    if (sum > best) { best = sum; bestX = x; bestY = y; }
                }
            }
            Vector3 peak = Direction(bestX, bestY, w, h);

            // Sky around the sun (a ring 4-8 degrees out) and the disc's excess over it (within 3 degrees).
            int reach = Mathf.CeilToInt(8.5f * Mathf.Deg2Rad / pixelAngle) + 2;
            float cosDisc = Mathf.Cos(3f * Mathf.Deg2Rad);
            float cosRingIn = Mathf.Cos(4f * Mathf.Deg2Rad), cosRingOut = Mathf.Cos(8f * Mathf.Deg2Rad);
            Vector3 ring = Vector3.zero;
            float ringWeight = 0f;
            ForNear(bestX, bestY, reach, w, h, peak, (o, cos, solid) =>
            {
                if (cos > cosRingIn || cos < cosRingOut) return;
                ring += new Vector3(rgb[o], rgb[o + 1], rgb[o + 2]) * solid;
                ringWeight += solid;
            });
            ring = ringWeight > 0f ? ring / ringWeight : Vector3.zero;

            Vector3 sun = Vector3.zero, centre = Vector3.zero;
            ForNear(bestX, bestY, reach, w, h, peak, (o, cos, solid) =>
            {
                if (cos < cosDisc) return;
                var excess = new Vector3(Mathf.Max(0f, rgb[o] - ring.x), Mathf.Max(0f, rgb[o + 1] - ring.y),
                    Mathf.Max(0f, rgb[o + 2] - ring.z)) * solid;
                sun += excess;
            });
            // Centroid of the disc's excess for a sub-pixel sun direction.
            float centreWeight = 0f;
            ForNearDir(bestX, bestY, reach, w, h, peak, (o, dir, cos, solid) =>
            {
                if (cos < cosDisc) return;
                float excess = Mathf.Max(0f, Lum(rgb, o) - PhotoSkyInfo.Luminance(ring)) * solid;
                centre += dir * excess;
                centreWeight += excess;
            });
            Vector3 sunDir = centreWeight > 0f ? centre.normalized : peak;

            // The sky without the disc: inside 3 degrees the picture is held near the ring's level.
            skyOnly = (float[])rgb.Clone();
            float[] sky = skyOnly;
            Vector3 ringCap = ring * 1.3f;
            float cosSoft = Mathf.Cos(2f * Mathf.Deg2Rad);
            ForNear(bestX, bestY, reach, w, h, peak, (o, cos, solid) =>
            {
                if (cos < cosDisc) return;
                float t = Mathf.InverseLerp(cosDisc, cosSoft, cos);
                sky[o] = Mathf.Lerp(sky[o], Mathf.Min(sky[o], ringCap.x), t);
                sky[o + 1] = Mathf.Lerp(sky[o + 1], Mathf.Min(sky[o + 1], ringCap.y), t);
                sky[o + 2] = Mathf.Lerp(sky[o + 2], Mathf.Min(sky[o + 2], ringCap.z), t);
            });

            // Light on flat ground from the sky, the horizon's air, the zenith, and the spherical harmonics.
            Vector3 skyUp = Vector3.zero, horizon = Vector3.zero, zenith = Vector3.zero;
            float horizonWeight = 0f, zenithWeight = 0f;
            var histogram = new double[4096];
            double histogramTotal = 0.0;
            for (int y = 0; y < h / 2; y++)
            {
                float elevation = (.5f - (y + .5f) / h) * 180f;
                float solid = (2f * Mathf.PI / w) * pixelAngle * Mathf.Cos(elevation * Mathf.Deg2Rad);
                float up = Mathf.Sin(elevation * Mathf.Deg2Rad);
                bool nearHorizon = elevation > .5f && elevation < 4f;
                bool overhead = elevation > 70f;
                for (int x = 0; x < w; x++)
                {
                    int o = (y * w + x) * 3;
                    var c = new Vector3(sky[o], sky[o + 1], sky[o + 2]);
                    skyUp += c * (solid * up);
                    if (nearHorizon) { horizon += c * solid; horizonWeight += solid; }
                    if (overhead) { zenith += c * solid; zenithWeight += solid; }
                    float l = Mathf.Max(sky[o], Mathf.Max(sky[o + 1], sky[o + 2]));
                    if (l > 0f)
                    {
                        int bin = Mathf.Clamp((int)((Mathf.Log(l, 2f) + 24f) * 64f), 0, histogram.Length - 1);
                        histogram[bin] += solid;
                        histogramTotal += solid;
                    }
                }
            }
            horizon = horizonWeight > 0f ? horizon / horizonWeight : Vector3.zero;
            zenith = zenithWeight > 0f ? zenith / zenithWeight : Vector3.zero;

            // The texture's white point: all but the brightest 0.4% of the sky (by area) fits below it.
            double target = histogramTotal * .996, running = 0.0;
            float scale = 1f;
            for (int bin = 0; bin < histogram.Length; bin++)
            {
                running += histogram[bin];
                if (running >= target) { scale = Mathf.Pow(2f, (bin + 1) / 64f - 24f); break; }
            }

            // No real disc (overcast, thick mist): the brightest patch is only a brighter cloud.
            float sunLum = PhotoSkyInfo.Luminance(sun), skyLum = PhotoSkyInfo.Luminance(skyUp);
            if (sunLum < skyLum * .05f) sun = Vector3.zero;

            float sunElevation = Mathf.Asin(Mathf.Clamp(sunDir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float sunAzimuth = Mathf.Atan2(sunDir.x, sunDir.z) * Mathf.Rad2Deg;

            return new PhotoSkyInfo
            {
                key = key.ToString(),
                source = source,
                scale = scale,
                sun = sun,
                sunAzimuth = sunAzimuth,
                sunElevation = sunElevation,
                skyUp = skyUp,
                horizon = horizon,
                zenith = zenith,
                sh = Harmonics(sky, w, h),
            };
        }

        private static void ForNear(int cx, int cy, int reach, int w, int h, Vector3 centre,
            Action<int, float, float> visit)
        {
            ForNearDir(cx, cy, reach, w, h, centre, (o, dir, cos, solid) => visit(o, cos, solid));
        }

        private static void ForNearDir(int cx, int cy, int reach, int w, int h, Vector3 centre,
            Action<int, Vector3, float, float> visit)
        {
            float pixelAngle = Mathf.PI / h;
            for (int y = Mathf.Max(0, cy - reach); y <= Mathf.Min(h - 1, cy + reach); y++)
            {
                float elevation = (.5f - (y + .5f) / h) * Mathf.PI;
                float solid = (2f * Mathf.PI / w) * pixelAngle * Mathf.Cos(elevation);
                // Near the zenith a degree spans many columns.
                int columns = Mathf.Min(w / 2, Mathf.CeilToInt(reach / Mathf.Max(.02f, Mathf.Cos(elevation))));
                for (int dx = -columns; dx <= columns; dx++)
                {
                    int x = ((cx + dx) % w + w) % w;
                    Vector3 dir = Direction(x, y, w, h);
                    visit((y * w + x) * 3, dir, Vector3.Dot(dir, centre), solid);
                }
            }
        }

        /// <summary>The upper sky's light as Unity spherical harmonics (the ground adds its own at run time).</summary>
        private static float[] Harmonics(float[] sky, int w, int h)
        {
            const int cellsX = 128, cellsY = 32;
            var sh = new SphericalHarmonicsL2();
            for (int cy = 0; cy < cellsY; cy++)
            {
                int y0 = cy * (h / 2) / cellsY, y1 = (cy + 1) * (h / 2) / cellsY;
                for (int cx = 0; cx < cellsX; cx++)
                {
                    int x0 = cx * w / cellsX, x1 = (cx + 1) * w / cellsX;
                    Vector3 light = Vector3.zero, dir = Vector3.zero;
                    float solidSum = 0f;
                    for (int y = y0; y < y1; y++)
                    {
                        float elevation = (.5f - (y + .5f) / h) * Mathf.PI;
                        float solid = (2f * Mathf.PI / w) * (Mathf.PI / h) * Mathf.Cos(elevation);
                        for (int x = x0; x < x1; x++)
                        {
                            int o = (y * w + x) * 3;
                            light += new Vector3(sky[o], sky[o + 1], sky[o + 2]) * solid;
                            dir += Direction(x, y, w, h) * solid;
                            solidSum += solid;
                        }
                    }
                    if (solidSum <= 0f) continue;
                    // Each patch of sky is a faint directional light: radiance times solid angle over pi.
                    sh.AddDirectionalLight(dir.normalized, new Color(light.x, light.y, light.z) / Mathf.PI, 1f);
                }
            }
            // In the convention where a uniform sky of radiance L lights a white surface with L.
            sh *= 1f / PhotoSky.UnitResponse;
            var values = new float[27];
            for (int c = 0; c < 3; c++)
                for (int k = 0; k < 9; k++) values[c * 9 + k] = sh[c, k];
            return values;
        }

        // ---------------------------------------------------------------- panorama

        /// <summary>
        /// The upper sky from 11.25 degrees below the horizon to the zenith, in
        /// sRGB with the white point at info.scale. Below the horizon each
        /// column keeps the colour of the air just above it (the pure-sky
        /// sources mirror the sky there). Both sides are powers of two: Unity
        /// leaves a mipmapped picture of any other size uncompressed (24 MB
        /// instead of 6 for 4096x1152), so the rows are a little taller than wide.
        /// </summary>
        public static byte[] EncodePanorama(Hdr hdr, float[] sky, PhotoSkyInfo info, out int width, out int height)
        {
            int w = hdr.Width, h = hdr.Height;
            width = Mathf.ClosestPowerOfTwo(Mathf.Min(MaxWidth, w));
            float span = 90f - PhotoSky.LowestElevation;
            height = PanoramaHeight(width);
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false, false);
            var pixels = new Color32[width * height];
            float inverse = 1f / info.scale;
            float step = (float)w / width;
            for (int y = 0; y < height; y++)
            {
                float elevation = PhotoSky.LowestElevation + (y + .5f) / height * span;
                float sourceY = (.5f - Mathf.Max(elevation, .6f) / 180f) * h - .5f;
                for (int x = 0; x < width; x++)
                {
                    Vector3 c = Box(sky, w, h, (x + .5f) * step - .5f, sourceY, step);
                    pixels[y * width + x] = new Color32(Encode(c.x * inverse), Encode(c.y * inverse),
                        Encode(c.z * inverse), 255);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false);
            byte[] jpg = texture.EncodeToJPG(JpegQuality);
            UnityEngine.Object.DestroyImmediate(texture);
            return jpg;
        }

        /// <summary>Rows of a panorama this wide: square pixels rounded to a power of two (4096 wide: 1024).</summary>
        public static int PanoramaHeight(int width) =>
            Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(width * (90f - PhotoSky.LowestElevation) / 360f));

        private static byte Encode(float linear) =>
            (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(Mathf.Clamp01(linear)) * 255f), 0, 255);

        /// <summary>Bilinear sample, averaged over `step` columns when shrinking.</summary>
        private static Vector3 Box(float[] sky, int w, int h, float fx, float fy, float step)
        {
            int taps = Mathf.Max(1, Mathf.RoundToInt(step));
            Vector3 sum = Vector3.zero;
            for (int t = 0; t < taps; t++)
            {
                float sx = fx + (t + .5f - taps * .5f);
                sum += Bilinear(sky, w, h, sx, fy);
            }
            return sum / taps;
        }

        private static Vector3 Bilinear(float[] sky, int w, int h, float fx, float fy)
        {
            fy = Mathf.Clamp(fy, 0f, h - 1.001f);
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            int xa = ((x0 % w) + w) % w, xb = (xa + 1) % w;
            int ya = y0, yb = Mathf.Min(h - 1, y0 + 1);
            Vector3 Get(int x, int y) { int o = (y * w + x) * 3; return new Vector3(sky[o], sky[o + 1], sky[o + 2]); }
            return Vector3.Lerp(Vector3.Lerp(Get(xa, ya), Get(xb, ya), tx), Vector3.Lerp(Get(xa, yb), Get(xb, yb), tx), ty);
        }

        private static void ConfigureImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 1;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.maxTextureSize = MaxWidth;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Standalone", overridden = true, maxTextureSize = MaxWidth, format = TextureImporterFormat.BC7,
            });
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = MaxWidth, format = TextureImporterFormat.ASTC_6x6,
            });
            importer.SaveAndReimport();
        }
    }
}
