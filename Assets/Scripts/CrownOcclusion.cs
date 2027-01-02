using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// How much open sky each leaf and each piece of wood in the crown sees,
    /// baked once into the vertex alpha. The leaves are counted into a coarse
    /// grid of leaf area per cubic metre; from every cell the light of the sky
    /// is followed out along a few directions (most weight from above) and
    /// dimmed by the leaves it passes, as light through a real canopy. Then
    /// every vertex reads the grid. A leaf deep in a clump or under the crown
    /// gets little sky; a leaf on the outside or by a gap gets all of it. The
    /// shader dims only the sky's light and reflection by it; the sun has its
    /// own shadow map.
    /// </summary>
    public static class CrownOcclusion
    {
        /// <summary>Metres per grid cell, near the size of a leaf clump.</summary>
        public const float CellSize = .32f;
        private const int MaxCells = 28;
        // Leaf area of one card vertex, in square metres: a spray card is
        // about 0.28 × 0.22 m, much of it leaf, over eight vertices.
        private const float AreaPerVertex = .0058f;
        // Light meets leaves at every angle, and a card is not all leaf: about a third of its area stops the light.
        private const float Projection = .32f;
        /// <summary>
        /// The sky still lights the darkest leaf: light bounces between leaves, and a
        /// sunlit crown glows through. High enough that the heart of the crown stays green, not black.
        /// </summary>
        public const float Floor = .62f;
        private const float WoodSoftening = .5f;

        private static readonly Vector3[] Directions;
        private static readonly float[] Weights;

        static CrownOcclusion()
        {
            Directions = BuildDirections(out Weights);
        }

        private static Vector3[] BuildDirections(out float[] weights)
        {
            // Straight up, a ring at 55° and a ring at 20°: the sky dome's light
            // comes mostly from above, a little from near the horizon.
            var dirs = new Vector3[13];
            weights = new float[13];
            dirs[0] = Vector3.up;
            weights[0] = 2f;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                dirs[1 + i] = Quaternion.Euler(-55f, 0f, 0f) * Vector3.forward;
                dirs[1 + i] = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) * dirs[1 + i];
                weights[1 + i] = 1f;
                dirs[7 + i] = Quaternion.Euler(0f, a * Mathf.Rad2Deg + 30f, 0f) *
                    (Quaternion.Euler(-20f, 0f, 0f) * Vector3.forward);
                weights[7 + i] = .45f;
            }
            return dirs;
        }

        /// <summary>
        /// Bakes the open sky seen by every vertex of <paramref name="leaves"/>
        /// and <paramref name="wood"/> into their colours' alpha (Floor..1).
        /// </summary>
        public static void Bake(Mesh leaves, Mesh wood)
        {
            if (leaves == null || leaves.vertexCount == 0) return;
            Vector3[] leafPoints = leaves.vertices;
            // The trunk below the crown is shaded by the leaves above it too.
            Bounds bounds = leaves.bounds;
            if (wood != null && wood.vertexCount > 0) bounds.Encapsulate(wood.bounds);
            bounds.Expand(CellSize * 4f);
            var grid = new Grid(bounds);
            // Leaf area per cubic metre in each cell, as an extinction of light per metre.
            float perVertex = AreaPerVertex * Projection / (grid.Cell.x * grid.Cell.y * grid.Cell.z);
            foreach (Vector3 p in leafPoints) grid.Add(p, perVertex);
            Vector3[] woodPoints = wood != null ? wood.vertices : new Vector3[0];
            // Only the cells some vertex reads are worked out.
            grid.Need(leafPoints);
            grid.Need(woodPoints);
            float[] sky = grid.SkyWhereNeeded(Directions, Weights);
            Write(leaves, leafPoints, grid, sky, 1f);
            // Limbs sit in the crown's heart but are lit from all round by the
            // leaves' own glow and the meadow: they are dimmed more gently.
            if (woodPoints.Length > 0) Write(wood, woodPoints, grid, sky, WoodSoftening);
        }

        private static void Write(Mesh mesh, Vector3[] points, Grid grid, float[] sky, float power)
        {
            Color[] colors = mesh.colors;
            if (colors.Length != points.Length) colors = Fill(points.Length);
            for (int i = 0; i < points.Length; i++)
            {
                Color c = colors[i];
                c.a = Mathf.Lerp(Floor, 1f, Mathf.Pow(grid.Sample(sky, points[i]), power));
                colors[i] = c;
            }
            mesh.colors = colors;
        }

        private static Color[] Fill(int count)
        {
            var colors = new Color[count];
            for (int i = 0; i < count; i++) colors[i] = Color.white;
            return colors;
        }

        private sealed class Grid
        {
            private readonly Vector3 min;
            private readonly int nx, ny, nz;
            private readonly float[] extinction;
            private readonly bool[] needed;
            public readonly Vector3 Cell;

            public Grid(Bounds bounds)
            {
                min = bounds.min;
                nx = Mathf.Clamp(Mathf.CeilToInt(bounds.size.x / CellSize), 1, MaxCells);
                ny = Mathf.Clamp(Mathf.CeilToInt(bounds.size.y / CellSize), 1, MaxCells);
                nz = Mathf.Clamp(Mathf.CeilToInt(bounds.size.z / CellSize), 1, MaxCells);
                Cell = new Vector3(bounds.size.x / nx, bounds.size.y / ny, bounds.size.z / nz);
                extinction = new float[nx * ny * nz];
                needed = new bool[extinction.Length];
            }

            /// <summary>Marks the eight cells each point is blended from.</summary>
            public void Need(Vector3[] points)
            {
                foreach (Vector3 p in points)
                {
                    int x0 = Mathf.FloorToInt((p.x - min.x) / Cell.x - .5f), y0 = Mathf.FloorToInt((p.y - min.y) / Cell.y - .5f),
                        z0 = Mathf.FloorToInt((p.z - min.z) / Cell.z - .5f);
                    for (int k = 0; k < 8; k++)
                    {
                        int x = x0 + (k & 1), y = y0 + ((k >> 1) & 1), z = z0 + ((k >> 2) & 1);
                        if (x >= 0 && y >= 0 && z >= 0 && x < nx && y < ny && z < nz) needed[Index(x, y, z)] = true;
                    }
                }
            }

            private int Index(int x, int y, int z) => (z * ny + y) * nx + x;

            public void Add(Vector3 p, float amount)
            {
                int x = (int)((p.x - min.x) / Cell.x), y = (int)((p.y - min.y) / Cell.y), z = (int)((p.z - min.z) / Cell.z);
                if (x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz) return;
                extinction[Index(x, y, z)] += amount;
            }

            /// <summary>The share of the sky's light (0-1) that reaches the middle of each needed cell.</summary>
            public float[] SkyWhereNeeded(Vector3[] directions, float[] weights)
            {
                var sky = new float[extinction.Length];
                float total = 0f;
                foreach (float w in weights) total += w;
                float step = Mathf.Min(Cell.x, Mathf.Min(Cell.y, Cell.z));
                Vector3 size = Vector3.Scale(new Vector3(nx, ny, nz), Cell);
                for (int z = 0; z < nz; z++)
                    for (int y = 0; y < ny; y++)
                        for (int x = 0; x < nx; x++)
                        {
                            int index = Index(x, y, z);
                            if (!needed[index]) continue;
                            Vector3 centre = min + Vector3.Scale(new Vector3(x + .5f, y + .5f, z + .5f), Cell);
                            float lit = 0f;
                            for (int d = 0; d < directions.Length; d++)
                            {
                                // Half the own cell: a leaf is shaded by its clump, not by itself.
                                float depth = extinction[index] * step * .5f;
                                for (int s = 1; depth < 6f; s++)
                                {
                                    Vector3 p = centre + directions[d] * (s * step) - min;
                                    if (p.x < 0f || p.y < 0f || p.z < 0f || p.x >= size.x || p.y >= size.y || p.z >= size.z)
                                        break;
                                    depth += extinction[Index((int)(p.x / Cell.x), (int)(p.y / Cell.y), (int)(p.z / Cell.z))] * step;
                                }
                                lit += weights[d] * Mathf.Exp(-depth);
                            }
                            sky[index] = lit / total;
                        }
                return sky;
            }

            /// <summary>The grid's value at p, blended between the eight nearest cell centres.</summary>
            public float Sample(float[] values, Vector3 p)
            {
                float fx = (p.x - min.x) / Cell.x - .5f, fy = (p.y - min.y) / Cell.y - .5f, fz = (p.z - min.z) / Cell.z - .5f;
                int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy), z0 = Mathf.FloorToInt(fz);
                float tx = fx - x0, ty = fy - y0, tz = fz - z0;
                float result = 0f;
                for (int k = 0; k < 8; k++)
                {
                    int x = x0 + (k & 1), y = y0 + ((k >> 1) & 1), z = z0 + ((k >> 2) & 1);
                    float w = ((k & 1) != 0 ? tx : 1f - tx) * (((k >> 1) & 1) != 0 ? ty : 1f - ty) *
                        (((k >> 2) & 1) != 0 ? tz : 1f - tz);
                    float v = x < 0 || y < 0 || z < 0 || x >= nx || y >= ny || z >= nz
                        ? 1f : values[Index(x, y, z)];
                    result += w * v;
                }
                return Mathf.Clamp01(result);
            }
        }
    }
}
