using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// A woven basket at the foot of the tree. Picked fruit drops into it in a
    /// soft arc and the basket slowly fills, so the player can see what the
    /// afternoon gathered. Purely visual: the save and counts never depend on it.
    /// </summary>
    public sealed class HarvestBasket : MonoBehaviour
    {
        public const float RimRadius = .2f, BottomRadius = .155f, Height = .19f, Wall = .012f;
        public const int MaxPile = 60;
        /// <summary>Left of and behind the trunk from the home view: on open grass, above the hint bar at the bottom of the screen.</summary>
        public static readonly Vector3 Offset = new Vector3(-.55f, 0f, 1.75f);

        public static HarvestBasket Active { get; private set; }

        private TreeGenerator tree;
        private OrchardAudio orchardAudio;
        private Transform visual, pileRoot, floor;
        private readonly List<GameObject> pile = new List<GameObject>();
        private readonly List<Apple> flights = new List<Apple>();
        private List<Pose> slots = new List<Pose>();
        private readonly List<Object> owned = new List<Object>();
        private Mesh pileMesh;
        private int shown, lastHarvested;
        private Coroutine emptying;
        private AudioSource sound;
        private AudioClip thump;
        private float bounce, basketScale = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            var scenery = FindFirstObjectByType<EnvironmentController>();
            var orchard = FindFirstObjectByType<OrchardGameController>();
            if (scenery == null || scenery.skyRenderer == null || orchard == null || orchard.tree == null) return;
            new GameObject("Harvest Basket").AddComponent<HarvestBasket>().Bind(orchard.tree);
        }

        public void Bind(TreeGenerator owner)
        {
            tree = owner;
            Active = this;
            Vector3 at = tree.transform.position + Offset;
            at.y = tree.transform.position.y + GroundGenerator.HeightAt(Offset.x, Offset.z) - .006f;
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 28f, 0f));
            BuildBasket();
            tree.HarvestChanged += OnHarvestChanged;
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            thump = Own(CreateThump());
            orchardAudio = FindFirstObjectByType<OrchardAudio>();
        }

        private T Own<T>(T item) where T : Object { owned.Add(item); return item; }

        private void OnDestroy()
        {
            if (tree != null) tree.HarvestChanged -= OnHarvestChanged;
            foreach (Object item in owned) if (item != null) Destroy(item);
            if (Active == this) Active = null;
        }

        // ---------- Catching fruit ----------

        /// <summary>
        /// A picked fruit asks where to fly. False (no basket, empty bed or reduced
        /// motion): it uses its plain pick animation and the pile simply grows.
        /// </summary>
        public bool TryCatch(Apple fruit, out Vector3 landing, out Quaternion rotation)
        {
            landing = default;
            rotation = Quaternion.identity;
            if (fruit == null || tree == null || tree.ReducedMotion || visual == null ||
                !visual.gameObject.activeSelf || slots.Count == 0) return false;
            if (!flights.Contains(fruit)) flights.Add(fruit);
            int slot = Mathf.Min(shown + flights.Count - 1, slots.Count - 1);
            landing = pileRoot.TransformPoint(slots[slot].position);
            rotation = pileRoot.rotation * slots[slot].rotation;
            return true;
        }

        /// <summary>The fruit has arrived. True when it stays visible as part of the pile.</summary>
        public bool Land(Apple fruit)
        {
            flights.Remove(fruit);
            bounce = 1f;
            PlayThump();
            int target = FillFor(Arrived, Total, slots.Count);
            if (target <= shown || fruit == null) return false;
            // The new top fruit takes the exact place, size and skin of the one that flew in.
            GameObject top = pile[shown];
            top.transform.localScale = fruit.transform.lossyScale / basketScale;
            var skin = fruit.GetComponent<MeshRenderer>();
            if (skin != null) top.GetComponent<MeshRenderer>().sharedMaterial = skin.sharedMaterial;
            ShowUpTo(target);
            return true;
        }

        private int Total => tree != null ? Mathf.Max(0, tree.TotalApples) : 0;
        private int Arrived => Mathf.Max(0, lastHarvested - flights.Count);

        /// <summary>How many pile fruit to show: the first pick shows one, the last fills the heap.</summary>
        public static int FillFor(int arrived, int total, int slotCount)
        {
            if (total <= 0 || slotCount <= 0 || arrived <= 0) return 0;
            return Mathf.Clamp(Mathf.CeilToInt(slotCount * (float)arrived / total), 0, slotCount);
        }

        private void OnHarvestChanged(int harvested, int total)
        {
            // Anything but a single pick (a new tree, a rebloom, a restored save)
            // ends the flights in progress.
            if (harvested != lastHarvested + 1) flights.Clear();
            bool emptied = harvested < lastHarvested;
            lastHarvested = harvested;
            if (emptied) EmptyGently();
        }

        private void LateUpdate()
        {
            if (tree == null) return;
            bool hasFruit = tree.Apples.Count > 0 && tree.TotalApples > 0;
            if (visual.gameObject.activeSelf != hasFruit) visual.gameObject.SetActive(hasFruit);
            if (!hasFruit) return;
            Apple first = tree.Apples[0];
            var filter = first != null ? first.GetComponent<MeshFilter>() : null;
            if (filter != null && filter.sharedMesh != pileMesh) RebuildPile(first, filter.sharedMesh);
            flights.RemoveAll(f => f == null || !f.IsHarvested);
            if (emptying == null)
            {
                int target = FillFor(Arrived, Total, slots.Count);
                if (target != shown) ShowUpTo(target);
            }
            if (bounce > 0f)
            {
                bounce = Mathf.Max(0f, bounce - Time.deltaTime * 5f);
                float squash = Mathf.Sin(bounce * Mathf.PI) * .035f;
                visual.localScale = basketScale * new Vector3(1f + squash * .5f, 1f - squash, 1f + squash * .5f);
            }
        }

        private void ShowUpTo(int count)
        {
            count = Mathf.Clamp(count, 0, pile.Count);
            for (int i = 0; i < pile.Count; i++)
            {
                bool on = i < count;
                if (pile[i].activeSelf == on) continue;
                pile[i].SetActive(on);
                if (on) continue;
                pile[i].transform.localPosition = slots[i].position;
            }
            shown = count;
        }

        private void EmptyGently()
        {
            if (emptying != null) StopCoroutine(emptying);
            emptying = isActiveAndEnabled && shown > 0 && tree != null && !tree.ReducedMotion
                ? StartCoroutine(SinkPile()) : null;
            if (emptying == null) ShowUpTo(0);
        }

        /// <summary>A rebloom: the gathered fruit settles away while the tree flowers again.</summary>
        private IEnumerator SinkPile()
        {
            const float duration = .9f;
            var scales = new Vector3[shown];
            for (int i = 0; i < shown; i++) scales[i] = pile[i].transform.localScale;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float a = Mathf.SmoothStep(0f, 1f, t / duration);
                for (int i = 0; i < scales.Length; i++)
                {
                    pile[i].transform.localScale = scales[i] * (1f - a);
                    pile[i].transform.localPosition = slots[i].position + Vector3.down * (.05f * a);
                }
                yield return null;
            }
            for (int i = 0; i < scales.Length; i++) pile[i].transform.localScale = scales[i];
            emptying = null;
            ShowUpTo(0);
        }

        // ---------- The pile ----------

        private void RebuildPile(Apple sample, Mesh mesh)
        {
            foreach (GameObject fruit in pile) Destroy(fruit);
            pile.Clear();
            pileMesh = mesh;
            shown = 0;
            Vector3 extents = mesh.bounds.extents;
            float scale = sample.transform.lossyScale.x;
            float radius = Mathf.Max(extents.x, extents.z) * scale;
            // A bowl for cherries, a basket for apples: the pile always looks full.
            basketScale = BasketScaleFor(radius);
            visual.localScale = Vector3.one * basketScale;
            radius /= basketScale;
            scale /= basketScale;
            slots = PileSlots(radius, MaxPile);
            var skins = new List<Material>();
            for (int i = 0; i < Mathf.Min(3, tree.Apples.Count); i++)
            {
                var renderer = tree.Apples[i].GetComponent<MeshRenderer>();
                if (renderer != null) skins.Add(renderer.sharedMaterial);
            }
            for (int i = 0; i < slots.Count; i++)
            {
                var fruit = new GameObject("Picked " + (i + 1), typeof(MeshFilter), typeof(MeshRenderer));
                fruit.transform.SetParent(pileRoot, false);
                fruit.transform.localPosition = slots[i].position;
                fruit.transform.localRotation = slots[i].rotation;
                fruit.transform.localScale = Vector3.one * scale;
                fruit.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = fruit.GetComponent<MeshRenderer>();
                if (skins.Count > 0) renderer.sharedMaterial = skins[i % skins.Count];
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fruit.SetActive(false);
                pile.Add(fruit);
            }
            // Small fruit only fill the top of the basket: a bed of straw lies beneath.
            float floorY = slots.Count > 0 ? Mathf.Max(Wall, slots[0].position.y - radius) : Wall;
            floor.localPosition = new Vector3(0f, floorY, 0f);
            float floorRadius = WallRadiusAt(floorY) - Wall;
            floor.localScale = new Vector3(floorRadius, 1f, floorRadius);
            ShowUpTo(FillFor(Arrived, Total, slots.Count));
        }

        /// <summary>Basket size for this fruit, so every species fills about the same heap.</summary>
        public static float BasketScaleFor(float fruitRadius) => Mathf.Clamp(fruitRadius / .034f, .35f, 1.2f);

        public static float WallRadiusAt(float y) =>
            Mathf.Lerp(BottomRadius, RimRadius, Mathf.Pow(Mathf.Clamp01(y / Height), .8f));

        /// <summary>
        /// Resting places for picked fruit, filled in order: layer by layer from the
        /// bottom, then a rounded heap above the rim. Only the top <paramref name="max"/>
        /// are kept, so small fruit still end in a full heap.
        /// </summary>
        public static List<Pose> PileSlots(float fruitRadius, int max)
        {
            float r = Mathf.Max(fruitRadius, .012f);
            float spacing = r * 1.9f, rise = r * 1.5f;
            float rimInner = RimRadius - Wall - r * .8f;
            float domeTop = Height + Mathf.Max(r, rimInner * .55f);
            var random = new System.Random(4207);
            var all = new List<Pose>();
            int layer = 0;
            for (float y = Wall + r * .85f; y <= domeTop + .0001f; y += rise, layer++)
            {
                float inner;
                if (y <= Height) inner = WallRadiusAt(y) - Wall - r * .8f;
                else
                {
                    float over = (y - Height) / (domeTop - Height + r * .5f);
                    inner = rimInner * Mathf.Sqrt(Mathf.Max(0f, 1f - over * over));
                }
                var ring = new List<Pose>();
                float shift = (layer % 2) * spacing * .5f;
                int span = Mathf.CeilToInt(Mathf.Max(0f, inner) / spacing) + 1;
                for (int row = -span; row <= span; row++)
                    for (int col = -span; col <= span; col++)
                    {
                        float x = (col + (row & 1) * .5f) * spacing + shift;
                        float z = row * spacing * .866f;
                        if (x * x + z * z > inner * inner) continue;
                        ring.Add(SlotAt(x, y, z, r, random));
                    }
                if (ring.Count == 0) ring.Add(SlotAt(0f, y, 0f, r, random));
                // A scattered order: the pile rises evenly rather than row by row.
                var order = new List<KeyValuePair<double, Pose>>();
                foreach (Pose pose in ring) order.Add(new KeyValuePair<double, Pose>(random.NextDouble(), pose));
                order.Sort((a, b) => a.Key.CompareTo(b.Key));
                foreach (var entry in order) all.Add(entry.Value);
                if (inner <= 0f && y > Height) break;
            }
            if (all.Count > max) all.RemoveRange(0, all.Count - max);
            return all;
        }

        private static Pose SlotAt(float x, float y, float z, float r, System.Random random)
        {
            float jitter = r * .14f;
            var position = new Vector3(x + (float)(random.NextDouble() - .5) * jitter, y,
                z + (float)(random.NextDouble() - .5) * jitter);
            var rotation = Quaternion.Euler((float)(random.NextDouble() - .5) * 50f,
                (float)random.NextDouble() * 360f, (float)(random.NextDouble() - .5) * 50f);
            return new Pose(position, rotation);
        }

        // ---------- The basket itself ----------

        private void BuildBasket()
        {
            visual = new GameObject("Basket").transform;
            visual.SetParent(transform, false);
            Shader shader = Shader.Find("FruitTree/VertexLit") ?? Shader.Find("Standard");
            var wicker = Own(new Material(shader) { name = "Wicker" });
            if (wicker.HasProperty("_MainTex")) wicker.SetTexture("_MainTex", Own(WickerTexture()));
            if (wicker.HasProperty("_AmbientLight")) wicker.SetFloat("_AmbientLight", .62f);
            if (wicker.HasProperty("_Cull")) wicker.SetFloat("_Cull", 0f);
            if (wicker.HasProperty("_Color")) wicker.SetColor("_Color", new Color(1.22f, 1.22f, 1.22f, 1f));
            Part("Woven Wall", Own(BuildWickerMesh()), wicker);
            floor = Part("Straw", Own(BuildFloorMesh()), wicker).transform;
            floor.localScale = new Vector3(BottomRadius, 1f, BottomRadius);
            pileRoot = new GameObject("Picked Fruit").transform;
            pileRoot.SetParent(visual, false);

            var shadowSource = Resources.Load<Material>("CrownShadowMaterial");
            if (shadowSource != null)
            {
                var shadow = Own(new Material(shadowSource) { name = "Basket Shadow" });
                shadow.SetTexture("_MainTex", Own(SoftDisc()));
                if (shadow.HasProperty("_Strength")) shadow.SetFloat("_Strength", .42f);
                var under = Part("Contact Shadow", Own(GroundQuad(.36f)), shadow);
                under.transform.localPosition = new Vector3(.02f, .004f, -.02f);
            }
        }

        private GameObject Part(string label, Mesh mesh, Material material)
        {
            var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(visual, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private static readonly Color Straw = new Color(.80f, .62f, .38f);

        /// <summary>Outer and inner walls with a basket-weave checker, a rolled rim and a handle.</summary>
        public static Mesh BuildWickerMesh()
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            const int sides = 36, rows = 9;
            for (int pass = 0; pass < 2; pass++)
            {
                bool inside = pass == 1;
                for (int row = 0; row < rows; row++)
                    for (int side = 0; side < sides; side++)
                    {
                        float y0 = Height * row / rows, y1 = Height * (row + 1) / rows;
                        float a0 = side * Mathf.PI * 2f / sides, a1 = (side + 1) * Mathf.PI * 2f / sides;
                        float inset = inside ? Wall : 0f;
                        Vector3 p00 = Ring(a0, y0, WallRadiusAt(y0) - inset), p10 = Ring(a1, y0, WallRadiusAt(y0) - inset);
                        Vector3 p01 = Ring(a0, y1, WallRadiusAt(y1) - inset), p11 = Ring(a1, y1, WallRadiusAt(y1) - inset);
                        // Alternate strands over and under: a simple woven look.
                        float band = row == rows - 1 ? .86f : 1f;
                        Color tone = Straw * band * (inside ? .7f : 1f);
                        tone.a = 1f;
                        Vector3 outward = new Vector3(Mathf.Cos((a0 + a1) * .5f), .12f, Mathf.Sin((a0 + a1) * .5f)).normalized;
                        Quad(v, n, c, uv, tris, p00, p10, p11, p01, inside ? -outward : outward, tone, inside,
                            new Rect(side / 4f, row / 4f, .25f, .25f));
                    }
            }
            // A rolled rim: a short tube around the top edge.
            Tube(v, n, c, uv, tris, sides, 6, .013f, Straw * .9f,
                t => Ring(t * Mathf.PI * 2f, Height, RimRadius - Wall * .5f), true);
            // The handle arches over the basket from side to side.
            Tube(v, n, c, uv, tris, 22, 6, .011f, Straw * .86f, t =>
            {
                float a = t * Mathf.PI;
                return new Vector3(Mathf.Cos(a) * (RimRadius - Wall), Height + Mathf.Sin(a) * RimRadius * 1.05f, 0f);
            }, false);
            var mesh = new Mesh { name = "Wicker Basket" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 Ring(float angle, float y, float radius) =>
            new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);

        private static void Quad(List<Vector3> v, List<Vector3> n, List<Color> c, List<Vector2> uv, List<int> tris,
            Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 normal, Color tone, bool flip, Rect cell)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(d); v.Add(e);
            for (int k = 0; k < 4; k++) { n.Add(normal); c.Add(tone); }
            uv.Add(new Vector2(cell.xMin, cell.yMin)); uv.Add(new Vector2(cell.xMax, cell.yMin));
            uv.Add(new Vector2(cell.xMax, cell.yMax)); uv.Add(new Vector2(cell.xMin, cell.yMax));
            if (!flip) { tris.Add(i); tris.Add(i + 3); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); }
            else { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
        }

        private static void Tube(List<Vector3> v, List<Vector3> n, List<Color> c, List<Vector2> uv, List<int> tris,
            int length, int around, float radius, Color tone, System.Func<float, Vector3> path, bool closed)
        {
            tone.a = 1f;
            int start = v.Count;
            int rings = closed ? length : length + 1;
            for (int i = 0; i < rings; i++)
            {
                float t = i / (float)length;
                Vector3 p = path(t);
                Vector3 ahead = path(Mathf.Min(1f, t + .01f)) - path(Mathf.Max(0f, t - .01f));
                if (ahead.sqrMagnitude < 1e-8f) ahead = Vector3.forward;
                Vector3 forward = ahead.normalized;
                Vector3 side = Vector3.Cross(forward, Vector3.up);
                if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(forward, Vector3.right);
                side.Normalize();
                Vector3 up = Vector3.Cross(side, forward);
                for (int j = 0; j < around; j++)
                {
                    float a = j * Mathf.PI * 2f / around;
                    Vector3 dir = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                    v.Add(p + dir * radius);
                    n.Add(dir);
                    c.Add(tone * ((i + j) % 2 == 0 ? 1f : .9f));
                    uv.Add(new Vector2(t * length / 4f, j / (float)around * .25f));
                }
            }
            for (int i = 0; i < length; i++)
            {
                int a = start + i * around, b = start + ((i + 1) % rings) * around;
                for (int j = 0; j < around; j++)
                {
                    int j1 = (j + 1) % around;
                    tris.Add(a + j); tris.Add(b + j); tris.Add(b + j1);
                    tris.Add(a + j); tris.Add(b + j1); tris.Add(a + j1);
                }
            }
        }

        /// <summary>Unit disc of straw, scaled to the basket's inner radius at its height.</summary>
        private static Mesh BuildFloorMesh()
        {
            const int sides = 24;
            var v = new List<Vector3> { Vector3.zero };
            var c = new List<Color> { Straw * .62f };
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                v.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
                Color tone = Straw * (i % 2 == 0 ? .55f : .5f);
                tone.a = 1f;
                c.Add(tone);
                tris.Add(0); tris.Add(1 + (i + 1) % sides); tris.Add(1 + i);
            }
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            foreach (Vector3 p in v) { normals.Add(Vector3.up); uv.Add(new Vector2(p.x * .5f + .5f, p.z * .5f + .5f)); }
            var mesh = new Mesh { name = "Basket Straw" };
            mesh.SetVertices(v);
            mesh.SetNormals(normals);
            mesh.SetColors(c);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            return mesh;
        }

        /// <summary>
        /// Four stakes by four rows of basket weave: each weaver passes over one
        /// stake and under the next, the row above the other way round.
        /// </summary>
        public static Texture2D WickerTexture()
        {
            const int width = 128, height = 64, cellW = width / 4, cellH = height / 4;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, true)
            {
                name = "Wicker Weave",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2
            };
            var pixels = new Color[width * height];
            var grain = new System.Random(808);
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int cx = x / cellW, cy = y / cellH;
                    float fx = (x % cellW + .5f) / cellW, fy = (y % cellH + .5f) / cellH;
                    float shade;
                    if (((cx + cy) & 1) == 0)
                    {
                        // The weaver on top: a rounded strand that dips under at both ends.
                        float round = Mathf.Sin(fy * Mathf.PI);
                        float dip = Mathf.Clamp01(Mathf.Min(fx, 1f - fx) * 5f);
                        shade = .5f + .5f * Mathf.Pow(round, .7f) * (.72f + .28f * dip);
                    }
                    else
                    {
                        // Between them the upright stake shows, with dark gaps either side.
                        float stake = Mathf.Clamp01(1f - Mathf.Abs(fx - .5f) / .34f);
                        shade = .3f + .5f * Mathf.Sqrt(stake) * (.8f + .2f * Mathf.Sin(fy * Mathf.PI));
                    }
                    shade *= .9f + .2f * (float)grain.NextDouble();
                    pixels[y * width + x] = new Color(shade * 1.08f, shade, shade * .9f);
                }
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private static Mesh GroundQuad(float half)
        {
            var mesh = new Mesh { name = "Basket Shadow" };
            mesh.SetVertices(new List<Vector3> {
                new Vector3(-half, 0f, -half), new Vector3(half, 0f, -half),
                new Vector3(half, 0f, half), new Vector3(-half, 0f, half) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Texture2D SoftDisc()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + .5f) / size * 2f - 1f, dy = (y + .5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(.35f, 1f, d));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            texture.Apply(false, true);
            return texture;
        }

        // ---------- Sound ----------

        private void PlayThump()
        {
            if (sound == null || thump == null || orchardAudio != null && orchardAudio.IsMuted) return;
            sound.pitch = .92f + Random.value * .16f;
            sound.PlayOneShot(thump, .2f * AudioLevels.Gain(AudioChannel.Effects));
        }

        /// <summary>Fruit settling on fruit in a wicker basket: a soft, low, short bump.</summary>
        public static AudioClip CreateThump()
        {
            const int rate = 22050;
            const float duration = .16f;
            var random = new System.Random(5150);
            var data = new float[(int)(rate * duration)];
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate;
                float white = (float)random.NextDouble() * 2f - 1f;
                low += .12f * (white - low);
                float body = Mathf.Sin(2f * Mathf.PI * (140f * t - 90f * t * t)) * Mathf.Exp(-t * 32f);
                float rustle = low * Mathf.Exp(-t * 26f) * 1.4f;
                float attack = Mathf.Clamp01(t / .003f);
                data[i] = (body * .55f + rustle) * attack * .6f;
            }
            var clip = AudioClip.Create("Basket thump", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
