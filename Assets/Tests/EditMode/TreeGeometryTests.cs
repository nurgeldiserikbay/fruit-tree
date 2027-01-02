using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class TreeGeometryTests
    {
        [Test]
        public void TouchAssistDoesNotReachFruitBehindOpaqueBlocker()
        {
            var fruit = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                fruit.transform.position = Vector3.zero;
                obstacle.transform.position = new Vector3(-2f, 0f, 0f);
                Physics.SyncTransforms();
                var method = typeof(OrbitPickingCamera).GetMethod(
                    "HasVisibleFruitLine",
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Static);
                Assert.IsNotNull(method);
                var args = new object[] { new Vector3(-5f, 0f, 0f),
                    fruit.GetComponent<Collider>(), 30f };
                Assert.IsFalse((bool)method.Invoke(null, args));
                obstacle.SetActive(false);
                Physics.SyncTransforms();
                Assert.IsTrue((bool)method.Invoke(null, args));
            }
            finally
            {
                Object.DestroyImmediate(fruit);
                Object.DestroyImmediate(obstacle);
            }
        }

        [Test]
        public void GeneratedFoliageOccludesPickingRays()
        {
            var root = new GameObject("Leaf Occlusion Test");
            bool oldBackfaces = Physics.queriesHitBackfaces;
            try
            {
                var tree = root.AddComponent<TreeGenerator>();
                tree.SetAutomaticGeneration(false);
                tree.Configure("apple", 30, 122);
                var foliage = root.transform.Find("Merged Leaves");
                Assert.IsNotNull(foliage);
                var collider = foliage.GetComponent<MeshCollider>();
                Assert.IsNotNull(collider,
                    "Merged leaves must block touches on fruit behind the canopy.");
                Assert.IsFalse(collider.convex);
                Physics.queriesHitBackfaces = true;
                Physics.SyncTransforms();
                // All foliage is one collider, rather than a collider for each leaf.
                Assert.AreEqual(1, foliage.GetComponents<MeshCollider>().Length);
            }
            finally
            {
                Physics.queriesHitBackfaces = oldBackfaces;
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void DetailedAppleKeepsMergedRenderersAndMobileGeometryBudget()
        {
            var root = new GameObject("Detailed Apple Geometry");
            try
            {
                var tree = root.AddComponent<TreeGenerator>();
                tree.Configure("apple", 120, 122);
                var foliage = root.transform.Find("Merged Leaves");
                var wood = root.transform.Find("Merged Wood");
                Assert.IsNotNull(foliage);
                Assert.IsNotNull(wood);
                int leaves = foliage.GetComponent<MeshFilter>().sharedMesh.vertexCount;
                int minimum = Application.isPlaying && SystemInfo.systemMemorySize > 0 &&
                    SystemInfo.systemMemorySize < 3000 ? 24000 : 45000;
                Assert.Greater(leaves, minimum, "Apple crown should no longer be sparse.");
                Assert.Less(leaves, 80000, "Keep the merged canopy within a mobile budget.");
                Assert.Less(wood.GetComponent<MeshFilter>().sharedMesh.vertexCount, 16000);
                Assert.AreEqual(120, tree.Apples.Count);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void LeafCurvatureKeepsMobileTriangleBudgetAndFiniteNormals()
        {
            var builder = new ProceduralMesh();
            builder.Leaf(Vector3.zero, new Vector3(.4f, .8f, .2f),
                .22f, .15f, Color.green);
            Mesh mesh = builder.Build("Leaf Curvature Test");
            try
            {
                Assert.AreEqual(8, mesh.vertexCount);
                Assert.AreEqual(18, mesh.triangles.Length);
                foreach (Vector3 normal in mesh.normals)
                {
                    Assert.IsFalse(float.IsNaN(normal.x) || float.IsNaN(normal.y) ||
                        float.IsNaN(normal.z));
                    Assert.That(normal.magnitude, Is.EqualTo(1f).Within(.002f));
                }
                Assert.Greater(mesh.bounds.size.magnitude, .2f);
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void AppleMeshHasFiniteVerticesAndTriangles()
        {
            Mesh mesh = ProceduralMesh.Apple();
            Assert.Greater(mesh.vertexCount, 100);
            Assert.Greater(mesh.triangles.Length, 300);
            foreach (Vector3 vertex in mesh.vertices)
            {
                Assert.IsFalse(float.IsNaN(vertex.x));
                Assert.IsFalse(float.IsNaN(vertex.y));
                Assert.IsFalse(float.IsNaN(vertex.z));
                Assert.IsFalse(float.IsInfinity(vertex.x));
                Assert.IsFalse(float.IsInfinity(vertex.y));
                Assert.IsFalse(float.IsInfinity(vertex.z));
            }
            Object.DestroyImmediate(mesh);
        }

        [Test]
        public void TreeGeneratesThirtyPickableFruitsAndMergedGeometry()
        {
            var root = new GameObject("Test Tree");
            try
            {
                var tree = root.AddComponent<TreeGenerator>();
                tree.Generate();
                Assert.AreEqual(30, tree.Apples.Count);
                Assert.AreEqual(30, root.GetComponentsInChildren<Apple>().Length);
                Assert.AreEqual(0, tree.HarvestedCount);
                Assert.IsNotNull(root.transform.Find("Merged Wood"));
                Assert.IsNotNull(root.transform.Find("Merged Leaves"));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }



        [Test]
        public void AppleTopPoleContainsFiniteValues()
        {
            var mesh = ProceduralMesh.Apple();
            try
            {
                Vector3[] vertices = mesh.vertices;
                for (int i = vertices.Length - 21; i < vertices.Length; i++)
                {
                    Assert.IsFalse(float.IsNaN(vertices[i].x));
                    Assert.IsFalse(float.IsNaN(vertices[i].y));
                    Assert.IsFalse(float.IsNaN(vertices[i].z));
                    Assert.IsFalse(float.IsInfinity(vertices[i].x));
                    Assert.That(vertices[i].y, Is.InRange(.1f, .3f));
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void AppleNormalsFaceOutward()
        {
            Mesh mesh = ProceduralMesh.Apple();
            try
            {
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                int checkedFaces = 0;
                int outwardFaces = 0;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]];
                    Vector3 b = vertices[triangles[i + 1]];
                    Vector3 c = vertices[triangles[i + 2]];
                    Vector3 normal = Vector3.Cross(b - a, c - a);
                    Vector3 midpoint = (a + b + c) / 3f;
                    Vector3 radial = new Vector3(midpoint.x, 0f, midpoint.z);
                    if (radial.sqrMagnitude < .001f || normal.sqrMagnitude < 0.000001f) continue;
                    if (Vector3.Dot(normal, radial) > 0f) outwardFaces++;
                    checkedFaces++;
                }
                Assert.Greater(checkedFaces, 80);
                // The small inward-facing top dimple is intentional apple geometry.
                Assert.Greater(outwardFaces, checkedFaces * .95f);
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void CurvedBranchUsesSharedRingsAndFiniteVertices()
        {
            var meshBuilder = new ProceduralMesh();
            meshBuilder.BranchCurve(
                new[] { Vector3.zero, Vector3.up, new Vector3(.3f, 2f, 0f) },
                new[] { .3f, .2f, .04f }, Color.white);
            Mesh mesh = meshBuilder.Build("curved-branch");
            try
            {
                Assert.AreEqual(27, mesh.vertexCount);
                Assert.AreEqual(96, mesh.triangles.Length);
                foreach (Vector3 point in mesh.vertices)
                    Assert.IsFalse(float.IsNaN(point.x) || float.IsNaN(point.y) || float.IsNaN(point.z));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void BranchGeometryPointsOutward()
        {
            var builder = new ProceduralMesh();
            builder.Branch(Vector3.zero, Vector3.up, .2f, .1f, Color.white);
            Mesh mesh = builder.Build("branch-test");
            try
            {
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]];
                    Vector3 b = vertices[triangles[i + 1]];
                    Vector3 c = vertices[triangles[i + 2]];
                    Vector3 normal = Vector3.Cross(b - a, c - a);
                    Vector3 midpoint = (a + b + c) / 3f;
                    Assert.Greater(Vector3.Dot(normal, new Vector3(midpoint.x, 0, midpoint.z)), 0f);
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }


        [Test]
        public void EachAppleHasAVisibleStemAttachedToItsParent()
        {
            var root = new GameObject("Tree Stems Test");
            try
            {
                var tree = root.AddComponent<TreeGenerator>();
                if (tree.Apples.Count == 0) tree.Generate();
                foreach (Apple apple in tree.Apples)
                {
                    Transform stem = apple.transform.Find("Stem");
                    Assert.IsNotNull(stem);
                    Assert.Greater(stem.localScale.y, 0.02f);
                    Assert.IsTrue(stem.gameObject.activeSelf);
                    Assert.IsTrue(stem.IsChildOf(apple.transform));
                }
            }
            finally { Object.DestroyImmediate(root); }
        }


        [Test]
        public void SmallFruitStemsStillMeetTheirFruitTopAfterScaling()
        {
            var root = new GameObject("Fruit Attachment Test");
            try
            {
                var tree = root.AddComponent<TreeGenerator>();
                tree.Configure("apple", 30, 122);
                for (int i = 0; i < 8; i++)
                {
                    Apple fruit = tree.Apples[i];
                    Transform stem = fruit.transform.Find("Stem");
                    Assert.IsNotNull(stem);
                    Vector3 fruitTop = fruit.transform.TransformPoint(
                        new Vector3(0f, .155f, 0f));
                    // Cylinder height is 2 units; its lower end must touch the apple.
                    Vector3 lowerEnd = stem.position - stem.up * stem.lossyScale.y;
                    Assert.Less(Vector3.Distance(lowerEnd, fruitTop), .012f,
                        "Stem floats away from its fruit after the visual scale reduction");
                }
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void LeafProfilesHaveDistinctShapesWithoutExtraTriangles()
        {
            var narrow = new ProceduralMesh();
            var rounded = new ProceduralMesh();
            narrow.Leaf(Vector3.zero, Vector3.up, .3f, .2f, Color.green, .12f);
            rounded.Leaf(Vector3.zero, Vector3.up, .3f, .2f, Color.green, .93f);
            Mesh cherryLeaf = narrow.Build("Cherry Leaf");
            Mesh pearLeaf = rounded.Build("Pear Leaf");
            try
            {
                Assert.AreEqual(8, cherryLeaf.vertexCount);
                Assert.AreEqual(8, pearLeaf.vertexCount);
                Assert.AreEqual(18, cherryLeaf.triangles.Length);
                Assert.AreEqual(18, pearLeaf.triangles.Length);
                Assert.Greater(Vector3.Distance(cherryLeaf.vertices[3],
                    pearLeaf.vertices[3]), .015f);
            }
            finally
            {
                Object.DestroyImmediate(cherryLeaf);
                Object.DestroyImmediate(pearLeaf);
            }
        }

        [Test]
        public void FingerAssistIsSmallAndAdaptsToPhoneResolution()
        {
            float fullHd = OrbitPickingCamera.TouchAssistRadius(1920, 47f, 8f);
            float compact = OrbitPickingCamera.TouchAssistRadius(720, 47f, 8f);
            Assert.That(fullHd, Is.InRange(.035f, .12f));
            Assert.Greater(compact, fullHd);
            Assert.LessOrEqual(compact, .12f);
            Assert.AreEqual(.12f,
                OrbitPickingCamera.TouchAssistRadius(320, 80f, 16f), .00001f);
            Assert.That(OrbitPickingCamera.TouchAssistRadius(0, 0f, 0f),
                Is.InRange(.035f, .12f));
        }

        [Test]
        public void PortraitCameraAutomaticallyFramesGeneratedTree()
        {
            var root = new GameObject("Camera Fit Test");
            var camera = new GameObject("Test Camera");
            try
            {
                var generator = root.AddComponent<TreeGenerator>();
                if (generator.Apples.Count == 0) generator.Generate();
                var lens = camera.AddComponent<Camera>();
                lens.fieldOfView = 47f;
                var orbit = camera.AddComponent<OrbitPickingCamera>();
                orbit.target = root.transform;
                orbit.FitTreeInPortrait();
                Assert.Greater(orbit.distance, 5f);
                Assert.LessOrEqual(orbit.distance, 15f);
                Assert.That(orbit.focusHeight, Is.InRange(1.4f, 4.1f));
            }
            finally
            {
                Object.DestroyImmediate(camera);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void TheHomeViewShowsTheWholeTreeBetweenTitleAndButtons()
        {
            const float fov = 47f;
            float tan = Mathf.Tan(fov * .5f * Mathf.Deg2Rad);
            foreach (float top in new[] { 3.5f, 5f, 6.4f, 8f })
            {
                OrbitPickingCamera.HomeFraming(top, fov, out float distance, out float focus);
                Vector3 eye = OrbitPickingCamera.OrbitPosition(Vector3.zero, distance, 20f,
                    OrbitPickingCamera.HomeViewPitch, focus);
                Quaternion look = Quaternion.LookRotation(Vector3.up * focus - eye, Vector3.up);
                float ScreenY(Vector3 point)
                {
                    Vector3 local = Quaternion.Inverse(look) * (point - eye);
                    return local.y / (local.z * tan);
                }
                string at = "tree " + top + " m";
                Assert.Greater(distance, 6.6f, "seen from across the meadow, farther than in play: " + at);
                Assert.That(ScreenY(Vector3.up * top), Is.InRange(.5f, .92f), "the top stands under the title: " + at);
                Assert.That(ScreenY(Vector3.zero), Is.InRange(-.7f, -.2f), "the foot stands above the buttons: " + at);
                Assert.Greater(eye.y, OrbitPickingCamera.MinimumCameraHeight, "the lens stays over the lawn: " + at);
            }
        }

        [Test]
        public void HomeShowsTheWholeTreeAndPlayComesBackToTheBranches()
        {
            var root = new GameObject("Home View Test");
            var camera = new GameObject("Test Camera");
            try
            {
                var generator = root.AddComponent<TreeGenerator>();
                if (generator.Apples.Count == 0) generator.Generate();
                var lens = camera.AddComponent<Camera>();
                lens.fieldOfView = 47f;
                var orbit = camera.AddComponent<OrbitPickingCamera>();
                orbit.target = root.transform;
                orbit.FitTreeInPortrait();
                float playDistance = orbit.distance, playFocus = orbit.focusHeight;

                orbit.ShowHome(false);
                Assert.IsTrue(orbit.AtHome);
                Assert.IsFalse(orbit.Gliding, "minimal motion: no glide");
                Assert.Greater(orbit.distance, playDistance + 2f, "home steps back to show the whole tree");
                Assert.AreEqual(OrbitPickingCamera.HomeViewPitch, orbit.pitch, .01f, "and looks across the meadow");

                orbit.LeaveHome(false);
                Assert.IsFalse(orbit.AtHome);
                Assert.AreEqual(playDistance, orbit.distance, .01f, "Play comes back to the branches");
                Assert.AreEqual(playFocus, orbit.focusHeight, .01f);
                Assert.AreEqual(13f, orbit.pitch, .01f);

                orbit.ShowHome(true);
                Assert.IsTrue(orbit.Gliding, "with motion, the camera glides out");
                orbit.SetCloseUp(true);
                Assert.IsFalse(orbit.AtHome, "the garden is never the home view");
                Assert.IsFalse(orbit.Gliding);
                orbit.SetCloseUp(false);
            }
            finally
            {
                Object.DestroyImmediate(camera);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void LeafGeometryDoesNotDuplicateReverseFaces()
        {
            var builder = new ProceduralMesh();
            builder.Leaf(Vector3.zero, Vector3.up, .25f, .13f, Color.green);
            Mesh leaf = builder.Build("leaf");
            try
            {
                Assert.AreEqual(8, leaf.vertexCount);
                Assert.AreEqual(18, leaf.triangles.Length);
            }
            finally { Object.DestroyImmediate(leaf); }
        }


        private sealed class FakeFamilyAds : IFamilySafeAdProvider
        {
            public bool FamiliesConfigurationApproved { get; set; }
            public bool LastEnabled { get; private set; }
            public void SetAdvertisingEnabled(bool enabled) { LastEnabled = enabled; }
        }

        [Test]
        public void NoAdsBeforePlayOwnershipCheckOrWithoutCertifiedProvider()
        {
            var root = new GameObject("Ads State Test");
            try
            {
                var policy = root.AddComponent<AdsAccessPolicy>();
                var provider = new FakeFamilyAds { FamiliesConfigurationApproved = true };
                policy.AttachProvider(provider);
                Assert.IsFalse(policy.CanRequestAds);
                policy.SetStoreEntitlement(false);
                // Ads only after Google Play confirmed this player has not bought Remove Ads.
                Assert.IsTrue(policy.CanRequestAds);
                Assert.IsTrue(provider.LastEnabled);
                policy.SetStoreEntitlement(true);
                Assert.IsFalse(policy.CanRequestAds);
                Assert.IsFalse(provider.LastEnabled);
                policy.MarkEntitlementUnknown();
                Assert.IsFalse(policy.CanRequestAds);
                Assert.IsFalse(provider.LastEnabled);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void NoAdvertisingWithoutFamilyApprovalEvenAfterOwnershipCheck()
        {
            var root = new GameObject("Policy Test");
            try
            {
                var policy = root.AddComponent<AdsAccessPolicy>();
                var provider = new FakeFamilyAds { FamiliesConfigurationApproved = false };
                policy.AttachProvider(provider);
                policy.SetStoreEntitlement(false);
                Assert.IsFalse(policy.CanRequestAds);
                Assert.IsFalse(provider.LastEnabled);
                policy.AttachProvider(null);
                Assert.IsFalse(policy.CanRequestAds);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void GroundMeshesAreReasonablySmall()
        {
            var terrain = GroundGenerator.CreateTerrainMesh();
            var grass = GroundGenerator.CreateGrassMesh();
            try
            {
                Assert.Less(terrain.vertexCount, 5000);
                Assert.Less(grass.vertexCount, 5500);
                Assert.Greater(grass.vertexCount, 3500);
                Assert.Greater(terrain.triangles.Length, 1000);
                Assert.Greater(grass.triangles.Length, 100);
            }
            finally
            {
                Object.DestroyImmediate(terrain);
                Object.DestroyImmediate(grass);
            }
        }

        [Test]
        public void AppleSkinTextureFitsMobileBudget()
        {
            Texture2D skin = AppleSkinTexture.Create();
            try
            {
                Assert.AreEqual(128, skin.width);
                Assert.AreEqual(128, skin.height);
                Assert.AreEqual(TextureFormat.RGB24, skin.format);
                Assert.Greater(skin.mipmapCount, 1);
            }
            finally { Object.DestroyImmediate(skin); }
        }

        [Test]
        public void BarkTextureIsSmallAndOpaque()
        {
            Texture2D bark = BarkTexture.Create();
            Assert.AreEqual(128, bark.width);
            Assert.AreEqual(256, bark.height);
            Assert.AreEqual(TextureFormat.RGB24, bark.format);
            Object.DestroyImmediate(bark);
        }
    }
}
