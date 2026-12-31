using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class NatureTests
    {
        [Test]
        public void BrookStaysClearOfTheTreeAndOrbit()
        {
            for (float x = -Brook.HalfLength; x <= Brook.HalfLength; x += .25f)
            {
                Vector3 center = Brook.CenterAt(x);
                float nearestBank = new Vector2(center.x, center.z).magnitude - Brook.WidthAt(x) * .5f;
                Assert.Greater(nearestBank, 3.9f, "x " + x);
            }
        }

        [Test]
        public void NatureMeshesStaySmall()
        {
            Mesh[] meshes =
            {
                Brook.BuildWater(), Brook.BuildStones(731), Wildlife.BuildFlyingBird(),
                Wildlife.BuildSparrow(), Wildlife.BuildSparrow(true), Wildlife.BuildButterfly(Color.white)
            };
            try
            {
                foreach (Mesh mesh in meshes)
                {
                    Assert.Greater(mesh.vertexCount, 0, mesh.name);
                    Assert.Less(mesh.vertexCount, 6000, mesh.name);
                }
            }
            finally
            {
                foreach (Mesh mesh in meshes) Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void SparrowsArePaintedCocksAndHens()
        {
            var plumage = Resources.Load<Texture2D>(Wildlife.SparrowTexture);
            Assert.IsNotNull(plumage, "the sparrow plumage ships in Resources");
            Assert.AreEqual(512, plumage.width);
            Assert.AreEqual(256, plumage.height);
            Mesh cock = Wildlife.BuildSparrow(false), hen = Wildlife.BuildSparrow(true);
            try
            {
                // The cock is painted from the left half of the plumage, the hen from the right.
                foreach (var (mesh, low, high) in new[] { (cock, 0f, .5f), (hen, .5f, 1f) })
                {
                    var uvs = new List<Vector2>();
                    mesh.GetUVs(0, uvs);
                    Assert.AreEqual(mesh.vertexCount, uvs.Count, mesh.name + ": every vertex has its plumage");
                    Assert.AreEqual(mesh.vertexCount, mesh.normals.Length, mesh.name);
                    foreach (Vector2 uv in uvs)
                    {
                        Assert.That(uv.x, Is.InRange(low, high), mesh.name);
                        Assert.That(uv.y, Is.InRange(0f, 1f), mesh.name);
                    }
                    foreach (Vector3 normal in mesh.normals) Assert.AreEqual(1f, normal.magnitude, .01f, mesh.name);
                    Bounds bounds = mesh.bounds;
                    Assert.That(bounds.size.z, Is.InRange(.14f, .2f), mesh.name + ": about 16 cm from bill to tail");
                    Assert.That(bounds.min.y, Is.InRange(-.003f, .003f), mesh.name + ": stands on its feet");
                    Assert.Less(mesh.vertexCount, 1500, mesh.name);
                }
            }
            finally
            {
                Object.DestroyImmediate(cock);
                Object.DestroyImmediate(hen);
            }
            Shader shader = Resources.Load<Material>("WildlifeMaterial").shader;
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_MainTex"), 0);
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_Soft"), 0);
        }

        [Test]
        public void NatureMaterialsShipWithTheirShaders()
        {
            Assert.AreEqual("FruitTree/Water", Resources.Load<Material>("WaterMaterial").shader.name);
            Assert.AreEqual("FruitTree/Wildlife", Resources.Load<Material>("WildlifeMaterial").shader.name);
        }

        [Test]
        public void FruitMustBeCloseToPick()
        {
            Assert.Less(OrbitPickingCamera.MaximumPickDistance, OrbitPickingCamera.MaximumOrbitDistance);
            Assert.Greater(OrbitPickingCamera.MaximumPickDistance, OrbitPickingCamera.MinimumOrbitDistance);
        }

        [Test]
        public void BrookSoundLoopsWithoutClipping()
        {
            AudioClip clip = Brook.CreateBrookSound();
            try
            {
                var samples = new float[clip.samples];
                clip.GetData(samples, 0);
                foreach (float sample in samples) Assert.That(sample, Is.InRange(-.8f, .8f));
            }
            finally { Object.DestroyImmediate(clip); }
        }
    }
}
