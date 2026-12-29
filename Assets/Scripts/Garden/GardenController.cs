using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree.Garden
{
    /// <summary>
    /// The player's own garden. Every fully picked orchard tree gives a seed; a
    /// planted seed grows by itself over a day and a half and never wilts. The
    /// young tree is built for how far it has grown (a sprout really is a
    /// sprout), and the player sees it grow into each new size. Care is a small
    /// pleasure, never a duty: water falls on the soil, the soil darkens, the
    /// tree drinks and grows faster for a while; optional sunshine saves a
    /// little waiting. Uses the orchard's tree, camera and scene, one bed at a time.
    /// </summary>
    public sealed class GardenController : MonoBehaviour
    {
        private const string SeenGrowthKey = "FruitTree.Garden.SeenGrowth";
        /// <summary>PlayerPrefs key of the garden's second copy.</summary>
        public const string MirrorKey = "FruitTree.Garden.Copy";
        private const EnvironmentTheme GardenTheme = EnvironmentTheme.Park;
        private const int Drops = 64;
        private static readonly Color DrySoil = new Color(.58f, .42f, .29f);
        private static readonly Color WetSoil = new Color(.27f, .18f, .12f);
        private static readonly Color DropColor = new Color(.56f, .75f, .92f);
        private static readonly Color MoteColor = new Color(1f, .9f, .55f);
        private static GardenController instance;

        private OrchardGameController orchard;
        private FruitTreeScreenFlow flow;
        private TreeGenerator tree;
        private OrbitPickingCamera orbitCamera;
        private EnvironmentController environment;
        private OrchardAudio orchardAudio;
        private GardenSaveRepository saves;
        private GardenState state;
        private GardenScreen screen;
        private AudioSource sound;
        private AudioClip pourClip, chimeClip, rustleClip;
        private int plot;
        private bool inGarden;
        private GardenStage shownStage;
        private float nextRefresh, shownMoisture, soilDrinksAt;
        private Coroutine growing, sway, pouring, showering;
        private GameObject soil;
        private Transform can;
        private Vector3 canRestPosition;
        private Quaternion canRestRotation = Quaternion.identity;
        private Material soilMaterial, dropMaterial, moteMaterial;
        /// <summary>How far the can tips forward to pour.</summary>
        private const float PourTilt = 40f;
        private readonly List<Transform> drops = new List<Transform>();
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();

        public static bool IsInGarden => instance != null && instance.inGarden;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            var orchard = FindFirstObjectByType<OrchardGameController>();
            var flow = FindFirstObjectByType<FruitTreeScreenFlow>();
            if (orchard == null || flow == null || orchard.tree == null) return;
            new GameObject("Garden").AddComponent<GardenController>().Bind(orchard, flow);
        }

        private void Bind(OrchardGameController owner, FruitTreeScreenFlow screens)
        {
            instance = this;
            orchard = owner;
            flow = screens;
            tree = owner.tree;
            orbitCamera = owner.orbitCamera;
            environment = owner.environment;
        }

        private IEnumerator Start()
        {
            // The orchard loads its save in its own Start; wait for it.
            while (orchard != null && !orchard.IsReady) yield return null;
            if (orchard == null) yield break;
            orchardAudio = FindFirstObjectByType<OrchardAudio>();
            saves = new GardenSaveRepository(Application.persistentDataPath, MirrorKey);
            GardenSaveData loaded = saves.Load();
            // Garden files that are there but cannot be read are kept aside, never written over.
            if (loaded == null && saves.Exists) saves.KeepUnreadable();
            state = new GardenState(loaded);
            if (state.IsBare)
            {
                // A welcome seed, and one for every tree already picked clean. Also
                // restores the seeds of a garden whose save was lost (an early
                // build could not read its own garden file and wrote an empty one).
                state.AddSeed("apple");
                foreach (string species in orchard.ClearedSpecies()) state.AddSeed(species);
                Save();
            }
            orchard.TreeCleared += OnOrchardTreeCleared;
            AdMobRewardedProvider.ReadyChanged += OnSunReadyChanged;
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            AddHomeButton();
        }

        private void OnDestroy()
        {
            if (orchard != null) orchard.TreeCleared -= OnOrchardTreeCleared;
            if (tree != null) tree.FruitPicked -= OnGardenFruitPicked;
            if (orbitCamera != null) orbitCamera.TappedWithoutFruit -= OnTapped;
            AdMobRewardedProvider.ReadyChanged -= OnSunReadyChanged;
            if (pourClip != null) Destroy(pourClip);
            if (chimeClip != null) Destroy(chimeClip);
            if (rustleClip != null) Destroy(rustleClip);
            foreach (UnityEngine.Object item in owned) if (item != null) Destroy(item);
            if (instance == this) instance = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        private void OnOrchardTreeCleared()
        {
            if (state == null) return;
            string species = orchard.ActiveSpeciesId;
            state.AddSeed(species);
            Save();
            if (orchard.hud != null && orchard.hud.messageText != null)
                orchard.hud.messageText.text = "Tree cleared! A " + species + " seed is waiting in your garden.";
        }

        private void OnSunReadyChanged()
        {
            if (inGarden) RefreshInfo();
        }

        // ---------- Entering and leaving ----------

        public void Open()
        {
            if (state == null || inGarden) return;
            inGarden = true;
            state.RefreshAll(DateTime.UtcNow);
            Save();
            orchard.CloseTreeMenu();
            orchard.HarvestSuspended = true;
            if (flow.homePanel != null) flow.homePanel.SetActive(false);
            if (flow.gameplayControls != null) flow.gameplayControls.SetActive(false);
            if (flow.pause != null) flow.pause.Resume();
            if (orbitCamera != null)
            {
                orbitCamera.enabled = true;
                orbitCamera.SetCloseUp(true);
            }
            if (environment != null) environment.ApplyThemeDirect(GardenTheme);
            tree.FruitPicked += OnGardenFruitPicked;
            if (orbitCamera != null) orbitCamera.TappedWithoutFruit += OnTapped;
            EnsureScreen();
            EnsureSoil();
            soil.SetActive(true);
            screen.Show();
            plot = FirstPlantedPlot();
            ShowPlot();
        }

        public void Close()
        {
            if (!inGarden) return;
            inGarden = false;
            StopAllCoroutines();
            growing = sway = pouring = showering = null;
            StopPouring();
            tree.FruitPicked -= OnGardenFruitPicked;
            if (orbitCamera != null) orbitCamera.TappedWithoutFruit -= OnTapped;
            screen.Hide();
            soil.SetActive(false);
            Save();
            tree.transform.localScale = Vector3.one;
            tree.transform.localRotation = Quaternion.identity;
            if (orbitCamera != null) orbitCamera.SetCloseUp(false);
            orchard.HarvestSuspended = false;
            orchard.RedisplayActiveTree(); // Also brings back the orchard tree's scenery.
            flow.ReturnHome();
        }

        /// <summary>Android Back: close the seed list, then leave the garden.</summary>
        public static bool HandleBack()
        {
            if (!IsInGarden) return false;
            if (instance.screen.IsPickingSeed) instance.screen.HideSeedPicker();
            else instance.Close();
            return true;
        }

        private void Update()
        {
            if (!inGarden) return;
            DateTime now = DateTime.UtcNow;
            // The soil darkens as it drinks (once the water reaches it) and slowly pales as it dries.
            float moisture = state.Moisture(plot, now);
            if (Time.unscaledTime < soilDrinksAt) moisture = Mathf.Min(moisture, shownMoisture);
            shownMoisture = Mathf.MoveTowards(shownMoisture, moisture, Time.unscaledDeltaTime * .7f);
            PaintSoil(shownMoisture);

            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 15f;
            bool changed = state.RefreshAll(now);
            GardenStage stage = state.Stage(plot, now);
            if (changed || stage != shownStage) { ShowPlot(); return; }
            // While the player watches, the young tree keeps growing a little.
            if (growing == null && IsYoung(stage) && state.Growth(plot, now) - tree.YoungGrowth > .004f)
                GrowYoungTo((float)state.Growth(plot, now), null);
            RefreshInfo();
        }

        // ---------- Showing a bed ----------

        private static bool IsYoung(GardenStage stage) =>
            stage == GardenStage.Sprout || stage == GardenStage.Sapling ||
            stage == GardenStage.YoungTree || stage == GardenStage.Blossom;

        private static int TreeSeed(int bed) => 7001 + bed * 131;

        private int FirstPlantedPlot()
        {
            for (int i = 0; i < GardenState.PlotCount; i++)
                if (!string.IsNullOrEmpty(state.Plot(i).speciesId)) return i;
            return 0;
        }

        private void Browse(int step)
        {
            plot = (plot + step + GardenState.PlotCount) % GardenState.PlotCount;
            ShowPlot();
        }

        private void ShowPlot()
        {
            if (growing != null) { StopCoroutine(growing); growing = null; }
            StopPouring();
            DateTime now = DateTime.UtcNow;
            GardenPlotData bed = state.Plot(plot);
            shownStage = state.Stage(plot, now);
            shownMoisture = state.Moisture(plot, now);
            tree.transform.localScale = Vector3.one;
            tree.transform.localRotation = Quaternion.identity;
            float growth = (float)state.Growth(plot, now);
            // How grown the player last saw this tree: since then it has grown.
            float seen = Mathf.Min(PlayerPrefs.GetFloat(SeenGrowthKey + plot, growth), growth);
            if (shownStage == GardenStage.Empty)
            {
                tree.ClearTree(); // An empty bed: just the soil, waiting for a seed.
            }
            else if (IsYoung(shownStage))
            {
                tree.GenerateYoung(bed.speciesId, TreeSeed(plot), seen);
                if (seen < growth - .003f) GrowYoungTo(growth, null);
            }
            else if (shownStage == GardenStage.Fruit && seen < .999f)
            {
                // It ripened while the player was away: grow the last bit, then bloom into fruit.
                tree.GenerateYoung(bed.speciesId, TreeSeed(plot), seen);
                GrowYoungTo(.999f, () => ShowGrownTree(true));
            }
            else ShowGrownTree(false);
            PlayerPrefs.SetFloat(SeenGrowthKey + plot, growth);
            PlaceCan();
            StartCoroutine(FitNextFrame());
            RefreshInfo();
        }

        private void ShowGrownTree(bool ripenNow)
        {
            GardenPlotData bed = state.Plot(plot);
            tree.Configure(bed.speciesId, GardenState.FruitPerTree, TreeSeed(plot));
            if (ripenNow)
            {
                // Blossom, then fruit swelling: the orchard's own regrowth.
                tree.ResetHarvestAnimated();
                PlayChime();
                StartCoroutine(FitNextFrame(true));
            }
            else tree.RestorePickedFruits(shownStage == GardenStage.Fruit ? bed.pickedFruitIds : AllFruitIds());
        }

        private IEnumerator FitNextFrame(bool smooth = false)
        {
            // Old tree objects are destroyed at the end of the frame.
            yield return null;
            if (orbitCamera != null) orbitCamera.FitTreeInPortrait(smooth);
            CrownShadow.RebuildSoon();
        }

        private void GrowYoungTo(float target, Action then)
        {
            if (growing != null) StopCoroutine(growing);
            growing = StartCoroutine(GrowYoung(tree.YoungGrowth, target, then));
        }

        /// <summary>The young tree grows into its new size: new leaves unfold, shoots lengthen.</summary>
        private IEnumerator GrowYoung(float from, float to, Action then)
        {
            string species = state.Plot(plot).speciesId;
            int treeSeed = TreeSeed(plot);
            float seconds = Mathf.Clamp(1.6f + (to - from) * 10f, 1.6f, 4.5f);
            GardenStage stage = GardenState.StageAt(from);
            // Thirty times a second, in place: the tree's meshes are refilled (a few
            // millimetres of growth each time, too little to see as a step) and its
            // tap colliders wait for the end.
            float nextBuild = 0f;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (t >= nextBuild)
                {
                    float g = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds));
                    tree.GenerateYoung(species, treeSeed, g, false);
                    if (orbitCamera != null) orbitCamera.FitTreeInPortrait(true);
                    GardenStage now = GardenState.StageAt(g);
                    if (now != stage) { stage = now; PlayChime(); }
                    nextBuild = t + 1f / 30f;
                }
                yield return null;
            }
            tree.GenerateYoung(species, treeSeed, to);
            if (orbitCamera != null) orbitCamera.FitTreeInPortrait(true);
            CrownShadow.RebuildSoon();
            growing = null;
            then?.Invoke();
        }

        private static List<string> AllFruitIds()
        {
            var ids = new List<string>(GardenState.FruitPerTree);
            for (int i = 0; i < GardenState.FruitPerTree; i++) ids.Add("fruit_" + i.ToString("D4"));
            return ids;
        }

        private static int LocalDay => (int)(DateTime.Now.Date - new DateTime(2020, 1, 1)).TotalDays;

        private void RefreshInfo()
        {
            DateTime now = DateTime.UtcNow;
            GardenPlotData bed = state.Plot(plot);
            GardenStage stage = state.Stage(plot, now);
            string wait = GardenState.Describe(state.TimeToFruit(plot, now));
            string name = stage == GardenStage.Empty ? "EMPTY BED" : TreeTitle(bed.speciesId);
            string status;
            switch (stage)
            {
                case GardenStage.Empty:
                    status = state.TotalSeeds > 0 ? "Plant a seed here. It grows by itself."
                        : "Pick every fruit on an orchard tree to earn its seed.";
                    break;
                case GardenStage.Sprout: status = "A tiny sprout. Fruit in " + wait + "."; break;
                case GardenStage.Sapling: status = "A young sapling. Fruit in " + wait + "."; break;
                case GardenStage.YoungTree: status = "Growing strong. Fruit in " + wait + "."; break;
                case GardenStage.Blossom: status = "In blossom! Fruit in " + wait + "."; break;
                case GardenStage.Fruit:
                    status = "Ripe fruit! Turn the tree and pick it:  " + bed.pickedFruitIds.Count +
                        " / " + GardenState.FruitPerTree;
                    break;
                default: status = "Resting after the harvest. New fruit in " + wait + "."; break;
            }

            string action;
            bool enabled, water = false;
            float growth = stage == GardenStage.Empty ? -1f : (float)state.Growth(plot, now);
            if (stage == GardenStage.Empty)
            {
                enabled = state.TotalSeeds > 0;
                action = enabled ? "PLANT A SEED" : "NO SEEDS YET";
            }
            else if (stage == GardenStage.Fruit)
            {
                enabled = false;
                action = "PICK THE FRUIT";
                growth = 1f - bed.pickedFruitIds.Count / (float)GardenState.FruitPerTree;
            }
            else
            {
                water = true;
                enabled = state.CanWater(plot, now);
                action = enabled ? "WATER" : "SOIL IS MOIST";
                status += enabled ? "\nThe soil is dry. Water helps it grow faster."
                    : "\nIt is drinking and growing faster for " +
                      GardenState.Describe(state.SoilMoistFor(plot, now)) + ".";
                if (stage == GardenStage.Resting)
                    growth = 1f - (float)(state.TimeToFruit(plot, now).TotalSeconds / GardenState.RestTime.TotalSeconds);
            }

            string sun = null;
            bool sunEnabled = false;
            if (AdMobRewardedProvider.Available && stage != GardenStage.Empty && stage != GardenStage.Fruit)
            {
                int left = state.SunLeft(LocalDay);
                if (left <= 0) sun = "MORE SUNSHINE TOMORROW";
                else if (!AdMobRewardedProvider.IsReady) sun = "SUNSHINE IS ON ITS WAY...";
                else
                {
                    sunEnabled = growing == null;
                    sun = AdMobRewardedProvider.IsFree ? "SUNSHINE: 2 H SOONER" : "WATCH A VIDEO: 2 H SOONER";
                }
            }
            string bedLine = "BED " + (plot + 1) + " OF " + GardenState.PlotCount;
            string age = GardenState.AgeLine(bed, now);
            if (age.Length > 0) bedLine += "  -  " + age;
            screen.SetInfo(bedLine, name, status, action,
                enabled, water, state.TotalSeeds, true, growth, sun, sunEnabled);
        }

        public static string TreeTitle(string species)
        {
            return string.IsNullOrEmpty(species) ? "" : species.ToUpperInvariant() + " TREE";
        }

        // ---------- Care ----------

        private void OnAction()
        {
            DateTime now = DateTime.UtcNow;
            GardenStage stage = state.Stage(plot, now);
            if (stage == GardenStage.Empty)
            {
                var seeds = new List<KeyValuePair<string, int>>();
                foreach (string species in state.SeedSpecies())
                    seeds.Add(new KeyValuePair<string, int>(species, state.SeedCount(species)));
                if (seeds.Count > 0) screen.ShowSeedPicker(seeds);
                return;
            }
            if (!state.TryWater(plot, now)) return;
            Save();
            StartWatering();
            RefreshInfo();
        }

        /// <summary>The can lifts, pours over the soil and goes back; without it, water simply falls.</summary>
        private void StartWatering()
        {
            StopPouring();
            if (can == null || Camera.main == null)
            {
                PlayPour();
                showering = StartCoroutine(Shower(false));
                soilDrinksAt = Time.unscaledTime + .45f;
                if (sway != null) StopCoroutine(sway);
                sway = StartCoroutine(Sway(.9f, SwayDegrees(5f, 2.4f)));
                return;
            }
            // Lift and tip take about a second; the soil stays as it is until the water lands.
            soilDrinksAt = Time.unscaledTime + 1.5f;
            pouring = StartCoroutine(Pour());
        }

        private void OnSun()
        {
            DateTime now = DateTime.UtcNow;
            if (!state.CanSun(plot, now, LocalDay)) return;
            int bed = plot;
            AdMobRewardedProvider.TryShow(earned =>
            {
                if (!earned || !inGarden || bed != plot) return;
                if (!state.TrySun(bed, DateTime.UtcNow, LocalDay)) return;
                Save();
                PlayChime();
                StopPouring();
                showering = StartCoroutine(Shower(true));
                DateTime later = DateTime.UtcNow;
                state.RefreshAll(later);
                GardenStage stage = state.Stage(bed, later);
                float growth = (float)state.Growth(bed, later);
                PlayerPrefs.SetFloat(SeenGrowthKey + bed, growth);
                if (IsYoung(stage)) GrowYoungTo(growth, RefreshInfo);
                else if (stage == GardenStage.Fruit && shownStage != GardenStage.Fruit)
                {
                    shownStage = GardenStage.Fruit;
                    GrowYoungTo(.999f, () => { ShowGrownTree(true); RefreshInfo(); });
                }
                else if (stage != shownStage) ShowPlot();
                RefreshInfo();
            });
        }

        private void Plant(string species)
        {
            screen.HideSeedPicker();
            DateTime now = DateTime.UtcNow;
            if (!state.TryPlant(plot, species, now)) return;
            // A new seed is always watered in, so the first moist hours come with it.
            state.TryWater(plot, now);
            PlayerPrefs.SetFloat(SeenGrowthKey + plot, 0f);
            Save();
            ShowPlot();
            shownMoisture = 0f; // Still dry until the can has poured.
            StartWatering();
        }

        // ---------- Touch ----------

        /// <summary>A tap that took no fruit: on the tree or its bed it touches the tree; on an empty bed it offers seeds.</summary>
        private void OnTapped(Vector2 point, Collider hit)
        {
            if (!inGarden || screen == null || screen.IsPickingSeed || pouring != null) return;
            GardenStage stage = state.Stage(plot, DateTime.UtcNow);
            if (stage == GardenStage.Empty)
            {
                if (TapIsOnBed(point)) OnAction();
                return;
            }
            // Ripe trees are for picking: a missed fruit should not set the branches moving.
            if (stage == GardenStage.Fruit) return;
            bool onTree = hit != null && hit.transform.IsChildOf(tree.transform);
            if (onTree || TapIsOnBed(point)) TouchTree();
        }

        private bool TapIsOnBed(Vector2 point)
        {
            Camera view = Camera.main;
            if (view == null) return false;
            Ray ray = view.ScreenPointToRay(point);
            Vector3 root = tree.transform.position;
            if (!new Plane(Vector3.up, root).Raycast(ray, out float enter)) return false;
            Vector3 at = ray.GetPoint(enter) - root;
            at.y = 0f;
            return at.magnitude <= GardenProps.BorderRadius + .08f;
        }

        /// <summary>The tree under the hand: a soft rustle and a little sway, like a real young tree.</summary>
        private void TouchTree()
        {
            if (sway != null) StopCoroutine(sway);
            sway = StartCoroutine(Sway(0f, SwayDegrees(7f, 1.6f)));
            PlayRustle();
            Haptics.Tick();
        }

        /// <summary>Small trees bend further than big ones.</summary>
        private float SwayDegrees(float sprout, float grown) =>
            Mathf.Lerp(sprout, grown, Mathf.InverseLerp(.3f, 2.5f, CurrentTreeHeight()));

        private float CurrentTreeHeight()
        {
            if (string.IsNullOrEmpty(tree.SpeciesId) || state.Stage(plot, DateTime.UtcNow) == GardenStage.Empty) return 0f;
            return tree.YoungGrowth < 1f ? TreeGenerator.YoungTreeHeight(tree.SpeciesId, tree.YoungGrowth) : 4f;
        }

        private void OnGardenFruitPicked(Apple fruit)
        {
            if (!inGarden || fruit == null) return;
            bool done = state.PickFruit(plot, fruit.StableFruitId, DateTime.UtcNow);
            Save();
            if (done)
            {
                shownStage = GardenStage.Resting;
                PlayChime();
            }
            RefreshInfo();
        }

        private void Save()
        {
            if (saves != null && state != null) saves.Save(state.Data);
            PlayerPrefs.Save();
        }

        // ---------- The bed, the water and the sunshine ----------

        private void EnsureSoil()
        {
            if (soil != null) return;
            soil = new GameObject("Garden Soil");
            soil.transform.SetParent(tree.transform.parent, false);
            soil.transform.position = tree.transform.position;
            Mesh mesh = Own(CreateSoilMesh());
            soil.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = soil.AddComponent<MeshRenderer>();
            soilMaterial = Own(new Material(Shader.Find("Standard")) { name = "Garden Soil", color = DrySoil });
            soilMaterial.mainTexture = Own(CreateSoilTexture());
            renderer.sharedMaterial = soilMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dropMaterial = Own(new Material(Shader.Find("Standard")) { name = "Water Drop", color = DropColor });
            if (dropMaterial.HasProperty("_Glossiness")) dropMaterial.SetFloat("_Glossiness", .9f);
            moteMaterial = Own(new Material(Shader.Find("Standard")) { name = "Sun Mote", color = MoteColor });
            if (moteMaterial.HasProperty("_EmissionColor"))
            {
                moteMaterial.EnableKeyword("_EMISSION");
                moteMaterial.SetColor("_EmissionColor", MoteColor * .8f);
            }
            for (int i = 0; i < Drops; i++)
            {
                var drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                drop.name = "Garden Drop";
                Destroy(drop.GetComponent<Collider>());
                drop.transform.SetParent(transform, false);
                drop.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                drop.SetActive(false);
                drops.Add(drop.transform);
            }
            // The log edging and the watering can: they make it a bed someone looks after.
            var props = Resources.Load<Material>("WildlifeMaterial");
            if (props != null)
            {
                Material propMaterial = Own(new Material(props) { name = "Garden Props" });
                Prop("Garden Border", Own(GardenProps.BuildBorder()), propMaterial);
                can = Prop("Watering Can", Own(GardenProps.BuildWateringCan()), propMaterial).transform;
            }
            soil.SetActive(false);
        }

        private GameObject Prop(string name, Mesh mesh, Material material)
        {
            var prop = new GameObject(name);
            prop.transform.SetParent(soil.transform, false);
            prop.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = prop.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return prop;
        }

        /// <summary>The bed seen from the camera: the tree's foot, the way into the picture, and to its right.</summary>
        private void FlatFrame(out Vector3 root, out Vector3 away, out Vector3 right)
        {
            root = tree.transform.position;
            away = Camera.main != null ? root - Camera.main.transform.position : Vector3.forward;
            away.y = 0f;
            away = away.sqrMagnitude > .0001f ? away.normalized : Vector3.forward;
            right = Vector3.Cross(Vector3.up, away);
        }

        /// <summary>The can waits just outside the edging, behind the tree and to its right, seen side on.</summary>
        private void PlaceCan()
        {
            if (can == null) return;
            FlatFrame(out Vector3 root, out Vector3 away, out Vector3 right);
            canRestPosition = root + away * .97f + right * .36f;
            canRestRotation = Quaternion.LookRotation(-right * .92f - away * .3f, Vector3.up);
            if (pouring == null)
            {
                can.position = canRestPosition;
                can.rotation = canRestRotation;
            }
        }

        private void StopPouring()
        {
            if (pouring != null) { StopCoroutine(pouring); pouring = null; }
            if (showering != null) { StopCoroutine(showering); showering = null; }
            foreach (Transform drop in drops) drop.gameObject.SetActive(false);
            soilDrinksAt = 0f;
            if (can != null)
            {
                can.position = canRestPosition;
                can.rotation = canRestRotation;
            }
        }

        /// <summary>
        /// The can lifts from beside the bed, tips over the soil by the trunk and
        /// pours; the soil darkens as the water lands and the tree gives a happy
        /// little sway. Then the can goes back to its place.
        /// </summary>
        private IEnumerator Pour()
        {
            FlatFrame(out Vector3 root, out Vector3 away, out Vector3 right);
            float size = Mathf.InverseLerp(.3f, 2.5f, CurrentTreeHeight());
            // The close portrait view of a sprout is narrow: the can pours from just behind
            // it, spout towards the viewer. A bigger tree is seen from further away, so the
            // can comes in from its right side. It never hides the tree either way.
            Vector3 rose = root + right * Mathf.Lerp(.1f, .5f, size) + away * Mathf.Lerp(.14f, -.06f, size) +
                Vector3.up * Mathf.Lerp(.34f, .95f, size);
            Vector3 spout = (-right * Mathf.Lerp(.5f, 1f, size) - away * Mathf.Lerp(.85f, .1f, size)).normalized;
            Quaternion level = Quaternion.LookRotation(spout, Vector3.up);
            Quaternion tipped = level * Quaternion.Euler(PourTilt, 0f, 0f);
            Vector3 pourAt = rose - tipped * GardenProps.RoseLocal;
            Vector3 hoverAt = pourAt + Vector3.up * .05f;

            yield return MoveCan(can.position, can.rotation, hoverAt, level, .6f, .2f);
            yield return MoveCan(hoverAt, level, pourAt, tipped, .35f, 0f);
            PlayPour();
            showering = StartCoroutine(Shower(false, can.TransformPoint(GardenProps.RoseLocal)));
            soilDrinksAt = Time.unscaledTime + .45f;
            if (sway != null) StopCoroutine(sway);
            sway = StartCoroutine(Sway(.5f, SwayDegrees(5f, 2.4f)));
            for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime)
            {
                // A small living wobble while the water runs.
                can.rotation = tipped * Quaternion.Euler(Mathf.Sin(t * 7f) * 1.5f, 0f, 0f);
                yield return null;
            }
            yield return MoveCan(pourAt, can.rotation, hoverAt, level, .35f, 0f);
            yield return MoveCan(hoverAt, level, canRestPosition, canRestRotation, .65f, .2f);
            pouring = null;
        }

        private IEnumerator MoveCan(Vector3 fromPosition, Quaternion fromRotation, Vector3 toPosition,
            Quaternion toRotation, float seconds, float arc)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float s = Mathf.SmoothStep(0f, 1f, t / seconds);
                can.position = Vector3.Lerp(fromPosition, toPosition, s) + Vector3.up * (arc * Mathf.Sin(s * Mathf.PI));
                can.rotation = Quaternion.Slerp(fromRotation, toRotation, s);
                yield return null;
            }
            can.position = toPosition;
            can.rotation = toRotation;
        }

        private T Own<T>(T item) where T : UnityEngine.Object
        {
            owned.Add(item);
            return item;
        }

        private void PaintSoil(float moisture)
        {
            if (soilMaterial == null) return;
            soilMaterial.color = Color.Lerp(DrySoil, WetSoil, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(moisture * 1.3f)));
            if (soilMaterial.HasProperty("_Glossiness"))
                soilMaterial.SetFloat("_Glossiness", Mathf.Lerp(.08f, .42f, moisture));
        }

        /// <summary>A small round bed of soil, slightly raised, with a soft uneven edge.</summary>
        public static Mesh CreateSoilMesh()
        {
            const int rings = 4, sides = 28;
            const float radius = .62f;
            var vertices = new List<Vector3> { new Vector3(0f, .035f, 0f) };
            var triangles = new List<int>();
            for (int ring = 1; ring <= rings; ring++)
            {
                float r = radius * ring / rings;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float edge = ring == rings ? 1f + .07f * Mathf.Sin(a * 5f + 1.3f) + .04f * Mathf.Sin(a * 9f) : 1f;
                    float y = Mathf.Lerp(.035f, .004f, Mathf.Pow(ring / (float)rings, 2f)) +
                        .006f * Mathf.Sin(a * 7f + ring * 2.1f);
                    vertices.Add(new Vector3(Mathf.Cos(a) * r * edge, y, Mathf.Sin(a) * r * edge));
                }
            }
            for (int s = 0; s < sides; s++) triangles.AddRange(new[] { 0, 1 + (s + 1) % sides, 1 + s });
            for (int ring = 1; ring < rings; ring++)
            {
                int inner = 1 + (ring - 1) * sides, outer = 1 + ring * sides;
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    triangles.AddRange(new[] { inner + s, inner + n, outer + s });
                    triangles.AddRange(new[] { inner + n, outer + n, outer + s });
                }
            }
            var mesh = new Mesh { name = "Garden Soil" };
            var uv = new List<Vector2>(vertices.Count);
            foreach (Vector3 v in vertices) uv.Add(new Vector2(v.x, v.z) * 1.4f);
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Crumbly garden soil: clumps, small dark hollows and a few pale grains.</summary>
        public static Texture2D CreateSoilTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, true) { name = "Garden Soil", wrapMode = TextureWrapMode.Repeat };
            var pixels = new Color32[size * size];
            var rng = new System.Random(4242);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    // Tileable noise from a few whole-period waves plus fine grain.
                    float clumps = .5f + .25f * Mathf.Sin((u * 5f + Mathf.Sin(v * 6.283f * 2f) * .3f) * 6.283f) *
                        Mathf.Sin((v * 4f + Mathf.Sin(u * 6.283f * 3f) * .25f) * 6.283f) +
                        .12f * Mathf.Sin((u * 11f + v * 7f) * 6.283f);
                    float grain = (float)rng.NextDouble();
                    float shade = Mathf.Clamp01(.62f + clumps * .5f + (grain - .5f) * .35f);
                    if (grain > .985f) shade = 1.35f;
                    byte value = (byte)Mathf.Clamp(shade * 190f, 0f, 255f);
                    pixels[y * size + x] = new Color32(value, (byte)(value * .93f), (byte)(value * .86f), 255);
                }
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>Water poured onto the soil (from the can's rose when given), or warm sunshine drifting down.</summary>
        private IEnumerator Shower(bool sunshine, Vector3? from = null)
        {
            if (drops.Count == 0 || Camera.main == null) yield break;
            Vector3 root = tree.transform.position;
            Vector3 toCamera = Camera.main.transform.position - root;
            toCamera.y = 0f;
            toCamera = toCamera.sqrMagnitude > .01f ? toCamera.normalized : Vector3.back;
            Vector3 side = Vector3.Cross(Vector3.up, toCamera);
            float height = tree.YoungGrowth < 1f ? TreeGenerator.YoungTreeHeight(tree.SpeciesId, tree.YoungGrowth) : 4f;
            Vector3 spout = from ?? root + toCamera * .55f + side * .35f + Vector3.up * Mathf.Clamp(height * .55f + .35f, .6f, 1.6f);
            var rng = new System.Random(System.Environment.TickCount);
            float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var start = new Vector3[drops.Count];
            var velocity = new Vector3[drops.Count];
            var born = new float[drops.Count];
            float flight = sunshine ? 1.6f : .42f;
            Vector3 gravity = sunshine ? Vector3.down * .4f : Vector3.down * 9.8f;
            for (int i = 0; i < drops.Count; i++)
            {
                born[i] = i / (float)drops.Count * (sunshine ? 1.2f : 1.1f);
                if (sunshine)
                {
                    start[i] = root + new Vector3(Rand(-1f, 1f), 0f, Rand(-1f, 1f)) * Mathf.Max(.4f, height * .45f) +
                        Vector3.up * (height + Rand(.2f, .7f));
                    Vector3 end = root + new Vector3(Rand(-.6f, .6f), 0f, Rand(-.6f, .6f)) * Mathf.Max(.3f, height * .35f) +
                        Vector3.up * (height * Rand(.3f, .9f));
                    velocity[i] = (end - start[i] - .5f * gravity * flight * flight) / flight;
                }
                else
                {
                    start[i] = spout + new Vector3(Rand(-.02f, .02f), Rand(-.02f, .02f), Rand(-.02f, .02f));
                    // From the can the water falls in a soft cone just ahead of the rose, by the trunk.
                    Vector3 aim = from.HasValue ? Vector3.Lerp(new Vector3(spout.x, root.y, spout.z), root, .45f) : root;
                    float spread = from.HasValue ? .15f : .32f;
                    Vector3 end = aim + new Vector3(Rand(-spread, spread), .02f, Rand(-spread, spread));
                    velocity[i] = (end - start[i] - .5f * gravity * flight * flight) / flight;
                }
                var renderer = drops[i].GetComponent<MeshRenderer>();
                renderer.sharedMaterial = sunshine ? moteMaterial : dropMaterial;
            }
            float total = born[drops.Count - 1] + flight;
            // Drops are sized for a tree seen from a few metres; seen up close they shrink to stay drops.
            float dropScale = Mathf.Clamp(Vector3.Distance(Camera.main.transform.position, root) / 4.5f, .5f, 1.1f);
            for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
            {
                for (int i = 0; i < drops.Count; i++)
                {
                    float age = t - born[i];
                    bool alive = age >= 0f && age < flight;
                    if (drops[i].gameObject.activeSelf != alive) drops[i].gameObject.SetActive(alive);
                    if (!alive) continue;
                    drops[i].position = start[i] + velocity[i] * age + .5f * gravity * age * age;
                    if (sunshine)
                    {
                        float glow = Mathf.Sin(age / flight * Mathf.PI);
                        drops[i].localScale = Vector3.one * (.035f * glow);
                    }
                    else
                    {
                        Vector3 v = velocity[i] + gravity * age;
                        drops[i].rotation = Quaternion.FromToRotation(Vector3.up, v);
                        drops[i].localScale = new Vector3(.011f, .034f, .011f) * dropScale;
                    }
                }
                yield return null;
            }
            foreach (Transform drop in drops) drop.gameObject.SetActive(false);
        }

        private IEnumerator Sway(float delay, float degrees)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            const float seconds = 2.4f;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                float fade = 1f - t / seconds;
                float tilt = degrees * fade * fade;
                tree.transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 5.5f) * tilt, 0f,
                    Mathf.Sin(t * 4.3f + 1f) * tilt);
                yield return null;
            }
            tree.transform.localRotation = Quaternion.identity;
            sway = null;
        }

        // ---------- Home button ----------

        /// <summary>
        /// Adds MY GARDEN under MY TREES on the home screen and spaces the five
        /// buttons evenly in the room the four used to take.
        /// </summary>
        private void AddHomeButton()
        {
            if (flow.homePanel == null) return;
            Transform home = flow.homePanel.transform;
            Transform collection = home.Find("Home Collection");
            if (collection == null || home.Find("Home Garden") != null) return;
            var garden = Instantiate(collection.gameObject, home);
            garden.name = "Home Garden";
            garden.transform.SetSiblingIndex(collection.GetSiblingIndex() + 1);
            var button = garden.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(Open);
            foreach (Text text in garden.GetComponentsInChildren<Text>(true))
                if (string.Equals(text.text, "MY TREES", StringComparison.OrdinalIgnoreCase)) text.text = "MY GARDEN";

            string[] order = { "Home Play", "Home Collection", "Home Garden", "Home Settings", "Home How To Play" };
            const float top = .55f, bottom = .135f, gap = .016f;
            float height = (top - bottom - gap * (order.Length - 1)) / order.Length;
            for (int i = 0; i < order.Length; i++)
            {
                var rect = home.Find(order[i]) as RectTransform;
                if (rect == null) continue;
                float high = top - i * (height + gap);
                rect.anchorMin = new Vector2(rect.anchorMin.x, high - height);
                rect.anchorMax = new Vector2(rect.anchorMax.x, high);
            }
            // The storybook layout: MY TREES and MY GARDEN become two tiles side by side.
            UiSkin.LayoutHome(home);
        }

        private void EnsureScreen()
        {
            if (screen != null) return;
            Canvas canvas = flow.homePanel != null ? flow.homePanel.GetComponentInParent<Canvas>(true) : null;
            Transform parent = canvas != null ? canvas.rootCanvas.transform : transform;
            Font font = orchard.hud != null && orchard.hud.messageText != null ? orchard.hud.messageText.font : null;
            screen = GardenScreen.Create(parent, font, () => Browse(-1), () => Browse(1), OnAction, OnSun, Close, Plant);
        }

        // ---------- Sounds ----------

        private void PlayPour()
        {
            if (sound == null || (orchardAudio != null && orchardAudio.IsMuted)) return;
            if (pourClip == null) pourClip = CreatePour();
            sound.PlayOneShot(pourClip, .5f * AudioLevels.Gain(AudioChannel.Effects));
        }

        private void PlayChime()
        {
            if (sound == null || (orchardAudio != null && orchardAudio.IsMuted)) return;
            if (chimeClip == null) chimeClip = CreateChime();
            sound.PlayOneShot(chimeClip, .35f * AudioLevels.Gain(AudioChannel.Effects));
        }

        private void PlayRustle()
        {
            if (sound == null || (orchardAudio != null && orchardAudio.IsMuted)) return;
            if (rustleClip == null) rustleClip = CreateRustle();
            sound.PlayOneShot(rustleClip, .3f * AudioLevels.Gain(AudioChannel.Effects));
        }

        /// <summary>Young leaves brushed by a hand: a short, soft, papery rustle.</summary>
        public static AudioClip CreateRustle()
        {
            const int rate = 22050;
            const float length = .8f;
            int count = (int)(rate * length);
            var rng = new System.Random(8080);
            var data = new float[count];
            float low = 0f, band = 0f, flutter = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                low += .55f * (white - low);
                band += .12f * (low - band);
                // Leaves touch one another in little bursts, not as a steady hiss.
                if (rng.NextDouble() < .004) flutter = .5f + .5f * (float)rng.NextDouble();
                flutter *= .9975f;
                float envelope = Mathf.Clamp01(t / .04f) * Mathf.Clamp01((length - t) / .5f);
                data[i] = Mathf.Clamp((low - band) * (.3f + flutter) * envelope * .9f, -.6f, .6f);
            }
            var clip = AudioClip.Create("Leaf rustle", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>A soft trickle of water with a few small drops.</summary>
        public static AudioClip CreatePour()
        {
            const int rate = 22050;
            int count = (int)(rate * 1.5f);
            var rng = new System.Random(5150);
            var data = new float[count];
            float low = 0f, band = 0f, drop = 0f, dropPhase = 0f, dropPitch = 900f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                low += .35f * (white - low);
                band += .08f * (low - band);
                float stream = (low - band) * (.75f + .25f * Mathf.Sin(t * 43f) * Mathf.Sin(t * 17f));
                if (rng.NextDouble() < .0009)
                {
                    drop = .5f + .5f * (float)rng.NextDouble();
                    dropPitch = 700f + 900f * (float)rng.NextDouble();
                }
                drop *= .9985f;
                dropPhase += 2f * Mathf.PI * dropPitch * (1f + drop * .6f) / rate;
                float envelope = Mathf.Clamp01(t / .12f) * Mathf.Clamp01((1.5f - t) / .45f);
                data[i] = Mathf.Clamp((stream * .9f + Mathf.Sin(dropPhase) * drop * .18f) * envelope, -.8f, .8f);
            }
            var clip = AudioClip.Create("Watering", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Two soft bell notes, rising: a new stage, ripe fruit, sunshine.</summary>
        public static AudioClip CreateChime()
        {
            const int rate = 22050;
            int count = (int)(rate * 1.8f);
            var data = new float[count];
            float[] notes = { 659.25f, 987.77f };
            float[] starts = { 0f, .16f };
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)rate;
                float sample = 0f;
                for (int n = 0; n < notes.Length; n++)
                {
                    float age = t - starts[n];
                    if (age < 0f) continue;
                    float envelope = Mathf.Clamp01(age / .008f) * Mathf.Exp(-age * 3.2f);
                    float phase = 2f * Mathf.PI * notes[n] * age;
                    sample += envelope * (Mathf.Sin(phase) * .7f + Mathf.Sin(phase * 2.76f) * .12f * Mathf.Exp(-age * 6f));
                }
                data[i] = Mathf.Clamp(sample * .45f, -.8f, .8f);
            }
            var clip = AudioClip.Create("Garden chime", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
