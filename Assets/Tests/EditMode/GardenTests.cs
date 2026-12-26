using System;
using FruitTree.Garden;
using NUnit.Framework;
using UnityEngine;

namespace FruitTree.Tests
{
    public sealed class GardenTests
    {
        private static readonly DateTime Start = new DateTime(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

        private static GardenState WithSeed(string species = "apple")
        {
            var garden = new GardenState(new GardenSaveData());
            garden.AddSeed(species);
            return garden;
        }

        [Test]
        public void PlantingUsesOneSeedAndOnlyAnEmptyBed()
        {
            var garden = WithSeed();
            garden.AddSeed("apple");
            Assert.AreEqual(GardenState.PlotCount, garden.Data.plots.Count);
            Assert.IsTrue(garden.TryPlant(0, "apple", Start));
            Assert.AreEqual(1, garden.SeedCount("apple"));
            Assert.IsFalse(garden.TryPlant(0, "apple", Start), "The bed is taken.");
            Assert.IsFalse(garden.TryPlant(1, "cherry", Start), "No cherry seed.");
            Assert.AreEqual(GardenStage.Sprout, garden.Stage(0, Start));
        }

        [Test]
        public void TreeGrowsByItselfAndNeverWilts()
        {
            var garden = WithSeed();
            garden.TryPlant(0, "apple", Start);
            double previous = 0;
            for (int hour = 0; hour <= 24 * 30; hour += 3)
            {
                double growth = garden.Growth(0, Start.AddHours(hour));
                Assert.GreaterOrEqual(growth, previous, "A tree never shrinks.");
                previous = growth;
            }
            Assert.AreEqual(GardenStage.Fruit, garden.Stage(0, Start + GardenState.GrowTime));
            Assert.AreEqual(GardenStage.Fruit, garden.Stage(0, Start.AddDays(60)),
                "Weeks without a visit: still a healthy tree with fruit.");
        }

        [Test]
        public void WateringSpeedsGrowthGraduallyAndIsNeverNeeded()
        {
            var watered = WithSeed();
            var left = WithSeed();
            watered.TryPlant(0, "apple", Start);
            left.TryPlant(0, "apple", Start);
            DateTime water = Start.AddHours(1);
            Assert.IsTrue(watered.TryWater(0, water));
            Assert.AreEqual(left.Growth(0, water), watered.Growth(0, water), 1e-9, "No jump when watering.");
            Assert.IsFalse(watered.TryWater(0, water.AddHours(1)), "The soil is still moist.");
            Assert.Greater(watered.Growth(0, water.AddHours(1)), left.Growth(0, water.AddHours(1)));
            Assert.Less(watered.Growth(0, water.AddHours(1)) - left.Growth(0, water.AddHours(1)),
                1.0 / 36 + 1e-9, "One hour moist: half an hour extra, not more.");
            DateTime dry = water + GardenState.MoistTime;
            double gained = (watered.Growth(0, dry.AddHours(5)) - left.Growth(0, dry.AddHours(5))) *
                GardenState.GrowTime.TotalHours;
            Assert.AreEqual(2.0, gained, 1e-6, "Four moist hours at 1.5x: two hours sooner.");
            Assert.AreEqual(0f, watered.Moisture(0, dry));
            Assert.IsTrue(watered.TryWater(0, dry), "Dry again: it may drink again.");
            Assert.AreEqual(GardenStage.Fruit, left.Stage(0, Start + GardenState.GrowTime));
        }

        [Test]
        public void TimeToFruitCountsTheFasterMoistHours()
        {
            var garden = WithSeed();
            garden.TryPlant(0, "apple", Start);
            garden.TryWater(0, Start);
            TimeSpan wait = garden.TimeToFruit(0, Start);
            Assert.AreEqual(34.0, wait.TotalHours, 1e-6);
            Assert.AreEqual(GardenStage.Fruit, garden.Stage(0, Start + wait));
        }

        [Test]
        public void SunshineSavesTwoHoursThreeTimesADay()
        {
            var garden = WithSeed();
            garden.TryPlant(0, "apple", Start);
            const int day = 2522;
            double before = garden.Growth(0, Start.AddHours(1));
            for (int i = 0; i < GardenState.SunPerDay; i++)
                Assert.IsTrue(garden.TrySun(0, Start.AddHours(1), day));
            Assert.IsFalse(garden.TrySun(0, Start.AddHours(1), day), "Enough sunshine for today.");
            Assert.AreEqual(0, garden.SunLeft(day));
            Assert.AreEqual(6.0, (garden.Growth(0, Start.AddHours(1)) - before) * 36, 1e-6);
            Assert.AreEqual(GardenState.SunPerDay, garden.SunLeft(day + 1), "A new day, new sunshine.");
            Assert.IsTrue(garden.TrySun(0, Start.AddHours(1), day + 1));
        }

        private static Mesh YoungLeaves(GameObject host) =>
            host.transform.Find("Merged Leaves").GetComponent<MeshFilter>().sharedMesh;

        private static float LeafArea(Mesh mesh)
        {
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            float area = 0f;
            for (int i = 0; i < t.Length; i += 3)
                area += Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).magnitude * .5f;
            return area;
        }

        [Test]
        public void GrowingTreeIsRefilledInPlaceNotRemade()
        {
            var host = new GameObject("Young Tree In Place");
            var other = new GameObject("Young Tree Fresh");
            try
            {
                var tree = host.AddComponent<TreeGenerator>();
                tree.SetAutomaticGeneration(false);
                tree.GenerateYoung("apple", 7001, .3f);
                Transform leaves = host.transform.Find("Merged Leaves");
                Mesh mesh = YoungLeaves(host);
                var collider = leaves.GetComponent<MeshCollider>();
                Assert.IsTrue(collider.enabled && collider.sharedMesh == mesh, "A shown tree can be tapped.");
                int before = mesh.vertexCount;

                // A frame of growing: the same objects and mesh, only bigger; no collider cooking.
                tree.GenerateYoung("apple", 7001, .5f, false);
                Assert.AreSame(leaves, host.transform.Find("Merged Leaves"));
                Assert.AreSame(mesh, YoungLeaves(host));
                Assert.Greater(mesh.vertexCount, before);
                Assert.AreEqual(2, host.transform.childCount, "Wood and leaves, nothing left over.");
                Assert.IsFalse(collider.enabled, "No collider while it grows.");

                // The last frame brings the collider back, matching the new shape.
                tree.GenerateYoung("apple", 7001, .5f);
                Assert.IsTrue(collider != null, "The same collider is kept.");
                Assert.AreSame(leaves, host.transform.Find("Merged Leaves"), "Still in place.");
                Assert.IsTrue(collider.enabled, "Collider back on.");
                Assert.AreSame(mesh, collider.sharedMesh, "Collider uses the grown mesh.");

                // Refilled in place is exactly what a fresh build makes.
                var fresh = other.AddComponent<TreeGenerator>();
                fresh.SetAutomaticGeneration(false);
                fresh.GenerateYoung("apple", 7001, .5f);
                Assert.AreEqual(YoungLeaves(other).vertexCount, mesh.vertexCount);
                Assert.Less(Vector3.Distance(YoungLeaves(other).bounds.size, mesh.bounds.size), 1e-4f);

                // Blossom comes and goes with the same tree.
                tree.GenerateYoung("apple", 7001, .92f, false);
                Assert.IsTrue(host.transform.Find("Young Blossoms").gameObject.activeSelf);

                // Another bed is another tree: made anew.
                tree.GenerateYoung("apple", 7132, .5f);
                Assert.AreNotSame(mesh, YoungLeaves(host));

                // For the record: a growing frame against a full remake (with colliders).
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 20; i++) tree.GenerateYoung("apple", 7132, .85f + i * .001f, false);
                double growingMs = watch.Elapsed.TotalMilliseconds / 20;
                watch.Restart();
                for (int i = 0; i < 5; i++) tree.GenerateYoung("apple", 7200 + i, .85f);
                double remadeMs = watch.Elapsed.TotalMilliseconds / 5;
                Debug.Log("Young tree at .85: growing frame " + growingMs.ToString("F2") + " ms, full remake " +
                    remadeMs.ToString("F2") + " ms");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(other);
            }
        }

        [Test]
        public void YoungTreeGrowsWithoutSuddenLeaps()
        {
            var host = new GameObject("Young Tree Smooth");
            try
            {
                var tree = host.AddComponent<TreeGenerator>();
                tree.SetAutomaticGeneration(false);
                foreach (string species in new[] { "apple", "cherry", "lemon" })
                {
                    // Small steps (the growing animation takes about a fifth of this per frame).
                    // A shoot appearing with grown leaves would add a quarter of a sprout's leaves at once.
                    const float step = .002f;
                    tree.GenerateYoung(species, 7001, .02f);
                    float area = LeafArea(YoungLeaves(host));
                    float worst = 0f, worstAt = 0f;
                    for (float g = .02f + step; g < .99f; g += step)
                    {
                        tree.GenerateYoung(species, 7001, g, false);
                        float now = LeafArea(YoungLeaves(host));
                        // A leap: a share of the crown appearing at once (a new shoot with grown leaves).
                        float leap = (now - area) / Mathf.Max(area, 1e-4f);
                        if (leap > worst) { worst = leap; worstAt = g; }
                        area = now;
                    }
                    Debug.Log(species + " young growth: largest one-step leaf gain " + (worst * 100f).ToString("F2") + " % at " + worstAt.ToString("F3"));
                    Assert.Less(worst, .1f, species + " jumps at growth " + worstAt);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void SproutIsASmallPlantNotAShrunkenTree()
        {
            var host = new GameObject("Young Tree Test");
            try
            {
                var tree = host.AddComponent<TreeGenerator>();
                tree.SetAutomaticGeneration(false);
                tree.GenerateYoung("apple", 7001, .02f);
                Mesh sproutLeaves = host.transform.Find("Merged Leaves").GetComponent<MeshFilter>().sharedMesh;
                Mesh sproutWood = host.transform.Find("Merged Wood").GetComponent<MeshFilter>().sharedMesh;
                int sproutLeafCount = sproutLeaves.vertexCount / 8;
                float sproutHeight = sproutWood.bounds.max.y;
                Assert.AreEqual(0, tree.Apples.Count, "A young tree carries no fruit.");
                Assert.AreEqual(0, TreeGenerator.YoungBranchCount("apple", .02f), "A sprout has no side branches.");
                Assert.LessOrEqual(sproutLeafCount, 14, "A sprout has only a few leaves.");
                Assert.That(sproutHeight, Is.InRange(.25f, .4f));

                tree.GenerateYoung("apple", 7001, .35f);
                int saplingLeaves = host.transform.Find("Merged Leaves").GetComponent<MeshFilter>().sharedMesh.vertexCount / 8;
                Assert.That(TreeGenerator.YoungBranchCount("apple", .35f), Is.InRange(2, 6), "First side shoots.");
                Assert.Greater(saplingLeaves, sproutLeafCount);

                tree.GenerateYoung("apple", 7001, .9f);
                int youngLeaves = host.transform.Find("Merged Leaves").GetComponent<MeshFilter>().sharedMesh.vertexCount / 8;
                Assert.Greater(youngLeaves, saplingLeaves);
                Assert.IsNotNull(host.transform.Find("Young Blossoms"), "Blossom before fruit.");

                tree.Configure("apple", GardenState.FruitPerTree, 7001);
                int grownLeaves = host.transform.Find("Merged Leaves").GetComponent<MeshFilter>().sharedMesh.vertexCount / 8;
                Assert.Greater(grownLeaves, youngLeaves * 2, "A grown crown is far fuller than a young one.");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void YoungTreeGrowsSmoothlyWithoutChangingShape()
        {
            var host = new GameObject("Young Tree Test");
            try
            {
                var tree = host.AddComponent<TreeGenerator>();
                tree.SetAutomaticGeneration(false);
                float previousHeight = 0f;
                int previousLeaves = 0;
                for (float g = 0f; g < 1f; g += .05f)
                {
                    tree.GenerateYoung("cherry", 7132, g);
                    Mesh wood = host.transform.Find("Merged Wood").GetComponent<MeshFilter>().sharedMesh;
                    int leaves = host.transform.Find("Merged Leaves").GetComponent<MeshFilter>().sharedMesh.vertexCount / 8;
                    Assert.GreaterOrEqual(wood.bounds.max.y, previousHeight, "Never shrinks at " + g);
                    Assert.GreaterOrEqual(leaves, previousLeaves - 1, "Leaves are not lost at " + g);
                    previousHeight = wood.bounds.max.y;
                    previousLeaves = leaves;
                }
                // The same tree a moment later is nearly identical: no reshuffled branches.
                tree.GenerateYoung("cherry", 7132, .6f);
                Vector3 before = host.transform.Find("Merged Wood").GetComponent<MeshFilter>().sharedMesh.bounds.center;
                tree.GenerateYoung("cherry", 7132, .605f);
                Vector3 after = host.transform.Find("Merged Wood").GetComponent<MeshFilter>().sharedMesh.bounds.center;
                Assert.Less(Vector3.Distance(before, after), .05f);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void ChimeAndSoilStaySoftAndSmall()
        {
            AudioClip clip = GardenController.CreateChime();
            Mesh soil = GardenController.CreateSoilMesh();
            try
            {
                var samples = new float[clip.samples];
                clip.GetData(samples, 0);
                foreach (float sample in samples) Assert.That(sample, Is.InRange(-.8f, .8f));
                Assert.Less(soil.bounds.extents.x, .75f);
                Assert.Less(soil.bounds.max.y, .06f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clip);
                UnityEngine.Object.DestroyImmediate(soil);
            }
        }

        [Test]
        public void ClockSetBackwardsNeverShrinksTheTree()
        {
            var garden = WithSeed();
            garden.TryPlant(0, "apple", Start);
            Assert.AreEqual(GardenStage.Sprout, garden.Stage(0, Start.AddDays(-3)));
            Assert.AreEqual(0, garden.Growth(0, Start.AddDays(-3)));
        }

        [Test]
        public void PickedTreeRestsThenFruitsAgain()
        {
            var garden = WithSeed();
            garden.TryPlant(0, "apple", Start);
            DateTime ripe = Start + GardenState.GrowTime;
            for (int i = 0; i < GardenState.FruitPerTree - 1; i++)
                Assert.IsFalse(garden.PickFruit(0, "fruit_" + i.ToString("D4"), ripe));
            Assert.IsFalse(garden.PickFruit(0, "fruit_0000", ripe), "The same fruit counts once.");
            Assert.IsTrue(garden.PickFruit(0, "fruit_" + (GardenState.FruitPerTree - 1).ToString("D4"), ripe));
            Assert.AreEqual(GardenStage.Resting, garden.Stage(0, ripe));
            Assert.AreEqual(1, garden.Growth(0, ripe), "A resting tree keeps its full size.");
            Assert.IsFalse(garden.RefreshResting(0, ripe.AddHours(1)));
            Assert.IsTrue(garden.RefreshResting(0, ripe + GardenState.RestTime));
            Assert.AreEqual(GardenStage.Fruit, garden.Stage(0, ripe + GardenState.RestTime));
            Assert.AreEqual(0, garden.Plot(0).pickedFruitIds.Count);
        }

        [Test]
        public void GardenSaveSurvivesJson()
        {
            var garden = WithSeed("cherry");
            garden.TryPlant(2, "cherry", Start);
            garden.TryWater(2, Start.AddHours(2));
            string json = JsonUtility.ToJson(garden.Data);
            var loaded = new GardenState(JsonUtility.FromJson<GardenSaveData>(json));
            Assert.AreEqual("cherry", loaded.Plot(2).speciesId);
            Assert.AreEqual(garden.Growth(2, Start.AddHours(5)), loaded.Growth(2, Start.AddHours(5)), 1e-9);
        }

        [Test]
        public void GardenSurvivesClosingTheGameOnDisk()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fruit-tree-garden-test-" + Guid.NewGuid());
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var saves = new GardenSaveRepository(folder);
                var garden = WithSeed();
                garden.AddSeed("cherry");
                garden.TryPlant(0, "apple", Start);
                garden.TryWater(0, Start.AddHours(1));
                Assert.IsTrue(saves.Save(garden.Data), "First save.");
                garden.TryPlant(3, "cherry", Start.AddHours(2));
                Assert.IsTrue(saves.Save(garden.Data), "Second save replaces the first.");

                // A new launch: a fresh repository reads what the last one wrote.
                GardenSaveData loaded = new GardenSaveRepository(folder).Load();
                Assert.IsNotNull(loaded, "The saved garden must load again.");
                var again = new GardenState(loaded);
                Assert.AreEqual("apple", again.Plot(0).speciesId);
                Assert.AreEqual(Start.AddHours(1).Ticks, again.Plot(0).lastWateredTicks);
                Assert.AreEqual("cherry", again.Plot(3).speciesId);
                Assert.AreEqual(0, again.TotalSeeds);

                // Picked garden fruit is kept too.
                DateTime ripe = Start + GardenState.GrowTime;
                for (int i = 0; i < 25; i++) again.PickFruit(0, "fruit_" + i.ToString("D4"), ripe);
                Assert.IsTrue(saves.Save(again.Data));
                Assert.AreEqual(25, new GardenSaveRepository(folder).Load().plots[0].pickedFruitIds.Count);
            }
            finally { System.IO.Directory.Delete(folder, true); }
        }

        [Test]
        public void FirstGardenSavesStillLoad()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fruit-tree-garden-test-" + Guid.NewGuid());
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var old = new GardenSaveData { schemaVersion = 1 };
                old.plots.Add(new GardenPlotData { speciesId = "plum", plantedTicks = Start.Ticks });
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "fruit-tree-garden.json"), JsonUtility.ToJson(old));
                GardenSaveData loaded = new GardenSaveRepository(folder).Load();
                Assert.IsNotNull(loaded);
                Assert.AreEqual("plum", new GardenState(loaded).Plot(0).speciesId);
            }
            finally { System.IO.Directory.Delete(folder, true); }
        }

        [Test]
        public void PlantedTreeSurvivesLosingTheGardenFile()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fruit-tree-garden-test-" + Guid.NewGuid());
            string key = "FruitTree.Test.GardenCopy." + Guid.NewGuid().ToString("N");
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var garden = WithSeed();
                garden.TryPlant(4, "apple", Start);
                Assert.IsTrue(new GardenSaveRepository(folder, key).Save(garden.Data));
                foreach (string file in System.IO.Directory.GetFiles(folder)) System.IO.File.Delete(file);

                var saves = new GardenSaveRepository(folder, key);
                Assert.IsTrue(saves.Exists, "The second copy is still there.");
                GardenSaveData loaded = saves.Load();
                Assert.IsNotNull(loaded, "The tree comes back from the second copy.");
                Assert.AreEqual("apple", new GardenState(loaded).Plot(4).speciesId);
            }
            finally
            {
                System.IO.Directory.Delete(folder, true);
                PlayerPrefs.DeleteKey(key);
            }
        }

        [Test]
        public void NewestGardenCopyWins()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fruit-tree-garden-test-" + Guid.NewGuid());
            string key = "FruitTree.Test.GardenCopy." + Guid.NewGuid().ToString("N");
            string main = System.IO.Path.Combine(folder, "fruit-tree-garden.json");
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                var saves = new GardenSaveRepository(folder, key);
                var garden = WithSeed();
                garden.AddSeed("cherry");
                garden.TryPlant(0, "apple", Start);
                Assert.IsTrue(saves.Save(garden.Data));
                garden.TryPlant(1, "cherry", Start.AddHours(1));
                Assert.IsTrue(saves.Save(garden.Data));

                // The main file is broken: the backup is one save behind, the copy is current.
                System.IO.File.WriteAllText(main, "{ broken");
                var loaded = new GardenState(new GardenSaveRepository(folder, key).Load());
                Assert.AreEqual("cherry", loaded.Plot(1).speciesId, "The newest copy, not the older backup.");

                // Saving again sets the broken file aside; it never becomes the backup.
                Assert.IsTrue(saves.Save(garden.Data));
                Assert.AreEqual("{ broken", System.IO.File.ReadAllText(main + ".unreadable"));
                Assert.IsNotNull(JsonUtility.FromJson<GardenSaveData>(System.IO.File.ReadAllText(main + ".bak")).plots);

                // An older copy never wins over a newer file.
                PlayerPrefs.SetString(key, JsonUtility.ToJson(new GardenSaveData { saveCount = 1 }));
                Assert.AreEqual("cherry", new GardenState(new GardenSaveRepository(folder, key).Load()).Plot(1).speciesId);
            }
            finally
            {
                System.IO.Directory.Delete(folder, true);
                PlayerPrefs.DeleteKey(key);
            }
        }

        [Test]
        public void UnreadableGardenIsKeptAsideNotWrittenOver()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fruit-tree-garden-test-" + Guid.NewGuid());
            string main = System.IO.Path.Combine(folder, "fruit-tree-garden.json");
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                System.IO.File.WriteAllText(main, "not a garden");
                var saves = new GardenSaveRepository(folder);
                Assert.IsNull(saves.Load());
                Assert.IsTrue(saves.Exists);
                saves.KeepUnreadable();
                Assert.AreEqual("not a garden", System.IO.File.ReadAllText(main + ".unreadable"));
            }
            finally { System.IO.Directory.Delete(folder, true); }
        }

        [Test]
        public void LostGardenGetsItsWelcomeSeedsBack()
        {
            // A new garden and one emptied by the old save bug look the same.
            Assert.IsTrue(new GardenState(null).IsBare);
            Assert.IsTrue(new GardenState(new GardenSaveData()).IsBare);

            var holding = new GardenState(null);
            holding.AddSeed("apple");
            Assert.IsFalse(holding.IsBare, "Seeds in hand: nothing to give back.");

            var planted = WithSeed();
            planted.TryPlant(2, "apple", Start);
            Assert.AreEqual(0, planted.TotalSeeds);
            Assert.IsFalse(planted.IsBare, "A planted bed is a real garden, not a lost one.");

            // Picked clean and resting: the tree stays in its bed.
            DateTime ripe = Start + GardenState.GrowTime;
            for (int i = 0; i < GardenState.FruitPerTree; i++) planted.PickFruit(2, "fruit_" + i.ToString("D4"), ripe);
            Assert.IsFalse(planted.IsBare);
        }

        [Test]
        public void WaitingTimeReadsNaturally()
        {
            Assert.AreEqual("about 3 h", GardenState.Describe(TimeSpan.FromHours(2.2)));
            Assert.AreEqual("about 25 min", GardenState.Describe(TimeSpan.FromMinutes(24.5)));
            Assert.AreEqual("a moment", GardenState.Describe(TimeSpan.FromSeconds(20)));
        }

        [Test]
        public void WateringSoundStaysSoft()
        {
            AudioClip clip = GardenController.CreatePour();
            try
            {
                var samples = new float[clip.samples];
                clip.GetData(samples, 0);
                foreach (float sample in samples) Assert.That(sample, Is.InRange(-.8f, .8f));
            }
            finally { UnityEngine.Object.DestroyImmediate(clip); }
        }

        [Test]
        public void TreeKeepsItsPlantingDayAndCountsItsHarvests()
        {
            var garden = WithSeed();
            garden.TryPlant(0, "apple", Start);
            Assert.AreEqual(Start.Ticks, garden.Plot(0).firstPlantedTicks);
            Assert.AreEqual(0, garden.Plot(0).harvests);
            DateTime ripe = Start + GardenState.GrowTime;
            for (int round = 1; round <= 2; round++)
            {
                for (int i = 0; i < GardenState.FruitPerTree; i++)
                    garden.PickFruit(0, "fruit_" + i.ToString("D4"), ripe);
                Assert.AreEqual(round, garden.Plot(0).harvests);
                ripe += GardenState.RestTime;
                Assert.IsTrue(garden.RefreshResting(0, ripe));
            }
            Assert.AreEqual(Start.Ticks, garden.Plot(0).firstPlantedTicks, "Harvests never change the planting day.");
            StringAssert.EndsWith("2 HARVESTS", GardenState.AgeLine(garden.Plot(0), ripe));
        }

        [Test]
        public void AgeLineReadsNaturally()
        {
            var garden = WithSeed();
            garden.TryPlant(0, "apple", Start);
            GardenPlotData bed = garden.Plot(0);
            Assert.AreEqual("PLANTED TODAY", GardenState.AgeLine(bed, Start.AddMinutes(5)));
            Assert.AreEqual("PLANTED YESTERDAY", GardenState.AgeLine(bed, Start.AddDays(1)));
            Assert.AreEqual("PLANTED 5 DAYS AGO", GardenState.AgeLine(bed, Start.AddDays(5)));
            Assert.AreEqual("PLANTED TODAY", GardenState.AgeLine(bed, Start.AddDays(-2)), "A clock set back reads as today.");
            bed.harvests = 1;
            Assert.AreEqual("PLANTED 5 DAYS AGO  -  1 HARVEST", GardenState.AgeLine(bed, Start.AddDays(5)));
            Assert.AreEqual("", GardenState.AgeLine(garden.Plot(1), Start), "An empty bed has no story yet.");
        }

        [Test]
        public void TreesFromOlderSavesGetAPlantingDay()
        {
            var save = new GardenSaveData();
            save.plots.Add(new GardenPlotData { speciesId = "plum", plantedTicks = Start.Ticks });
            var garden = new GardenState(save);
            Assert.AreEqual(Start.Ticks, garden.Plot(0).firstPlantedTicks);
            Assert.AreEqual(0, garden.Plot(1).firstPlantedTicks);
            var restored = new GardenState(JsonUtility.FromJson<GardenSaveData>(JsonUtility.ToJson(garden.Data)));
            Assert.AreEqual(Start.Ticks, restored.Plot(0).firstPlantedTicks);
        }

        [Test]
        public void BedHasAnEdgeOfLogsAndASmallWateringCan()
        {
            Mesh soil = GardenController.CreateSoilMesh();
            Mesh border = GardenProps.BuildBorder();
            Mesh can = GardenProps.BuildWateringCan();
            try
            {
                float soilReach = 0f;
                foreach (Vector3 v in soil.vertices) soilReach = Mathf.Max(soilReach, new Vector2(v.x, v.z).magnitude);
                float innerEdge = float.MaxValue, outerEdge = 0f;
                foreach (Vector3 v in border.vertices)
                {
                    float r = new Vector2(v.x, v.z).magnitude;
                    innerEdge = Mathf.Min(innerEdge, r);
                    outerEdge = Mathf.Max(outerEdge, r);
                }
                Assert.Greater(innerEdge, soilReach, "The logs stand round the soil, not on it.");
                Assert.Less(outerEdge, .9f);
                Assert.Less(border.bounds.max.y, .15f, "A low edging, below a sprout's leaves.");

                // A small can, about the height of a sprout, its rose the front tip of the spout.
                Assert.That(can.bounds.size.y, Is.InRange(.2f, .32f));
                Assert.Less(Mathf.Max(can.bounds.size.x, can.bounds.size.z), .45f);
                Vector3 rose = GardenProps.RoseLocal;
                Assert.Greater(rose.y, GardenProps.CanHeight, "Water leaves above the body, so the can must tip to pour.");
                Assert.AreEqual(can.bounds.max.z, rose.z, .03f);
                foreach (Color c in can.colors) Assert.AreEqual(0f, c.a, "Alpha 0: the Wildlife shader must not flap the can.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(soil);
                UnityEngine.Object.DestroyImmediate(border);
                UnityEngine.Object.DestroyImmediate(can);
            }
        }

        [Test]
        public void TouchRustleIsShortAndSoft()
        {
            AudioClip clip = GardenController.CreateRustle();
            try
            {
                Assert.Less(clip.length, 1.2f);
                var samples = new float[clip.samples];
                clip.GetData(samples, 0);
                float peak = 0f;
                foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
                Assert.That(peak, Is.InRange(.05f, .6f), "Audible but never sharp.");
                Assert.Less(Mathf.Abs(samples[samples.Length - 1]), .01f, "Fades out, no click at the end.");
            }
            finally { UnityEngine.Object.DestroyImmediate(clip); }
        }
    }
}
