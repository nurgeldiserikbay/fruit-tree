using System;
using static FruitTree.Editor.PaintKit;

namespace FruitTree.Editor
{
    /// <summary>
    /// Paints the house sparrows' plumage (512x256): the cock on the left half,
    /// the hen on the right. Each half holds the body unrolled round its length,
    /// the head likewise, a folded wing and the tail, plus a white strip for the
    /// beak, eyes and legs, which take their colour from the vertices. The cock
    /// has a grey crown, a chestnut band from the eye round the nape, white
    /// cheeks and a black bib; the hen a buff stripe over the eye and plainer
    /// grey-buff underparts. Both have a warm brown back streaked black and
    /// buff, and wings of dark feathers with rufous edges and a pale bar.
    /// <see cref="SparrowTextureBuilder"/> saves it; the mesh is
    /// <c>Wildlife.BuildSparrow</c>, whose UVs follow <see cref="Layout"/>.
    /// </summary>
    public static class SparrowPainter
    {
        public const int Width = 512, Height = 256;

        /// <summary>Pixel rectangles inside one 256 px half: x, y (from the bottom), width, height.</summary>
        public static class Layout
        {
            public static readonly int[] Body = { 0, 128, 256, 128 };
            public static readonly int[] Head = { 0, 64, 256, 64 };
            public static readonly int[] Wing = { 0, 0, 176, 64 };
            public static readonly int[] White = { 176, 0, 16, 64 };
            public static readonly int[] Tail = { 192, 0, 64, 64 };
        }

        public static float[] Paint()
        {
            var canvas = new Canvas(Width, Height);
            for (int half = 0; half < 2; half++)
            {
                bool hen = half == 1;
                int x0 = half * 256;
                Use(canvas, x0, Layout.Body); Body(canvas, hen);
                Use(canvas, x0, Layout.Head); Head(canvas, hen);
                Use(canvas, x0, Layout.Wing); Wing(canvas, hen);
                Use(canvas, x0, Layout.Tail); Tail(canvas);
                Use(canvas, x0, Layout.White); canvas.Paint((u, v) => new Rgb(1f, 1f, 1f));
            }
            canvas.Dilate();
            return canvas.ToRgba();
        }

        private static void Use(Canvas canvas, int x0, int[] r) => canvas.Region(x0 + r[0], r[1], r[2], r[3]);

        /// <summary>How near the top of a body unrolled with its seam under the belly: 1 on the back, 0 under the belly.</summary>
        private static float Top(float u) => 1f - Math.Abs(u - .5f) * 2f;

        /// <summary>
        /// The mantle: rows of feathers lying toward the tail, each with a black
        /// centre, warm brown sides and a pale buff fringe, so the back reads as
        /// broken black and buff streaks.
        /// </summary>
        private static Rgb Streaked(float u, float v, bool hen, int seed)
        {
            float x = u * 15f + (Noise(v * 2.5f, u * 4f, seed) - .5f) * 1.1f;
            float column = (float)Math.Floor(x), across = Math.Abs(x - column - .5f) * 2f;
            // Feathers in neighbouring columns start at different places.
            float y = v * 7f + Noise(column * 1.7f + .5f, .5f, seed + 1) * 3f;
            float along = Frac(y);
            Rgb brown = hen ? new Rgb(.55f, .44f, .31f) : new Rgb(.52f, .36f, .21f);
            Rgb dark = hen ? new Rgb(.2f, .15f, .11f) : new Rgb(.11f, .08f, .06f);
            Rgb buff = hen ? new Rgb(.83f, .72f, .53f) : new Rgb(.82f, .66f, .43f);
            // Black down the middle of the visible part, tapering to the tip (along 0).
            float streak = (1f - SmoothStep(.34f, .52f, across + (1f - SmoothStep(0f, .5f, along)) * .3f)) *
                SmoothStep(.04f, .14f, along);
            Rgb c = Rgb.Lerp(brown, dark, streak);
            float fringe = SmoothStep(.82f, .98f, across) * .45f + (1f - SmoothStep(0f, .08f, along)) * .55f;
            c = Rgb.Lerp(c, buff, Clamp01(fringe) * .85f);
            return c * (.92f + .14f * Noise(u * 60f, v * 30f, seed + 3));
        }

        private static void Body(Canvas canvas, bool hen)
        {
            canvas.Paint((u, v) =>
            {
                float top = Top(u);
                Rgb belly = hen ? new Rgb(.78f, .74f, .66f) : new Rgb(.78f, .78f, .77f);
                Rgb flank = hen ? new Rgb(.66f, .6f, .5f) : new Rgb(.58f, .58f, .57f);
                Rgb c = Rgb.Lerp(belly, flank, SmoothStep(.1f, .45f, top));
                // Mantle streaked; the rump plain grey-brown.
                Rgb back = Rgb.Lerp(new Rgb(.52f, .46f, .38f), Streaked(u, v, hen, 11), SmoothStep(.22f, .4f, v));
                c = Rgb.Lerp(c, back, SmoothStep(.6f, .74f, top));
                if (!hen)
                {
                    // The cock's black bib runs down the upper breast, ragged at its foot.
                    float foot = .74f + .07f * (Noise(u * 12f, 3f, 17) - .5f);
                    float reach = Lerp(.2f, .38f, SmoothStep(.74f, .95f, v)) + .04f * (Noise(u * 9f, v * 9f, 18) - .5f);
                    float bib = SmoothStep(foot - .02f, foot + .02f, v) * (1f - SmoothStep(reach - .05f, reach, top));
                    c = Rgb.Lerp(c, new Rgb(.08f, .07f, .07f), bib);
                    // A chestnut collar on the sides of the neck.
                    float collar = SmoothStep(.86f, .92f, v) * SmoothStep(.42f, .52f, top) * (1f - SmoothStep(.7f, .78f, top));
                    c = Rgb.Lerp(c, new Rgb(.55f, .3f, .15f), collar);
                }
                // Soft feathering: broad mottling and the faint scallops of single feathers.
                return c * (.93f + .1f * Fbm(u * 30f, v * 14f, 19)) * (.95f + .08f * Noise(u * 70f, v * 45f, 29));
            });
        }

        private static void Head(Canvas canvas, bool hen)
        {
            canvas.Paint((u, v) =>
            {
                float top = Top(u);
                Rgb c;
                if (!hen)
                {
                    // Grey crown; chestnut from behind the eye round the nape; white cheek; black bib and lores.
                    // The eye sits at top .58, v .66.
                    c = new Rgb(.82f, .82f, .81f);
                    c = Rgb.Lerp(c, new Rgb(.56f, .3f, .14f), SmoothStep(.55f, .6f, top) * (1f - SmoothStep(.6f, .68f, v)));
                    float crown = Math.Max(SmoothStep(.77f, .83f, top), SmoothStep(.6f, .65f, top) * SmoothStep(.6f, .68f, v));
                    c = Rgb.Lerp(c, new Rgb(.45f, .46f, .5f), crown);
                    // A small white spot just behind the eye.
                    float spot = SmoothStep(.59f, .61f, top) * (1f - SmoothStep(.65f, .67f, top)) * SmoothStep(.5f, .53f, v) * (1f - SmoothStep(.58f, .61f, v));
                    c = Rgb.Lerp(c, new Rgb(.9f, .89f, .86f), spot * .85f);
                    c = Rgb.Lerp(c, new Rgb(.52f, .32f, .18f), (1f - SmoothStep(.12f, .26f, v)) * SmoothStep(.5f, .6f, top));
                    float lore = SmoothStep(.66f, .72f, v) * SmoothStep(.53f, .56f, top) * (1f - SmoothStep(.62f, .66f, top));
                    c = Rgb.Lerp(c, new Rgb(.07f, .06f, .06f), lore);
                    float throat = Lerp(.26f, .38f, SmoothStep(.4f, .8f, v));
                    c = Rgb.Lerp(c, new Rgb(.08f, .07f, .07f), (1f - SmoothStep(throat - .05f, throat, top)) * SmoothStep(.22f, .3f, v));
                }
                else
                {
                    // Brown crown, buff stripe over the eye, a darker stripe through it, pale throat.
                    c = new Rgb(.68f, .63f, .56f);
                    c = Rgb.Lerp(c, new Rgb(.8f, .77f, .7f), 1f - SmoothStep(.26f, .34f, top));
                    c = Rgb.Lerp(c, new Rgb(.4f, .31f, .24f), SmoothStep(.53f, .56f, top) * (1f - SmoothStep(.6f, .63f, top)) * (1f - SmoothStep(.7f, .76f, v)));
                    c = Rgb.Lerp(c, new Rgb(.83f, .74f, .57f), SmoothStep(.62f, .65f, top) * (1f - SmoothStep(.7f, .73f, top)) * (1f - SmoothStep(.68f, .74f, v)));
                    c = Rgb.Lerp(c, new Rgb(.49f, .41f, .32f), SmoothStep(.72f, .76f, top));
                }
                return c * (.94f + .1f * Fbm(u * 34f, v * 10f, 23));
            });
        }

        /// <summary>One feather lying along the wing: dark down the middle, a pale edge, a rounded tip.</summary>
        private static void Feather(Canvas canvas, float start, float end, float centre, float half, Rgb middle, Rgb edge, float rim, int seed)
        {
            // The wing region is about 2.75 times as long as it is tall.
            const float aspect = 2.75f;
            canvas.Fill(start, centre - half, end, centre + half, (u, v) =>
            {
                if (u < start || u > end) return false;
                float tip = Clamp01((end - u) * aspect / (half * 1.6f));
                return Math.Abs(v - centre) < half * (float)Math.Sqrt(tip);
            }, (u, v) =>
            {
                float tip = Clamp01((end - u) * aspect / (half * 1.6f));
                float side = Math.Abs(v - centre) / Math.Max(half * (float)Math.Sqrt(tip), .001f);
                float pale = Math.Max(SmoothStep(1f - rim - .08f, 1f - rim, side), 1f - SmoothStep(.0f, rim * .9f, tip));
                Rgb c = Rgb.Lerp(middle, edge, pale);
                // A shaft down the middle and fine barbs.
                if (side < .07f && tip > .2f) c = c * 1.15f;
                return c * (.93f + .1f * Noise(u * 120f, v * 30f, seed));
            });
        }

        private static void Wing(Canvas canvas, bool hen)
        {
            canvas.Paint((u, v) => new Rgb(.24f, .17f, .12f));
            Rgb dark = new Rgb(.19f, .14f, .1f), pale = new Rgb(.56f, .46f, .34f);
            for (int k = 0; k < 5; k++)
                Feather(canvas, .34f, 1f - k * .035f, .1f + k * .065f, .085f, dark, pale, .24f, 31 + k);
            for (int k = 0; k < 4; k++)
                Feather(canvas, .3f, .8f - k * .03f, .34f + k * .06f, .1f, dark, pale, .28f, 41 + k);
            Rgb rufous = hen ? new Rgb(.7f, .57f, .4f) : new Rgb(.64f, .44f, .26f);
            for (int k = 0; k < 3; k++)
                Feather(canvas, .3f, .76f - k * .05f, .6f + k * .13f, .14f, new Rgb(.14f, .1f, .08f), rufous, .42f, 51 + k);
            // Greater coverts with pale tips: a second, fainter bar.
            for (int k = 0; k < 6; k++)
                Feather(canvas, .18f, .42f - (k % 2) * .02f, .08f + k * .16f, .1f, new Rgb(.2f, .14f, .1f), rufous, .45f, 61 + k);
            // The lesser coverts on the upper shoulder, blending into the coverts
            // round them, with the white tips of the median row a short bar behind.
            Rgb shoulder = hen ? new Rgb(.5f, .4f, .28f) : new Rgb(.54f, .32f, .17f);
            Rgb bar = hen ? new Rgb(.82f, .77f, .66f) : new Rgb(.9f, .88f, .84f);
            canvas.Fill(0f, .3f, .3f, 1f, (u, v) => u < .24f - .05f * (v - .5f) && v > .36f, (u, v) =>
            {
                float edge = .24f - .05f * (v - .5f) - u;
                float scallop = Frac(v * 7f + u * 3f);
                Rgb c = shoulder * (.88f + .18f * scallop * Noise(u * 60f, v * 20f, 71));
                // Soft where it meets the coverts below.
                c = Rgb.Lerp(new Rgb(.3f, .21f, .14f), c, SmoothStep(.36f, .5f, v));
                float white = (1f - SmoothStep(.025f, .045f, edge)) * SmoothStep(.46f, .54f, v) * (1f - SmoothStep(.86f, .93f, v));
                return Rgb.Lerp(c, bar * (.92f + .08f * Noise(u * 80f, v * 40f, 72)), white);
            });
        }

        private static void Tail(Canvas canvas)
        {
            canvas.Paint((u, v) => new Rgb(.26f, .19f, .14f));
            for (int k = 0; k < 4; k++)
            {
                float centre = .16f + k * .23f;
                canvas.Fill(centre - .2f, 0f, centre + .2f, 1f, (u, v) => Math.Abs(u - centre) < .17f, (u, v) =>
                {
                    float side = Math.Abs(u - centre) / .17f;
                    Rgb c = Rgb.Lerp(new Rgb(.22f, .16f, .12f), new Rgb(.52f, .43f, .32f), SmoothStep(.62f, .82f, side));
                    if (side < .08f) c = c * 1.15f;
                    return c * Lerp(1.05f, .85f, v) * (.93f + .1f * Noise(u * 50f, v * 70f, 81 + k));
                });
            }
        }
    }
}
