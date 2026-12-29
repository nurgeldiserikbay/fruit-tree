using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// Patches of meadow flowers round the tree, as in a picture book:
    /// daisies, buttercups, bluebells, pink campion and taller cosmos, each on
    /// its own stem with a few leaves at its foot. One merged, texture-free mesh (one draw
    /// call); the heads sway in the wind through the shared VertexLit shader.
    /// </summary>
    public static class Wildflowers
    {
        // From just outside the root flares to where flowers would only be specks.
        public const float InnerRadius = .8f, OuterRadius = 6.2f;
        /// <summary>GRAPHICS: HIGH and LOW.</summary>
        public const int FullCount = 700, LowCount = 300;
        public const float Wind = .024f;
        public const int Seed = 5150;
        private const float BasketClearance = .6f, BrookClearance = .5f;

        public enum Kind { Daisy, Buttercup, Bluebell, Campion, Cosmos }

        private static readonly Color DaisyPetal = new Color(.97f, .96f, .91f);
        private static readonly Color DaisyHeart = new Color(1f, .76f, .16f);
        private static readonly Color ButtercupPetal = new Color(1f, .80f, .18f);
        private static readonly Color ButtercupHeart = new Color(.93f, .62f, .12f);
        private static readonly Color CampionPetal = new Color(.95f, .55f, .73f);
        private static readonly Color CampionHeart = new Color(.99f, .90f, .92f);
        private static readonly Color CosmosPetal = new Color(.94f, .50f, .74f);
        private static readonly Color CosmosHeart = new Color(1f, .80f, .26f);
        private static readonly Color BellColor = new Color(.45f, .50f, .96f);
        private static readonly Color StemColor = new Color(.35f, .55f, .24f);
        private static readonly Color LeafColor = new Color(.33f, .53f, .23f);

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
            var builder = new Builder(count * 48);
            // Flowers grow in patches of one kind, with a few strays between them.
            int patches = Mathf.Max(1, count / 16);
            var centers = new Vector2[patches];
            var kinds = new Kind[patches];
            var sizes = new float[patches];
            for (int p = 0; p < patches; p++)
            {
                float angle = Next(random) * Mathf.PI * 2f;
                // More patches close to the tree, where the camera looks down at the grass.
                float radius = Mathf.Lerp(InnerRadius + .25f, OuterRadius - .5f, Mathf.Pow(Next(random), 1.35f));
                centers[p] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                kinds[p] = PickKind(Next(random));
                sizes[p] = Mathf.Lerp(.35f, .75f, Next(random));
            }
            int placed = 0;
            for (int attempt = 0; placed < count && attempt < count * 8; attempt++)
            {
                Vector2 at;
                Kind kind;
                float angle = Next(random) * Mathf.PI * 2f;
                if (Next(random) < .86f)
                {
                    int p = random.Next(patches);
                    // Thick in the middle of a patch, thinning out at its edge.
                    at = centers[p] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) *
                        (sizes[p] * Next(random));
                    kind = Next(random) < .85f ? kinds[p] : PickKind(Next(random));
                }
                else
                {
                    float radius = Mathf.Lerp(InnerRadius, OuterRadius, Mathf.Pow(Next(random), 1.4f));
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
            if (roll < .31f) return Kind.Daisy;
            if (roll < .50f) return Kind.Buttercup;
            if (roll < .68f) return Kind.Bluebell;
            if (roll < .84f) return Kind.Campion;
            return Kind.Cosmos;
        }

        private static float Next(System.Random random) => (float)random.NextDouble();

        private static float Between(System.Random random, float min, float max) =>
            min + (max - min) * (float)random.NextDouble();

        private static void AddFlower(Builder b, Kind kind, Vector2 at, System.Random random)
        {
            var root = new Vector3(at.x, GroundGenerator.HeightAt(at.x, at.y) - .01f, at.y);
            Vector3 outward = new Vector3(at.x, 0f, at.y).normalized;
            // Heads turn outward, towards wherever the camera circles, give or take.
            Vector3 facing = Quaternion.Euler(0f, Between(random, -35f, 35f), 0f) * outward;
            Vector3 across = new Vector3(-facing.z, 0f, facing.x);
            float height = kind == Kind.Daisy ? Between(random, .17f, .33f) :
                kind == Kind.Cosmos ? Between(random, .26f, .42f) :
                kind == Kind.Buttercup ? Between(random, .12f, .24f) :
                kind == Kind.Bluebell ? Between(random, .15f, .26f) : Between(random, .14f, .26f);
            Vector3 head = root + Vector3.up * height +
                facing * (height * Between(random, .04f, .2f)) + across * (height * Between(random, -.12f, .12f));
            float shade = Between(random, .86f, 1.1f);
            b.Stem(root, head, .0042f, across, StemColor * shade);
            // Two leaves at the foot; every third flower also stands in a tuft of long grass.
            int leaves = random.Next(3) == 0 ? 6 : 2;
            for (int i = 0; i < leaves; i++)
            {
                float turn = i * 2.4f + Between(random, -.5f, .5f);
                Vector3 out2 = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                bool grass = i >= 2;
                Vector3 tip = root + out2 * Between(random, .03f, grass ? .09f : .07f) +
                    Vector3.up * (grass ? Between(random, .14f, .26f) : Between(random, .05f, .11f));
                b.Blade(root + out2 * (grass ? .02f : 0f), tip, Between(random, .009f, .016f),
                    (grass ? StemColor : LeafColor) * Between(random, .85f, 1.12f));
            }
            // Heads tilt up and outward, so they read as round flowers, not lines.
            float tilt = Between(random, 30f, 55f) * Mathf.Deg2Rad;
            Vector3 normal = (Vector3.up * Mathf.Cos(tilt) + facing * Mathf.Sin(tilt)).normalized;
            float spin = Between(random, 0f, Mathf.PI * 2f);
            switch (kind)
            {
                case Kind.Daisy:
                    // A touch larger than life, as in a picture book, so they read from the orbit.
                    b.Head(head, normal, 8, Between(random, .052f, .074f), .8f, 0f, spin,
                        DaisyPetal * shade, DaisyHeart, .3f);
                    break;
                case Kind.Buttercup:
                    b.Head(head, normal, 5, Between(random, .036f, .048f), .98f, .3f, spin,
                        ButtercupPetal * shade, ButtercupHeart, .26f);
                    break;
                case Kind.Campion:
                    b.Head(head, normal, 5, Between(random, .04f, .054f), .9f, .12f, spin,
                        CampionPetal * shade, CampionHeart, .2f);
                    break;
                case Kind.Cosmos:
                    // Broad pink petals round a golden heart, standing above the rest.
                    b.Head(head, normal, 8, Between(random, .062f, .084f), .92f, .08f, spin,
                        CosmosPetal * shade, CosmosHeart, .24f);
                    break;
                default:
                    // Three or four bells nod from one side of the stem.
                    int bells = 3 + random.Next(2);
                    for (int i = 0; i < bells; i++)
                    {
                        Vector3 hang = head - Vector3.up * (.024f * i) + facing * (.012f * i) +
                            across * ((i % 2 == 0 ? 1f : -1f) * .009f);
                        Vector3 opening = (Vector3.down * .75f + facing * .55f +
                            across * Between(random, -.25f, .25f)).normalized;
                        b.Bell(hang, opening, Between(random, .029f, .037f), Between(random, .014f, .018f),
                            BellColor * shade);
                    }
                    break;
            }
        }

        /// <summary>Plain vertex lists; uv.y carries how far the wind may bend each vertex.</summary>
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

            private int Add(Vector3 position, Vector3 normal, Color color, float sway)
            {
                vertices.Add(position);
                normals.Add(normal);
                colors.Add(color);
                uvs.Add(new Vector2(.5f, sway));
                return vertices.Count - 1;
            }

            private void Tri(int a, int b, int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
            }

            /// <summary>A thin ribbon from the ground to the head; the material draws both sides.</summary>
            public void Stem(Vector3 root, Vector3 head, float width, Vector3 across, Color color)
            {
                Vector3 normal = Vector3.Cross(across, head - root).normalized;
                int a = Add(root - across * width, normal, color * .8f, 0f);
                int b = Add(root + across * width, normal, color * .8f, 0f);
                int c = Add(head - across * width * .7f, normal, color, 1f);
                int d = Add(head + across * width * .7f, normal, color, 1f);
                Tri(a, c, b);
                Tri(b, c, d);
            }

            /// <summary>One narrow leaf rising from the foot of the stem.</summary>
            public void Blade(Vector3 root, Vector3 tip, float width, Color color)
            {
                Vector3 up = tip - root;
                Vector3 side = Vector3.Cross(up, Vector3.up);
                side = side.sqrMagnitude < 1e-6f ? Vector3.right : side.normalized;
                Vector3 normal = Vector3.Cross(side, up).normalized;
                int a = Add(root - side * width, normal, color * .78f, 0f);
                int b = Add(root + side * width, normal, color * .78f, 0f);
                int c = Add(tip, normal, color * 1.1f, .45f);
                Tri(a, c, b);
            }

            /// <summary>A ring of kite-shaped petals round a raised heart.</summary>
            public void Head(Vector3 centre, Vector3 normal, int petals, float radius, float petalWidth,
                float cup, float spin, Color petal, Color heart, float heartRadius)
            {
                Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) > .95f ? Vector3.forward : Vector3.up).normalized;
                Vector3 v = Vector3.Cross(normal, u);
                float half = Mathf.PI / petals * petalWidth;
                Vector3 Around(float angle, float distance, float lift) =>
                    centre + (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * distance + normal * lift;
                Color tip = Color.Lerp(petal, Color.white, .12f);
                for (int k = 0; k < petals; k++)
                {
                    float angle = spin + k * Mathf.PI * 2f / petals;
                    int b0 = Add(Around(angle, radius * heartRadius * .7f, 0f), normal, petal * .9f, 1f);
                    int l = Add(Around(angle - half, radius * .62f, radius * cup * .6f), normal, petal, 1f);
                    int t = Add(Around(angle, radius, radius * cup), normal, tip, 1f);
                    int r = Add(Around(angle + half, radius * .62f, radius * cup * .6f), normal, petal, 1f);
                    Tri(b0, l, r);
                    Tri(l, t, r);
                }
                // The heart sits a touch above the petals so it never flickers into them.
                int middle = Add(centre + normal * (radius * .1f), normal, heart * 1.05f, 1f);
                const int heartSides = 6;
                int first = vertices.Count;
                for (int k = 0; k < heartSides; k++)
                {
                    float angle = spin + k * Mathf.PI * 2f / heartSides;
                    Add(Around(angle, radius * heartRadius, radius * .06f), normal, heart * .88f, 1f);
                }
                for (int k = 0; k < heartSides; k++)
                    Tri(middle, first + k, first + (k + 1) % heartSides);
            }

            /// <summary>A small hanging bell: a cone open at the bottom.</summary>
            public void Bell(Vector3 top, Vector3 opening, float length, float radius, Color color)
            {
                Vector3 u = Vector3.Cross(opening, Mathf.Abs(opening.y) > .95f ? Vector3.forward : Vector3.up).normalized;
                Vector3 v = Vector3.Cross(opening, u);
                int apex = Add(top, -opening, color * .72f, 1f);
                const int sides = 6;
                int first = vertices.Count;
                for (int k = 0; k < sides; k++)
                {
                    float angle = k * Mathf.PI * 2f / sides;
                    Vector3 round = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                    Add(top + opening * length + round * radius, (round + opening * .3f).normalized,
                        Color.Lerp(color, Color.white, .18f), 1f);
                }
                for (int k = 0; k < sides; k++)
                    Tri(apex, first + k, first + (k + 1) % sides);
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
