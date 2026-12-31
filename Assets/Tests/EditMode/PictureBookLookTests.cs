using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    /// <summary>Wildflowers, a painted crown with windows, moss and the magic look on HIGH.</summary>
    public sealed class PictureBookLookTests
    {
        [Test]
        public void WildflowersKeepOffTheRootsBasketAndStream()
        {
            Assert.IsTrue(Wildflowers.Blocked(0f, 0f), "trunk");
            Assert.IsTrue(Wildflowers.Blocked(HarvestBasket.Offset.x, HarvestBasket.Offset.z), "basket");
            Vector3 brook = Brook.CenterAt(1f);
            Assert.IsTrue(Wildflowers.Blocked(brook.x, brook.z), "stream");
            Assert.IsFalse(Wildflowers.Blocked(2f, -2f), "open grass");

            Mesh mesh = Wildflowers.Create(Wildflowers.FullCount);
            try
            {
                // Stems start on the ground: every vertex sits beside an open spot.
                foreach (Vector3 v in mesh.vertices)
                {
                    float fromTrunk = new Vector2(v.x, v.z).magnitude;
                    Assert.Greater(fromTrunk, Wildflowers.InnerRadius - .15f);
                    Assert.Less(fromTrunk, Wildflowers.OuterRadius + .2f);
                    Assert.Less(v.y, .45f, "flowers stay low");
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void WildflowersAreOneLightMeshThatSwaysAtTheTop()
        {
            Mesh full = Wildflowers.Create(Wildflowers.FullCount);
            Mesh low = Wildflowers.Create(Wildflowers.LowCount);
            Mesh again = Wildflowers.Create(Wildflowers.FullCount);
            try
            {
                Assert.That(full.vertexCount, Is.InRange(16000, 60000), "a full meadow, still one light mesh with 16-bit indices");
                Assert.Less(low.vertexCount, full.vertexCount * .55f, "GRAPHICS: LOW grows fewer");
                Assert.AreEqual(full.vertexCount, full.colors.Length);
                Assert.AreEqual(full.vertexCount, full.normals.Length);
                Assert.AreEqual(full.vertexCount, again.vertexCount, "same meadow every time");
                Assert.AreEqual(full.vertices[100], again.vertices[100]);
                // The wind's bend rides in the vertex alpha, so the UVs are free for the atlas.
                int rooted = 0, swaying = 0;
                foreach (Color c in full.colors)
                {
                    if (c.a < .01f) rooted++;
                    if (c.a > .99f) swaying++;
                }
                Assert.Greater(rooted, 0, "stem feet hold still");
                Assert.Greater(swaying, full.vertexCount / 5, "heads move with the wind");
                foreach (Vector2 t in full.uv)
                    Assert.IsTrue(t.x >= 0f && t.x <= 1f && t.y >= 0f && t.y <= 1f, "every vertex samples the atlas");
                foreach (Vector3 n in full.normals)
                    Assert.IsFalse(float.IsNaN(n.x) || float.IsNaN(n.y) || float.IsNaN(n.z));
            }
            finally
            {
                Object.DestroyImmediate(full);
                Object.DestroyImmediate(low);
                Object.DestroyImmediate(again);
            }
        }

        [Test]
        public void WildflowersArePaintedFlowersFromTheAtlas()
        {
            var atlas = Resources.Load<Texture2D>(Wildflowers.AtlasResource);
            Assert.IsNotNull(atlas, "the painted flower atlas ships in Resources");
            Assert.AreEqual(Wildflowers.Columns * 256, atlas.width);
            Assert.AreEqual(Wildflowers.Rows * 256, atlas.height);
            Assert.AreEqual(8, System.Enum.GetValues(typeof(Wildflowers.Kind)).Length,
                "daisy, buttercup, poppy, cornflower, clover, campion, wild carrot, harebell");
            // Each painted head has its own cell; cells tile the atlas without overlap.
            Rect daisy = Wildflowers.CellRect((int)Wildflowers.Kind.Daisy);
            Assert.AreEqual(0f, daisy.xMin, 1e-5f);
            Assert.AreEqual(1f, daisy.yMax, 1e-5f, "cell 0 is the top-left cell");
            Rect stem = Wildflowers.CellRect(Wildflowers.StemCell);
            Assert.AreEqual(1f, stem.xMax, 1e-5f);
            Assert.AreEqual(0f, stem.yMin, 1e-5f, "the last cell is bottom right");

            var material = new Material(Shader.Find("FruitTree/VertexLit"));
            try { Assert.IsTrue(material.HasProperty("_SwayFromAlpha"), "flowers bend by vertex alpha"); }
            finally { Object.DestroyImmediate(material); }
        }

        [Test]
        public void WildflowersGrowWithTheGrassAndHideOnGravel()
        {
            var root = new GameObject("Flower Ground");
            var ground = root.AddComponent<GroundGenerator>();
            const System.Reflection.BindingFlags hidden =
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            try
            {
                // Edit Mode does not wake MonoBehaviours by itself.
                typeof(GroundGenerator).GetMethod("Awake", hidden).Invoke(ground, null);
                Transform flowers = root.transform.Find("Merged Wildflowers");
                Assert.IsNotNull(flowers);
                Assert.Greater(ground.WildflowerVertices, 0);
                var renderer = flowers.GetComponent<MeshRenderer>();
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, renderer.shadowCastingMode);
                ground.SetPhotoGround(Texture2D.whiteTexture, Color.white, true, false);
                Assert.IsFalse(renderer.enabled, "gravel gardens and the shore have no flowers");
                ground.SetPhotoGround(Texture2D.whiteTexture, Color.white, true, true);
                Assert.IsTrue(renderer.enabled);
            }
            finally
            {
                typeof(GroundGenerator).GetMethod("OnDestroy", hidden).Invoke(ground, null);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CrownHasWindowsAndToneMassesButKeepsItsFruitAndTop()
        {
            var root = new GameObject("Painted Crown");
            try
            {
                var tree = root.AddComponent<TreeGenerator>();
                tree.SetAutomaticGeneration(false);
                tree.Configure("apple", 30, 122);
                // The sunlit top never opens.
                var centre = new Vector3(0f, 4f, 0f);
                for (int i = 0; i < 40; i++)
                {
                    float a = i * .7f;
                    Assert.IsFalse(tree.CrownWindow(centre + new Vector3(Mathf.Cos(a), 1.6f, Mathf.Sin(a)), centre, 3f));
                }
                int open = 0;
                float warmest = 0f, coolest = 9f;
                for (int i = 0; i < 400; i++)
                {
                    var p = new Vector3((i % 20) * .3f - 3f, 1.5f + (i / 20) * .15f, ((i * 7) % 20) * .3f - 3f);
                    if (tree.CrownWindow(p, centre, 3f)) open++;
                    Color tone = tree.ClumpTone(p);
                    Assert.That(tone.g, Is.InRange(.7f, 1.3f));
                    float warmth = tone.r / tone.b;
                    warmest = Mathf.Max(warmest, warmth);
                    coolest = Mathf.Min(coolest, warmth);
                }
                Assert.That(open, Is.InRange(8, 140), "a few windows, not a bare tree");
                Assert.Greater(warmest - coolest, .25f, "warm and cool masses of green");
                Assert.AreEqual(30, tree.Apples.Count);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void FruitHangsOnShortStalksAtTrueToSpeciesSizes()
        {
            float WidthOf(string id)
            {
                var root = new GameObject("Hanging " + id);
                try
                {
                    var tree = root.AddComponent<TreeGenerator>();
                    tree.SetAutomaticGeneration(false);
                    tree.Configure(id, 30, 122);
                    float width = 0f;
                    foreach (Apple fruit in tree.Apples)
                    {
                        float scale = fruit.transform.lossyScale.x;
                        Mesh mesh = fruit.GetComponent<MeshFilter>().sharedMesh;
                        width += mesh.bounds.size.x * scale;
                        Transform stalk = fruit.transform.Find("Stem");
                        float length = stalk.lossyScale.y * 2f;
                        Assert.That(length, Is.InRange(.004f, .05f), id + ": a stalk, not a pin into the air");
                        // The stalk rises from the top of the fruit: the fruit hangs below it.
                        Vector3 up = (stalk.position - fruit.transform.position).normalized;
                        Assert.Greater(up.y, .9f, id + " hangs nearly plumb");
                        Assert.Greater(fruit.GetComponent<SphereCollider>().radius * scale, .09f,
                            id + ": still easy to tap");
                    }
                    return width / tree.Apples.Count;
                }
                finally { Object.DestroyImmediate(root); }
            }
            float apple = WidthOf("apple"), cherry = WidthOf("cherry");
            float apricot = WidthOf("apricot"), pomegranate = WidthOf("pomegranate");
            Assert.Less(cherry, apple * .5f, "a cherry is far smaller than an apple");
            Assert.Less(apricot, apple * .7f, "an apricot is about half way");
            Assert.Greater(pomegranate, apricot * 1.5f);
            Assert.That(apple, Is.InRange(.09f, .13f), "apples a little larger than life, not melons");
        }

        [Test]
        public void MossGreensSomeOfTheBarkButNotAll()
        {
            var root = new GameObject("Mossy Tree");
            try
            {
                var tree = root.AddComponent<TreeGenerator>();
                tree.SetAutomaticGeneration(false);
                tree.Configure("apple", 30, 122);
                if (Resources.Load<Texture2D>("TreeTextures/Bark") == null)
                    Assert.Ignore("Moss grows on the photo bark only.");
                Color[] colors = root.transform.Find("Merged Wood").GetComponent<MeshFilter>().sharedMesh.colors;
                int mossy = 0;
                foreach (Color c in colors)
                    if (c.g > c.r * 1.04f) mossy++;
                Assert.Greater(mossy, colors.Length / 50, "moss shows");
                Assert.Less(mossy, colors.Length * 3 / 5, "bark stays bark");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void GrownTrunkForksIntoMossyLeadersThatPartWays()
        {
            bool photoBark = Resources.Load<Texture2D>("TreeTextures/Bark") != null;
            Vector3 At(Vector3[] path, float height)
            {
                for (int i = 1; i < path.Length; i++)
                    if (height <= path[i].y)
                        return Vector3.Lerp(path[i - 1], path[i], Mathf.InverseLerp(path[i - 1].y, path[i].y, height));
                return path[path.Length - 1];
            }
            foreach (string id in new[] { "apple", "pear", "cherry", "peach", "orange",
                         "apricot", "plum", "lemon", "mandarin", "pomegranate" })
            {
                var root = new GameObject("Forked " + id);
                try
                {
                    var tree = root.AddComponent<TreeGenerator>();
                    tree.SetAutomaticGeneration(false);
                    tree.Configure(id, 30, 122);
                    FruitSpeciesProfile profile = FruitSpeciesProfile.Get(id);
                    Assert.AreEqual(30, tree.Apples.Count, id);
                    Assert.AreEqual(profile.PhotoLeaders, tree.LeaderCount, id);
                    if (tree.LeaderCount == 0) continue; // the bush grows from several stems
                    float fork = tree.ForkHeight;
                    Assert.That(fork, Is.InRange(.75f, 1.5f), id);
                    Assert.Less(fork, profile.CrownHeightLow + profile.PhotoCrownBase, id + " forks below its limbs");
                    for (int a = 0; a < tree.LeaderCount; a++)
                    {
                        Vector3 start = tree.LeaderPaths[a][0];
                        Assert.Less(start.y, fork, id + ": each leader rises out of the trunk");
                        Assert.Less(new Vector2(start.x, start.z).magnitude, .15f, id + ": from inside the trunk");
                        for (int b = a + 1; b < tree.LeaderCount; b++)
                        {
                            Vector3 one = At(tree.LeaderPaths[a], fork + 1f), other = At(tree.LeaderPaths[b], fork + 1f);
                            Assert.Greater(new Vector2(one.x - other.x, one.z - other.z).magnitude, .35f,
                                id + ": a metre above the fork the leaders have parted");
                        }
                    }
                    Mesh wood = root.transform.Find("Merged Wood").GetComponent<MeshFilter>().sharedMesh;
                    Vector3[] points = wood.vertices;
                    Vector3[] normals = wood.normals;
                    Color[] colors = wood.colors;
                    // Bare bark keeps the green-to-red balance of its tint; moss tips it green.
                    float bareGreen = .92f * profile.PhotoBarkTint.g / (.96f * profile.PhotoBarkTint.r);
                    int crotch = 0, mossyCrotch = 0;
                    for (int i = 0; i < points.Length; i++)
                    {
                        Vector3 p = points[i];
                        if (Mathf.Abs(p.y - fork) < .4f && normals[i].y > .1f && new Vector2(p.x, p.z).magnitude < .6f)
                        {
                            crotch++;
                            if (colors[i].g > colors[i].r * bareGreen * 1.1f) mossyCrotch++;
                        }
                    }
                    Assert.Greater(crotch, 8, id + ": the crotch has upper faces");
                    if (photoBark)
                        Assert.Greater(mossyCrotch, crotch / 3, id + ": moss gathers in the fork");
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        [Test]
        public void MagicLookFollowsGraphicsQuality()
        {
            bool wasHigh = GraphicsQuality.High;
            bool? wasOverride = MagicAtmosphere.Override;
            try
            {
                MagicAtmosphere.Override = null;
                GraphicsQuality.Set(false);
                Assert.IsFalse(MagicAtmosphere.Wanted, "LOW keeps the plain, cheaper look");
                GraphicsQuality.Set(true);
                Assert.AreEqual(MagicAtmosphere.Enabled, MagicAtmosphere.Wanted);
            }
            finally
            {
                GraphicsQuality.Set(wasHigh);
                MagicAtmosphere.Override = wasOverride;
            }
        }

        [Test]
        public void ScreenLightSkipsCellsThatAddNothing()
        {
            Mesh full = MagicAtmosphere.BuildScreenMesh("Full", (x, y) => .2f);
            Mesh corner = MagicAtmosphere.BuildScreenMesh("Corner", (x, y) => x < -.3f && y > .3f ? .2f : 0f);
            try
            {
                Assert.AreEqual(8 * 14 * 6, full.triangles.Length);
                Assert.Greater(corner.triangles.Length, 0);
                Assert.Less(corner.triangles.Length, full.triangles.Length / 4);
            }
            finally
            {
                Object.DestroyImmediate(full);
                Object.DestroyImmediate(corner);
            }
        }

        [Test]
        public void ScreenLightRidesOnTheCameraSoATurnNeverSlidesIt()
        {
            var eye = new GameObject("Test Eye").AddComponent<Camera>();
            eye.fieldOfView = 47f;
            eye.nearClipPlane = .06f;
            var magic = new GameObject("Test Magic").AddComponent<MagicAtmosphere>();
            try
            {
                magic.FitScreenLight(eye);
                Transform corners = eye.transform.Find("Soft Corners");
                Transform light = eye.transform.Find("Light From Above");
                Assert.IsNotNull(corners, "the soft corners hang on the camera");
                Assert.IsNotNull(light, "the light from above hangs on the camera");

                // The camera swings round the tree; nothing re-places the layers.
                eye.transform.SetPositionAndRotation(new Vector3(4.2f, 2.9f, -3.1f), Quaternion.Euler(14f, -63f, 0f));
                Vector3 wanted = eye.transform.position + eye.transform.forward * (eye.nearClipPlane + .05f);
                foreach (Transform layer in new[] { corners, light })
                {
                    Assert.Less(Vector3.Distance(layer.position, wanted), 1e-4f, layer.name);
                    Assert.Less(Quaternion.Angle(layer.rotation, eye.transform.rotation), .01f, layer.name);
                }
            }
            finally
            {
                foreach (MeshRenderer layer in eye.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Object.DestroyImmediate(layer.sharedMaterial);
                    Object.DestroyImmediate(layer.GetComponent<MeshFilter>().sharedMesh);
                }
                Object.DestroyImmediate(magic.gameObject);
                Object.DestroyImmediate(eye.gameObject);
            }
        }

        [Test]
        public void LightRaysDimWhileTheViewTurnsAndGlowBackOnceCaughtUp()
        {
            Assert.AreEqual(1f, MagicAtmosphere.RaysSettled(0f), 1e-5f);
            Assert.AreEqual(1f, MagicAtmosphere.RaysSettled(-MagicAtmosphere.RaysSteadyDegrees), 1e-5f);
            Assert.AreEqual(0f, MagicAtmosphere.RaysSettled(40f), 1e-5f, "a quick turn hides them");
            Assert.AreEqual(0f, MagicAtmosphere.RaysSettled(-120f), 1e-5f);
            float previous = 1f;
            for (float behind = 0f; behind <= 40f; behind += 2f)
            {
                float settled = MagicAtmosphere.RaysSettled(behind);
                Assert.LessOrEqual(settled, previous + 1e-5f, "they fade smoothly, never flicker");
                previous = settled;
            }
            // The slow idle drift trails by rate × follow time, which must stay in the steady zone.
            float driftLag = OrbitPickingCamera.DriftDegreesPerSecond * MagicAtmosphere.MoteFollowSeconds / 3f;
            Assert.Less(driftLag, MagicAtmosphere.RaysSteadyDegrees, "the idle drift keeps the rays on");
        }

        [Test]
        public void FarTreesStandBeyondTheOrbitAndOutOfTheStream()
        {
            foreach (EnvironmentTheme theme in System.Enum.GetValues(typeof(EnvironmentTheme)))
            {
                Mesh mesh = DistantOrchard.Create(theme);
                Mesh again = DistantOrchard.Create(theme);
                try
                {
                    Assert.That(mesh.vertexCount, Is.InRange(3000, 16000), theme + ": a few soft trees, cheap");
                    Assert.AreEqual(mesh.vertexCount, again.vertexCount, theme + ": the same garden every time");
                    Assert.AreEqual(mesh.vertexCount, mesh.colors.Length);
                    foreach (Vector3 v in mesh.vertices)
                    {
                        float out2 = new Vector2(v.x, v.z).magnitude;
                        Assert.Greater(out2, OrbitPickingCamera.MaximumOrbitDistance + 1.5f,
                            theme + ": nothing comes between the player and the fruit");
                        Assert.Less(v.y, 6f, theme + ": below the painted tree line");
                    }
                    foreach (Vector3 n in mesh.normals)
                        Assert.IsFalse(float.IsNaN(n.x) || float.IsNaN(n.y) || float.IsNaN(n.z));
                }
                finally
                {
                    Object.DestroyImmediate(mesh);
                    Object.DestroyImmediate(again);
                }
            }
            Assert.IsTrue(DistantOrchard.Blocked(0f, Brook.CenterAt(0f).z), "never in the stream");
        }

        [Test]
        public void MistSoftensTheCrownButNeverHidesItsFruit()
        {
            float clear = EnvironmentController.FogFactor(WeatherLook.For(WeatherKind.Clear).FogScale, 1f);
            WeatherLook mist = WeatherLook.For(WeatherKind.Mist);
            float misty = EnvironmentController.FogFactor(mist.FogScale, DayCycle.LookAt(6.5f).FogScale);
            Assert.Greater(EnvironmentController.FogStart(clear, 0f), 20f, "a clear day keeps the tree crisp");
            Assert.Less(EnvironmentController.FogStart(misty, mist.Veil), 5f, "mist reaches in to the tree");
            Assert.GreaterOrEqual(EnvironmentController.FogEnd(misty), 15f, "but the far side of the crown still shows");
            Assert.Less(EnvironmentController.FogEnd(misty), DistantOrchard.OuterRadius, "and the far trees fade away");
            Assert.LessOrEqual(EnvironmentController.FogEnd(clear), 33f, "the ground edge stays hidden");
        }

        [Test]
        public void EachSpeciesHasItsOwnPaintedLeaf()
        {
            string[] species = { "apple", "pear", "cherry", "peach", "orange", "apricot", "plum", "lemon", "mandarin", "pomegranate" };
            var seen = new System.Collections.Generic.HashSet<int>();
            foreach (string id in species)
            {
                Texture2D leaf = LeafTexture.For(id);
                Assert.IsNotNull(leaf, id);
                Assert.IsTrue(leaf.isReadable, id + ": picking reads the leaf outline");
                Assert.Less(leaf.GetPixelBilinear(.02f, .02f).a, .1f, id + ": corners are clear");
                Assert.Less(leaf.GetPixelBilinear(.98f, .98f).a, .1f, id);
                Assert.Greater(leaf.GetPixelBilinear(.5f, .5f).a, .9f, id + ": the leaf itself is solid");
                Assert.AreSame(leaf, LeafTexture.For(id), id + ": made once, then shared");
                int opaque = 0;
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                        if (leaf.GetPixelBilinear((x + .5f) / 32f, (y + .5f) / 32f).a > .5f) opaque++;
                seen.Add(opaque);
            }
            Assert.Greater(seen.Count, 5, "leaf outlines differ between species");
        }
    }
}
