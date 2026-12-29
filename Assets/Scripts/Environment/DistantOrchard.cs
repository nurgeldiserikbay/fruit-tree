using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// Soft, round trees standing a little way off, between the fruit tree and
    /// the painted tree line, so the garden has depth: an orchard behind the
    /// tree in the meadow, blossom in the Japanese garden, slim firs in the
    /// mountains. In mist the fog turns them to pale shapes. One merged,
    /// texture-free mesh per theme (one draw call, no collider); every tree
    /// stands beyond the camera's orbit, so none can come between the player
    /// and the fruit.
    /// </summary>
    public static class DistantOrchard
    {
        public const float InnerRadius = 12f, OuterRadius = 19.5f;
        public const float Wind = .02f;
        private const float BrookClearance = 2.6f;

        private static readonly Color Bark = new Color(.34f, .26f, .2f);
        // The air between: far trees take on a little of the sky's pale blue.
        private static readonly Color Air = new Color(.62f, .72f, .76f);

        private enum Shape { Round, Tall }

        private readonly struct Kind
        {
            public readonly int Count;
            public readonly Color Leaves, Second;
            public readonly float SecondShare;
            public readonly Shape Shape;

            public Kind(int count, Color leaves, Color second, float secondShare, Shape shape)
            {
                Count = count;
                Leaves = leaves;
                Second = second;
                SecondShare = secondShare;
                Shape = shape;
            }
        }

        private static Kind For(EnvironmentTheme theme)
        {
            switch (theme)
            {
                case EnvironmentTheme.Park:
                    return new Kind(13, new Color(.33f, .53f, .25f), new Color(.42f, .58f, .27f), .3f, Shape.Round);
                case EnvironmentTheme.CityPark:
                    return new Kind(11, new Color(.34f, .51f, .28f), new Color(.40f, .55f, .30f), .3f, Shape.Round);
                case EnvironmentTheme.Mountains:
                    return new Kind(14, new Color(.22f, .40f, .27f), new Color(.30f, .47f, .27f), .25f, Shape.Tall);
                case EnvironmentTheme.JapaneseGarden:
                    // Some of the trees are in blossom.
                    return new Kind(11, new Color(.38f, .56f, .34f), new Color(.95f, .74f, .82f), .4f, Shape.Round);
                case EnvironmentTheme.ChineseGarden:
                    return new Kind(11, new Color(.45f, .60f, .31f), new Color(.36f, .53f, .29f), .4f, Shape.Round);
                case EnvironmentTheme.Lakeside:
                    return new Kind(10, new Color(.31f, .50f, .35f), new Color(.26f, .44f, .30f), .35f, Shape.Tall);
                case EnvironmentTheme.EveningGarden:
                    return new Kind(13, new Color(.30f, .44f, .29f), new Color(.36f, .48f, .30f), .3f, Shape.Round);
                default:
                    // The meadow: an old orchard of round fruit trees.
                    return new Kind(15, new Color(.35f, .55f, .24f), new Color(.43f, .60f, .26f), .3f, Shape.Round);
            }
        }

        /// <summary>True where a far tree would stand in the stream.</summary>
        public static bool Blocked(float x, float z)
        {
            Vector3 brook = Brook.CenterAt(x);
            return Mathf.Abs(z - brook.z) < Brook.WidthAt(x) * .5f + BrookClearance;
        }

        /// <summary>The trees for a theme; the same theme always gives the same garden.</summary>
        public static Mesh Create(EnvironmentTheme theme)
        {
            Kind kind = For(theme);
            var random = new System.Random(7100 + (int)theme * 31);
            var builder = new Builder();
            int placed = 0;
            for (int attempt = 0; placed < kind.Count && attempt < kind.Count * 6; attempt++)
            {
                float angle = (attempt + Between(random, -.3f, .3f)) * Mathf.PI * 2f / kind.Count +
                    (attempt / kind.Count) * .37f;
                float radius = Between(random, InnerRadius, OuterRadius);
                float x = Mathf.Cos(angle) * radius, z = Mathf.Sin(angle) * radius;
                if (Blocked(x, z)) continue;
                bool second = random.NextDouble() < kind.SecondShare;
                Color leaves = (second ? kind.Second : kind.Leaves) * Between(random, .9f, 1.08f);
                // A little of the air between, more for the farther trees.
                leaves = Color.Lerp(leaves, Air, Mathf.Lerp(.24f, .4f,
                    Mathf.InverseLerp(InnerRadius, OuterRadius, radius)));
                var root = new Vector3(x, GroundGenerator.HeightAt(x, z) - .05f, z);
                if (kind.Shape == Shape.Tall) TallTree(builder, root, leaves, random);
                else RoundTree(builder, root, leaves, random);
                placed++;
            }
            return builder.Build("Distant Orchard " + theme);
        }

        private static void RoundTree(Builder b, Vector3 root, Color leaves, System.Random random)
        {
            float height = Between(random, 1.3f, 1.8f);
            float crown = Between(random, 1.15f, 1.55f);
            b.Trunk(root, root + Vector3.up * (height + .2f), Between(random, .11f, .15f), Bark);
            Vector3 middle = root + Vector3.up * (height + crown * .35f);
            b.Puff(middle + Vector3.up * crown * .3f, crown * .72f, leaves * 1.06f, random);
            int around = 4;
            float turn = Between(random, 0f, Mathf.PI * 2f);
            for (int i = 0; i < around; i++)
            {
                float a = turn + i * Mathf.PI * 2f / around + Between(random, -.3f, .3f);
                Vector3 offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * crown * Between(random, .48f, .58f) +
                    Vector3.up * crown * Between(random, -.18f, .12f);
                b.Puff(middle + offset, crown * Between(random, .56f, .68f), leaves * Between(random, .9f, 1.02f), random);
            }
        }

        private static void TallTree(Builder b, Vector3 root, Color leaves, System.Random random)
        {
            // One tall, smooth crown, like a cypress or a poplar, with a soft tip.
            float height = Between(random, 3.6f, 4.8f);
            float width = Between(random, .62f, .82f);
            b.Trunk(root, root + Vector3.up * (height * .4f), Between(random, .08f, .11f), Bark);
            b.Puff(root + Vector3.up * (height * .55f), width, leaves, random, height * .45f / width / .86f);
            b.Puff(root + Vector3.up * (height * .86f), width * .55f, leaves * 1.08f, random, 1.3f);
        }

        private static float Between(System.Random random, float min, float max) =>
            min + (max - min) * (float)random.NextDouble();

        /// <summary>Plain vertex lists; uv.y carries how far the wind may bend each vertex.</summary>
        private sealed class Builder
        {
            private readonly List<Vector3> vertices = new List<Vector3>(4096);
            private readonly List<Vector3> normals = new List<Vector3>(4096);
            private readonly List<Color> colors = new List<Color>(4096);
            private readonly List<Vector2> uvs = new List<Vector2>(4096);
            private readonly List<int> triangles = new List<int>(8192);

            private static Vector3[] sphere;
            private static int[] sphereTriangles;

            private int Add(Vector3 position, Vector3 normal, Color color, float sway)
            {
                vertices.Add(position);
                normals.Add(normal);
                colors.Add(color);
                uvs.Add(new Vector2(.5f, sway));
                return vertices.Count - 1;
            }

            /// <summary>A six-sided trunk, narrowing upward, its top hidden in the crown.</summary>
            public void Trunk(Vector3 foot, Vector3 top, float radius, Color color)
            {
                const int sides = 6;
                int first = vertices.Count;
                for (int k = 0; k < sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    var round = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Add(foot + round * radius, round, color * .8f, 0f);
                    Add(top + round * radius * .6f, round, color, 0f);
                }
                for (int k = 0; k < sides; k++)
                {
                    int a0 = first + k * 2, a1 = a0 + 1;
                    int b0 = first + (k + 1) % sides * 2, b1 = b0 + 1;
                    triangles.Add(a0); triangles.Add(a1); triangles.Add(b0);
                    triangles.Add(b0); triangles.Add(a1); triangles.Add(b1);
                }
            }

            /// <summary>
            /// One lumpy ball of leaves, lit from above and darker underneath, its
            /// smooth normals rounding it in the sun like a painted puff.
            /// </summary>
            public void Puff(Vector3 centre, float radius, Color color, System.Random random, float stretch = 1f)
            {
                EnsureSphere();
                int first = vertices.Count;
                float phase = (float)random.NextDouble() * 10f;
                foreach (Vector3 unit in sphere)
                {
                    float lump = 1f + .11f * Mathf.Sin(unit.x * 5.1f + phase) * Mathf.Sin(unit.z * 4.3f + phase * .7f) +
                        .06f * Mathf.Sin(unit.y * 7f + phase * 1.3f);
                    Vector3 offset = unit * radius * lump;
                    offset.y *= stretch * .86f;
                    float up = unit.y * .5f + .5f;
                    Color shade = color * Mathf.Lerp(.62f, 1.1f, up);
                    shade.a = 1f;
                    Add(centre + offset, unit, shade, .25f + .5f * up);
                }
                foreach (int index in sphereTriangles) triangles.Add(first + index);
            }

            /// <summary>An icosahedron split twice: 162 points, 320 faces, round even against the sky.</summary>
            private static void EnsureSphere()
            {
                if (sphere != null) return;
                float t = (1f + Mathf.Sqrt(5f)) * .5f;
                var points = new List<Vector3>
                {
                    new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                    new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                    new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
                };
                for (int i = 0; i < points.Count; i++) points[i] = points[i].normalized;
                int[] faces =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                    1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                    4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
                };
                var middles = new Dictionary<long, int>();
                int Middle(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (middles.TryGetValue(key, out int found)) return found;
                    points.Add(((points[a] + points[b]) * .5f).normalized);
                    middles[key] = points.Count - 1;
                    return points.Count - 1;
                }
                for (int pass = 0; pass < 2; pass++)
                {
                    var split = new List<int>(faces.Length * 4);
                    for (int f = 0; f < faces.Length; f += 3)
                    {
                        int a = faces[f], b = faces[f + 1], c = faces[f + 2];
                        int ab = Middle(a, b), bc = Middle(b, c), ca = Middle(c, a);
                        split.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                    }
                    faces = split.ToArray();
                }
                sphere = points.ToArray();
                sphereTriangles = faces;
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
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
