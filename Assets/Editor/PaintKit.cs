using System;
using System.Collections.Generic;

namespace FruitTree.Editor
{
    /// <summary>
    /// Drawing tools shared by the editor's procedural painters (meadow flowers,
    /// sparrow plumage): a straight-alpha canvas with 3x3-sampled shapes, colour
    /// sums and smooth value noise. Plain C# with no Unity types, so a painter
    /// can also be run and looked at outside the editor.
    /// </summary>
    internal static class PaintKit
    {
        public const float Tau = (float)(Math.PI * 2.0);

        public struct Rgb
        {
            public float R, G, B;
            public Rgb(float r, float g, float b) { R = r; G = g; B = b; }
            public static Rgb operator *(Rgb c, float k) => new Rgb(c.R * k, c.G * k, c.B * k);
            public static Rgb operator +(Rgb a, Rgb b) => new Rgb(a.R + b.R, a.G + b.G, a.B + b.B);
            public static Rgb Lerp(Rgb a, Rgb b, float t)
            {
                t = Clamp01(t);
                return new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
            }
        }

        /// <summary>
        /// A canvas, rows bottom first. Shapes are drawn in local units: either a
        /// square <see cref="View"/> (-1..1 round a centre) or a <see cref="Region"/>
        /// (0..1 across a rectangle, e.g. an unrolled body). Drawing never leaves
        /// the current view or region.
        /// </summary>
        public sealed class Canvas
        {
            public readonly float[] R, G, B, A;
            public readonly int Width, Height;
            private float ox, oy, sx, sy;
            private int clipX0, clipY0, clipX1, clipY1;

            public Canvas(int width, int height)
            {
                Width = width; Height = height;
                R = new float[width * height]; G = new float[width * height];
                B = new float[width * height]; A = new float[width * height];
                View(width * .5f, height * .5f, Math.Min(width, height) * .5f);
            }

            /// <summary>Draw in -1..1 round a centre: centre and half size in pixels.</summary>
            public void View(float centreX, float centreY, float halfSize)
            {
                ox = centreX; oy = centreY; sx = sy = halfSize;
                clipX0 = (int)Math.Floor(centreX - halfSize); clipY0 = (int)Math.Floor(centreY - halfSize);
                clipX1 = (int)Math.Ceiling(centreX + halfSize) - 1; clipY1 = (int)Math.Ceiling(centreY + halfSize) - 1;
            }

            /// <summary>Draw in 0..1 across a rectangle of pixels.</summary>
            public void Region(int x, int y, int width, int height)
            {
                ox = x; oy = y; sx = width; sy = height;
                clipX0 = x; clipY0 = y; clipX1 = x + width - 1; clipY1 = y + height - 1;
            }

            private void Pixels(float minX, float minY, float maxX, float maxY, out int x0, out int y0, out int x1, out int y1)
            {
                x0 = Math.Max(clipX0, (int)Math.Floor(ox + minX * sx) - 1);
                y0 = Math.Max(clipY0, (int)Math.Floor(oy + minY * sy) - 1);
                x1 = Math.Min(clipX1, (int)Math.Ceiling(ox + maxX * sx) + 1);
                y1 = Math.Min(clipY1, (int)Math.Ceiling(oy + maxY * sy) + 1);
                x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(Width - 1, x1); y1 = Math.Min(Height - 1, y1);
            }

            /// <summary>Covers a shape, 3x3 samples a pixel for clean edges, coloured at the pixel's centre.</summary>
            public void Fill(float minX, float minY, float maxX, float maxY, Func<float, float, bool> inside, Func<float, float, Rgb> colour)
            {
                Pixels(minX, minY, maxX, maxY, out int x0, out int y0, out int x1, out int y1);
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        int hits = 0;
                        for (int s = 0; s < 3; s++)
                            for (int t = 0; t < 3; t++)
                                if (inside((px + (t + .5f) / 3f - ox) / sx, (py + (s + .5f) / 3f - oy) / sy)) hits++;
                        if (hits == 0) continue;
                        Rgb c = colour((px + .5f - ox) / sx, (py + .5f - oy) / sy);
                        Over(py * Width + px, c, hits / 9f);
                    }
            }

            /// <summary>Paints every pixel of the current view or region.</summary>
            public void Paint(Func<float, float, Rgb> colour)
            {
                for (int py = Math.Max(0, clipY0); py <= Math.Min(Height - 1, clipY1); py++)
                    for (int px = Math.Max(0, clipX0); px <= Math.Min(Width - 1, clipX1); px++)
                        Over(py * Width + px, colour((px + .5f - ox) / sx, (py + .5f - oy) / sy), 1f);
            }

            /// <summary>Darkens what is already painted, e.g. a shadow cast by the next layer.</summary>
            public void Shade(float minX, float minY, float maxX, float maxY, Func<float, float, float> factor)
            {
                Pixels(minX, minY, maxX, maxY, out int x0, out int y0, out int x1, out int y1);
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        int i = py * Width + px;
                        if (A[i] <= 0f) continue;
                        float k = factor((px + .5f - ox) / sx, (py + .5f - oy) / sy);
                        R[i] *= k; G[i] *= k; B[i] *= k;
                    }
            }

            private void Over(int i, Rgb c, float coverage)
            {
                float under = A[i] * (1f - coverage), alpha = coverage + under;
                if (alpha <= 0f) return;
                R[i] = (c.R * coverage + R[i] * under) / alpha;
                G[i] = (c.G * coverage + G[i] * under) / alpha;
                B[i] = (c.B * coverage + B[i] * under) / alpha;
                A[i] = alpha;
            }

            /// <summary>
            /// Gives clear pixels the colour of the nearest painted ones, so smaller
            /// mipmaps fade to the painted colour, never to a dark halo.
            /// </summary>
            public void Dilate()
            {
                var known = new bool[Width * Height];
                double sr = 0, sg = 0, sb = 0; int painted = 0;
                for (int i = 0; i < known.Length; i++)
                    if (A[i] > 0f) { known[i] = true; sr += R[i]; sg += G[i]; sb += B[i]; painted++; }
                if (painted == 0) return;
                var next = new List<int>();
                for (int pass = 0; pass < 24; pass++)
                {
                    next.Clear();
                    for (int y = 0; y < Height; y++)
                        for (int x = 0; x < Width; x++)
                        {
                            int i = y * Width + x;
                            if (known[i]) continue;
                            float r = 0, g = 0, b = 0; int n = 0;
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                {
                                    int nx = x + dx, ny = y + dy;
                                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                                    int j = ny * Width + nx;
                                    if (!known[j]) continue;
                                    r += R[j]; g += G[j]; b += B[j]; n++;
                                }
                            if (n == 0) continue;
                            R[i] = r / n; G[i] = g / n; B[i] = b / n;
                            next.Add(i);
                        }
                    if (next.Count == 0) break;
                    foreach (int i in next) known[i] = true;
                }
                for (int i = 0; i < known.Length; i++)
                    if (!known[i]) { R[i] = (float)(sr / painted); G[i] = (float)(sg / painted); B[i] = (float)(sb / painted); }
            }

            /// <summary>RGBA, four floats a pixel, rows bottom first, clamped to 0..1.</summary>
            public float[] ToRgba()
            {
                var rgba = new float[Width * Height * 4];
                for (int i = 0; i < Width * Height; i++)
                {
                    rgba[i * 4] = Clamp01(R[i]); rgba[i * 4 + 1] = Clamp01(G[i]);
                    rgba[i * 4 + 2] = Clamp01(B[i]); rgba[i * 4 + 3] = Clamp01(A[i]);
                }
                return rgba;
            }
        }

        public static void Frame(float x, float y, float angle, out float along, out float across)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            along = x * c + y * s;
            across = -x * s + y * c;
        }

        /// <summary>A box round a petal lying along <paramref name="angle"/> from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public static void Box(float angle, float from, float to, float width, out float x0, out float y0, out float x1, out float y1)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            float ax = c * from, ay = s * from, bx = c * to, by = s * to;
            x0 = Math.Min(ax, bx) - width; x1 = Math.Max(ax, bx) + width;
            y0 = Math.Min(ay, by) - width; y1 = Math.Max(ay, by) + width;
        }

        public static float Range(Random random, float low, float high) => low + (float)random.NextDouble() * (high - low);
        public static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float Sq(float v) => v * v;
        public static float Frac(float v) => v - (float)Math.Floor(v);

        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Smooth value noise, 0..1.</summary>
        public static float Noise(float x, float y, int seed)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
        }

        public static float Fbm(float x, float y, int seed) =>
            Noise(x, y, seed) * .55f + Noise(x * 2.1f, y * 2.1f, seed + 1) * .3f + Noise(x * 4.3f, y * 4.3f, seed + 2) * .15f;
    }
}
