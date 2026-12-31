using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// Small life around the tree: a passing flock, butterflies in fair weather and
    /// sparrows hopping on the ground. No colliders, so picking is never blocked.
    /// </summary>
    public sealed class Wildlife : MonoBehaviour
    {
        private const int FlockSize = 5, ButterflyCount = 3, SparrowCount = 3;
        private const float FlockSpeed = 5.5f, FlockReach = 24f;
        private readonly List<Object> owned = new List<Object>();
        private Transform[] birds, butterflies, sparrows;
        private WeatherController weather;
        private bool weatherSearched;
        private System.Random random;

        private int flockCount;
        private float flockTimer, flockTime = -1f;
        private Vector3 flockStart, flockDirection;
        private readonly Vector3[] birdOffsets = new Vector3[FlockSize];
        private readonly float[] birdLags = new float[FlockSize];

        private readonly Vector3[] butterflyTargets = new Vector3[ButterflyCount];
        private readonly Vector3[] butterflyVelocities = new Vector3[ButterflyCount];
        private readonly float[] butterflyRetarget = new float[ButterflyCount];

        private readonly float[] sparrowTimers = new float[SparrowCount];
        private readonly float[] lookTimers = new float[SparrowCount];
        private readonly float[] hopTimes = new float[SparrowCount];
        private readonly float[] sparrowHeadings = new float[SparrowCount];
        private readonly Vector3[] hopFrom = new Vector3[SparrowCount];
        private readonly Vector3[] hopTo = new Vector3[SparrowCount];

        // Only the real game scene gets nature, not bare test rigs.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            var scenery = FindFirstObjectByType<EnvironmentController>();
            if (scenery == null || scenery.skyRenderer == null) return;
            var nature = new GameObject("Nature");
            nature.AddComponent<Wildlife>();
            nature.AddComponent<Brook>().Initialize(scenery);
        }

        private void Start()
        {
            random = new System.Random(System.Environment.TickCount ^ 0x5a17);
            var source = Resources.Load<Material>("WildlifeMaterial");
            if (source == null)
            {
                enabled = false;
                return;
            }
            var material = Track(new Material(source) { name = "Runtime Wildlife" });
            // Sparrows wear their painted plumage under a soft feather light.
            var sparrowMaterial = Track(new Material(source) { name = "Runtime Sparrow" });
            var plumage = Resources.Load<Texture2D>(SparrowTexture);
            if (plumage != null) sparrowMaterial.SetTexture("_MainTex", plumage);
            else Debug.LogWarning("Sparrow plumage texture is missing: " + SparrowTexture);
            sparrowMaterial.SetFloat("_Soft", 1f);
            Mesh birdMesh = Track(BuildFlyingBird());
            Mesh cockMesh = Track(BuildSparrow(false)), henMesh = Track(BuildSparrow(true));
            birds = new Transform[FlockSize];
            for (int i = 0; i < FlockSize; i++) birds[i] = Spawn("Bird", birdMesh, material);
            Color[] wingColors =
            {
                new Color(.95f, .55f, .16f), new Color(.96f, .95f, .9f), new Color(.95f, .84f, .3f)
            };
            butterflies = new Transform[ButterflyCount];
            for (int i = 0; i < ButterflyCount; i++)
                butterflies[i] = Spawn("Butterfly",
                    Track(BuildButterfly(wingColors[i % wingColors.Length])), material);
            sparrows = new Transform[SparrowCount];
            for (int i = 0; i < SparrowCount; i++)
            {
                // A pair and a lone cock: the hen is the plainer one.
                sparrows[i] = Spawn("Sparrow", i == 1 ? henMesh : cockMesh, sparrowMaterial);
                float angle = Between(0f, Mathf.PI * 2f);
                float radius = Between(2.7f, 3.7f);
                PlaceSparrow(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius),
                    Between(0f, 360f));
                sparrowTimers[i] = Between(.5f, 2.5f);
                lookTimers[i] = Between(.3f, 1f);
                hopTimes[i] = -1f;
            }
            for (int i = 0; i < ButterflyCount; i++)
            {
                butterflyTargets[i] = AroundTree(3.4f, 5.2f, .6f, 2.3f);
                butterflies[i].position = butterflyTargets[i];
            }
            flockTimer = Between(6f, 14f);
        }

        private Transform Spawn(string label, Mesh mesh, Material material)
        {
            var animal = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            animal.transform.SetParent(transform, false);
            animal.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = animal.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            animal.SetActive(false);
            return animal.transform;
        }

        private T Track<T>(T asset) where T : Object
        {
            owned.Add(asset);
            return asset;
        }

        private float Between(float low, float high)
        {
            return low + (float)random.NextDouble() * (high - low);
        }

        private Vector3 AroundTree(float minRadius, float maxRadius, float minHeight, float maxHeight)
        {
            float angle = Between(0f, Mathf.PI * 2f);
            float radius = Between(minRadius, maxRadius);
            return new Vector3(Mathf.Cos(angle) * radius, Between(minHeight, maxHeight),
                Mathf.Sin(angle) * radius);
        }

        private WeatherKind CurrentWeather()
        {
            if (weather == null && !weatherSearched)
            {
                weather = FindFirstObjectByType<WeatherController>();
                weatherSearched = true;
            }
            return weather != null ? weather.Current : WeatherKind.Clear;
        }

        private void Update()
        {
            if (!GraphicsQuality.High)
            {
                HideAll();
                return;
            }
            float delta = Time.deltaTime;
            WeatherKind kind = CurrentWeather();
            bool dry = kind != WeatherKind.Rain && kind != WeatherKind.Storm;
            // Birds sleep at night; butterflies fly only in daylight.
            bool awake = DayCycle.Current.BirdRate > .25f;
            UpdateFlock(delta, dry && awake);
            UpdateButterflies(delta, (kind == WeatherKind.Clear || kind == WeatherKind.Cloudy) &&
                DayCycle.Current.Butterflies > .5f);
            UpdateSparrows(delta, dry && awake);
        }

        private void HideAll()
        {
            foreach (Transform[] group in new[] { birds, butterflies, sparrows })
                foreach (Transform animal in group)
                    if (animal.gameObject.activeSelf) animal.gameObject.SetActive(false);
            flockTime = -1f;
        }

        private void UpdateFlock(float delta, bool dry)
        {
            if (flockTime < 0f)
            {
                if (!dry) return;
                flockTimer -= delta;
                if (flockTimer > 0f) return;
                BeginFlock();
            }
            flockTime += delta;
            float duration = FlockReach * 2f / FlockSpeed;
            bool anyFlying = false;
            for (int i = 0; i < FlockSize; i++)
            {
                float t = flockTime - birdLags[i];
                bool flying = i < flockCount && t >= 0f && t <= duration;
                if (birds[i].gameObject.activeSelf != flying) birds[i].gameObject.SetActive(flying);
                if (!flying) continue;
                anyFlying = true;
                Vector3 position = flockStart + flockDirection * (FlockSpeed * t) + birdOffsets[i];
                position.y += Mathf.Sin(t * 1.3f + i) * .25f;
                birds[i].position = position;
                birds[i].rotation = Quaternion.LookRotation(flockDirection) *
                    Quaternion.Euler(0f, 0f, Mathf.Sin(t * .8f + i) * 8f);
            }
            if (!anyFlying && flockTime > 1f)
            {
                flockTime = -1f;
                flockTimer = Between(18f, 45f);
            }
        }

        private void BeginFlock()
        {
            flockTime = 0f;
            flockCount = random.Next(3, FlockSize + 1);
            float angle = Between(0f, Mathf.PI * 2f);
            Vector3 inward = -new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 side = new Vector3(-inward.z, 0f, inward.x);
            flockDirection = (inward + side * Between(-.25f, .25f)).normalized;
            flockStart = -inward * FlockReach + side * Between(-10f, 10f) +
                Vector3.up * Between(8f, 12f);
            Vector3 right = new Vector3(flockDirection.z, 0f, -flockDirection.x);
            for (int i = 0; i < FlockSize; i++)
            {
                // A loose V: alternate sides, each pair a little further back.
                int rank = (i + 1) / 2;
                float sideSign = i % 2 == 0 ? 1f : -1f;
                birdOffsets[i] = right * (sideSign * rank * .9f) - flockDirection * (rank * .8f) +
                    Vector3.up * Between(-.3f, .3f);
                birdLags[i] = Between(0f, .4f);
            }
        }

        private void UpdateButterflies(float delta, bool sunny)
        {
            for (int i = 0; i < ButterflyCount; i++)
            {
                Transform butterfly = butterflies[i];
                if (butterfly.gameObject.activeSelf != sunny)
                {
                    butterfly.gameObject.SetActive(sunny);
                    if (sunny) butterfly.position = AroundTree(3.4f, 5.2f, .6f, 2.3f);
                }
                if (!sunny) continue;
                butterflyRetarget[i] -= delta;
                if (butterflyRetarget[i] <= 0f)
                {
                    butterflyTargets[i] = AroundTree(3.4f, 5.2f, .6f, 2.3f);
                    butterflyRetarget[i] = Between(2f, 4f);
                }
                Vector3 desired = (butterflyTargets[i] - butterfly.position).normalized * .7f;
                butterflyVelocities[i] = Vector3.Lerp(butterflyVelocities[i], desired, delta * 1.5f);
                float time = Time.time;
                Vector3 flutter = new Vector3(Mathf.Sin(time * 7f + i) * .25f,
                    Mathf.Sin(time * 9.3f + i * 2f) * .35f, Mathf.Cos(time * 6f + i) * .25f);
                butterfly.position += (butterflyVelocities[i] + flutter) * delta;
                Vector3 heading = butterflyVelocities[i];
                heading.y = 0f;
                if (heading.sqrMagnitude > .0001f) butterfly.rotation = Quaternion.LookRotation(heading);
            }
        }

        private void UpdateSparrows(float delta, bool dry)
        {
            for (int i = 0; i < SparrowCount; i++)
            {
                Transform sparrow = sparrows[i];
                if (sparrow.gameObject.activeSelf != dry) sparrow.gameObject.SetActive(dry);
                if (!dry) continue;
                if (hopTimes[i] >= 0f)
                {
                    hopTimes[i] += delta;
                    float f = Mathf.Clamp01(hopTimes[i] / .22f);
                    sparrow.position = Vector3.Lerp(hopFrom[i], hopTo[i], f) +
                        Vector3.up * (Mathf.Sin(Mathf.PI * f) * .05f);
                    if (f >= 1f)
                    {
                        hopTimes[i] = -1f;
                        sparrowTimers[i] = Between(.6f, 3f);
                    }
                    continue;
                }
                sparrowTimers[i] -= delta;
                // Between hops a sparrow keeps glancing round in quick little turns.
                lookTimers[i] -= delta;
                if (lookTimers[i] <= 0f)
                {
                    sparrowHeadings[i] += Between(-35f, 35f);
                    lookTimers[i] = Between(.35f, 1.2f);
                }
                // Short pecks at the ground between hops.
                float peck = Mathf.Repeat(sparrowTimers[i], 1.4f) < .2f ? 38f : 0f;
                sparrow.rotation = Quaternion.Euler(peck, sparrowHeadings[i], 0f);
                if (sparrowTimers[i] > 0f) continue;
                Vector3 from = sparrow.position;
                float heading = sparrowHeadings[i] + Between(-60f, 60f);
                Vector3 step = Quaternion.Euler(0f, heading, 0f) * Vector3.forward * Between(.2f, .45f);
                Vector3 to = from + step;
                float radius = new Vector2(to.x, to.z).magnitude;
                if (radius < 2.4f || radius > 3.9f)
                {
                    // Turn back toward the open ring between the trunk and the brook.
                    Vector3 toward = new Vector3(from.x, 0f, from.z).normalized * 3.1f - new Vector3(from.x, 0f, from.z);
                    heading = Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg;
                    to = from + Quaternion.Euler(0f, heading, 0f) * Vector3.forward * .35f;
                }
                to.y = GroundGenerator.HeightAt(to.x, to.z);
                hopFrom[i] = from;
                hopTo[i] = to;
                hopTimes[i] = 0f;
                sparrowHeadings[i] = heading;
                sparrow.rotation = Quaternion.Euler(0f, heading, 0f);
            }
        }

        private void PlaceSparrow(int index, Vector3 position, float heading)
        {
            position.y = GroundGenerator.HeightAt(position.x, position.z);
            sparrows[index].position = position;
            sparrowHeadings[index] = heading;
            sparrows[index].rotation = Quaternion.Euler(0f, heading, 0f);
        }

        /// <summary>Puts every animal in front of a camera; used for preview screenshots.</summary>
        public void Showcase(Camera view)
        {
            Transform eye = view.transform;
            Vector3 flat = eye.forward;
            flat.y = 0f;
            flat.Normalize();
            Vector3 right = new Vector3(flat.z, 0f, -flat.x);
            for (int i = 0; i < FlockSize; i++)
            {
                birds[i].gameObject.SetActive(true);
                birds[i].position = eye.position + eye.forward * 14f + Vector3.up * 3f +
                    right * ((i - 2) * 1.1f) - flat * (Mathf.Abs(i - 2) * .7f);
                birds[i].rotation = Quaternion.LookRotation(right);
            }
            for (int i = 0; i < ButterflyCount; i++)
            {
                butterflies[i].gameObject.SetActive(true);
                butterflies[i].position = eye.position + eye.forward * 2.2f +
                    right * ((i - 1) * .5f) + Vector3.up * (i * .15f);
                butterflies[i].rotation = Quaternion.LookRotation(right);
            }
            for (int i = 0; i < SparrowCount; i++)
            {
                sparrows[i].gameObject.SetActive(true);
                Vector3 ground = eye.position + flat * (5f + i * .5f) + right * ((i - 1) * .6f);
                PlaceSparrow(i, ground, Mathf.Atan2(right.x, right.z) * Mathf.Rad2Deg + i * 40f);
            }
        }

        private void OnDestroy()
        {
            foreach (Object asset in owned)
                if (asset != null) Destroy(asset);
        }

        // ---- Low-poly meshes. Vertex alpha marks wings; UV2 holds wing speed and travel.

        private sealed class Builder
        {
            public readonly List<Vector3> Vertices = new List<Vector3>();
            public readonly List<Color> Colors = new List<Color>();
            public readonly List<Vector2> Flap = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
            // Painted animals give every vertex its own normal and texture spot.
            public readonly List<Vector3> Normals = new List<Vector3>();
            public readonly List<Vector2> Uvs = new List<Vector2>();
            private readonly Vector2 flap;

            public Builder(float beatsPerSecond, float tipTravel)
            {
                flap = new Vector2(beatsPerSecond * Mathf.PI * 2f, tipTravel);
            }

            public int Add(Vector3 position, Color color, float wing)
            {
                Vertices.Add(position);
                color.a = wing;
                Colors.Add(color);
                Flap.Add(flap);
                return Vertices.Count - 1;
            }

            /// <summary>A painted vertex; on an animal that never flaps, alpha is gloss.</summary>
            public int Add(Vector3 position, Vector3 normal, Vector2 uv, Color color, float gloss)
            {
                Normals.Add(normal.normalized);
                Uvs.Add(uv);
                return Add(position, color, gloss);
            }

            public void Tri(int a, int b, int c)
            {
                Triangles.Add(a);
                Triangles.Add(b);
                Triangles.Add(c);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(Vertices);
                mesh.SetColors(Colors);
                mesh.SetUVs(1, Flap);
                mesh.SetTriangles(Triangles, 0);
                if (Uvs.Count == Vertices.Count) mesh.SetUVs(0, Uvs);
                if (Normals.Count == Vertices.Count) mesh.SetNormals(Normals);
                else mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public static Mesh BuildFlyingBird()
        {
            var b = new Builder(2.2f, .16f);
            Color back = new Color(.16f, .15f, .14f), belly = new Color(.30f, .28f, .25f);
            int nose = b.Add(new Vector3(0f, 0f, .15f), back, 0f);
            int top = b.Add(new Vector3(0f, .03f, .02f), back, 0f);
            int bottom = b.Add(new Vector3(0f, -.025f, .02f), belly, 0f);
            int left = b.Add(new Vector3(-.035f, 0f, .02f), back, 0f);
            int right = b.Add(new Vector3(.035f, 0f, .02f), back, 0f);
            int tail = b.Add(new Vector3(0f, 0f, -.13f), back, 0f);
            int tailLeft = b.Add(new Vector3(-.07f, 0f, -.22f), back, 0f);
            int tailRight = b.Add(new Vector3(.07f, 0f, -.22f), back, 0f);
            b.Tri(nose, top, left); b.Tri(nose, right, top);
            b.Tri(nose, left, bottom); b.Tri(nose, bottom, right);
            b.Tri(tail, left, top); b.Tri(tail, top, right);
            b.Tri(tail, bottom, left); b.Tri(tail, right, bottom);
            b.Tri(tail, tailLeft, tailRight);
            for (int side = -1; side <= 1; side += 2)
            {
                int rootFront = b.Add(new Vector3(side * .03f, 0f, .05f), back, 0f);
                int rootBack = b.Add(new Vector3(side * .03f, 0f, -.04f), back, 0f);
                int middle = b.Add(new Vector3(side * .2f, 0f, .02f), back, .6f);
                int trailing = b.Add(new Vector3(side * .22f, 0f, -.07f), back, .6f);
                int tip = b.Add(new Vector3(side * .38f, 0f, -.05f), back, 1f);
                b.Tri(rootFront, middle, rootBack);
                b.Tri(middle, trailing, rootBack);
                b.Tri(middle, tip, trailing);
            }
            return b.Build("Flying Bird");
        }

        public static Mesh BuildButterfly(Color wing)
        {
            var b = new Builder(3.6f, .045f);
            Color edge = wing * .72f, body = new Color(.12f, .1f, .08f);
            int head = b.Add(new Vector3(0f, .004f, .03f), body, 0f);
            int tailEnd = b.Add(new Vector3(0f, .004f, -.04f), body, 0f);
            int under = b.Add(new Vector3(0f, -.004f, 0f), body, 0f);
            b.Tri(head, tailEnd, under);
            for (int side = -1; side <= 1; side += 2)
            {
                int root = b.Add(new Vector3(0f, 0f, .006f), wing, 0f);
                int front = b.Add(new Vector3(side * .055f, 0f, .04f), edge, 1f);
                int outer = b.Add(new Vector3(side * .05f, 0f, -.01f), wing, .9f);
                b.Tri(root, front, outer);
                int lowerRoot = b.Add(new Vector3(0f, 0f, -.006f), wing, 0f);
                int lowerOuter = b.Add(new Vector3(side * .04f, 0f, -.012f), wing, .8f);
                int lowerTip = b.Add(new Vector3(side * .025f, 0f, -.045f), edge, .9f);
                b.Tri(lowerRoot, lowerOuter, lowerTip);
            }
            return b.Build("Butterfly");
        }

        // ---- The house sparrow, painted from the plumage texture.

        /// <summary>The plumage (cock on the left half, hen on the right), in Resources.</summary>
        public const string SparrowTexture = "Wildlife/Sparrow";

        // Where each part lies in one 256 px half of the 512x256 plumage; the
        // editor's SparrowPainter paints the same rectangles.
        private static readonly RectInt PlumageBody = new RectInt(0, 128, 256, 128);
        private static readonly RectInt PlumageHead = new RectInt(0, 64, 256, 64);
        private static readonly RectInt PlumageWing = new RectInt(0, 0, 176, 64);
        private static readonly RectInt PlumageWhite = new RectInt(176, 0, 16, 64);
        private static readonly RectInt PlumageTail = new RectInt(192, 0, 64, 64);

        private static Vector2 Plumage(RectInt part, bool hen, float u, float v)
        {
            // Kept a pixel and a half inside the part, so its neighbours never bleed in.
            const float inset = 1.5f;
            float x = (hen ? 256f : 0f) + part.x + inset + Mathf.Clamp01(u) * (part.width - 2f * inset);
            float y = part.y + inset + Mathf.Clamp01(v) * (part.height - 2f * inset);
            return new Vector2(x / 512f, y / 256f);
        }

        private static float Smooth(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// A house sparrow about 16 cm long, standing on its feet at the origin and
        /// facing +z: an egg of a body tilted breast-up, a round head with a stout
        /// conical bill and dark eyes, folded wings over the flanks, a notched tail
        /// and thin pink-brown legs. The plumage texture gives the cock his grey
        /// crown, chestnut nape and black bib, the hen her plain buff and brown.
        /// </summary>
        public static Mesh BuildSparrow(bool hen = false)
        {
            var b = new Builder(0f, 0f);
            Color white = Color.white;

            // Body: u round it from the belly (0) over the right side to the back
            // (.5) and back, v from the tail (0) to the breast (1).
            var centre = new Vector3(0f, .053f, -.006f);
            float tilt = 20f * Mathf.Deg2Rad;
            var axis = new Vector3(0f, Mathf.Sin(tilt), Mathf.Cos(tilt));
            var up = new Vector3(0f, Mathf.Cos(tilt), -Mathf.Sin(tilt));
            const float halfLength = .055f, girth = .033f, width = .9f;
            System.Func<float, float> radius = s =>
            {
                float k = 1f - s * s;
                return k <= 0f ? 0f : girth * Mathf.Sqrt(k) * (1f + .14f * s);
            };
            System.Func<float, float, Vector3> body = (u, v) =>
            {
                float s = v * 2f - 1f, a = u * Mathf.PI * 2f;
                // A fuller belly than back.
                float r = radius(s) * (1f + .08f * Mathf.Max(0f, Mathf.Cos(a)));
                return centre + axis * (s * halfLength) + Vector3.right * (Mathf.Sin(a) * r * width) -
                    up * (Mathf.Cos(a) * r);
            };
            Surface(b, 16, 8, body, (u, v) => body(u, v) - centre, PlumageBody, hen,
                n => Grey(Mathf.Lerp(.84f, 1f, Smooth(-.9f, .15f, n.y))));

            // Head: an egg round the z axis, u as on the body, v from the nape to the bill.
            var headCentre = new Vector3(0f, .092f, .044f);
            var headSize = new Vector3(.018f, .0195f, .0225f);
            System.Func<float, float, Vector3> head = (u, v) =>
            {
                float polar = v * Mathf.PI, a = u * Mathf.PI * 2f, ring = Mathf.Sin(polar);
                return headCentre + new Vector3(Mathf.Sin(a) * ring * headSize.x,
                    -Mathf.Cos(a) * ring * headSize.y, -Mathf.Cos(polar) * headSize.z);
            };
            Surface(b, 14, 7, head, (u, v) => head(u, v) - headCentre, PlumageHead, hen,
                n => Grey(Mathf.Lerp(.9f, 1f, Smooth(-.9f, 0f, n.y))));

            // Eyes a little above the middle of each side, two thirds of the way to the bill.
            for (int side = -1; side <= 1; side += 2)
            {
                float u = side > 0 ? .25f + 14f / 360f : .75f - 14f / 360f;
                Vector3 spot = head(u, .66f);
                Vector3 normal = Vector3.Scale(spot - headCentre, new Vector3(1f / (headSize.x * headSize.x),
                    1f / (headSize.y * headSize.y), 1f / (headSize.z * headSize.z))).normalized;
                Bead(b, spot + normal * .0008f, normal, .0028f, new Color(.035f, .03f, .03f), 1f,
                    Plumage(PlumageWhite, hen, .5f, .5f));
            }

            // Bill: a short stout cone, black on the cock, horn on the hen.
            Color bill = hen ? new Color(.6f, .54f, .42f) : new Color(.16f, .15f, .16f);
            var billDirection = new Vector3(0f, -.26f, 1f).normalized;
            var billUp = Vector3.Cross(billDirection, Vector3.right).normalized;
            Cone(b, new Vector3(0f, .0895f, .0635f), billDirection, billUp, .0125f, .005f, .0058f, bill, .35f,
                Plumage(PlumageWhite, hen, .5f, .3f));

            // Folded wings: u from the shoulder to the tips crossing over the rump,
            // v from the lower edge on the flank to the upper edge by the back.
            for (int side = -1; side <= 1; side += 2)
            {
                float sign = side;
                System.Func<float, float, Vector3> wing = (u, v) =>
                {
                    float t = Mathf.LerpUnclamped(.03f, -.07f, u);
                    // Tucked in at the shoulder, standing a little proud of the body behind it.
                    float proud = Smooth(0f, .3f, u);
                    float r = Mathf.Max(radius(t / halfLength) * Mathf.Lerp(1f, 1.08f, proud) +
                        Mathf.Lerp(.0006f, .0024f, proud), .013f);
                    float low = Mathf.Lerp(-10f, 12f, Mathf.Pow(Mathf.Clamp01(u), 1.6f));
                    float high = Mathf.LerpUnclamped(60f, 40f, u);
                    float elevation = Mathf.LerpUnclamped(low, high, v) * Mathf.Deg2Rad;
                    return centre + axis * t + Vector3.right * (sign * Mathf.Cos(elevation) * r * width) +
                        up * (Mathf.Sin(elevation) * r);
                };
                Surface(b, 6, 3, wing, (u, v) => wing(u, v) - (centre + axis * Mathf.LerpUnclamped(.03f, -.07f, u)),
                    PlumageWing, hen, n => Grey(.97f));
            }

            // Tail: a gently ridged, slightly notched fan from under the rump.
            var tailBase = new Vector3(0f, .035f, -.046f);
            var tailTip = new Vector3(0f, .024f, -.092f);
            System.Func<float, float, Vector3> tail = (u, v) =>
            {
                float across = u * 2f - 1f, middle = 1f - Mathf.Abs(across);
                float reach = v * (1f - .09f * middle * v);
                return Vector3.LerpUnclamped(tailBase, tailTip, reach) +
                    new Vector3(across * Mathf.Lerp(.0075f, .0125f, v), .0018f * middle, 0f);
            };
            Surface(b, 2, 3, tail, (u, v) => Vector3.up, PlumageTail, hen, n => Grey(.92f));

            // Legs: thin pink-brown shanks with three toes forward and one back.
            Color leg = new Color(.56f, .43f, .37f);
            Vector2 legSpot = Plumage(PlumageWhite, hen, .5f, .7f);
            for (int side = -1; side <= 1; side += 2)
            {
                var knee = new Vector3(side * .0085f, .028f, .002f);
                var foot = new Vector3(side * .0095f, .0015f, .006f);
                Shank(b, knee, foot, .0011f, leg, legSpot);
                foreach (float yaw in new[] { -28f, 0f, 28f, 180f })
                {
                    float length = yaw > 90f ? .008f : yaw == 0f ? .013f : .011f;
                    Vector3 along = Quaternion.Euler(0f, yaw + side * 6f, 0f) * Vector3.forward;
                    Vector3 across = new Vector3(along.z, 0f, -along.x) * .0009f;
                    int a = b.Add(foot + across, Vector3.up, legSpot, leg, 0f);
                    int c = b.Add(foot - across, Vector3.up, legSpot, leg, 0f);
                    int tip = b.Add(foot + along * length + Vector3.down * .001f, Vector3.up, legSpot, leg, 0f);
                    b.Tri(a, tip, c);
                }
            }
            return b.Build(hen ? "Sparrow Hen" : "Sparrow");
        }

        private static Color Grey(float value) => new Color(value, value, value);

        /// <summary>
        /// A grid over a smooth surface given as (u, v) to a point. Each vertex
        /// gets the surface's own normal, turned to agree with
        /// <paramref name="outward"/>, and its spot in one part of the plumage.
        /// </summary>
        private static void Surface(Builder b, int columns, int rows, System.Func<float, float, Vector3> at,
            System.Func<float, float, Vector3> outward, RectInt part, bool hen, System.Func<Vector3, Color> shade)
        {
            int first = b.Vertices.Count;
            const float step = .002f;
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= columns; i++)
                {
                    float u = (float)i / columns, v = (float)j / rows;
                    // At a pole the ring has no width, so take the slope just inside it.
                    float sv = Mathf.Clamp(v, .02f, .98f);
                    // Slopes per unit of u and v: a sparrow is so small that raw differences
                    // fall below what Unity will normalise.
                    Vector3 alongU = (at(u + step, sv) - at(u - step, sv)) / (2f * step);
                    Vector3 alongV = (at(u, sv + step) - at(u, sv - step)) / (2f * step);
                    Vector3 normal = Vector3.Cross(alongU, alongV);
                    Vector3 hint = outward(u, v);
                    if (normal.sqrMagnitude < 1e-12f) normal = hint;
                    else if (Vector3.Dot(normal, hint) < 0f) normal = -normal;
                    normal.Normalize();
                    b.Add(at(u, v), normal, Plumage(part, hen, u, v), shade(normal), 0f);
                }
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < columns; i++)
                {
                    int a = first + j * (columns + 1) + i, c = a + 1, d = a + columns + 1, e = d + 1;
                    b.Tri(a, d, c);
                    b.Tri(c, d, e);
                }
        }

        /// <summary>A small round bead seated on a surface: an eye.</summary>
        private static void Bead(Builder b, Vector3 at, Vector3 normal, float size, Color color, float gloss, Vector2 uv)
        {
            Vector3 side = Vector3.Cross(normal, Mathf.Abs(normal.y) > .9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 other = Vector3.Cross(normal, side);
            const int around = 8;
            int tip = b.Add(at + normal * size * .75f, normal, uv, color, gloss);
            float[] lift = { .5f, 0f, -.6f }, spread = { .78f, 1f, .8f };
            int first = b.Vertices.Count;
            for (int ring = 0; ring < lift.Length; ring++)
                for (int k = 0; k < around; k++)
                {
                    float angle = k * Mathf.PI * 2f / around;
                    Vector3 spoke = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                    b.Add(at + spoke * (size * spread[ring]) + normal * (size * lift[ring]),
                        spoke + normal * lift[ring] * 1.4f, uv, color, gloss);
                }
            for (int k = 0; k < around; k++)
            {
                int next = (k + 1) % around;
                b.Tri(tip, first + k, first + next);
                for (int ring = 0; ring < lift.Length - 1; ring++)
                {
                    int a = first + ring * around + k, c = first + ring * around + next;
                    b.Tri(a, a + around, c);
                    b.Tri(c, a + around, c + around);
                }
            }
        }

        /// <summary>A rounded cone, wider than tall at its base: a bill.</summary>
        private static void Cone(Builder b, Vector3 root, Vector3 direction, Vector3 top, float length,
            float halfWidth, float halfHeight, Color color, float gloss, Vector2 uv)
        {
            Vector3 side = Vector3.Cross(top, direction).normalized;
            const int around = 8;
            float[] along = { 0f, .55f }, scale = { 1f, .52f };
            int first = b.Vertices.Count;
            for (int ring = 0; ring < along.Length; ring++)
                for (int k = 0; k < around; k++)
                {
                    float angle = k * Mathf.PI * 2f / around;
                    float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                    Vector3 offset = side * (c * halfWidth) + top * (s * halfHeight);
                    // The tip curves down a little, as a finch's does.
                    Vector3 centre = root + direction * (length * along[ring]) - top * (length * .05f * along[ring]);
                    Vector3 normal = (side * c / halfWidth + top * s / halfHeight).normalized + direction * .35f;
                    b.Add(centre + offset * scale[ring], normal, uv, color, gloss);
                }
            int tip = b.Add(root + direction * length - top * (length * .12f), direction, uv, color, gloss);
            for (int k = 0; k < around; k++)
            {
                int next = (k + 1) % around;
                b.Tri(first + k, first + around + k, first + next);
                b.Tri(first + next, first + around + k, first + around + next);
                b.Tri(first + around + k, tip, first + around + next);
            }
        }

        /// <summary>A thin three-sided shank from knee to foot.</summary>
        private static void Shank(Builder b, Vector3 from, Vector3 to, float thickness, Color color, Vector2 uv)
        {
            Vector3 along = (to - from).normalized;
            Vector3 side = Vector3.Cross(along, Vector3.right).normalized;
            Vector3 other = Vector3.Cross(along, side);
            int first = b.Vertices.Count;
            for (int k = 0; k < 3; k++)
            {
                float angle = k * Mathf.PI * 2f / 3f;
                Vector3 spoke = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
                b.Add(from + spoke * thickness, spoke, uv, color, 0f);
                b.Add(to + spoke * thickness, spoke, uv, color, 0f);
            }
            for (int k = 0; k < 3; k++)
            {
                int a = first + k * 2, c = first + ((k + 1) % 3) * 2;
                b.Tri(a, a + 1, c);
                b.Tri(c, a + 1, c + 1);
            }
        }

        /// <summary>
        /// A hedgehog about 26 cm long, facing +z: a low dome of brown spines
        /// with pale tips, a tan face with a pointed snout, a black nose and eyes.
        /// </summary>
        public static Mesh BuildHedgehog()
        {
            var b = new Builder(0f, 0f);
            Color spineDark = new Color(.24f, .19f, .14f), spineTip = new Color(.74f, .67f, .56f);
            Color coat = new Color(.36f, .29f, .22f), belly = new Color(.58f, .49f, .38f);
            Color face = new Color(.62f, .52f, .40f), black = new Color(.06f, .05f, .05f);
            float[,] body = { { .13f, 0f }, { .115f, .045f }, { .08f, .07f }, { .02f, .082f },
                { -.04f, .08f }, { -.09f, .066f }, { -.12f, .04f }, { -.13f, 0f } };
            var center = new Vector3(0f, .062f, 0f);
            Lathe(b, center, body, 10, coat, belly);

            // Spines over the back, leaning backward, pale at the tips.
            for (int row = 0; row < 7; row++)
            {
                float z = Mathf.Lerp(-.11f, .07f, row / 6f);
                float radius = ProfileRadius(body, z);
                int around = 7;
                for (int i = 0; i < around; i++)
                {
                    float angle = Mathf.Lerp(18f, 162f, (i + (row % 2) * .5f) / around) * Mathf.Deg2Rad;
                    var normal = new Vector3(Mathf.Cos(angle) * .85f, Mathf.Sin(angle), 0f).normalized;
                    Vector3 root = center + new Vector3(Mathf.Cos(angle) * radius * .85f,
                        Mathf.Sin(angle) * radius, z);
                    Vector3 side = Vector3.Cross(normal, Vector3.forward).normalized * .011f;
                    int a = b.Add(root + side, spineDark, 0f);
                    int c = b.Add(root - side, spineDark, 0f);
                    int d = b.Add(root + Vector3.forward * .014f, spineDark, 0f);
                    int tip = b.Add(root + normal * .036f - Vector3.forward * .03f, spineTip, 0f);
                    b.Tri(a, tip, c); b.Tri(c, tip, d); b.Tri(d, tip, a);
                }
            }

            // Snout: a cone from the face to the nose, pointing a little down.
            var snoutBase = new Vector3(0f, .055f, .105f);
            var snoutTip = new Vector3(0f, .036f, .19f);
            int ring = b.Vertices.Count;
            for (int s = 0; s < 8; s++)
            {
                float angle = s * Mathf.PI * 2f / 8f;
                b.Add(snoutBase + new Vector3(Mathf.Cos(angle) * .036f, Mathf.Sin(angle) * .032f, 0f), face, 0f);
            }
            int tipIndex = b.Add(snoutTip, face, 0f);
            for (int s = 0; s < 8; s++) b.Tri(ring + s, ring + (s + 1) % 8, tipIndex);
            AddBead(b, snoutTip + new Vector3(0f, .002f, .004f), .009f, black);
            AddBead(b, new Vector3(-.028f, .07f, .125f), .0065f, black);
            AddBead(b, new Vector3(.028f, .07f, .125f), .0065f, black);
            // Four short legs, mostly hidden under the dome.
            for (int leg = 0; leg < 4; leg++)
            {
                float x = leg % 2 == 0 ? -.045f : .045f, z = leg < 2 ? .065f : -.06f;
                int top = b.Add(new Vector3(x, .03f, z), belly, 0f);
                int front = b.Add(new Vector3(x, 0f, z + .014f), face, 0f);
                int back = b.Add(new Vector3(x - .01f, 0f, z - .01f), face, 0f);
                int outer = b.Add(new Vector3(x + .01f, 0f, z - .01f), face, 0f);
                b.Tri(top, front, back); b.Tri(top, outer, front); b.Tri(top, back, outer);
            }
            return b.Build("Hedgehog");
        }

        private static float ProfileRadius(float[,] profile, float z)
        {
            for (int i = 0; i < profile.GetLength(0) - 1; i++)
            {
                float z0 = profile[i, 0], z1 = profile[i + 1, 0];
                if (z > z0 || z < z1) continue;
                return Mathf.Lerp(profile[i, 1], profile[i + 1, 1], (z0 - z) / (z0 - z1));
            }
            return 0f;
        }

        /// <summary>A tiny four-sided bead: an eye or a nose.</summary>
        private static void AddBead(Builder b, Vector3 at, float size, Color color)
        {
            int up = b.Add(at + Vector3.up * size, color, 0f);
            int down = b.Add(at - Vector3.up * size, color, 0f);
            int left = b.Add(at - Vector3.right * size, color, 0f);
            int right = b.Add(at + Vector3.right * size, color, 0f);
            int front = b.Add(at + Vector3.forward * size, color, 0f);
            b.Tri(up, left, front); b.Tri(up, front, right);
            b.Tri(down, front, left); b.Tri(down, right, front);
        }

        private static void Lathe(Builder b, Vector3 center, float[,] profile, int sides,
            Color upper, Color lower)
        {
            int rings = profile.GetLength(0);
            int first = b.Vertices.Count;
            for (int ring = 0; ring < rings; ring++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    float radius = profile[ring, 1];
                    Vector3 offset = new Vector3(Mathf.Cos(angle) * radius * .85f,
                        Mathf.Sin(angle) * radius, profile[ring, 0]);
                    b.Add(center + offset, Color.Lerp(lower, upper, Mathf.Sin(angle) * .5f + .5f), 0f);
                }
            }
            for (int ring = 0; ring < rings - 1; ring++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = first + ring * sides + s;
                    int c = first + ring * sides + (s + 1) % sides;
                    int d = a + sides, e = c + sides;
                    b.Tri(a, d, c);
                    b.Tri(c, d, e);
                }
            }
        }
    }
}
