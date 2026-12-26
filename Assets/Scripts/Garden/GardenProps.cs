using System.Collections.Generic;
using UnityEngine;

namespace FruitTree.Garden
{
    /// <summary>
    /// The little things that make a patch of soil a cared-for garden bed,
    /// built in code for the Wildlife shader (vertex colour, soft light, dims
    /// with the weather and the night): a ring of short upright logs edging the
    /// soil, and the small watering can that does the watering. Both also give
    /// the eye a sense of size, so a sprout reads as a sprout.
    /// </summary>
    public static class GardenProps
    {
        /// <summary>Centre line of the log ring; the soil reaches about .69 m.</summary>
        public const float BorderRadius = .735f;
        public const float LogRadius = .034f;

        // The can, in its own space: base on the ground, +y up, +z the spout side.
        public const float CanRadius = .085f, CanHeight = .17f;
        public static readonly Vector3 SpoutBase = new Vector3(0f, .04f, .06f);
        public static readonly Vector3 SpoutTip = new Vector3(0f, .225f, .235f);
        public const float RoseLength = .032f;

        /// <summary>The centre of the rose, where the water leaves the can.</summary>
        public static Vector3 RoseLocal => SpoutTip + SpoutDirection * RoseLength;
        public static Vector3 SpoutDirection => (SpoutTip - SpoutBase).normalized;

        // Weathered, light wood: dark bark reads as black posts in the evening light.
        private static readonly Color BarkDark = new Color(.50f, .40f, .29f);
        private static readonly Color BarkLight = new Color(.66f, .55f, .41f);
        private static readonly Color CutDark = new Color(.86f, .75f, .56f);
        private static readonly Color CutLight = new Color(.96f, .88f, .70f);
        private static readonly Color CanBody = new Color(.42f, .62f, .60f);
        private static readonly Color CanShade = new Color(.31f, .47f, .46f);
        private static readonly Color CanTop = new Color(.50f, .70f, .67f);
        private static readonly Color Brass = new Color(.80f, .67f, .38f);
        private static readonly Color Opening = new Color(.08f, .11f, .11f);

        /// <summary>A ring of short logs standing round the soil, each a little different.</summary>
        public static Mesh BuildBorder(int seed = 31)
        {
            var b = new MeshBuilder();
            var rng = new System.Random(seed);
            float Rand() => (float)rng.NextDouble();
            int count = Mathf.RoundToInt(2f * Mathf.PI * BorderRadius / (LogRadius * 2.1f));
            for (int i = 0; i < count; i++)
            {
                float angle = (i + (Rand() - .5f) * .25f) * Mathf.PI * 2f / count;
                var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var along = new Vector3(-outward.z, 0f, outward.x);
                float height = .045f + Rand() * .04f;
                // Sunk a little into the lawn, leaning slightly as hand-set logs do.
                Vector3 root = outward * BorderRadius + Vector3.down * .03f;
                Vector3 axis = (Vector3.up + outward * (Rand() * .14f) + along * ((Rand() - .5f) * .1f)).normalized *
                    (height + .03f);
                float shade = Rand();
                b.Cylinder(root, axis, LogRadius * (.85f + Rand() * .3f), 9,
                    Color.Lerp(BarkDark, BarkLight, shade), Color.Lerp(CutDark, CutLight, Rand()), true);
            }
            return b.Build("Garden Border");
        }

        /// <summary>A small watering can: round body, long spout with a rose, a handle at the back.</summary>
        public static Mesh BuildWateringCan()
        {
            var b = new MeshBuilder();
            b.Cylinder(Vector3.zero, Vector3.up * CanHeight, CanRadius, 16, CanBody, CanTop, true);
            // The filling hole near the back of the top.
            b.Disc(new Vector3(0f, CanHeight + .0015f, -.03f), Vector3.up, .028f, 12, Opening);
            // A rim round the top edge.
            b.Tube(new[] { Vector3.up * (CanHeight - .006f), Vector3.up * (CanHeight + .004f) },
                CanRadius + .004f, CanRadius + .004f, 16, CanShade);
            // Spout, rising from low on the front, narrowing towards the rose.
            b.Tube(new[] { SpoutBase, SpoutTip }, .017f, .010f, 8, CanBody);
            // The rose: a short cone opening outwards, its face full of little holes.
            Vector3 roseEnd = RoseLocal;
            b.Tube(new[] { SpoutTip - SpoutDirection * .004f, roseEnd }, .011f, .027f, 10, Brass);
            b.Disc(roseEnd, SpoutDirection, .027f, 10, Color.Lerp(Brass, Opening, .35f));
            // Handle: a loop on the back, from near the top down to the middle.
            var handle = new List<Vector3>();
            var centre = new Vector3(0f, .105f, -CanRadius);
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.Lerp(78f, -78f, i / 10f) * Mathf.Deg2Rad;
                handle.Add(centre + new Vector3(0f, Mathf.Sin(a) * .058f, -Mathf.Cos(a) * .05f + .006f));
            }
            b.Tube(handle.ToArray(), .009f, .009f, 7, CanShade);
            return b.Build("Watering Can");
        }

        /// <summary>Vertex-coloured mesh pieces. Colour alpha stays 0: the Wildlife shader flaps only wings.</summary>
        private sealed class MeshBuilder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Color> colors = new List<Color>();
            private readonly List<int> triangles = new List<int>();

            private int Add(Vector3 position, Color color)
            {
                vertices.Add(position);
                color.a = 0f;
                colors.Add(color);
                return vertices.Count - 1;
            }

            private static void Basis(Vector3 axis, out Vector3 u, out Vector3 v)
            {
                Vector3 up = axis.normalized;
                Vector3 helper = Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right;
                u = Vector3.Cross(up, helper).normalized;
                v = Vector3.Cross(up, u);
            }

            /// <summary>A closed-top cylinder; the top is a flat cut face of its own colour.</summary>
            public void Cylinder(Vector3 bottom, Vector3 axis, float radius, int sides, Color side, Color cap, bool capTop)
            {
                Tube(new[] { bottom, bottom + axis }, radius, radius, sides, side);
                if (capTop) Disc(bottom + axis, axis, radius, sides, cap);
            }

            /// <summary>A flat round face, lighter in the middle like the rings of a cut log.</summary>
            public void Disc(Vector3 centre, Vector3 normal, float radius, int sides, Color color)
            {
                Basis(normal, out Vector3 u, out Vector3 v);
                int middle = Add(centre, Color.Lerp(color, Color.white, .12f));
                int first = vertices.Count;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    Add(centre + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius, color * .92f);
                }
                for (int i = 0; i < sides; i++)
                {
                    triangles.Add(middle);
                    triangles.Add(first + (i + 1) % sides);
                    triangles.Add(first + i);
                }
            }

            /// <summary>An open tube along a path, its radius changing evenly from start to end.</summary>
            public void Tube(Vector3[] path, float startRadius, float endRadius, int sides, Color color)
            {
                int first = vertices.Count;
                Vector3 u = Vector3.zero;
                for (int p = 0; p < path.Length; p++)
                {
                    Vector3 direction = (p == 0 ? path[1] - path[0] :
                        p == path.Length - 1 ? path[p] - path[p - 1] : path[p + 1] - path[p - 1]).normalized;
                    // Carry the ring's orientation along the bend, so a curved tube never twists.
                    if (p > 0) u = Vector3.ProjectOnPlane(u, direction);
                    if (p == 0 || u.sqrMagnitude < 1e-8f) Basis(direction, out u, out _);
                    u.Normalize();
                    Vector3 v = Vector3.Cross(direction, u);
                    float radius = Mathf.Lerp(startRadius, endRadius, p / (float)(path.Length - 1));
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides;
                        Add(path[p] + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius, color);
                    }
                }
                for (int p = 0; p < path.Length - 1; p++)
                {
                    int ring = first + p * sides, next = ring + sides;
                    for (int i = 0; i < sides; i++)
                    {
                        int n = (i + 1) % sides;
                        triangles.Add(ring + i); triangles.Add(next + i); triangles.Add(ring + n);
                        triangles.Add(ring + n); triangles.Add(next + i); triangles.Add(next + n);
                    }
                }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
