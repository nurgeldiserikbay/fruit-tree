using System;
using System.Collections.Generic;

namespace FruitTree.Garden
{
    /// <summary>One bed in the player's garden, as saved on the device.</summary>
    [Serializable]
    public sealed class GardenPlotData
    {
        public string speciesId = "";
        /// <summary>UTC ticks when the seed went into the ground (or the last harvest ended).</summary>
        public long plantedTicks;
        /// <summary>Extra growth already earned by past waterings and sunshine, in seconds.</summary>
        public long bonusSeconds;
        public long lastWateredTicks;
        /// <summary>True once the fruit of the current round has all been picked.</summary>
        public bool harvested;
        public List<string> pickedFruitIds = new List<string>();
        /// <summary>UTC ticks when this tree was planted; kept through every harvest.</summary>
        public long firstPlantedTicks;
        /// <summary>How many times every fruit of this tree has been picked.</summary>
        public int harvests;
    }

    [Serializable]
    public sealed class GardenSeedData
    {
        public string speciesId = "";
        public int count;
    }

    [Serializable]
    public sealed class GardenSaveData
    {
        public const int CurrentVersion = 2;
        public int schemaVersion = CurrentVersion;
        /// <summary>Counts up with every save, so the newest copy can be told from older ones.</summary>
        public int saveCount;
        /// <summary>The local day of the last sunshine boost, and how many were used that day.</summary>
        public int sunDay;
        public int sunUsed;
        public List<GardenSeedData> seeds = new List<GardenSeedData>();
        public List<GardenPlotData> plots = new List<GardenPlotData>();
    }

    public enum GardenStage { Empty, Sprout, Sapling, YoungTree, Blossom, Fruit, Resting }

    /// <summary>
    /// The calm garden: seeds come from fully picked orchard trees, a planted
    /// seed grows by itself in real time and never wilts or dies. Watering is
    /// optional: moist soil makes the tree grow faster for a few hours, never in
    /// one jump. Sunshine (an optional short video) saves a little waiting. Ripe
    /// fruit can be picked; afterwards the tree rests and fruits again later.
    /// Pure logic, no Unity.
    /// </summary>
    public sealed class GardenState
    {
        public const int PlotCount = 6;
        public const int FruitPerTree = 60;
        public static readonly TimeSpan GrowTime = TimeSpan.FromHours(36);
        public static readonly TimeSpan RestTime = TimeSpan.FromHours(20);
        /// <summary>How long watered soil stays moist; it can be watered again once dry.</summary>
        public static readonly TimeSpan MoistTime = TimeSpan.FromHours(4);
        /// <summary>Growth speed while the soil is moist (1 = normal).</summary>
        public const double MoistGrowthRate = 1.5;
        /// <summary>Waiting saved by one sunshine boost.</summary>
        public static readonly TimeSpan SunBoost = TimeSpan.FromHours(2);
        public const int SunPerDay = 3;

        private readonly GardenSaveData data;

        public GardenState(GardenSaveData save)
        {
            data = save ?? new GardenSaveData();
            if (data.seeds == null) data.seeds = new List<GardenSeedData>();
            if (data.plots == null) data.plots = new List<GardenPlotData>();
            while (data.plots.Count < PlotCount) data.plots.Add(new GardenPlotData());
            foreach (GardenPlotData plot in data.plots)
            {
                if (plot.speciesId == null) plot.speciesId = "";
                if (plot.pickedFruitIds == null) plot.pickedFruitIds = new List<string>();
                if (plot.bonusSeconds < 0) plot.bonusSeconds = 0;
                if (plot.harvests < 0) plot.harvests = 0;
                // Trees planted before the planting day was kept: the best guess we have.
                if (!string.IsNullOrEmpty(plot.speciesId) && plot.firstPlantedTicks <= 0)
                    plot.firstPlantedTicks = plot.plantedTicks;
            }
            data.schemaVersion = GardenSaveData.CurrentVersion;
        }

        public GardenSaveData Data => data;
        public GardenPlotData Plot(int index) => data.plots[index];

        // ---------- Seeds ----------

        public int SeedCount(string species)
        {
            foreach (GardenSeedData seed in data.seeds)
                if (seed.speciesId == species) return seed.count;
            return 0;
        }

        public int TotalSeeds
        {
            get
            {
                int total = 0;
                foreach (GardenSeedData seed in data.seeds) total += Math.Max(0, seed.count);
                return total;
            }
        }

        /// <summary>
        /// No seed in hand and nothing in the ground. A seed is only ever spent by
        /// planting it and a tree never leaves its bed, so this is a new garden or
        /// one whose save was lost; both get the welcome seeds.
        /// </summary>
        public bool IsBare
        {
            get
            {
                if (TotalSeeds > 0) return false;
                foreach (GardenPlotData plot in data.plots)
                    if (!string.IsNullOrEmpty(plot.speciesId)) return false;
                return true;
            }
        }

        /// <summary>Species with at least one seed, in the order they were first earned.</summary>
        public List<string> SeedSpecies()
        {
            var list = new List<string>();
            foreach (GardenSeedData seed in data.seeds)
                if (seed.count > 0) list.Add(seed.speciesId);
            return list;
        }

        public void AddSeed(string species, int count = 1)
        {
            if (string.IsNullOrEmpty(species) || count <= 0) return;
            foreach (GardenSeedData seed in data.seeds)
            {
                if (seed.speciesId != species) continue;
                seed.count += count;
                return;
            }
            data.seeds.Add(new GardenSeedData { speciesId = species, count = count });
        }

        // ---------- Planting and growing ----------

        public bool TryPlant(int plot, string species, DateTime nowUtc)
        {
            if (!ValidPlot(plot) || !string.IsNullOrEmpty(Plot(plot).speciesId)) return false;
            GardenSeedData seed = data.seeds.Find(s => s.speciesId == species && s.count > 0);
            if (seed == null) return false;
            seed.count--;
            GardenPlotData bed = Plot(plot);
            bed.speciesId = species;
            bed.plantedTicks = nowUtc.Ticks;
            bed.firstPlantedTicks = nowUtc.Ticks;
            bed.harvests = 0;
            bed.bonusSeconds = 0;
            bed.lastWateredTicks = 0;
            bed.harvested = false;
            bed.pickedFruitIds.Clear();
            return true;
        }

        /// <summary>0 at planting, 1 when the first fruit is ripe. Never goes back.</summary>
        public double Growth(int plot, DateTime nowUtc)
        {
            GardenPlotData bed = Plot(plot);
            if (string.IsNullOrEmpty(bed.speciesId)) return 0;
            if (bed.harvested) return 1;
            return Math.Min(1.0, Elapsed(bed, nowUtc).TotalSeconds / GrowTime.TotalSeconds);
        }

        public GardenStage Stage(int plot, DateTime nowUtc)
        {
            GardenPlotData bed = Plot(plot);
            if (string.IsNullOrEmpty(bed.speciesId)) return GardenStage.Empty;
            if (bed.harvested) return GardenStage.Resting;
            return StageAt(Growth(plot, nowUtc));
        }

        public static GardenStage StageAt(double growth)
        {
            if (growth >= 1.0) return GardenStage.Fruit;
            if (growth >= .85) return GardenStage.Blossom;
            if (growth >= .5) return GardenStage.YoungTree;
            if (growth >= .2) return GardenStage.Sapling;
            return GardenStage.Sprout;
        }

        /// <summary>Time until the next fruit; zero when ripe or the bed is empty.</summary>
        public TimeSpan TimeToFruit(int plot, DateTime nowUtc)
        {
            GardenPlotData bed = Plot(plot);
            if (string.IsNullOrEmpty(bed.speciesId)) return TimeSpan.Zero;
            TimeSpan goal = bed.harvested ? RestTime : GrowTime;
            TimeSpan left = goal - Elapsed(bed, nowUtc);
            if (left <= TimeSpan.Zero) return TimeSpan.Zero;
            // While the soil is moist the clock runs faster too.
            TimeSpan moist = SoilMoistFor(plot, nowUtc);
            TimeSpan fastPart = TimeSpan.FromTicks((long)(moist.Ticks * MoistGrowthRate));
            if (fastPart >= left) return TimeSpan.FromTicks((long)(left.Ticks / MoistGrowthRate));
            return moist + (left - fastPart);
        }

        // ---------- Watering ----------

        public bool CanWater(int plot, DateTime nowUtc)
        {
            if (!ValidPlot(plot)) return false;
            GardenStage stage = Stage(plot, nowUtc);
            if (stage == GardenStage.Empty || stage == GardenStage.Fruit) return false;
            return SoilMoistFor(plot, nowUtc) <= TimeSpan.Zero;
        }

        /// <summary>
        /// Optional care: the soil stays moist for a few hours and the tree grows
        /// faster meanwhile. Nothing jumps, and nothing is lost when it dries.
        /// </summary>
        public bool TryWater(int plot, DateTime nowUtc)
        {
            if (!CanWater(plot, nowUtc)) return false;
            GardenPlotData bed = Plot(plot);
            // The last moist spell is over: keep what it earned.
            bed.bonusSeconds += (long)MoistExtra(bed, nowUtc).TotalSeconds;
            bed.lastWateredTicks = nowUtc.Ticks;
            return true;
        }

        /// <summary>Time until the soil is dry again; zero when dry.</summary>
        public TimeSpan SoilMoistFor(int plot, DateTime nowUtc)
        {
            long last = Plot(plot).lastWateredTicks;
            if (last == 0) return TimeSpan.Zero;
            // A clock set backwards: the soil simply counts as just watered.
            TimeSpan since = TimeSpan.FromTicks(Math.Max(0, nowUtc.Ticks - last));
            TimeSpan left = MoistTime - since;
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }

        /// <summary>1 right after watering, fading to 0 as the soil dries.</summary>
        public float Moisture(int plot, DateTime nowUtc)
        {
            return (float)(SoilMoistFor(plot, nowUtc).TotalSeconds / MoistTime.TotalSeconds);
        }

        // ---------- Sunshine ----------

        public int SunLeft(int localDay)
        {
            return data.sunDay == localDay ? Math.Max(0, SunPerDay - data.sunUsed) : SunPerDay;
        }

        public bool CanSun(int plot, DateTime nowUtc, int localDay)
        {
            if (!ValidPlot(plot) || SunLeft(localDay) <= 0) return false;
            GardenStage stage = Stage(plot, nowUtc);
            return stage != GardenStage.Empty && stage != GardenStage.Fruit;
        }

        /// <summary>Saves a little waiting. The caller shows the tree growing into it.</summary>
        public bool TrySun(int plot, DateTime nowUtc, int localDay)
        {
            if (!CanSun(plot, nowUtc, localDay)) return false;
            if (data.sunDay != localDay)
            {
                data.sunDay = localDay;
                data.sunUsed = 0;
            }
            data.sunUsed++;
            Plot(plot).bonusSeconds += (long)SunBoost.TotalSeconds;
            return true;
        }

        // ---------- Harvest ----------

        /// <summary>Records one picked garden fruit. True when the whole tree is now picked.</summary>
        public bool PickFruit(int plot, string fruitId, DateTime nowUtc)
        {
            if (Stage(plot, nowUtc) != GardenStage.Fruit || string.IsNullOrEmpty(fruitId)) return false;
            GardenPlotData bed = Plot(plot);
            if (!bed.pickedFruitIds.Contains(fruitId)) bed.pickedFruitIds.Add(fruitId);
            if (bed.pickedFruitIds.Count < FruitPerTree) return false;
            // All picked: the tree rests, then fruits again. It never wilts.
            bed.harvested = true;
            bed.harvests++;
            bed.plantedTicks = nowUtc.Ticks;
            bed.bonusSeconds = 0;
            bed.lastWateredTicks = 0;
            bed.pickedFruitIds.Clear();
            return true;
        }

        /// <summary>A resting tree that has waited long enough carries new fruit.</summary>
        public bool RefreshResting(int plot, DateTime nowUtc)
        {
            GardenPlotData bed = Plot(plot);
            if (!bed.harvested || string.IsNullOrEmpty(bed.speciesId)) return false;
            if (Elapsed(bed, nowUtc) < RestTime) return false;
            bed.harvested = false;
            // Planted far enough back that the tree counts as fully grown again.
            bed.plantedTicks = (nowUtc - GrowTime).Ticks;
            bed.bonusSeconds = 0;
            bed.lastWateredTicks = 0;
            bed.pickedFruitIds.Clear();
            return true;
        }

        public bool RefreshAll(DateTime nowUtc)
        {
            bool changed = false;
            for (int i = 0; i < PlotCount; i++) changed |= RefreshResting(i, nowUtc);
            return changed;
        }

        private static TimeSpan Elapsed(GardenPlotData bed, DateTime nowUtc)
        {
            // A clock set backwards never makes a tree shrink.
            long ticks = nowUtc.Ticks - bed.plantedTicks;
            if (ticks < 0) ticks = 0;
            return TimeSpan.FromTicks(ticks) + TimeSpan.FromSeconds(Math.Max(0, bed.bonusSeconds)) +
                MoistExtra(bed, nowUtc);
        }

        /// <summary>The extra growth of the current (or last) moist spell, earned bit by bit.</summary>
        private static TimeSpan MoistExtra(GardenPlotData bed, DateTime nowUtc)
        {
            if (bed.lastWateredTicks == 0) return TimeSpan.Zero;
            long from = Math.Max(bed.lastWateredTicks, bed.plantedTicks);
            long moist = Math.Min(Math.Max(0, nowUtc.Ticks - from), MoistTime.Ticks);
            return TimeSpan.FromTicks((long)(moist * (MoistGrowthRate - 1.0)));
        }

        private static bool ValidPlot(int plot) => plot >= 0 && plot < PlotCount;

        /// <summary>
        /// The tree's own story in a few words: "PLANTED TODAY", "PLANTED 5 DAYS AGO",
        /// with "2 HARVESTS" once it has given fruit. Days follow the phone's calendar.
        /// </summary>
        public static string AgeLine(GardenPlotData bed, DateTime nowUtc)
        {
            if (bed == null || string.IsNullOrEmpty(bed.speciesId) || bed.firstPlantedTicks <= 0) return "";
            DateTime planted = new DateTime(bed.firstPlantedTicks, DateTimeKind.Utc).ToLocalTime().Date;
            DateTime today = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc).ToLocalTime().Date;
            int days = Math.Max(0, (int)Math.Round((today - planted).TotalDays));
            string line = days == 0 ? "PLANTED TODAY" : days == 1 ? "PLANTED YESTERDAY" : "PLANTED " + days + " DAYS AGO";
            if (bed.harvests == 1) line += "  -  1 HARVEST";
            else if (bed.harvests > 1) line += "  -  " + bed.harvests + " HARVESTS";
            return line;
        }

        /// <summary>"about 3 h", "about 25 min", "a moment".</summary>
        public static string Describe(TimeSpan span)
        {
            if (span.TotalMinutes < 1) return "a moment";
            if (span.TotalHours < 1) return "about " + Math.Max(1, (int)Math.Ceiling(span.TotalMinutes)) + " min";
            if (span.TotalHours < 36) return "about " + (int)Math.Ceiling(span.TotalHours) + " h";
            return "about " + (int)Math.Round(span.TotalDays) + " days";
        }
    }
}
