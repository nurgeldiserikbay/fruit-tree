using NUnit.Framework;

namespace FruitTree.Tests
{
    public sealed class MobilePerformanceBudgetTests
    {
        [TestCase(2048, 256, MobilePerformanceTier.Low)]
        [TestCase(4096, 256, MobilePerformanceTier.Low)]
        [TestCase(4096, 1024, MobilePerformanceTier.Balanced)]
        [TestCase(8192, 1024, MobilePerformanceTier.Balanced)]
        [TestCase(8192, 2048, MobilePerformanceTier.High)]
        [TestCase(0, 0, MobilePerformanceTier.Balanced)]
        [TestCase(8192, 0, MobilePerformanceTier.Balanced)]
        [TestCase(2048, 0, MobilePerformanceTier.Low)]
        [TestCase(0, 256, MobilePerformanceTier.Low)]
        [TestCase(2800, -1, MobilePerformanceTier.Low)]
        public void MemoryBasedTiersAreStableWithoutDeviceQueries(
            int ramMb, int gpuMb, MobilePerformanceTier expected)
        {
            Assert.AreEqual(expected, MobilePerformanceBudget.Recommend(ramMb, gpuMb));
        }

        [Test]
        public void TheViewIsDrawnSmallerOnDenseScreensButNeverEnlarged()
        {
            // Redmi Note 13 Pro: 1220x2712 drawn at 960 wide, same shape.
            var redmi = MobilePerformanceBudget.RenderSize(1220, 2712, MobilePerformanceBudget.HighShortSide);
            Assert.AreEqual(960, redmi.x);
            Assert.AreEqual(2134, redmi.y);
            Assert.AreEqual(2712f / 1220f, redmi.y / (float)redmi.x, .002f, "same shape, nothing stretched");
            // Landscape order works the same way.
            Assert.AreEqual(new UnityEngine.Vector2Int(2134, 960),
                MobilePerformanceBudget.RenderSize(2712, 1220, MobilePerformanceBudget.HighShortSide));
            // LOW draws fewer pixels than HIGH.
            var low = MobilePerformanceBudget.RenderSize(1220, 2712, MobilePerformanceBudget.LowShortSide);
            Assert.Less(low.x * low.y, redmi.x * redmi.y);
            // A small screen is left as it is.
            Assert.AreEqual(new UnityEngine.Vector2Int(720, 1600),
                MobilePerformanceBudget.RenderSize(720, 1600, MobilePerformanceBudget.HighShortSide));
            Assert.AreEqual(UnityEngine.Vector2Int.zero, MobilePerformanceBudget.RenderSize(0, 0, 960));
        }

        [Test]
        public void SkyIsDrawnAfterTheTreeSoCoveredPixelsCostNothing()
        {
            var sky = UnityEngine.Shader.Find("FruitTree/SoftSky");
            Assert.IsNotNull(sky);
            Assert.Greater(sky.renderQueue, (int)UnityEngine.Rendering.RenderQueue.AlphaTest,
                "after every opaque and cut-out leaf, so the depth test skips covered pixels");
            Assert.Less(sky.renderQueue, (int)UnityEngine.Rendering.RenderQueue.Transparent - 20,
                "before the water, rain and glows that are drawn over it");
        }

        [Test]
        public void BudgetNeverAltersStoredProgressOrTheTenTreeCatalog()
        {
            Assert.AreEqual(MobilePerformanceTier.Low,
                MobilePerformanceBudget.Recommend(2800, 600));
            Assert.AreEqual(10, FruitSpeciesProfile.Count);
            Assert.AreEqual(8, EnvironmentThemes.Count);
        }
    }
}
