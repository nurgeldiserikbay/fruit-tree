using System;
using System.Collections.Generic;

namespace FruitTree.Editor
{
    /// <summary>
    /// Paints the meadow flowers' atlas (a 4x3 grid of 256 px cells) as real
    /// flowers seen from above: an oxeye daisy with two dozen toothed white rays
    /// round a domed disc of florets, a glossy buttercup, a corn poppy with
    /// crumpled scarlet petals and a black blotch, a frilled cornflower, a red
    /// clover head of tiny florets (a few already browning), a notched pink
    /// campion and the white lace of wild carrot with its one dark floret.
    /// Then a harebell's skin (unrolled, five pointed lobes at the lip), a
    /// lance leaf, a clover leaf with its pale chevron, four buds and a stem
    /// strip. Pure C# with no Unity types, so the same painter can be run and
    /// looked at outside the editor; <see cref="FlowerAtlasBuilder"/> saves it.
    /// Rows are stored bottom first, as Unity's SetPixels expects.
    /// </summary>
    public static class FlowerAtlasPainter
    {
        public const int Cell = 256, Columns = 4, Rows = 3;
        public const int Width = Cell * Columns, Height = Cell * Rows;

        /// <summary>RGBA, four floats a pixel, sRGB, row 0 at the bottom.</summary>
        public static float[] Paint()
        {
            var atlas = new float[Width * Height * 4];
            for (int cell = 0; cell < Columns * Rows; cell++)
            {
                var layer = new Layer(Cell);
                var random = new Random(9300 + cell * 131);
                switch (cell)
                {
                    case 0: Daisy(layer, random); break;
                    case 1: Buttercup(layer, random); break;
                    case 2: Poppy(layer, random); break;
                    case 3: Cornflower(layer, random); break;
                    case 4: Clover(layer, random); break;
                    case 5: Campion(layer, random); break;
                    case 6: WildCarrot(layer, random); break;
                    case 7: Bell(layer); break;
                    case 8: Leaf(layer); break;
                    case 9: Trefoil(layer); break;
                    case 10: Buds(layer, random); break;
                    default: Stem(layer); break;
                }
                layer.Dilate();
                int originX = (cell % Columns) * Cell, originY = (Rows - 1 - cell / Columns) * Cell;
                for (int y = 0; y < Cell; y++)
                    for (int x = 0; x < Cell; x++)
                    {
                        int from = y * Cell + x, to = ((originY + y) * Width + originX + x) * 4;
                        atlas[to] = Clamp01(layer.R[from]);
                        atlas[to + 1] = Clamp01(layer.G[from]);
                        atlas[to + 2] = Clamp01(layer.B[from]);
                        atlas[to + 3] = Clamp01(layer.A[from]);
                    }
            }
            return atlas;
        }

        // ---------------------------------------------------------------- flowers

        private struct Petal
        {
            public float Angle, Length, Width, Curve, Bright, Depth;
        }

        private static void Daisy(Layer layer, Random random)
        {
            const float disc = .215f, start = .14f;
            int count = 27;
            var petals = new List<Petal>(count);
            for (int k = 0; k < count; k++)
                petals.Add(new Petal
                {
                    Angle = k * Tau / count + Range(random, -.09f, .09f),
                    Length = Range(random, .83f, .96f),
                    Width = Range(random, .064f, .08f),
                    Curve = Range(random, -.07f, .07f),
                    Bright = Range(random, .93f, 1.03f),
                    Depth = (k % 2) + Range(random, 0f, .8f)
                });
            petals.Sort((a, b) => a.Depth.CompareTo(b.Depth));
            var white = new Rgb(.97f, .97f, .95f);
            foreach (Petal p in petals)
            {
                Petal petal = p;
                bool back = petal.Depth < 1f;
                Box(petal.Angle, start, petal.Length, petal.Width + Math.Abs(petal.Curve), out float x0, out float y0, out float x1, out float y1);
                layer.Fill(x0, y0, x1, y1,
                    (x, y) =>
                    {
                        Frame(x, y, petal.Angle, out float along, out float across);
                        if (along < start || along > petal.Length) return false;
                        float t = (along - start) / (petal.Length - start);
                        across -= petal.Curve * t * t;
                        float w = petal.Width * (t < .2f ? Lerp(.42f, 1f, SmoothStep(0f, .2f, t)) :
                            t > .82f ? (float)Math.Sqrt(Math.Max(0f, 1f - Sq((t - .82f) / .18f))) : 1f);
                        if (Math.Abs(across) >= w) return false;
                        // Three small teeth at the tip of each ray.
                        float cut = .017f * (1f - Math.Abs((float)Math.Cos(across / petal.Width * 1.5f * Math.PI)));
                        return along < petal.Length - cut;
                    },
                    (x, y) =>
                    {
                        Frame(x, y, petal.Angle, out float along, out float across);
                        float t = (along - start) / (petal.Length - start);
                        float side = Clamp01(Math.Abs(across - petal.Curve * t * t) / petal.Width);
                        float shade = petal.Bright * (back ? .86f : 1f);
                        // Fine grooves along the ray, a curled edge and the disc's shadow at the base.
                        shade *= .95f + .05f * Sq((float)Math.Cos(side * 3f * Math.PI));
                        shade *= 1f - .13f * (float)Math.Pow(side, 4);
                        shade *= Lerp(.74f, 1f, SmoothStep(0f, .3f, t));
                        shade *= .97f + .06f * Fbm(x * 9f, y * 9f, 3);
                        Rgb c = white * shade;
                        c.B += (1f - shade) * .06f;
                        return c;
                    });
            }
            // The disc stands up a little: its shadow lies on the ray bases.
            layer.Shade(-disc * 1.5f, -disc * 1.5f, disc * 1.5f, disc * 1.5f, (x, y) =>
            {
                float r = (float)Math.Sqrt(x * x + y * y);
                return r < disc ? 1f : Lerp(.62f, 1f, SmoothStep(disc, disc * 1.45f, r));
            });
            layer.Fill(-disc, -disc, disc, disc, (x, y) => x * x + y * y < disc * disc, (x, y) =>
            {
                float r = (float)Math.Sqrt(x * x + y * y) / disc;
                Rgb c = Rgb.Lerp(new Rgb(1f, .78f, .13f), new Rgb(.93f, .62f, .07f), r);
                c = Rgb.Lerp(new Rgb(.74f, .62f, .1f), c, SmoothStep(.08f, .3f, r));
                return c * Lerp(1.02f, .8f, SmoothStep(.75f, 1f, r));
            });
            // Florets in the sunflower spiral, each a tiny dome; the outer ring open and brighter.
            const int florets = 190;
            for (int i = 1; i < florets; i++)
            {
                float rho = disc * .97f * (float)Math.Sqrt(i / (float)florets);
                float a = i * 2.39996f;
                float fx = rho * (float)Math.Cos(a), fy = rho * (float)Math.Sin(a);
                float size = .0125f * (rho > disc * .72f ? 1.25f : 1f);
                bool open = rho > disc * .72f;
                layer.Fill(fx - size, fy - size, fx + size, fy + size, (x, y) => Sq(x - fx) + Sq(y - fy) < size * size, (x, y) =>
                {
                    float d = (float)Math.Sqrt(Sq(x - fx) + Sq(y - fy)) / size;
                    float lit = Clamp01(1f - Sq((x - fx + size * .35f) / size) - Sq((y - fy - size * .35f) / size));
                    Rgb c = open ? new Rgb(1f, .83f, .2f) : new Rgb(.98f, .74f, .12f);
                    return c * (Lerp(.72f, 1.05f, 1f - d * d) + lit * .12f) * Lerp(.9f, 1f, rho / disc);
                });
            }
        }

        private static void Buttercup(Layer layer, Random random)
        {
            float turn = Range(random, 0f, Tau);
            for (int k = 0; k < 5; k++)
            {
                float angle = turn + k * Tau / 5f + Range(random, -.1f, .1f);
                float length = Range(random, .84f, .92f), width = Range(random, .44f, .49f), bright = Range(random, .95f, 1.04f);
                Box(angle, 0f, length, width, out float x0, out float y0, out float x1, out float y1);
                Func<float, float, float> half = (along, across) =>
                {
                    float t = along / length;
                    return width * (float)Math.Pow(Math.Max(t, 0f), .55f) * (float)Math.Sqrt(Math.Max(0f, 1f - Math.Pow(t, 6)));
                };
                layer.Fill(x0, y0, x1, y1,
                    (x, y) =>
                    {
                        Frame(x, y, angle, out float along, out float across);
                        return along > 0f && along < length && Math.Abs(across) < half(along, across);
                    },
                    (x, y) =>
                    {
                        Frame(x, y, angle, out float along, out float across);
                        float t = along / length, w = Math.Max(half(along, across), .001f);
                        float side = across / w;
                        Rgb c = Rgb.Lerp(new Rgb(.86f, .78f, .12f), new Rgb(1f, .83f, .05f), SmoothStep(0f, .3f, t));
                        c = Rgb.Lerp(c, new Rgb(.95f, .66f, .03f), SmoothStep(.8f, 1f, Math.Abs(side)) * .6f);
                        // Buttercups shine: a lacquered patch on every petal.
                        float gloss = (float)Math.Exp(-Sq(t - .55f) / .035f - side * side / .22f);
                        c = c * (bright * (.97f + .03f * (float)Math.Cos(across * 95f))) + new Rgb(.3f, .27f, .16f) * gloss;
                        // The next petal lies over this one's leading edge.
                        return c * Lerp(1f, .8f, SmoothStep(.35f, 1f, side));
                    });
            }
            // Stamens in a ring, then the green heart.
            for (int i = 0; i < 95; i++)
            {
                float a = Range(random, 0f, Tau), rho = Range(random, .1f, .25f), size = Range(random, .017f, .024f);
                float fx = rho * (float)Math.Cos(a), fy = rho * (float)Math.Sin(a);
                float tone = Range(random, .9f, 1.05f);
                layer.Fill(fx - size, fy - size, fx + size, fy + size, (x, y) => Sq(x - fx) + Sq(y - fy) < size * size, (x, y) =>
                {
                    float d = (float)Math.Sqrt(Sq(x - fx) + Sq(y - fy)) / size;
                    return new Rgb(1f, .76f, .1f) * tone * Lerp(1.05f, .7f, d * d);
                });
            }
            layer.Fill(-.13f, -.13f, .13f, .13f, (x, y) => x * x + y * y < .12f * .12f, (x, y) =>
            {
                float r = (float)Math.Sqrt(x * x + y * y) / .12f;
                return Rgb.Lerp(new Rgb(.66f, .72f, .2f), new Rgb(.5f, .55f, .12f), r) * (.88f + .22f * Noise(x * 70f, y * 70f, 11));
            });
        }

        private static void Poppy(Layer layer, Random random)
        {
            float turn = Range(random, 0f, Tau);
            for (int k = 0; k < 4; k++)
            {
                bool inner = k >= 2;
                float angle = turn + (inner ? Tau / 4f : 0f) + (k % 2) * Tau / 2f + Range(random, -.12f, .12f);
                float reach = inner ? Range(random, .84f, .9f) : Range(random, .92f, .96f);
                float radius = reach * .5f, centre = reach - radius, phase = Range(random, 0f, Tau);
                int seed = 40 + k;
                Func<float, float, float> edge = (along, across) =>
                {
                    float a = (float)Math.Atan2(across, along - centre);
                    return radius * (1f + .035f * (float)Math.Sin(a * 7f + phase) + .03f * (Noise(a * 3f + 9f, phase, seed) - .5f));
                };
                Func<float, float, bool> inside = (x, y) =>
                {
                    Frame(x, y, angle, out float along, out float across);
                    return Sq(along - centre) + across * across < Sq(edge(along, across));
                };
                if (inner)
                {
                    // An inner petal casts a soft shadow on the outer one beneath it.
                    layer.Shade(-1f, -1f, 1f, 1f, (x, y) =>
                    {
                        Frame(x, y, angle, out float along, out float across);
                        float d = (float)Math.Sqrt(Sq(along - centre) + across * across) - edge(along, across);
                        return d <= 0f ? 1f : Lerp(.72f, 1f, SmoothStep(0f, .07f, d));
                    });
                }
                float bright = Range(random, .94f, 1.04f);
                layer.Fill(-1f, -1f, 1f, 1f, inside, (x, y) =>
                {
                    Frame(x, y, angle, out float along, out float across);
                    float fromCentre = (float)Math.Sqrt(Sq(along - centre) + across * across) / edge(along, across);
                    float r = (float)Math.Sqrt(x * x + y * y);
                    float fan = (float)Math.Atan2(across, Math.Max(along, .01f));
                    float crumple = Fbm(x * 7f + seed, y * 7f, seed);
                    float veins = .5f + .5f * (float)Math.Sin(fan * 46f + crumple * 5f);
                    Rgb c = new Rgb(.86f, .09f, .05f) * (bright * (.84f + .26f * crumple) * (.95f + .05f * veins));
                    // Thin, sunlit rims; a black blotch at the base.
                    c = Rgb.Lerp(c, new Rgb(.98f, .3f, .1f), SmoothStep(.84f, 1f, fromCentre) * .55f);
                    float blotch = .19f + .035f * (Noise(fan * 4f, 2f, seed) - .5f);
                    c = Rgb.Lerp(c, new Rgb(.07f, .03f, .04f), 1f - SmoothStep(blotch - .03f, blotch + .025f, r));
                    return c * (inner ? 1f : .9f);
                });
            }
            for (int i = 0; i < 130; i++)
            {
                float a = Range(random, 0f, Tau), rho = Range(random, .085f, .2f), size = Range(random, .011f, .017f);
                float fx = rho * (float)Math.Cos(a), fy = rho * (float)Math.Sin(a);
                layer.Fill(fx - size, fy - size, fx + size, fy + size, (x, y) => Sq(x - fx) + Sq(y - fy) < size * size,
                    (x, y) => new Rgb(.1f, .07f, .12f) * Lerp(1.3f, .7f, (float)Math.Sqrt(Sq(x - fx) + Sq(y - fy)) / size));
            }
            // The seed capsule, crowned with dark stigma rays.
            layer.Fill(-.1f, -.1f, .1f, .1f, (x, y) => x * x + y * y < .095f * .095f, (x, y) =>
            {
                float r = (float)Math.Sqrt(x * x + y * y);
                float a = (float)Math.Atan2(y, x);
                float ray = Math.Abs(Frac(a / Tau * 9f + .5f) - .5f) * Tau / 9f * r;
                Rgb c = Rgb.Lerp(new Rgb(.58f, .66f, .46f), new Rgb(.4f, .48f, .32f), r / .095f);
                return r > .015f && ray < .007f ? new Rgb(.22f, .1f, .2f) : c;
            });
        }

        private static void Cornflower(Layer layer, Random random)
        {
            for (int ring = 0; ring < 2; ring++)
            {
                int count = ring == 0 ? 11 : 9;
                float turn = Range(random, 0f, Tau), start = ring == 0 ? .2f : .13f, tip = ring == 0 ? .94f : .64f;
                for (int k = 0; k < count; k++)
                {
                    float angle = turn + k * Tau / count + Range(random, -.08f, .08f);
                    float reach = tip * Range(random, .94f, 1f), widest = (ring == 0 ? .24f : .19f) * Range(random, .92f, 1.08f);
                    float bright = Range(random, .9f, 1.05f) * (ring == 0 && k % 2 == 1 ? .86f : 1f);
                    Func<float, float> half = along => Lerp(.035f, widest, (float)Math.Pow(Clamp01((along - start) / (reach - start)), .9f));
                    Box(angle, start, reach, widest, out float x0, out float y0, out float x1, out float y1);
                    layer.Fill(x0, y0, x1, y1,
                        (x, y) =>
                        {
                            Frame(x, y, angle, out float along, out float across);
                            if (along < start) return false;
                            float w = half(along);
                            if (Math.Abs(across) >= w) return false;
                            // A funnel ending in five sharp teeth.
                            return along < reach - .07f * Math.Abs((float)Math.Sin(across / w * 2.5f * Math.PI));
                        },
                        (x, y) =>
                        {
                            Frame(x, y, angle, out float along, out float across);
                            float t = Clamp01((along - start) / (reach - start)), side = across / half(along);
                            Rgb c = Rgb.Lerp(new Rgb(.17f, .2f, .62f), new Rgb(.2f, .4f, .96f), SmoothStep(0f, .55f, t));
                            c = Rgb.Lerp(c, new Rgb(.42f, .62f, 1f), SmoothStep(.75f, 1f, t) * .6f);
                            float vein = Math.Abs((float)Math.Cos(side * 2.5f * Math.PI));
                            return c * (bright * (.86f + .14f * vein) * (.94f + .1f * Noise(x * 40f, y * 40f, 5)));
                        });
                }
            }
            for (int i = 0; i < 46; i++)
            {
                float a = Range(random, 0f, Tau), rho = .19f * (float)Math.Sqrt(random.NextDouble()), size = Range(random, .018f, .025f);
                float fx = rho * (float)Math.Cos(a), fy = rho * (float)Math.Sin(a);
                layer.Fill(fx - size, fy - size, fx + size, fy + size, (x, y) => Sq(x - fx) + Sq(y - fy) < size * size, (x, y) =>
                {
                    float d = (float)Math.Sqrt(Sq(x - fx) + Sq(y - fy)) / size;
                    Rgb c = d < .35f ? new Rgb(.12f, .06f, .18f) : Rgb.Lerp(new Rgb(.6f, .42f, .85f), new Rgb(.3f, .14f, .46f), d);
                    return c;
                });
            }
        }

        private static void Clover(Layer layer, Random random)
        {
            // A dark heart so the gaps between florets read as depth, not holes.
            layer.Fill(-.66f, -.66f, .66f, .66f, (x, y) => x * x + y * y < .62f * .62f,
                (x, y) => new Rgb(.56f, .2f, .42f) * (.8f + .3f * Noise(x * 30f, y * 30f, 3)));
            var florets = new List<(float rho, float angle, float bright, bool brown)>();
            for (int i = 0; i < 430; i++)
            {
                float rho = .82f * (float)Math.Sqrt(random.NextDouble());
                florets.Add((rho, Range(random, 0f, Tau), Range(random, .85f, 1.1f), rho > .64f && random.NextDouble() < .16));
            }
            // Outer florets sit lower round the globe: draw them first.
            florets.Sort((a, b) => b.rho.CompareTo(a.rho));
            foreach (var f in florets)
            {
                float point = f.angle + Range(random, -.5f, .5f);
                float bx = f.rho * (float)Math.Cos(f.angle), by = f.rho * (float)Math.Sin(f.angle);
                float length = .05f + .15f * (float)Math.Pow(f.rho, 1.4f), width = Range(random, .03f, .038f);
                var floret = f;
                float minX = bx - length - width, maxX = bx + length + width, minY = by - length - width, maxY = by + length + width;
                layer.Fill(minX, minY, maxX, maxY,
                    (x, y) =>
                    {
                        Frame(x - bx, y - by, point, out float along, out float across);
                        if (along < 0f || along > length) return false;
                        float t = along / length;
                        return Math.Abs(across) < width * (.55f + .45f * (float)Math.Sin(Math.PI * Math.Min(1f, t * 1.15f)));
                    },
                    (x, y) =>
                    {
                        Frame(x - bx, y - by, point, out float along, out float across);
                        float t = Clamp01(along / length);
                        Rgb c = floret.brown
                            ? Rgb.Lerp(new Rgb(.42f, .26f, .22f), new Rgb(.66f, .48f, .38f), t)
                            : Rgb.Lerp(Rgb.Lerp(new Rgb(.55f, .14f, .38f), new Rgb(.86f, .44f, .7f), SmoothStep(0f, .5f, t)),
                                new Rgb(.98f, .8f, .92f), SmoothStep(.55f, 1f, t));
                        return c * (floret.bright * (1f - .25f * Math.Abs(across) / width) * Lerp(.82f, 1f, 1f - floret.rho));
                    });
            }
        }

        private static void Campion(Layer layer, Random random)
        {
            float turn = Range(random, 0f, Tau);
            for (int k = 0; k < 5; k++)
            {
                float angle = turn + k * Tau / 5f + Range(random, -.08f, .08f);
                float scale = Range(random, .95f, 1.04f), bright = Range(random, .94f, 1.04f);
                float lobe = .21f * scale, lobeAt = .62f * scale, lobeSide = .155f * scale;
                Func<float, float, bool> inside = (x, y) =>
                {
                    Frame(x, y, angle, out float along, out float across);
                    if (along > .06f && along < .46f * scale && Math.Abs(across) < Lerp(.04f, .22f, SmoothStep(.12f, .42f, along / scale)))
                        return true;
                    // Two round lobes, a deep notch between them.
                    return Sq(along - lobeAt) + Sq(across - lobeSide) < lobe * lobe ||
                           Sq(along - lobeAt) + Sq(across + lobeSide) < lobe * lobe ||
                           Sq(along - .44f * scale) + across * across < Sq(.22f * scale);
                };
                layer.Fill(-1f, -1f, 1f, 1f, inside, (x, y) =>
                {
                    Frame(x, y, angle, out float along, out float across);
                    float t = Clamp01(along / (.9f * scale));
                    float fan = (float)Math.Atan2(across, Math.Max(along, .02f));
                    Rgb c = Rgb.Lerp(new Rgb(.98f, .76f, .86f), new Rgb(.9f, .32f, .58f), SmoothStep(.12f, .45f, t));
                    float vein = .5f + .5f * (float)Math.Cos(fan * 34f);
                    return c * (bright * (.92f + .08f * vein) * (.95f + .08f * Noise(x * 25f, y * 25f, 8)) * Lerp(1f, .86f, SmoothStep(.7f, 1f, t)));
                });
            }
            for (int i = 0; i < 10; i++)
            {
                float a = turn + i * Tau / 10f, fx = .12f * (float)Math.Cos(a), fy = .12f * (float)Math.Sin(a);
                layer.Fill(fx - .03f, fy - .03f, fx + .03f, fy + .03f, (x, y) => Sq(x - fx) + Sq(y - fy) < .024f * .024f,
                    (x, y) => new Rgb(.99f, .9f, .94f));
            }
            layer.Fill(-.06f, -.06f, .06f, .06f, (x, y) => x * x + y * y < .05f * .05f,
                (x, y) => Rgb.Lerp(new Rgb(.3f, .08f, .18f), new Rgb(.62f, .24f, .4f), (float)Math.Sqrt(x * x + y * y) / .05f));
        }

        private static void WildCarrot(Layer layer, Random random)
        {
            var umbels = new List<(float x, float y, float r)> { (0f, 0f, .12f) };
            float turn = Range(random, 0f, Tau);
            for (int i = 0; i < 6; i++)
            {
                float a = turn + i * Tau / 6f + Range(random, -.15f, .15f), rho = Range(random, .33f, .39f);
                umbels.Add((rho * (float)Math.Cos(a), rho * (float)Math.Sin(a), Range(random, .12f, .14f)));
            }
            for (int i = 0; i < 11; i++)
            {
                float a = turn + .3f + i * Tau / 11f + Range(random, -.1f, .1f), rho = Range(random, .66f, .73f);
                umbels.Add((rho * (float)Math.Cos(a), rho * (float)Math.Sin(a), Range(random, .135f, .16f)));
            }
            // Green rays from the stalk to each little umbel.
            foreach (var u in umbels)
            {
                if (u.x == 0f && u.y == 0f) continue;
                float angle = (float)Math.Atan2(u.y, u.x), length = (float)Math.Sqrt(u.x * u.x + u.y * u.y);
                Box(angle, 0f, length, .01f, out float x0, out float y0, out float x1, out float y1);
                layer.Fill(x0, y0, x1, y1, (x, y) =>
                {
                    Frame(x, y, angle, out float along, out float across);
                    return along > 0f && along < length && Math.Abs(across) < .0075f;
                }, (x, y) => new Rgb(.42f, .52f, .28f));
            }
            foreach (var u in umbels)
            {
                int florets = 26;
                bool outer = u.x * u.x + u.y * u.y > .3f;
                for (int i = 0; i < florets; i++)
                {
                    float rho = u.r * .92f * (float)Math.Sqrt((i + .5f) / florets), a = i * 2.39996f;
                    float fx = u.x + rho * (float)Math.Cos(a), fy = u.y + rho * (float)Math.Sin(a);
                    // Florets on the rim of the outer umbels grow larger outer petals.
                    float size = Range(random, .019f, .025f);
                    if (outer && rho > u.r * .6f && fx * u.x + fy * u.y > (u.x * u.x + u.y * u.y) * 1.02f) size *= 1.35f;
                    float spin = Range(random, 0f, Tau), tone = Range(random, .92f, 1.03f);
                    layer.Fill(fx - size, fy - size, fx + size, fy + size, (x, y) =>
                    {
                        float d = (float)Math.Sqrt(Sq(x - fx) + Sq(y - fy));
                        float a2 = (float)Math.Atan2(y - fy, x - fx) + spin;
                        return d < size * (1f - .22f * Math.Abs((float)Math.Sin(a2 * 2.5f)));
                    }, (x, y) =>
                    {
                        float d = (float)Math.Sqrt(Sq(x - fx) + Sq(y - fy)) / size;
                        Rgb c = d < .25f ? new Rgb(.86f, .86f, .62f) : new Rgb(.97f, .96f, .91f);
                        return c * (tone * Lerp(1f, .8f, d * d));
                    });
                }
            }
            layer.Fill(-.04f, -.04f, .04f, .04f, (x, y) => x * x + y * y < .032f * .032f,
                (x, y) => new Rgb(.36f, .07f, .12f) * Lerp(1.2f, .7f, (float)Math.Sqrt(x * x + y * y) / .032f));
        }

        // ------------------------------------------------------------- the rest

        /// <summary>A harebell's skin unrolled: x goes round the bell, y from the stalk (bottom) to the lip.</summary>
        private static void Bell(Layer layer)
        {
            layer.Fill(-1f, -1f, 1f, 1f, (x, y) =>
            {
                float u = (x + 1f) * .5f, t = (y + 1f) * .5f;
                float p = Frac(u * 5f);
                return t < .82f + .165f * (float)Math.Pow(1f - Math.Abs(2f * p - 1f), 1.3f);
            }, (x, y) =>
            {
                float u = (x + 1f) * .5f, t = (y + 1f) * .5f, p = Frac(u * 5f);
                Rgb c = t < .5f ? Rgb.Lerp(new Rgb(.3f, .3f, .66f), new Rgb(.46f, .48f, .88f), t / .5f)
                    : Rgb.Lerp(new Rgb(.46f, .48f, .88f), new Rgb(.64f, .66f, .96f), (t - .5f) / .5f);
                float vein = (float)Math.Exp(-Sq((p - .5f) / .035f)) * (.4f + .6f * t);
                return c * ((1f - .2f * vein) * (.95f + .08f * Noise(u * 60f, t * 12f, 21)));
            });
        }

        /// <summary>A lance leaf standing up the cell: stalk at the bottom, tip at the top.</summary>
        private static void Leaf(Layer layer)
        {
            Func<float, float> mid = t => .05f * (float)Math.Sin(t * Math.PI);
            Func<float, float> half = t =>
            {
                float w = .3f * (float)Math.Pow(Math.Max(0f, (float)Math.Sin(Math.PI * Math.Pow(t, .75f))), .85f);
                w *= 1f - .05f * (.5f + .5f * (float)Math.Sin(t * 58f));
                return Math.Max(w, .035f * (1f - t / .14f));
            };
            layer.Fill(-1f, -1f, 1f, 1f, (x, y) =>
            {
                float t = (y + .98f) / 1.96f;
                return t > 0f && t < 1f && Math.Abs(x - mid(t)) < half(t);
            }, (x, y) =>
            {
                float t = Clamp01((y + .98f) / 1.96f), off = Math.Abs(x - mid(t)), w = Math.Max(half(t), .001f);
                Rgb c = t < .5f ? Rgb.Lerp(new Rgb(.2f, .37f, .11f), new Rgb(.3f, .5f, .16f), t / .5f)
                    : Rgb.Lerp(new Rgb(.3f, .5f, .16f), new Rgb(.37f, .55f, .19f), (t - .5f) / .5f);
                float q = t * 11f - off / w * 1.4f, vein = 1f - SmoothStep(.0f, .1f, Math.Abs(q - (float)Math.Round(q)));
                if (off < .022f) c = Rgb.Lerp(c, new Rgb(.52f, .64f, .33f), .75f);
                else c = c * (1f + .08f * vein);
                c = Rgb.Lerp(c, new Rgb(.48f, .58f, .22f), SmoothStep(.8f, 1f, off / w) * .45f);
                return c * (.93f + .1f * Fbm(x * 10f, y * 10f, 31));
            });
        }

        /// <summary>A clover leaf from above: three leaflets, each with a pale chevron.</summary>
        private static void Trefoil(Layer layer)
        {
            for (int k = 0; k < 3; k++)
            {
                float angle = (float)Math.PI / 2f + k * Tau / 3f;
                Func<float, float, bool> inside = (x, y) =>
                {
                    Frame(x, y, angle, out float along, out float across);
                    float l = (along - .48f) / .46f;
                    float b = .27f * (.8f + .25f * Clamp01((l + 1f) * .5f));
                    return l * l + Sq(across / b) < 1f && along > .02f;
                };
                layer.Fill(-1f, -1f, 1f, 1f, inside, (x, y) =>
                {
                    Frame(x, y, angle, out float along, out float across);
                    float l = (along - .48f) / .46f;
                    Rgb c = new Rgb(.21f, .41f, .13f) * (.9f + .14f * Fbm(x * 12f, y * 12f, 41));
                    float chevron = Math.Abs(Math.Abs(across) - (l + .15f) * .55f);
                    if (l > -.3f && l < .3f && chevron < .045f) c = Rgb.Lerp(c, new Rgb(.56f, .68f, .48f), .65f);
                    if (Math.Abs(across) < .012f) c = Rgb.Lerp(c, new Rgb(.4f, .55f, .3f), .6f);
                    return c * Lerp(1f, .82f, SmoothStep(.75f, 1f, Math.Abs(l)));
                });
            }
        }

        /// <summary>Four buds in quarter cells: daisy, nodding poppy, cornflower, campion.</summary>
        private static void Buds(Layer layer, Random random)
        {
            // Daisy: a round green bud of overlapping bracts on a short stalk.
            layer.View(64f, 192f, 64f);
            StalkUp(layer, -1f, -.25f);
            layer.Fill(-.5f, -.45f, .5f, .55f, (x, y) => Sq(x / .44f) + Sq((y - .05f) / .42f) < 1f, (x, y) =>
            {
                float a = (float)Math.Atan2(y - .05f, x), r = (float)Math.Sqrt(Sq(x / .44f) + Sq((y - .05f) / .42f));
                float scale = Frac(a / Tau * 9f + (r > .6f ? .5f : 0f));
                Rgb c = new Rgb(.34f, .5f, .2f) * (1f - .3f * SmoothStep(.75f, 1f, scale) - .2f * r * r);
                return y > .32f && Math.Abs(x) < .2f ? Rgb.Lerp(c, new Rgb(.92f, .92f, .86f), .7f) : c;
            });
            // Poppy: a hairy bud hanging from a hooked stalk.
            layer.View(192f, 192f, 64f);
            for (float t = 0f; t <= 1f; t += .01f)
            {
                float sx = .32f * (float)Math.Sin(t * Math.PI * .9f), sy = 1f - t * .62f;
                layer.Fill(sx - .07f, sy - .07f, sx + .07f, sy + .07f, (x, y) => Sq(x - sx) + Sq(y - sy) < .045f * .045f,
                    (x, y) => new Rgb(.36f, .48f, .25f));
            }
            Func<float, float, bool> poppyBud = (x, y) =>
            {
                float yy = (y + .15f) / .5f, w = .3f * (float)Math.Sqrt(Math.Max(0f, 1f - yy * yy)) * (yy < 0f ? (1f + yy * .45f) : 1f);
                return Math.Abs(x - .12f) < w;
            };
            for (int i = 0; i < 46; i++)
            {
                float yy = Range(random, -.95f, .95f), side = random.NextDouble() < .5 ? -1f : 1f;
                float w = .3f * (float)Math.Sqrt(1f - yy * yy) * (yy < 0f ? (1f + yy * .45f) : 1f);
                float hx = .12f + side * w, hy = yy * .5f - .15f, a = side > 0 ? Range(random, -.5f, .5f) : (float)Math.PI + Range(random, -.5f, .5f);
                float length = Range(random, .05f, .1f);
                Box(a, 0f, length, .01f, out float x0, out float y0, out float x1, out float y1);
                layer.Fill(hx + x0, hy + y0, hx + x1, hy + y1, (x, y) =>
                {
                    Frame(x - hx, y - hy, a, out float along, out float across);
                    return along > 0f && along < length && Math.Abs(across) < .007f;
                }, (x, y) => new Rgb(.74f, .78f, .62f));
            }
            layer.Fill(-.3f, -.7f, .5f, .4f, poppyBud, (x, y) =>
            {
                float side = Clamp01(Math.Abs(x - .12f) / .3f);
                return new Rgb(.44f, .55f, .32f) * (Lerp(1.05f, .7f, side * side) * (.92f + .12f * Noise(x * 30f, y * 30f, 51)));
            });
            // Cornflower: bracts with dark fringed edges and a blue tip.
            layer.View(64f, 64f, 64f);
            StalkUp(layer, -1f, -.25f);
            layer.Fill(-.4f, -.35f, .4f, .55f, (x, y) => Sq(x / .3f) + Sq((y - .08f) / .38f) < 1f, (x, y) =>
            {
                float r = (float)Math.Sqrt(Sq(x / .3f) + Sq((y - .08f) / .38f));
                float rows = Frac((y + 1f) * 6f + Math.Abs(x) * 4f);
                Rgb c = new Rgb(.4f, .52f, .26f) * (1f - .15f * r);
                c = rows > .8f ? new Rgb(.26f, .2f, .12f) : c;
                return y > .36f ? new Rgb(.26f, .42f, .9f) : c;
            });
            // Campion: an inflated calyx with dark red veins, pink at the mouth.
            layer.View(192f, 64f, 64f);
            StalkUp(layer, -1f, -.4f);
            layer.Fill(-.35f, -.5f, .35f, .62f, (x, y) => Sq(x / .26f) + Sq((y - .05f) / .5f) < 1f, (x, y) =>
            {
                float stripes = .5f + .5f * (float)Math.Cos(x / .26f * 5f * Math.PI);
                Rgb c = Rgb.Lerp(new Rgb(.58f, .5f, .38f), new Rgb(.42f, .14f, .2f), stripes * .7f);
                return y > .44f ? new Rgb(.9f, .36f, .6f) : c * (1f - .25f * Sq(x / .26f));
            });
            layer.View(128f, 128f, 128f);
        }

        private static void StalkUp(Layer layer, float from, float to)
        {
            layer.Fill(-.08f, from, .08f, to + .05f, (x, y) => y > from && y < to + .05f && Math.Abs(x) < .055f,
                (x, y) => new Rgb(.34f, .48f, .22f) * Lerp(.8f, 1.05f, 1f - Math.Abs(x) / .055f));
        }

        /// <summary>A pale, fibrous strip for stems and leaf blades: lighter down the middle, like a round stem.</summary>
        private static void Stem(Layer layer)
        {
            layer.Fill(-.84f, -.84f, .84f, .84f, (x, y) => Math.Abs(x) < .84f && Math.Abs(y) < .84f, (x, y) =>
            {
                float round = (float)Math.Cos(x / .84f * Math.PI * .5f);
                return new Rgb(1f, 1f, 1f) * ((.72f + .28f * round) * (.95f + .05f * Noise(x * 60f, y * 3f, 61)));
            });
        }

        // ----------------------------------------------------------------- tools

        private const float Tau = (float)(Math.PI * 2.0);

        private struct Rgb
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

        /// <summary>One cell, straight alpha, drawn in local units round a centre (the whole cell is -1..1).</summary>
        private sealed class Layer
        {
            public readonly float[] R, G, B, A;
            private readonly int size;
            private float cx, cy, scale;

            public Layer(int size)
            {
                this.size = size;
                R = new float[size * size]; G = new float[size * size]; B = new float[size * size]; A = new float[size * size];
                View(size * .5f, size * .5f, size * .5f);
            }

            /// <summary>Draw into part of the cell: centre and half size in pixels.</summary>
            public void View(float centreX, float centreY, float halfSize)
            {
                cx = centreX; cy = centreY; scale = halfSize;
            }

            private void Pixels(float minX, float minY, float maxX, float maxY, out int x0, out int y0, out int x1, out int y1)
            {
                x0 = Math.Max((int)Math.Floor(cx - scale), (int)Math.Floor(cx + minX * scale) - 1);
                y0 = Math.Max((int)Math.Floor(cy - scale), (int)Math.Floor(cy + minY * scale) - 1);
                x1 = Math.Min((int)Math.Ceiling(cx + scale) - 1, (int)Math.Ceiling(cx + maxX * scale) + 1);
                y1 = Math.Min((int)Math.Ceiling(cy + scale) - 1, (int)Math.Ceiling(cy + maxY * scale) + 1);
                x0 = Math.Max(0, x0); y0 = Math.Max(0, y0); x1 = Math.Min(size - 1, x1); y1 = Math.Min(size - 1, y1);
            }

            /// <summary>Covers a shape, 3x3 samples a pixel for clean edges, coloured at the pixel's centre.</summary>
            public void Fill(float minX, float minY, float maxX, float maxY, Func<float, float, bool> inside, Func<float, float, Rgb> colour)
            {
                Pixels(minX, minY, maxX, maxY, out int x0, out int y0, out int x1, out int y1);
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        int hits = 0;
                        for (int sy = 0; sy < 3; sy++)
                            for (int sx = 0; sx < 3; sx++)
                                if (inside((px + (sx + .5f) / 3f - cx) / scale, (py + (sy + .5f) / 3f - cy) / scale)) hits++;
                        if (hits == 0) continue;
                        Rgb c = colour((px + .5f - cx) / scale, (py + .5f - cy) / scale);
                        Over(py * size + px, c, hits / 9f);
                    }
            }

            /// <summary>Darkens what is already painted, e.g. a shadow cast by the next layer.</summary>
            public void Shade(float minX, float minY, float maxX, float maxY, Func<float, float, float> factor)
            {
                Pixels(minX, minY, maxX, maxY, out int x0, out int y0, out int x1, out int y1);
                for (int py = y0; py <= y1; py++)
                    for (int px = x0; px <= x1; px++)
                    {
                        int i = py * size + px;
                        if (A[i] <= 0f) continue;
                        float k = factor((px + .5f - cx) / scale, (py + .5f - cy) / scale);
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
            /// mipmaps fade to petal colour, never to a dark halo.
            /// </summary>
            public void Dilate()
            {
                var known = new bool[size * size];
                double sr = 0, sg = 0, sb = 0; int painted = 0;
                for (int i = 0; i < known.Length; i++)
                    if (A[i] > 0f) { known[i] = true; sr += R[i]; sg += G[i]; sb += B[i]; painted++; }
                if (painted == 0) return;
                var next = new List<int>();
                for (int pass = 0; pass < 24; pass++)
                {
                    next.Clear();
                    for (int y = 0; y < size; y++)
                        for (int x = 0; x < size; x++)
                        {
                            int i = y * size + x;
                            if (known[i]) continue;
                            float r = 0, g = 0, b = 0; int n = 0;
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                {
                                    int nx = x + dx, ny = y + dy;
                                    if (nx < 0 || ny < 0 || nx >= size || ny >= size) continue;
                                    int j = ny * size + nx;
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
        }

        private static void Frame(float x, float y, float angle, out float along, out float across)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            along = x * c + y * s;
            across = -x * s + y * c;
        }

        /// <summary>A box round a petal lying along <paramref name="angle"/> from <paramref name="from"/> to <paramref name="to"/>.</summary>
        private static void Box(float angle, float from, float to, float width, out float x0, out float y0, out float x1, out float y1)
        {
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            float ax = c * from, ay = s * from, bx = c * to, by = s * to;
            x0 = Math.Min(ax, bx) - width; x1 = Math.Max(ax, bx) + width;
            y0 = Math.Min(ay, by) - width; y1 = Math.Max(ay, by) + width;
        }

        private static float Range(Random random, float low, float high) => low + (float)random.NextDouble() * (high - low);
        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
        private static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        private static float Sq(float v) => v * v;
        private static float Frac(float v) => v - (float)Math.Floor(v);

        private static float SmoothStep(float edge0, float edge1, float x)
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
        private static float Noise(float x, float y, int seed)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
        }

        private static float Fbm(float x, float y, int seed) =>
            Noise(x, y, seed) * .55f + Noise(x * 2.1f, y * 2.1f, seed + 1) * .3f + Noise(x * 4.3f, y * 4.3f, seed + 2) * .15f;
    }
}
