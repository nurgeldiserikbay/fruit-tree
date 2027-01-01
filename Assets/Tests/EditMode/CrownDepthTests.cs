using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FruitTree.Tests
{
    /// <summary>Step 4: the crown has depth, the old wood is gnarled, and real grass stands round the tree.</summary>
    public sealed class CrownDepthTests
    {
        private static GameObject GrownTree(string species, out TreeGenerator tree)
        {
            var root = new GameObject("Crown Depth " + species);
            tree = root.AddComponent<TreeGenerator>();
            tree.SetAutomaticGeneration(false);
            tree.Configure(species, 30, 122);
            return root;
        }

        private static Mesh MeshOf(GameObject root, string child) =>
            root.transform.Find(child).GetComponent<MeshFilter>().sharedMesh;

        [Test]
        public void LeavesDeepInTheCrownSeeLessSkyThanLeavesOutside()
        {
            GameObject root = GrownTree("apple", out _);
            try
            {
                Mesh leaves = MeshOf(root, "Merged Leaves");
                Vector3[] points = leaves.vertices;
                Color[] colors = leaves.colors;
                Assert.AreEqual(points.Length, colors.Length);
                float reach = 0f, low = float.MaxValue, high = float.MinValue;
                foreach (Vector3 p in points)
                {
                    reach = Mathf.Max(reach, new Vector2(p.x, p.z).magnitude);
                    low = Mathf.Min(low, p.y);
                    high = Mathf.Max(high, p.y);
                }
                float inner = 0f, outer = 0f, top = 0f;
                int innerCount = 0, outerCount = 0, topCount = 0;
                float least = 1f, most = 0f;
                for (int i = 0; i < points.Length; i++)
                {
                    float a = colors[i].a;
                    Assert.That(a, Is.InRange(CrownOcclusion.Floor - .001f, 1.001f), "sky seen stays between the floor and open sky");
                    least = Mathf.Min(least, a);
                    most = Mathf.Max(most, a);
                    float out01 = new Vector2(points[i].x, points[i].z).magnitude / reach;
                    float up01 = Mathf.InverseLerp(low, high, points[i].y);
                    if (out01 < .45f && up01 > .3f && up01 < .7f) { inner += a; innerCount++; }
                    if (out01 > .85f) { outer += a; outerCount++; }
                    if (up01 > .9f) { top += a; topCount++; }
                }
                Assert.Greater(innerCount, 50);
                Assert.Greater(outerCount, 50);
                Assert.Greater(topCount, 50);
                inner /= innerCount; outer /= outerCount; top /= topCount;
                Assert.Less(inner + .12f, outer, "the heart of the crown is in the shade of its own leaves");
                Assert.Less(inner + .15f, top, "the top of the crown sees the open sky");
                Assert.Greater(most - least, .3f, "the crown is not lit evenly");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void TheWoodUnderTheCrownIsShadedMoreGentlyThanLeavesButStillShaded()
        {
            GameObject root = GrownTree("apple", out TreeGenerator tree);
            try
            {
                Mesh wood = MeshOf(root, "Merged Wood");
                Vector3[] points = wood.vertices;
                Color[] colors = wood.colors;
                float crotch = 0f; int count = 0;
                float least = 1f;
                for (int i = 0; i < points.Length; i++)
                {
                    least = Mathf.Min(least, colors[i].a);
                    if (Mathf.Abs(points[i].y - (tree.ForkHeight + .5f)) < .3f && new Vector2(points[i].x, points[i].z).magnitude < .5f)
                    {
                        crotch += colors[i].a;
                        count++;
                    }
                }
                Assert.Greater(count, 10);
                crotch /= count;
                Assert.Less(crotch, .95f, "the crown shades its own fork");
                Assert.GreaterOrEqual(least, CrownOcclusion.Floor - .001f, "bounce light still reaches the darkest wood");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void OnlyTheGrownTreeReadsItsBakedShadeAndLeafEdgesAreSoftened()
        {
            GameObject root = GrownTree("apple", out TreeGenerator tree);
            try
            {
                Material leaf = root.transform.Find("Merged Leaves").GetComponent<MeshRenderer>().sharedMaterial;
                Material bark = root.transform.Find("Merged Wood").GetComponent<MeshRenderer>().sharedMaterial;
                if (!leaf.HasProperty("_OcclusionFromAlpha")) Assert.Ignore("The FruitTree/VertexLit shader is not in use.");
                Assert.AreEqual(1f, leaf.GetFloat("_OcclusionFromAlpha"));
                Assert.AreEqual(1f, bark.GetFloat("_OcclusionFromAlpha"));
                if (leaf.mainTexture != null)
                    Assert.AreEqual(1f, leaf.GetFloat("_AlphaToCoverage"), "cutout leaves use alpha to coverage");
                Assert.AreEqual(0f, bark.GetFloat("_AlphaToCoverage"), "bark is solid");

                // A young garden tree's vertex alpha is not a baked shade.
                tree.GenerateYoung("apple", 7001, .5f);
                Material youngLeaf = root.transform.Find("Merged Leaves").GetComponent<MeshRenderer>().sharedMaterial;
                Material youngBark = root.transform.Find("Merged Wood").GetComponent<MeshRenderer>().sharedMaterial;
                Assert.AreEqual(0f, youngLeaf.GetFloat("_OcclusionFromAlpha"));
                Assert.AreEqual(0f, youngBark.GetFloat("_OcclusionFromAlpha"));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ContactShadeRunsOnTheFullFilmLightOnly()
        {
            int Count(string tier)
            {
                var data = Resources.Load<ScriptableRendererData>(tier + "-Renderer");
                Assert.IsNotNull(data, tier);
                int found = 0;
                foreach (ScriptableRendererFeature feature in data.rendererFeatures)
                    if (feature is ScreenSpaceAmbientOcclusion && feature.isActive) found++;
                return found;
            }
            Assert.AreEqual(1, Count(RenderTier.High), "the PC and strong phones shade every crease");
            Assert.AreEqual(0, Count(RenderTier.Medium), "the Galaxy A51 keeps its frame time");
            Assert.AreEqual(0, Count(RenderTier.Low));
        }

        [Test]
        public void GnarledWoodStaysClosedAndLitFromOutside()
        {
            var wood = new ProceduralMesh();
            Vector3[] path = { Vector3.zero, Vector3.up * .5f, Vector3.up * 1f, Vector3.up * 1.5f };
            float[] radii = { .4f, .35f, .3f, .2f };
            wood.BranchCurve(path, radii, Color.white, true, 12, .1f, 1.3f);
            Mesh mesh = wood.Build("Gnarled");
            try
            {
                Vector3[] points = mesh.vertices;
                Vector3[] normals = mesh.normals;
                Assert.AreEqual(path.Length * 13, points.Length, "twelve faces and a closing column per ring");
                float smallest = float.MaxValue, largest = 0f;
                for (int ring = 0; ring < path.Length; ring++)
                {
                    // The last column meets the first exactly: no crack down the trunk.
                    Assert.Less(Vector3.Distance(points[ring * 13], points[ring * 13 + 12]), 1e-4f);
                    for (int side = 0; side < 13; side++)
                    {
                        int i = ring * 13 + side;
                        Vector3 outward = points[i] - path[ring];
                        float r = outward.magnitude / radii[ring];
                        smallest = Mathf.Min(smallest, r);
                        largest = Mathf.Max(largest, r);
                        Assert.Greater(Vector3.Dot(normals[i], outward.normalized), .6f, "every face looks outward");
                    }
                }
                Assert.Less(smallest, .94f, "flutes sink into the wood");
                Assert.Greater(largest, 1.06f, "lumps swell out of it");
                Assert.Greater(smallest, .8f, "but the trunk keeps its girth");
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void MeadowBladesStandRoundTheTreeWithinBudget()
        {
            Mesh[] full = MeadowBlades.Create(MeadowBlades.FullClumps);
            Mesh[] colour = MeadowBlades.Create(MeadowBlades.ColourClumps);
            try
            {
                Assert.AreEqual(MeadowBlades.Sectors, full.Length);
                int fullVertices = 0, colourVertices = 0, blocked = 0;
                var quarters = new int[4];
                foreach (Mesh sector in full)
                {
                    fullVertices += sector.vertexCount;
                    Assert.Less(sector.vertexCount, 65000, "each sector fits a 16-bit index buffer");
                    Vector3[] points = sector.vertices;
                    Color[] colors = sector.colors;
                    List<Vector2> uvs = new List<Vector2>();
                    sector.GetUVs(0, uvs);
                    for (int i = 0; i < points.Length; i += 5)
                    {
                        Vector3 foot = points[i];
                        float r = new Vector2(foot.x, foot.z).magnitude;
                        Assert.That(r, Is.InRange(MeadowBlades.InnerRadius - .1f, MeadowBlades.OuterRadius + .1f));
                        if (Wildflowers.Blocked(foot.x, foot.z)) blocked++;
                        float height = points[i + 4].y - GroundGenerator.HeightAt(foot.x, foot.z);
                        Assert.That(height, Is.InRange(.01f, MeadowBlades.MaxHeight), "a lawn, not a hayfield");
                        Assert.AreEqual(0f, uvs[i].y, "the foot holds still in the wind");
                        Assert.AreEqual(1f, uvs[i + 4].y, "the tip sways");
                        Assert.Less(colors[i].g, colors[i + 4].g, "the foot is in the clump's shade");
                        quarters[(foot.x > 0 ? 1 : 0) + (foot.z > 0 ? 2 : 0)]++;
                    }
                }
                // Only a blade's foot at the very edge of a clump may stray over a border.
                Assert.Less(blocked, fullVertices / 5 / 100, "nothing grows on the roots, in the basket or the brook");
                foreach (Mesh sector in colour) colourVertices += sector.vertexCount;
                Assert.That(fullVertices, Is.InRange(100000, 230000), "dense on the full film light, within a phone's means");
                Assert.Less(colourVertices, fullVertices / 2, "the Galaxy A51 grows a thinner lawn");
                Assert.Greater(colourVertices, 25000);
                foreach (int q in quarters) Assert.Greater(q, fullVertices / 5 / 8, "grass on every side of the tree");
                Assert.AreEqual(0, MeadowBlades.ClumpsFor(FilmQuality.Off), "GRAPHICS: LOW keeps the old short turf alone");
            }
            finally
            {
                foreach (Mesh m in full) Object.DestroyImmediate(m);
                foreach (Mesh m in colour) Object.DestroyImmediate(m);
            }
        }

        [Test]
        public void MeadowBladesGrowTheSameEveryTime()
        {
            Mesh[] one = MeadowBlades.Create(300), two = MeadowBlades.Create(300);
            try
            {
                for (int s = 0; s < one.Length; s++)
                {
                    Assert.AreEqual(one[s].vertexCount, two[s].vertexCount);
                    if (one[s].vertexCount > 7) Assert.AreEqual(one[s].vertices[7], two[s].vertices[7]);
                }
            }
            finally
            {
                foreach (Mesh m in one) Object.DestroyImmediate(m);
                foreach (Mesh m in two) Object.DestroyImmediate(m);
            }
        }
    }
}
