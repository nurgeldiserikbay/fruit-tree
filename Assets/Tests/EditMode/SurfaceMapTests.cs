using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FruitTree.Tests
{
    /// <summary>
    /// Photographed relief on bark, leaves and lawn, and the sky they mirror.
    /// </summary>
    public sealed class SurfaceMapTests
    {
        private static readonly string[] Photos =
            { TreeGenerator.FurrowedBarkPhoto, TreeGenerator.SmoothBarkPhoto };

        [Test]
        public void PlainSurfacesStayMatte()
        {
            var material = new Material(Shader.Find("FruitTree/VertexLit"));
            try
            {
                Assert.AreEqual(0f, material.GetFloat("_NormalStrength"), "no relief unless a map is given");
                Assert.AreEqual(0f, material.GetFloat("_Specular"), "grass cards, flowers and scenery stay matte");
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void SurfaceMapsAreLinearCompressedAndPowerOfTwo()
        {
            var maps = new List<string> { "Ground/Lawn" };
            maps.AddRange(Photos);
            foreach (string photo in maps)
            {
                string path = SurfaceMaps.For(photo);
                var map = Resources.Load<Texture2D>(path);
                Assert.IsNotNull(map, path + " ships in Resources");
                Assert.IsTrue(Mathf.IsPowerOfTwo(map.width) && Mathf.IsPowerOfTwo(map.height), path);
                Assert.LessOrEqual(map.width, 1024, path + ": small enough for phones");
                Assert.Greater(map.mipmapCount, 1, path + ": mipmapped, so distant relief evens out");
                Assert.AreEqual(TextureWrapMode.Repeat, map.wrapMode, path + ": tiles like its photo");
                Assert.IsTrue(UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsCompressedFormat(map.format),
                    path + " is GPU-compressed, not " + map.format);
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map));
                Assert.IsFalse(importer.sRGBTexture, path + ": normals and roughness are data, not colour");
            }
            foreach (string photo in Photos)
            {
                var colour = Resources.Load<Texture2D>(photo);
                Assert.IsNotNull(colour, photo);
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(colour));
                Assert.IsTrue(importer.sRGBTexture, photo + " is a colour photo");
                Assert.IsTrue(Mathf.IsPowerOfTwo(colour.width), photo);
            }
        }

        [Test]
        public void StoneFruitAndCitrusGrowSmoothBark()
        {
            foreach (string id in new[] { "cherry", "plum", "peach", "apricot", "orange", "lemon", "mandarin" })
                Assert.AreEqual(TreeGenerator.SmoothBarkPhoto, TreeGenerator.BarkPhotoFor(id), id);
            foreach (string id in new[] { "apple", "pear", "pomegranate" })
                Assert.AreEqual(TreeGenerator.FurrowedBarkPhoto, TreeGenerator.BarkPhotoFor(id), id);
        }

        [Test]
        public void BarkKeepsItsShapeOnTrunkAndTwig()
        {
            foreach (float radius in new[] { .06f, .17f, .2f, .4f, .8f })
            {
                Vector2 wrap = ProceduralMesh.BarkWrap(radius);
                float around = 2f * Mathf.PI * radius;
                Assert.AreEqual(Mathf.Round(wrap.x), wrap.x, radius + ": whole wraps leave no seam");
                Assert.GreaterOrEqual(wrap.x, 1f);
                // One photo is as tall as it is wide on the wood.
                Assert.AreEqual(around / wrap.x, 1f / wrap.y, .001f, radius + ": photo keeps its proportions");
                if (radius >= .17f)
                    Assert.That(around / wrap.x, Is.InRange(ProceduralMesh.BarkTile * .6f, ProceduralMesh.BarkTile * 1.5f),
                        radius + ": the furrows keep their real size on thick wood");
            }
            Vector2 twig = ProceduralMesh.BarkWrap(.004f);
            Assert.AreEqual(1f, twig.x);
            Assert.LessOrEqual(twig.y, 6f / ProceduralMesh.BarkTile + .001f, "the finest twigs are not tiled into noise");
        }

        [Test]
        public void LimbUvsFollowTheBark()
        {
            var wood = new ProceduralMesh();
            wood.BranchCurve(new[] { Vector3.zero, Vector3.up, Vector3.up * 2f }, new[] { .4f, .3f, .2f }, Color.white);
            Mesh mesh = wood.Build("Limb");
            try
            {
                Vector2 wrap = ProceduralMesh.BarkWrap(.4f);
                var uvs = new List<Vector2>();
                mesh.GetUVs(0, uvs);
                float maxU = 0f, maxV = 0f;
                foreach (Vector2 uv in uvs)
                {
                    maxU = Mathf.Max(maxU, uv.x);
                    maxV = Mathf.Max(maxV, uv.y);
                }
                Assert.AreEqual(wrap.x, maxU, .001f, "the thickest ring wraps the photo a whole number of times");
                Assert.AreEqual(2f * wrap.y, maxV, .001f, "two metres of limb");
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void LeavesAreFoldedVeinedAndGlossyToTheirKind()
        {
            float appleRough = LeafRoughness("apple", out float appleLean, out Color corner);
            Assert.AreEqual(.5f, corner.r, .01f, "clear texels are flat");
            Assert.AreEqual(.5f, corner.g, .01f);
            Assert.Greater(appleLean, .12f, "leaves lean from their midribs, not flat cards");
            Assert.Less(appleLean, .6f, "a gentle fold, not a crumpled leaf");
            Assert.That(appleRough, Is.InRange(.45f, .7f), "apple leaves have a soft sheen");
            float citrusRough = LeafRoughness("lemon", out _, out _);
            Assert.Less(citrusRough, appleRough - .03f, "citrus leaves are glossier");

            Texture2D relief = LeafTexture.SurfaceFor("apple");
            Assert.AreSame(relief, LeafTexture.SurfaceFor("apple"), "made once, then shared");
            Assert.AreEqual(LeafTexture.Size, relief.width);
            Assert.Greater(relief.mipmapCount, 1);
            Assert.IsFalse(relief.isReadable, "no CPU copy is kept");
        }

        // Mean roughness and mean lean over the leafy texels.
        private static float LeafRoughness(string species, out float meanLean, out Color corner)
        {
            Color[] pixels = LeafTexture.SurfacePixels(species);
            Color[] colours = LeafTexture.For(species).GetPixels(0);
            corner = pixels[0];
            float rough = 0f, lean = 0f, leftHalf = 0f, rightHalf = 0f;
            int leafy = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (colours[i].a < .9f) continue;
                var tilt = new Vector2(pixels[i].r * 2f - 1f, pixels[i].g * 2f - 1f);
                rough += pixels[i].b;
                lean += tilt.magnitude;
                if (tilt.x - tilt.y > 0f) rightHalf++; else leftHalf++;
                leafy++;
            }
            Assert.Greater(leafy, 1000, species);
            Assert.Greater(Mathf.Min(leftHalf, rightHalf) / leafy, .25f,
                species + ": the halves of a fold lean opposite ways");
            meanLean = lean / leafy;
            return rough / leafy;
        }

        [Test]
        public void TheSkyIsMirroredAloneAndOnlyWhenItChanges()
        {
            bool realtime = QualitySettings.realtimeReflectionProbes;
            var root = new GameObject("Sky Reflection Test");
            var sky = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            try
            {
                SkyReflection reflection = SkyReflection.Create(root.transform, sky.GetComponent<Renderer>());
                Assert.AreEqual(SkyReflection.SkyLayer, sky.layer, "the sky has its own layer");
                Assert.IsTrue(QualitySettings.realtimeReflectionProbes);
                ReflectionProbe probe = reflection.Probe;
                Assert.AreEqual(ReflectionProbeMode.Realtime, probe.mode);
                Assert.AreEqual(ReflectionProbeRefreshMode.ViaScripting, probe.refreshMode, "rendered only on change");
                Assert.AreEqual(1 << SkyReflection.SkyLayer, probe.cullingMask, "the tree never blocks its own sky");
                Assert.IsFalse(probe.boxProjection);
                Assert.LessOrEqual(probe.resolution, 128, "small faces: the sky is soft anyway");

                var look = new SkyReflection.Look { HourA = 9, HourB = 12, Blend = .4f, Lift = 1f, Turn = .1f };
                Assert.IsFalse(look.DiffersFrom(look));
                var later = look;
                later.Blend += .01f;
                Assert.IsFalse(later.DiffersFrom(look), "a minute's drift does not re-render the sky");
                later.Blend += .05f;
                Assert.IsTrue(later.DiffersFrom(look));
                var turned = look;
                turned.Turn += 5f / 360f;
                Assert.IsTrue(turned.DiffersFrom(look), "the sun's turn moves the reflection");
                var weather = look;
                weather.Overcast = .5f;
                Assert.IsTrue(weather.DiffersFrom(look));
            }
            finally
            {
                Object.DestroyImmediate(sky);
                Object.DestroyImmediate(root);
                QualitySettings.realtimeReflectionProbes = realtime;
            }
        }
    }
}
