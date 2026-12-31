using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// The meadow round the tree, as a real summer meadow: oxeye daisies,
    /// buttercups, corn poppies, cornflowers, red clover, pink campion, the
    /// white lace of wild carrot and nodding harebells, each on a thin, gently
    /// curved stem with real leaves at its foot, a few still in bud.
    /// The heads are painted flowers (Resources/Vegetation/Flowers/FlowerAtlas,
    /// made by the editor's FlowerAtlasPainter) on small domed or cupped cards
    /// turned up to the sky; stems and leaves are tinted through the vertices.
    /// One merged mesh, one draw call. The shared VertexLit shader bends each
    /// vertex in the wind as far as its vertex colour's alpha allows: stem
    /// feet hold still, heads sway.
    /// </summary>
    public static class Wildflowers
    {
        // From just outside the root flares to where flowers would only be specks.
        public const float InnerRadius = .8f, OuterRadius = 6.2f;
        /// <summary>GRAPHICS: HIGH and LOW.</summary>
        public const int FullCount = 1600, LowCount = 650;
        public const float Wind = .024f;
        public const int Seed = 5150;
        public const string AtlasResource = "Vegetation/Flowers/FlowerAtlas";
        /// <summary>Alpha below which the painted cards are cut away.</summary>
        public const float Cutoff = .45f;
        private const float BasketClearance = .6f, BrookClearance = .5f;

        public enum Kind { Daisy, Buttercup, Poppy, Cornflower, Clover, Campion, WildCarrot, Harebell }

        /// <summary>The atlas is a 4 x 3 grid; cell 0 is top left. Cells 0-6 are the heads, in <see cref="Kind"/> order.</summary>
        public const int Columns = 4, Rows = 3;
        public const int BellCell = 7, LeafCell = 8, TrefoilCell = 9, BudCell = 10, StemCell = 11;

        private static readonly Color StemColor = new Color(.32f, .5f, .2f);
        private static readonly Color GrassColor = new Color(.36f, .53f, .2f);

        /// <summary>Where a cell lies in the atlas, in UV.</summary>
        public static Rect CellRect(int cell) => new Rect((cell % Columns) / (float)Columns,
            (Rows - 1 - cell / Columns) / (float)Rows, 1f / Columns, 1f / Rows);

        /// <summary>True where nothing should grow: the roots, the basket, the stream.</summary>
        public static bool Blocked(float x, float z)
        {
            if (x * x + z * z < InnerRadius * InnerRadius) return true;
            float bx = x - HarvestBasket.Offset.x, bz = z - HarvestBasket.Offset.z;
            if (bx * bx + bz * bz < BasketClearance * BasketClearance) return true;
            Vector3 brook = Brook.CenterAt(x);
            return Mathf.Abs(z - brook.z) < Brook.WidthAt(x) * .5f + BrookClearance;
        }

        /// <summary>Builds <paramref name="count"/> flowers; the same count and seed always give the same meadow.</summary>
        public static Mesh Create(int count, int seed = Seed)
        {
            var random = new System.Random(seed);
            var builder = new Builder(count * 30);
            // Flowers grow in drifts of one kind, as in a real meadow, with a few strays between them.
            int patches = Mathf.Max(1, count / 26);
            var centers = new Vector2[patches];
            var kinds = new Kind[patches];
            var sizes = new float[patches];
            for (int p = 0; p < patches; p++)
            {
                // Golden-angle steps round the tree, so no side of the meadow is left bare.
                float angle = p * 2.399963f + (Next(random) - .5f) * .7f;
                // Spread over the whole meadow, a little thicker towards the tree.
                float radius = Mathf.Lerp(InnerRadius + .25f, OuterRadius - .4f, Mathf.Pow(Next(random), .85f));
                centers[p] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                kinds[p] = PickKind(Next(random));
                sizes[p] = Mathf.Lerp(.3f, .8f, Next(random));
            }
            int placed = 0;
            for (int attempt = 0; placed < count && attempt < count * 8; attempt++)
            {
                Vector2 at;
                Kind kind;
                float angle = Next(random) * Mathf.PI * 2f;
                if (Next(random) < .8f)
                {
                    int p = random.Next(patches);
                    // Thick in the middle of a patch, thinning out at its edge.
                    at = centers[p] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) *
                        (sizes[p] * Next(random));
                    kind = Next(random) < .9f ? kinds[p] : PickKind(Next(random));
                }
                else
                {
                    float radius = Mathf.Lerp(InnerRadius, OuterRadius, Mathf.Pow(Next(random), .75f));
                    at = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    kind = PickKind(Next(random));
                }
                if (at.sqrMagnitude > OuterRadius * OuterRadius || Blocked(at.x, at.y)) continue;
                AddFlower(builder, kind, at, random);
                placed++;
            }
            return builder.Build("Merged Wildflowers");
        }

        private static Kind PickKind(float roll)
        {
            if (roll < .22f) return Kind.Daisy;
            if (roll < .40f) return Kind.Buttercup;
            if (roll < .53f) return Kind.Clover;
            if (roll < .63f) return Kind.Poppy;
            if (roll < .73f) return Kind.Cornflower;
            if (roll < .82f) return Kind.Campion;
            if (roll < .91f) return Kind.WildCarrot;
            return Kind.Harebell;
        }

        private static float Next(System.Random random) => (float)random.NextDouble();

        private static float Between(System.Random random, float min, float max) =>
            min + (max - min) * (float)random.NextDouble();

        /// <summary>How one kind grows. Heads are a little larger than life (see <see cref="HeadScale"/>), so they still read from the orbit.</summary>
        private struct Habit
        {
            public float MinHeight, MaxHeight, MinRadius, MaxRadius, MinTilt, MaxTilt;
            // Lift of the card's centre, edge middles and corners, in head radii: domed or cupped.
            public float Dome, Edge, Corner;
            public float Stem, Bud, LeafLength, LeafWidth;
            public int Leaves;
            public bool Trefoils;
        }

        private const float HeadScale = 1.3f;

        private static Habit HabitOf(Kind kind)
        {
            switch (kind)
            {
                case Kind.Daisy:
                    return new Habit { MinHeight = .22f, MaxHeight = .38f, MinRadius = .028f, MaxRadius = .04f, MinTilt = 25f, MaxTilt = 60f,
                        Dome = .1f, Edge = -.03f, Corner = -.1f, Stem = .0016f, Bud = .12f, LeafLength = .09f, LeafWidth = .012f, Leaves = 2 };
                case Kind.Buttercup:
                    return new Habit { MinHeight = .14f, MaxHeight = .3f, MinRadius = .016f, MaxRadius = .021f, MinTilt = 15f, MaxTilt = 45f,
                        Dome = -.12f, Edge = .2f, Corner = .32f, Stem = .0013f, Bud = .1f, LeafLength = .03f, Trefoils = true, Leaves = 2 };
                case Kind.Poppy:
                    return new Habit { MinHeight = .26f, MaxHeight = .36f, MinRadius = .034f, MaxRadius = .048f, MinTilt = 20f, MaxTilt = 55f,
                        Dome = -.05f, Edge = .14f, Corner = .24f, Stem = .0019f, Bud = .3f, LeafLength = .1f, LeafWidth = .014f, Leaves = 2 };
                case Kind.Cornflower:
                    return new Habit { MinHeight = .25f, MaxHeight = .38f, MinRadius = .02f, MaxRadius = .026f, MinTilt = 25f, MaxTilt = 55f,
                        Dome = .06f, Edge = .02f, Corner = 0f, Stem = .0014f, Bud = .2f, LeafLength = .1f, LeafWidth = .007f, Leaves = 2 };
                case Kind.Clover:
                    return new Habit { MinHeight = .07f, MaxHeight = .15f, MinRadius = .015f, MaxRadius = .019f, MinTilt = 5f, MaxTilt = 30f,
                        Dome = .6f, Edge = .08f, Corner = -.04f, Stem = .0016f, LeafLength = .022f, Trefoils = true, Leaves = 3 };
                case Kind.Campion:
                    return new Habit { MinHeight = .2f, MaxHeight = .34f, MinRadius = .017f, MaxRadius = .023f, MinTilt = 30f, MaxTilt = 60f,
                        Dome = 0f, Edge = .06f, Corner = .08f, Stem = .0018f, Bud = .2f, LeafLength = .08f, LeafWidth = .015f, Leaves = 2 };
                case Kind.WildCarrot:
                    return new Habit { MinHeight = .28f, MaxHeight = .4f, MinRadius = .036f, MaxRadius = .05f, MinTilt = 0f, MaxTilt = 18f,
                        Dome = .06f, Edge = 0f, Corner = -.05f, Stem = .002f, LeafLength = .1f, LeafWidth = .011f, Leaves = 2 };
                default:
                    return new Habit { MinHeight = .18f, MaxHeight = .3f, Stem = .0011f, LeafLength = .07f, LeafWidth = .005f, Leaves = 1 };
            }
        }

        private static void AddFlower(Builder b, Kind kind, Vector2 at, System.Random random)
        {
            Habit habit = HabitOf(kind);
            var root = new Vector3(at.x, GroundGenerator.HeightAt(at.x, at.y) - .01f, at.y);
            Vector3 outward = new Vector3(at.x, 0f, at.y).normalized;
            // Heads turn outward, towards wherever the camera circles, give or take.
            Vector3 facing = Quaternion.Euler(0f, Between(random, -50f, 50f), 0f) * outward;
            Vector3 across = new Vector3(-facing.z, 0f, facing.x);
            float height = Between(random, habit.MinHeight, habit.MaxHeight);
            float shade = Between(random, .88f, 1.06f);
            var tint = new Color(shade, shade * Between(random, .98f, 1.02f), shade * Between(random, .96f, 1.02f));
            bool bud = Next(random) < habit.Bud;
            bool nodding = bud && kind == Kind.Poppy;
            if (nodding) height *= .9f;
            Vector3 head = root + Vector3.up * height +
                facing * (height * Between(random, .03f, .18f)) + across * (height * Between(random, -.1f, .1f));
            Vector3 bend = across * (height * Between(random, -.06f, .06f)) + facing * (height * Between(random, 0f, .05f));
            b.Stem(root, head, bend, habit.Stem, across, StemColor * shade);

            // Leaves at the foot: lance leaves, or clover leaves for clover and buttercups.
            int leaves = Mathf.Max(1, habit.Leaves - (random.Next(2) == 0 ? 1 : 0));
            for (int i = 0; i < leaves; i++)
            {
                float turn = i * 2.4f + Between(random, -.5f, .5f);
                var out2 = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                Color leafTint = tint * Between(random, .86f, 1.08f);
                if (habit.Trefoils)
                {
                    float size = habit.LeafLength * Between(random, .75f, 1.15f);
                    Vector3 stalkTop = root + out2 * Between(random, .01f, .035f) + Vector3.up * Between(random, .02f, .05f);
                    Vector3 lean = (Vector3.up + out2 * Between(random, .3f, .8f)).normalized;
                    b.Card(stalkTop, lean, out2, size, CellRect(TrefoilCell), leafTint, .15f);
                }
                else
                {
                    float length = habit.LeafLength * Between(random, .7f, 1.2f);
                    b.Leaf(root, out2, length, habit.LeafWidth * Between(random, .85f, 1.15f), length * Between(random, .3f, .7f), leafTint);
                }
            }
            // Every fifth flower also stands in a few blades of longer grass.
            if (random.Next(5) == 0)
                for (int i = 0; i < 3; i++)
                {
                    float turn = i * 2.1f + Between(random, -.6f, .6f);
                    var out2 = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                    Vector3 tip = root + out2 * Between(random, .03f, .09f) + Vector3.up * Between(random, .12f, .24f);
                    b.Blade(root + out2 * .015f, tip, Between(random, .004f, .007f), GrassColor * Between(random, .85f, 1.12f));
                }

            if (kind == Kind.Harebell)
            {
                // Two or three bells nod from short stalks at the top of the stem.
                int bells = 1 + random.Next(3);
                for (int i = 0; i < bells; i++)
                {
                    Vector3 attach = head - Vector3.up * (.022f * i) + across * ((i % 2 == 0 ? 1f : -1f) * .006f * i);
                    Vector3 hangFrom = attach + facing * Between(random, .008f, .014f) + across * Between(random, -.006f, .006f);
                    b.Stem(attach, hangFrom, Vector3.up * .004f, .0008f, across, StemColor * shade);
                    Vector3 opening = (Vector3.down * .8f + facing * .55f + across * Between(random, -.3f, .3f)).normalized;
                    b.Bell(hangFrom, opening, Between(random, .02f, .026f) * HeadScale, Between(random, .01f, .013f) * HeadScale, tint);
                }
                return;
            }
            if (bud)
            {
                Rect cell = CellRect(BudCell);
                int quarter = kind == Kind.Poppy ? 1 : kind == Kind.Cornflower ? 2 : kind == Kind.Campion ? 3 : 0;
                var part = new Rect(cell.x + (quarter % 2) * cell.width * .5f, cell.y + (quarter < 2 ? cell.height * .5f : 0f),
                    cell.width * .5f, cell.height * .5f);
                float size = (kind == Kind.Poppy ? .05f : kind == Kind.Daisy || kind == Kind.Buttercup ? .026f : .036f) * HeadScale;
                b.Cross(head, size, nodding, part, tint, Between(random, 0f, 180f));
                return;
            }
            float tilt = Between(random, habit.MinTilt, habit.MaxTilt) * Mathf.Deg2Rad;
            Vector3 normal = (Vector3.up * Mathf.Cos(tilt) + facing * Mathf.Sin(tilt)).normalized;
            b.Head(head, normal, Between(random, 0f, Mathf.PI * 2f), Between(random, habit.MinRadius, habit.MaxRadius) * HeadScale,
                Inset(CellRect((int)kind)), habit.Dome, habit.Edge, habit.Corner, random.Next(2) == 0, tint);
        }

        /// <summary>Half a texel in from the cell's edge, so a neighbour never bleeds in.</summary>
        private static Rect Inset(Rect r) => new Rect(r.x + .0006f, r.y + .0008f, r.width - .0012f, r.height - .0016f);

        /// <summary>Plain vertex lists; the colour's alpha carries how far the wind may bend each vertex.</summary>
        private sealed class Builder
        {
            private readonly List<Vector3> vertices;
            private readonly List<Vector3> normals;
            private readonly List<Color> colors;
            private readonly List<Vector2> uvs;
            private readonly List<int> triangles;

            public Builder(int capacity)
            {
                vertices = new List<Vector3>(capacity);
                normals = new List<Vector3>(capacity);
                colors = new List<Color>(capacity);
                uvs = new List<Vector2>(capacity);
                triangles = new List<int>(capacity * 2);
            }

            private int Add(Vector3 position, Vector3 normal, Color color, float sway, Vector2 uv)
            {
                color.a = sway;
                vertices.Add(position);
                normals.Add(normal);
                colors.Add(color);
                uvs.Add(uv);
                return vertices.Count - 1;
            }

            private void Tri(int a, int b, int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }

            /// <summary>A thin ribbon from the ground to the head, gently bowed; the material draws both sides.</summary>
            public void Stem(Vector3 root, Vector3 head, Vector3 bend, float width, Vector3 across, Color color)
            {
                Rect cell = CellRect(StemCell);
                float left = cell.x + cell.width * .2f, right = cell.x + cell.width * .8f;
                Vector3 middle = (root + head) * .5f + bend;
                Vector3 normal = Vector3.Cross(across, head - root).normalized;
                int a = Add(root - across * width, normal, color * .8f, 0f, new Vector2(left, cell.y + cell.height * .12f));
                int b = Add(root + across * width, normal, color * .8f, 0f, new Vector2(right, cell.y + cell.height * .12f));
                int c = Add(middle - across * width * .85f, normal, color * .92f, .35f, new Vector2(left, cell.y + cell.height * .5f));
                int d = Add(middle + across * width * .85f, normal, color * .92f, .35f, new Vector2(right, cell.y + cell.height * .5f));
                int e = Add(head - across * width * .7f, normal, color, 1f, new Vector2(left, cell.y + cell.height * .88f));
                int f = Add(head + across * width * .7f, normal, color, 1f, new Vector2(right, cell.y + cell.height * .88f));
                Tri(a, c, b); Tri(b, c, d);
                Tri(c, e, d); Tri(d, e, f);
            }

            /// <summary>One narrow blade of grass by the stem.</summary>
            public void Blade(Vector3 root, Vector3 tip, float width, Color color)
            {
                Rect cell = CellRect(StemCell);
                Vector3 up = tip - root;
                Vector3 side = Vector3.Cross(up, Vector3.up);
                side = side.sqrMagnitude < 1e-6f ? Vector3.right : side.normalized;
                Vector3 normal = Vector3.Cross(side, up).normalized;
                int a = Add(root - side * width, normal, color * .78f, 0f, new Vector2(cell.x + cell.width * .2f, cell.y + cell.height * .12f));
                int b = Add(root + side * width, normal, color * .78f, 0f, new Vector2(cell.x + cell.width * .8f, cell.y + cell.height * .12f));
                int c = Add(tip, normal, color * 1.1f, .45f, new Vector2(cell.x + cell.width * .5f, cell.y + cell.height * .88f));
                Tri(a, c, b);
            }

            /// <summary>A painted lance leaf rising from the stem's foot and arching out.</summary>
            public void Leaf(Vector3 root, Vector3 outward, float length, float halfWidth, float rise, Color color)
            {
                Rect cell = CellRect(LeafCell);
                // The painted leaf fills the middle third of its cell's width.
                float left = cell.x + cell.width * .34f, right = cell.x + cell.width * .66f;
                Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
                Vector3 middle = root + outward * (length * .45f) + Vector3.up * rise;
                Vector3 tip = root + outward * length + Vector3.up * (rise * .55f);
                Vector3 lower = Vector3.Cross(middle - root, side).normalized;
                Vector3 upper = Vector3.Cross(tip - middle, side).normalized;
                if (lower.y < 0f) lower = -lower;
                if (upper.y < 0f) upper = -upper;
                int a = Add(root - side * halfWidth, lower, color * .82f, 0f, new Vector2(left, cell.y + cell.height * .01f));
                int b = Add(root + side * halfWidth, lower, color * .82f, 0f, new Vector2(right, cell.y + cell.height * .01f));
                int c = Add(middle - side * halfWidth, (lower + upper).normalized, color, .15f, new Vector2(left, cell.y + cell.height * .47f));
                int d = Add(middle + side * halfWidth, (lower + upper).normalized, color, .15f, new Vector2(right, cell.y + cell.height * .47f));
                int e = Add(tip - side * halfWidth, upper, color * 1.04f, .3f, new Vector2(left, cell.y + cell.height * .99f));
                int f = Add(tip + side * halfWidth, upper, color * 1.04f, .3f, new Vector2(right, cell.y + cell.height * .99f));
                Tri(a, c, b); Tri(b, c, d);
                Tri(c, e, d); Tri(d, e, f);
            }

            /// <summary>A flat painted card, e.g. a clover leaf held up on its stalk.</summary>
            public void Card(Vector3 centre, Vector3 normal, Vector3 toward, float halfSize, Rect uv, Color color, float sway)
            {
                Vector3 u = Vector3.Cross(normal, toward).normalized;
                Vector3 v = Vector3.Cross(u, normal);
                int a = Add(centre - u * halfSize - v * halfSize, normal, color, sway, new Vector2(uv.xMin, uv.yMin));
                int b = Add(centre + u * halfSize - v * halfSize, normal, color, sway, new Vector2(uv.xMax, uv.yMin));
                int c = Add(centre - u * halfSize + v * halfSize, normal, color, sway, new Vector2(uv.xMin, uv.yMax));
                int d = Add(centre + u * halfSize + v * halfSize, normal, color, sway, new Vector2(uv.xMax, uv.yMax));
                Tri(a, c, b); Tri(b, c, d);
            }

            /// <summary>
            /// A painted flower head on a 3 x 3 card, lifted in the middle (a domed
            /// disc) or at the rim (a cup), its normals following the shape.
            /// </summary>
            public void Head(Vector3 centre, Vector3 normal, float spin, float radius, Rect uv,
                float dome, float edge, float corner, bool mirror, Color color)
            {
                Vector3 baseU = Vector3.Cross(normal, Mathf.Abs(normal.y) > .95f ? Vector3.forward : Vector3.up).normalized;
                Vector3 baseV = Vector3.Cross(normal, baseU);
                Vector3 u = baseU * Mathf.Cos(spin) + baseV * Mathf.Sin(spin);
                Vector3 v = Vector3.Cross(normal, u) * (mirror ? -1f : 1f);
                int first = vertices.Count;
                for (int j = -1; j <= 1; j++)
                    for (int i = -1; i <= 1; i++)
                    {
                        float lift = i == 0 && j == 0 ? dome : i == 0 || j == 0 ? edge : corner;
                        Vector3 outward = u * i + v * j;
                        Vector3 n = i == 0 && j == 0 ? normal :
                            (normal + outward.normalized * ((dome - lift) * 1.2f)).normalized;
                        Add(centre + outward * radius + normal * (lift * radius), n, color, 1f,
                            new Vector2(uv.x + (i + 1) * .5f * uv.width, uv.y + (j + 1) * .5f * uv.height));
                    }
                for (int j = 0; j < 2; j++)
                    for (int i = 0; i < 2; i++)
                    {
                        int a = first + j * 3 + i;
                        Tri(a, a + 3, a + 1);
                        Tri(a + 1, a + 3, a + 4);
                    }
            }

            /// <summary>A bud on two crossed cards; a poppy's hangs from the top of its stalk.</summary>
            public void Cross(Vector3 anchor, float size, bool hanging, Rect uv, Color color, float spin)
            {
                for (int k = 0; k < 2; k++)
                {
                    Vector3 side = Quaternion.Euler(0f, spin + k * 90f, 0f) * Vector3.right;
                    Vector3 normal = Vector3.Cross(side, Vector3.up);
                    // An upright bud's painted stalk overlaps the real stem's end.
                    Vector3 bottom = hanging ? anchor - Vector3.up * size : anchor - Vector3.up * (size * .36f);
                    Vector3 top = bottom + Vector3.up * size;
                    float half = size * .5f;
                    int a = Add(bottom - side * half, normal, color, 1f, new Vector2(uv.xMin, uv.yMin));
                    int b = Add(bottom + side * half, normal, color, 1f, new Vector2(uv.xMax, uv.yMin));
                    int c = Add(top - side * half, normal, color, 1f, new Vector2(uv.xMin, uv.yMax));
                    int d = Add(top + side * half, normal, color, 1f, new Vector2(uv.xMax, uv.yMax));
                    Tri(a, c, b); Tri(b, c, d);
                }
            }

            /// <summary>A harebell: a closed top, a waist and a flared lip cut into five points by the painting.</summary>
            public void Bell(Vector3 top, Vector3 opening, float length, float radius, Color color)
            {
                Rect cell = CellRect(BellCell);
                Vector3 u = Vector3.Cross(opening, Mathf.Abs(opening.y) > .95f ? Vector3.forward : Vector3.up).normalized;
                Vector3 v = Vector3.Cross(opening, u);
                const int sides = 6;
                int apex = Add(top, -opening, color * .8f, 1f, new Vector2(cell.x + cell.width * .5f, cell.y + cell.height * .01f));
                float[] along = { .08f, .55f, 1f }, width = { .28f, .8f, 1f }, height = { .06f, .55f, .985f };
                int first = vertices.Count;
                for (int ring = 0; ring < 3; ring++)
                    for (int s = 0; s <= sides; s++)
                    {
                        float angle = s * Mathf.PI * 2f / sides;
                        Vector3 round = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                        Add(top + opening * (length * along[ring]) + round * (radius * width[ring]),
                            (round + opening * .25f).normalized, color, 1f,
                            new Vector2(cell.x + cell.width * s / sides, cell.y + cell.height * height[ring]));
                    }
                for (int s = 0; s < sides; s++) Tri(apex, first + s + 1, first + s);
                for (int ring = 0; ring < 2; ring++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = first + ring * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                        Tri(a, b, c);
                        Tri(b, d, c);
                    }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetColors(colors);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
