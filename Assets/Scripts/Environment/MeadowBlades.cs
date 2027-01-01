using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// Real grass round the tree: clumps of curved, tapering blades that lean
    /// out from their crown, dark at the foot where the light never reaches,
    /// green along the leaf and now and then dry at the tip, thick in some
    /// patches and short in others, as an unmown orchard lawn. It thins out
    /// over the roots and the basket, stops at the brook, and sinks into the
    /// photographed lawn before the painted grass far off takes over.
    /// The meadow is cut into sectors round the tree, so the camera never
    /// draws the grass behind it; the blades bend in the wind from their
    /// uv height, as the shared VertexLit shader does for all grass.
    /// </summary>
    public static class MeadowBlades
    {
        public const float InnerRadius = .9f, OuterRadius = 9.5f;
        /// <summary>Clumps on the full film light, on the colour grade alone (Galaxy A51), and on GRAPHICS: LOW.</summary>
        public const int FullClumps = 4200, ColourClumps = 1500, OffClumps = 0;
        public const int Sectors = 8;
        public const float MaxHeight = .36f;
        public const float Wind = .028f;
        public const int Seed = 7311;
        private const int VerticesPerBlade = 5;

        public static int ClumpsFor(FilmQuality quality) =>
            quality == FilmQuality.Full ? FullClumps : quality == FilmQuality.Colour ? ColourClumps : OffClumps;

        /// <summary>
        /// Builds the meadow's blades, one mesh per sector round the tree. The
        /// same count and seed always grow the same grass. The game keeps no
        /// copy in memory (<paramref name="readable"/> false); tests read it.
        /// </summary>
        public static Mesh[] Create(int clumps, int seed = Seed, bool readable = true)
        {
            var random = new System.Random(seed);
            var sectors = new Builder[Sectors];
            for (int s = 0; s < Sectors; s++) sectors[s] = new Builder(clumps * 9 * VerticesPerBlade / Sectors + 64);
            float inner2 = InnerRadius * InnerRadius, outer2 = OuterRadius * OuterRadius;
            int placed = 0;
            for (int attempt = 0; placed < clumps && attempt < clumps * 6; attempt++)
            {
                // Even over the ground, then thinned where grass grows poorly.
                float angle = Next(random) * Mathf.PI * 2f;
                float radius = Mathf.Sqrt(Mathf.Lerp(inner2, outer2, Next(random)));
                float keep = Next(random);
                float x = Mathf.Cos(angle) * radius, z = Mathf.Sin(angle) * radius;
                // Patches: lush tussocks in one place, thin short turf in the next.
                float lush = Mathf.PerlinNoise(x * .42f + 61f, z * .42f + 17f);
                float density = Mathf.Lerp(.25f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.22f, .7f, lush)));
                // Thin over the roots and in the crown's shade by the trunk.
                density *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(InnerRadius, 1.7f, radius));
                if (keep > density || Wildflowers.Blocked(x, z)) continue;
                int sector = Mathf.Clamp((int)(Mathf.Repeat(angle, Mathf.PI * 2f) / (Mathf.PI * 2f) * Sectors), 0, Sectors - 1);
                AddClump(sectors[sector], random, x, z, radius, lush);
                placed++;
            }
            var meshes = new Mesh[Sectors];
            for (int s = 0; s < Sectors; s++) meshes[s] = sectors[s].Build("Meadow Blades " + s, readable);
            return meshes;
        }

        private static void AddClump(Builder b, System.Random random, float x, float z, float radius, float lush)
        {
            // Sinks gently into the photo lawn near the painted grass far off.
            float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7f, OuterRadius, radius));
            float clumpHeight = Mathf.Lerp(.1f, .27f, Next(random)) * Mathf.Lerp(.65f, 1.25f, lush) *
                Mathf.Lerp(.55f, 1f, fade) * Mathf.Lerp(.7f, 1f, Mathf.InverseLerp(InnerRadius, 2f, radius));
            int blades = 6 + random.Next(7);
            float spread = Mathf.Lerp(.02f, .05f, Next(random));
            // Each clump its own green: fresh, bluish or yellowing.
            float tone = Next(random);
            Color green = tone < .5f ? Color.Lerp(new Color(.30f, .49f, .18f), new Color(.40f, .56f, .21f), tone * 2f)
                : tone < .8f ? Color.Lerp(new Color(.29f, .47f, .24f), new Color(.34f, .52f, .22f), (tone - .5f) / .3f)
                : Color.Lerp(new Color(.42f, .53f, .22f), new Color(.5f, .55f, .26f), (tone - .8f) / .2f);
            Color dry = new Color(.66f, .62f, .37f);
            var centre = new Vector3(x, GroundGenerator.HeightAt(x, z) - .012f, z);
            for (int i = 0; i < blades; i++)
            {
                float a = Next(random) * Mathf.PI * 2f;
                float from = Mathf.Sqrt(Next(random));
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 foot = centre + outward * (spread * from);
                // Outer blades lean further out of the clump and droop at the tip.
                float lean = Mathf.Lerp(.12f, .75f, from) * Mathf.Lerp(.7f, 1.2f, Next(random));
                float height = Mathf.Max(.035f, clumpHeight * Mathf.Lerp(.55f, 1f, Next(random)) * (1f - .25f * from));
                float width = Mathf.Lerp(.009f, .016f, Next(random));
                float twist = (Next(random) - .5f) * 1.2f;
                Vector3 across = Quaternion.AngleAxis(twist * Mathf.Rad2Deg, Vector3.up) * new Vector3(-outward.z, 0f, outward.x);
                bool dryTip = Next(random) < .22f;
                float light = Mathf.Lerp(.88f, 1.1f, Next(random));
                b.Blade(foot, outward, across, height, lean, width,
                    green * light, dryTip ? Color.Lerp(green, dry, .75f) * light : green * (light * 1.08f));
            }
        }

        private static float Next(System.Random random) => (float)random.NextDouble();

        private sealed class Builder
        {
            private readonly List<Vector3> vertices;
            private readonly List<Vector3> normals;
            private readonly List<Color32> colors;
            private readonly List<Vector2> uvs;
            private readonly List<int> triangles;

            public Builder(int capacity)
            {
                vertices = new List<Vector3>(capacity);
                normals = new List<Vector3>(capacity);
                colors = new List<Color32>(capacity);
                uvs = new List<Vector2>(capacity);
                triangles = new List<int>(capacity * 9 / 5);
            }

            /// <summary>One blade: a pair of points at the foot and halfway, and the tip.</summary>
            public void Blade(Vector3 foot, Vector3 outward, Vector3 across, float height, float lean,
                float width, Color leaf, Color tip)
            {
                int first = vertices.Count;
                // Light falls on the lawn from above: the blades take the ground's
                // upward normal, tilted a little with their lean, so the grass
                // shades like the turf it stands in, not like a field of slivers.
                Vector3 normal = (Vector3.up + outward * (lean * .35f)).normalized;
                Vector3 Along(float t) => foot + Vector3.up * (height * t * (1f - .3f * lean * t)) +
                    outward * (height * lean * t * t);
                Vector3 middle = Along(.5f), end = Along(1f);
                // The foot stays in the clump's shade; the leaf brightens up its length.
                Add(foot - across * width, normal, leaf * .5f, new Vector2(0f, 0f));
                Add(foot + across * width, normal, leaf * .5f, new Vector2(1f, 0f));
                Add(middle - across * (width * .72f), normal, leaf * .9f, new Vector2(0f, .5f));
                Add(middle + across * (width * .72f), normal, leaf * .9f, new Vector2(1f, .5f));
                Add(end, normal, tip, new Vector2(.5f, 1f));
                triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 1);
                triangles.Add(first + 1); triangles.Add(first + 2); triangles.Add(first + 3);
                triangles.Add(first + 2); triangles.Add(first + 4); triangles.Add(first + 3);
            }

            private void Add(Vector3 p, Vector3 n, Color c, Vector2 uv)
            {
                vertices.Add(p);
                normals.Add(n);
                c.a = 1f;
                colors.Add(c);
                uvs.Add(uv);
            }

            public Mesh Build(string name, bool readable)
            {
                var mesh = new Mesh { name = name };
                if (vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetColors(colors);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                // Fixed after upload: the meadow never changes until rebuilt.
                if (!readable) mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
