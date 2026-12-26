using System;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// A young garden tree, built for how far it has grown instead of shrinking
    /// a grown one: a green sprout with a few leaves, then a thin sapling with
    /// its first side shoots, then a young tree with a sparse crown and, at the
    /// end, blossom. Every branch, twig and leaf has fixed traits from the seed
    /// and grows in smoothly, so a tree rebuilt a little later is the same tree,
    /// just bigger. No fruit: a young tree is only looked after and watched.
    /// </summary>
    public sealed partial class TreeGenerator
    {
        private const float GoldenAngle = 2.39996323f;

        /// <summary>1 for a grown tree; below 1 for a young garden tree.</summary>
        public float YoungGrowth { get; private set; } = 1f;

        /// <summary>The height of a young tree, from a 28 cm sprout upwards.</summary>
        public static float YoungTreeHeight(string species, float growth)
        {
            FruitSpeciesProfile profile = FruitSpeciesProfile.Get(species);
            float full = (profile.CrownHeightHigh + 1.4f) * .8f;
            return Mathf.Lerp(.28f, full, Mathf.Pow(Mathf.Clamp01(growth), 1.1f));
        }

        /// <summary>How many side branches a young tree has at this growth (they appear one by one).</summary>
        public static int YoungBranchCount(string species, float growth)
        {
            int most = MostYoungBranches(FruitSpeciesProfile.Get(species));
            int count = 0;
            for (int i = 0; i < most; i++)
                if (growth - BranchBirth(i, most) > .004f) count++;
            return count;
        }

        // While a young tree grows on screen it is rebuilt every frame. Its objects,
        // meshes and materials are kept and only refilled: making them again (and
        // re-cooking the tap colliders) each time stuttered on phones.
        private readonly ProceduralMesh youngWood = new ProceduralMesh();
        private readonly ProceduralMesh youngFoliage = new ProceduralMesh();
        private readonly ProceduralMesh youngFlowers = new ProceduralMesh();
        private MeshFilter youngWoodFilter, youngLeafFilter, youngFlowerFilter;
        private bool youngLeafArt, youngPhotoBark;
        private readonly Vector3[] youngTrunk = new Vector3[6], youngLimb = new Vector3[4];
        private readonly float[] youngTrunkRadii = new float[6], youngLimbRadii = new float[4];

        /// <summary>Called by ClearTree: the young tree's parts are gone with the rest.</summary>
        private void ForgetYoungParts()
        {
            youngWoodFilter = youngLeafFilter = youngFlowerFilter = null;
        }

        /// <param name="withColliders">
        /// False while the tree grows on screen: its tap colliders are left out
        /// (cooking them is slow) and come back with the last build, given true.
        /// </param>
        public void GenerateYoung(string species, int generationSeed, float growth, bool withColliders = true)
        {
            if (!FruitSpeciesProfile.IsSupported(species))
                throw new ArgumentException("Unsupported tree species: " + species);
            // The same young tree a little later: refill its meshes in place.
            bool inPlace = youngWoodFilter != null && youngLeafFilter != null &&
                speciesId == species && seed == generationSeed && YoungGrowth < 1f;
            Texture2D leafArt = null;
            if (!inPlace)
            {
                ClearTree();
                speciesId = species;
                seed = generationSeed;
                leafArt = LoadLeafArt();
                youngLeafArt = leafArt != null;
                youngPhotoBark = Resources.Load<Texture2D>("TreeTextures/Bark") != null;
            }
            appleCount = 0;
            float g = Mathf.Clamp(growth, 0f, .999f);
            YoungGrowth = g;

            FruitSpeciesProfile profile = FruitSpeciesProfile.Get(species);
            Color bark = youngPhotoBark ? new Color(.90f, .86f, .80f) * profile.PhotoBarkTint : profile.BranchColor;
            // A seedling's stem is still green; it turns to bark as it grows.
            Color stemColor = Color.Lerp(new Color(1.05f, 1.3f, .72f), bark, Mathf.SmoothStep(0f, 1f, g / .32f));
            Color grown = youngLeafArt ? profile.PhotoLeafTint : profile.LeafColor;
            // Young leaves are a fresher, lighter green.
            Color leafBase = Color.Lerp(grown * new Color(1.10f, 1.17f, .88f), grown, g);
            float leafScale = Mathf.Lerp(.42f, .68f, g) * (youngLeafArt ? profile.PhotoLeafScale : 1f);
            // An older crown is lit as one soft volume; this comes on gradually.
            float crownSoftness = .72f * Mathf.SmoothStep(0f, 1f, (g - .4f) / .2f);

            ProceduralMesh wood = youngWood, foliage = youngFoliage, flowers = youngFlowers;
            wood.Clear();
            foliage.Clear();
            flowers.Clear();
            float height = YoungTreeHeight(species, g);
            float trunkRadius = Mathf.Lerp(.008f, .13f, Mathf.Pow(g, 1.4f));
            float leanAngle = Hash(0, 0) * 6.283f;
            Vector3 lean = new Vector3(Mathf.Cos(leanAngle), 0f, Mathf.Sin(leanAngle));
            Vector3 leanSide = new Vector3(-lean.z, 0f, lean.x);

            Vector3 TrunkAt(float y)
            {
                float f = Mathf.Clamp01(y / height);
                return lean * (Mathf.Sin(f * Mathf.PI * .9f) * .045f * height) +
                    leanSide * (Mathf.Sin(f * 6.283f + Hash(0, 1) * 6.283f) * .018f * height) +
                    Vector3.up * y;
            }
            float RadiusAt(float y) => Mathf.Lerp(trunkRadius, .003f, Mathf.Pow(Mathf.Clamp01(y / height), .8f));

            // The stem or trunk, with its leader at the top.
            Vector3[] trunk = youngTrunk;
            float[] radii = youngTrunkRadii;
            int trunkPoints = trunk.Length;
            for (int k = 0; k < trunkPoints; k++)
            {
                float y = height * k / (trunkPoints - 1);
                trunk[k] = TrunkAt(y);
                radii[k] = RadiusAt(y);
            }
            wood.BranchCurve(trunk, radii, stemColor);

            // Small root flares once the stem has become a little trunk; they spread out slowly.
            float flare = Mathf.Clamp01((g - .3f) / .12f);
            if (flare > .05f)
                for (int root = 0; root < 3; root++)
                {
                    float a = root * 2.1f + Hash(0, 2) * 6.283f;
                    Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 start = Vector3.up * (trunkRadius * .8f) + outward * (trunkRadius * .5f);
                    Vector3 end = outward * (trunkRadius * 2.6f) + Vector3.down * .04f;
                    wood.Branch(start, Vector3.Lerp(start, end, flare),
                        Mathf.Max(.004f, trunkRadius * .55f * flare), .004f, stemColor);
                }

            Vector3 crownCenter = Vector3.up * (height * .65f);
            void AddLeaf(Vector3 at, Vector3 outward, float size, int a, int b)
            {
                if (size < .04f) return;
                float length = Mathf.Lerp(profile.LeafLengthLow, profile.LeafLengthHigh, Hash(a, b)) * leafScale * size;
                float width = Mathf.Lerp(profile.LeafWidthLow, profile.LeafWidthHigh, Hash(a, b + 1)) *
                    leafScale * 1.05f * size;
                float tone = (Hash(a, b + 2) - .5f) * .16f;
                Color color = leafBase + new Color(tone, tone * .7f, tone * .45f);
                Vector3? soft = crownSoftness > 0f ? (at - crownCenter).normalized : (Vector3?)null;
                foliage.Leaf(at, outward, length, width, color, profile.LeafOvalness, soft, crownSoftness);
            }
            void AddFlower(Vector3 at, float size, int a, int b)
            {
                if (size < .05f) return;
                Color petal = PetalColor();
                float turn = Hash(a, b) * 6.283f;
                for (int p = 0; p < 5; p++)
                {
                    float angle = turn + p * 2f * Mathf.PI / 5f;
                    Vector3 direction = new Vector3(Mathf.Cos(angle), .25f, Mathf.Sin(angle)).normalized;
                    flowers.Leaf(at, direction, .075f * size, .052f * size, petal * (p % 2 == 0 ? 1f : .94f));
                }
            }
            float blossom = Mathf.Clamp01((g - .85f) / .1f);

            // Leaves along the top of the stem: a sprout is a stalk with a few leaves.
            float leaderStart = Mathf.Lerp(.3f, .6f, Mathf.Clamp01(g / .6f));
            float leaderLeaves = 4f + 5f * Mathf.Clamp01(g / .3f) + 7f * Mathf.Clamp01((g - .3f) / .6f);
            for (int j = 0; j < Mathf.CeilToInt(leaderLeaves); j++)
            {
                float size = Mathf.Clamp01(leaderLeaves - j);
                float f = Mathf.Lerp(leaderStart, .97f, (j + 1) / leaderLeaves);
                float y = Mathf.Min(f, 1f) * height;
                float a = j * GoldenAngle + Hash(1, j) * .4f;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 direction = (outward * .85f + Vector3.up * Mathf.Lerp(.55f, .3f, f)).normalized;
                AddLeaf(TrunkAt(y) + outward * RadiusAt(y), direction, size, 1, j * 3);
            }
            // The growing tip: a little tuft of the newest leaves.
            Vector3 top = TrunkAt(height);
            float tuft = 3f + 4f * g;
            for (int j = 0; j < Mathf.CeilToInt(tuft); j++)
            {
                float a = j * GoldenAngle + Hash(2, j) * .5f;
                Vector3 direction = (new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (.45f + .1f * j) + Vector3.up).normalized;
                Vector3 at = TrunkAt(height * (1f - .025f * j));
                AddLeaf(at, direction, .62f * Mathf.Clamp01(tuft - j), 2, j * 3);
            }

            int most = MostYoungBranches(profile);
            float spinStart = Hash(3, 0) * 6.283f;
            for (int i = 0; i < most; i++)
            {
                float birth = BranchBirth(i, most);
                if (g - birth <= .004f) continue;
                float age = Mathf.Clamp01((g - birth) / .5f);
                float order = i / (float)(most - 1);
                // Each branch stays where it sprouted; the trunk grows on above it.
                float y = YoungTreeHeight(species, birth) * Mathf.Lerp(.6f, .88f, Hash(10 + i, 1));
                float reach = profile.CrownSpread * 1.75f * Mathf.Lerp(.8f, 1.1f, Hash(10 + i, 2)) *
                    Mathf.Lerp(1f, .5f, order);
                // A new shoot grows out of the trunk instead of appearing at full first length.
                float emerge = Mathf.Clamp01(age / .06f);
                float length = Mathf.Min(reach * (.06f + .94f * Mathf.SmoothStep(0f, 1f, age)), height * .65f) * emerge;
                if (length < .006f) continue; // (its tube needs a few millimetres)
                float rise = (Mathf.Lerp(60f, 40f, g) + Mathf.Lerp(-8f, 8f, Hash(10 + i, 3)) + 12f * order) *
                    Mathf.Deg2Rad;
                float turn = spinStart + i * GoldenAngle + Mathf.Lerp(-.35f, .35f, Hash(10 + i, 4));
                Vector3 radial = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                Vector3 sideways = new Vector3(-radial.z, 0f, radial.x);
                Vector3 direction = (radial * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise)).normalized;
                float bend = Mathf.Lerp(-1f, 1f, Hash(10 + i, 5));
                float droop = .12f * g * Mathf.Lerp(.5f, 1f, Hash(10 + i, 6));
                Vector3 origin = TrunkAt(y);
                Vector3 Along(float t) => origin + direction * (length * t) +
                    Vector3.up * (length * (.1f * t * (1f - t) - droop * t * t)) +
                    sideways * (bend * length * .12f * Mathf.Sin(Mathf.PI * t));

                Vector3[] limb = youngLimb;
                float[] limbRadii = youngLimbRadii;
                float baseRadius = Mathf.Min(RadiusAt(y) * .7f, Mathf.Lerp(.004f, .06f, age * g));
                for (int k = 0; k < 4; k++)
                {
                    limb[k] = Along(k / 3f);
                    limbRadii[k] = Mathf.Lerp(baseRadius, .003f, k / 3f);
                }
                wood.BranchCurve(limb, limbRadii, stemColor);

                // Leaves along the branch; the newest one, near the tip, is still unfolding.
                float leaves = 14f * Mathf.Clamp01(age * 1.6f + .12f) * Mathf.Max(.5f, LeafDensity);
                for (int j = 0; j < Mathf.CeilToInt(leaves); j++)
                {
                    float t = Mathf.Min(1f, .25f + .75f * (j + 1) / Mathf.Max(1f, leaves));
                    float sign = j % 2 == 0 ? 1f : -1f;
                    Vector3 leafDirection = (direction * .45f + sideways * (sign * .75f) +
                        Vector3.up * (.3f + Hash(20 + i, j) * .2f)).normalized;
                    AddLeaf(Along(t), leafDirection, Mathf.Clamp01(leaves - j) * emerge, 20 + i, j * 3);
                    if (blossom > 0f && j % 4 == 1) AddFlower(Along(t) + Vector3.up * .03f, blossom, 20 + i, j);
                }
                Vector3 tip = Along(1f);
                for (int j = 0; j < 3; j++)
                {
                    Vector3 fan = (direction + sideways * ((j - 1) * .6f) + Vector3.up * .25f).normalized;
                    AddLeaf(tip, fan, (.5f + .4f * age) * emerge, 40 + i, j * 3);
                }
                if (blossom > 0f) AddFlower(tip + Vector3.up * .04f, blossom, 40 + i, 9);

                // Older branches put out twigs of their own.
                float twigs = 4f * Mathf.Clamp01((g - .45f) / .4f) * Mathf.Clamp01(age * 1.5f);
                for (int k = 0; k < Mathf.CeilToInt(twigs); k++)
                {
                    float size = Mathf.Clamp01(twigs - k);
                    float sign = k % 2 == 0 ? 1f : -1f;
                    Vector3 start = Along(.35f + .17f * k);
                    Vector3 twigDirection = (direction * .6f + sideways * (sign * .7f) +
                        Vector3.up * (.35f * profile.TwigUpwardFactor)).normalized;
                    float twigLength = length * .3f * size * Mathf.Lerp(.8f, 1.2f, Hash(60 + i, k));
                    if (twigLength < .015f) continue;
                    float twigLeaf = size * Mathf.Clamp01(twigLength / .06f); // its leaves unfold as it lengthens
                    Vector3 end = start + twigDirection * twigLength;
                    wood.Branch(start, end, .003f + .012f * size, .003f, stemColor);
                    for (int m = 0; m < 6; m++)
                    {
                        float t = .3f + .7f * (m + 1) / 6f;
                        Vector3 leafDirection = (twigDirection * .5f +
                            sideways * ((m % 2 == 0 ? 1f : -1f) * .7f) + Vector3.up * .35f).normalized;
                        AddLeaf(Vector3.Lerp(start, end, t), leafDirection, twigLeaf, 80 + i, k * 20 + m * 3);
                    }
                    if (blossom > 0f) AddFlower(end + Vector3.up * .03f, blossom, 80 + i, k);
                }
            }

            if (inPlace)
            {
                wood.BuildInto(youngWoodFilter.sharedMesh);
                foliage.BuildInto(youngLeafFilter.sharedMesh);
            }
            else
            {
                youngWoodFilter = MakeMeshObject("Merged Wood", Track(DynamicMesh(wood, "Young Wood")),
                    CreateBarkMaterial()).GetComponent<MeshFilter>();
                youngLeafFilter = MakeMeshObject("Merged Leaves", Track(DynamicMesh(foliage, "Young Leaves")),
                    CreateLeafMaterial(leafArt)).GetComponent<MeshFilter>();
            }
            if (flowers.VertexCount > 0)
            {
                if (youngFlowerFilter == null)
                {
                    var petals = Track(VertexMaterial("Young Blossom", Color.white));
                    if (petals.HasProperty("_Wind")) petals.SetFloat("_Wind", ReducedMotion ? .004f : .02f);
                    if (petals.HasProperty("_Cull")) petals.SetFloat("_Cull", 0f);
                    var flowerObject = MakeMeshObject("Young Blossoms", Track(DynamicMesh(flowers, "Young Blossoms")), petals);
                    flowerObject.GetComponent<MeshRenderer>().shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
                    youngFlowerFilter = flowerObject.GetComponent<MeshFilter>();
                }
                else flowers.BuildInto(youngFlowerFilter.sharedMesh);
                youngFlowerFilter.gameObject.SetActive(true);
            }
            else if (youngFlowerFilter != null) youngFlowerFilter.gameObject.SetActive(false);
            RefreshYoungCollider(youngWoodFilter, withColliders, inPlace);
            RefreshYoungCollider(youngLeafFilter, withColliders, inPlace);
        }

        private static Mesh DynamicMesh(ProceduralMesh builder, string name)
        {
            Mesh mesh = builder.Build(name);
            mesh.MarkDynamic();
            return mesh;
        }

        /// <summary>The tap collider follows the mesh only when asked: cooking it every frame is what stuttered.</summary>
        private static void RefreshYoungCollider(MeshFilter part, bool on, bool meshChanged)
        {
            var collider = part.GetComponent<MeshCollider>();
            if (collider == null) return;
            if (!on)
            {
                collider.enabled = false;
                collider.sharedMesh = null;
                return;
            }
            // On first: a disabled collider ignores a mesh given to it.
            collider.enabled = true;
            if (meshChanged || collider.sharedMesh != part.sharedMesh)
            {
                collider.sharedMesh = null;
                collider.sharedMesh = part.sharedMesh;
            }
        }

        private static int MostYoungBranches(FruitSpeciesProfile profile) =>
            Mathf.Clamp(Mathf.RoundToInt(profile.PhotoLimbs * .55f), 8, 15);

        /// <summary>The growth at which side branch <paramref name="index"/> sprouts: lowest first.</summary>
        private static float BranchBirth(int index, int count) =>
            .16f + .66f * index / Mathf.Max(1f, count - 1f);

        private Color PetalColor()
        {
            return speciesId == "cherry" || speciesId == "plum" ? new Color(.97f, .80f, .85f) :
                speciesId == "apricot" ? new Color(1f, .89f, .79f) :
                speciesId == "pomegranate" ? new Color(.96f, .72f, .70f) :
                speciesId == "pear" ? new Color(.97f, .98f, .92f) :
                new Color(.98f, .90f, .86f);
        }

        /// <summary>A fixed 0..1 value for one trait of this tree: stays the same at every rebuild.</summary>
        private float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)a * 0x85EBCA77u ^ (uint)(b + 1) * 0xC2B2AE3Du;
                h ^= h >> 15; h *= 0x2C1B3C6Du;
                h ^= h >> 12; h *= 0x297A2D39u;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
