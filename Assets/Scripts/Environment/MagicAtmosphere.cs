using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// The "magic" look, all switched by one value: warm light and golden
    /// leaf edges on the trees (VertexLit), a soft dreamy sky with a sun glow
    /// (SoftSky), light rays through the crown, motes drifting in the sun,
    /// softer-skinned fruit and a few sparks for every picked fruit. Kept
    /// quiet on purpose: a few soft lights, not a screen full of glints. On by default
    /// with GRAPHICS: HIGH; LOW keeps the plain look for slower phones.
    /// With it off nothing in the scene changes.
    /// </summary>
    public sealed class MagicAtmosphere : MonoBehaviour
    {
        public const string PrefKey = "FruitTree.MagicLook";
        public const int ShaftCount = 5, MoteCount = 36, SparksPerPick = 14;
        public const float FadeSeconds = 1.5f, SparkSeconds = 1.3f, MoteFollowSeconds = 2.5f;
        private static readonly Color DayLeak = new Color(1f, .86f, .6f, 1f);
        private static readonly Color NightLeak = new Color(.55f, .65f, 1f, 1f);
        private static readonly Color Vignette = new Color(.12f, .09f, .05f, 1f);
        private static readonly int MagicId = Shader.PropertyToID("_MagicLook");
        private static readonly int SunDirId = Shader.PropertyToID("_MagicSunDir");
        private static readonly Color ShaftColor = new Color(1f, .9f, .68f, 1f);
        private static readonly Color MoteColor = new Color(1f, .93f, .72f, .9f);
        private static readonly Color SparkColor = new Color(1f, .86f, .46f, 1f);
        private static readonly Color WarmSun = new Color(1.08f, .98f, .86f, 1f);
        private static readonly Color JuicyFruit = new Color(1.05f, 1.03f, 1f, 1f);
        private static int setting = -1;

        /// <summary>The look is on; remembered between sessions.</summary>
        public static bool Enabled
        {
            get
            {
                if (setting < 0) setting = PlayerPrefs.GetInt(PrefKey, 1) == 1 ? 1 : 0;
                return setting == 1;
            }
            set
            {
                setting = value ? 1 : 0;
                PlayerPrefs.SetInt(PrefKey, setting);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Previews switch the look without touching the saved choice.</summary>
        public static bool? Override;

        public static MagicAtmosphere Instance { get; private set; }

        /// <summary>0 to 1, eased towards on or off.</summary>
        public float Level { get; private set; }

        private EnvironmentController environment;
        private OrchardGameController orchard;
        private WeatherController weather;
        private TreeGenerator tree;
        private System.Random random = new System.Random(5281);

        private Material shaftSource;
        private readonly List<Shaft> shafts = new List<Shaft>();
        private Mesh shaftMesh;

        private Material moteMaterial;
        private MeshRenderer moteRenderer;
        private Mesh moteMesh;
        private float moteYaw = float.NaN;
        private float raysSettled = 1f;

        private Material leakMaterial, vignetteMaterial;
        private Transform leak, vignette;
        private Mesh leakMesh, vignetteMesh;

        private readonly List<Burst> bursts = new List<Burst>();
        private Material glowSource;

        private readonly Dictionary<Material, (Color color, float gloss)> fruitSkins =
            new Dictionary<Material, (Color, float)>();
        private float fruitLevel = -1f;
        private Color baseSunColor, appliedSunColor;
        private bool sunKnown;

        private sealed class Shaft
        {
            public Transform Transform;
            public Material Material;
            public Vector3 Axis, LocalAxis, LocalThrough;
            public float Phase, Above;
        }

        private sealed class Burst
        {
            public Mesh Mesh;
            public Material Material;
            public MeshRenderer Renderer;
            public Vector3 Origin;
            public Vector3[] Velocity = new Vector3[SparksPerPick];
            public Vector3[] Vertices = new Vector3[SparksPerPick * 4];
            public float Age = -1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            var owner = FindFirstObjectByType<EnvironmentController>();
            if (owner == null || owner.skyRenderer == null) return;
            var magic = new GameObject("Magic Atmosphere").AddComponent<MagicAtmosphere>();
            magic.environment = owner;
        }

        /// <summary>Whether the look should be showing now.</summary>
        public static bool Wanted => Override ?? (Enabled && GraphicsQuality.High);

        private void Awake() => Instance = this;

        private void Start()
        {
            orchard = FindFirstObjectByType<OrchardGameController>();
            weather = FindFirstObjectByType<WeatherController>();
            shaftSource = Resources.Load<Material>("MomentMaterial");
            glowSource = Resources.Load<Material>("GlowMaterial");
            Level = Wanted ? 1f : 0f;
            if (orchard != null)
            {
                tree = orchard.tree;
                orchard.TreeDisplayed += Place;
            }
            if (tree != null) tree.FruitPicked += OnPicked;
            Place();
        }

        private void OnDestroy()
        {
            if (orchard != null) orchard.TreeDisplayed -= Place;
            if (tree != null) tree.FruitPicked -= OnPicked;
            Shader.SetGlobalFloat(MagicId, 0f);
            foreach (Shaft shaft in shafts) Discard(shaft.Material);
            foreach (Burst burst in bursts) { Discard(burst.Material); Discard(burst.Mesh); }
            Discard(shaftMesh);
            Discard(moteMesh);
            Discard(moteMaterial);
            Discard(leakMaterial);
            Discard(vignetteMaterial);
            Discard(leakMesh);
            Discard(vignetteMesh);
            // The screen layers ride on the camera, not under this object.
            if (leak != null) Discard(leak.gameObject);
            if (vignette != null) Discard(vignette.gameObject);
            if (Instance == this) Instance = null;
        }

        private static void Discard(Object thing)
        {
            if (thing == null) return;
            if (Application.isPlaying) Destroy(thing); else DestroyImmediate(thing);
        }

        /// <summary>Jumps straight to on or off (previews).</summary>
        public void Snap() => Level = Wanted ? 1f : 0f;

        /// <summary>How strongly the sun shines now: 0 at night or in rain, 1 on a clear day.</summary>
        public float SunAmount
        {
            get
            {
                float weatherSun = weather != null ? WeatherLook.For(weather.Current).SunScale : 1f;
                float rain = weather != null ? weather.RainAmount : 0f;
                return Mathf.Clamp01((DayCycle.Current.SunScale * weatherSun - .35f) / .6f) * (1f - rain);
            }
        }

        private Vector3 SunRay
        {
            get
            {
                Vector3 down = environment != null && environment.sun != null ?
                    environment.sun.transform.forward : new Vector3(.3f, -.8f, .2f);
                // A low sun would lay the rays flat across the view; keep them falling.
                down.y = Mathf.Min(down.y, -.6f);
                return down.normalized;
            }
        }

        private void Update()
        {
            Level = Mathf.MoveTowards(Level, Wanted ? 1f : 0f, Time.unscaledDeltaTime / FadeSeconds);
            Shader.SetGlobalFloat(MagicId, Level);
            float sun = SunAmount;
            Vector3 toSun = -SunRay;
            Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, sun));

            float time = Time.time;
            for (int i = 0; i < shafts.Count; i++)
            {
                Shaft shaft = shafts[i];
                float breath = .7f + .3f * Mathf.Sin(time * .23f + shaft.Phase);
                float strength = Level * sun * breath * raysSettled;
                shaft.Material.SetFloat("_Intensity", strength);
                shaft.Transform.gameObject.SetActive(strength > .005f);
            }
            float daylight = Mathf.Clamp01(DayCycle.Current.SunScale * 1.3f - .25f);
            if (moteMaterial != null)
            {
                float rain = weather != null ? weather.RainAmount : 0f;
                float motes = Level * daylight * (1f - rain);
                moteMaterial.SetFloat("_Intensity", motes);
                moteRenderer.enabled = motes > .005f;
            }
            if (leakMaterial != null)
            {
                // Soft light from the top of the view: warm by day, moonlight by night.
                Color tint = Color.Lerp(NightLeak, DayLeak, daylight);
                leakMaterial.SetColor("_Color", tint);
                leakMaterial.SetFloat("_Intensity", Level * Mathf.Lerp(.45f, 1f, sun));
                vignetteMaterial.SetFloat("_Intensity", Level);
                leak.gameObject.SetActive(Level > .005f);
                vignette.gameObject.SetActive(Level > .005f);
            }
            UpdateBursts(Time.unscaledDeltaTime);
            if (!Mathf.Approximately(fruitLevel, Level)) ApplyFruit();
        }

        private void LateUpdate()
        {
            Camera view = Camera.main;
            if (view != null)
            {
                FollowCamera(view);
                FitScreenLight(view);
            }
            WarmTheSun();
        }

        // The portrait view sees a narrow slice past a wide crown, so the motes
        // and rays live on the player's side of the tree and slowly turn after
        // the camera. The rays always fall from the top left of the view, like
        // the light from above: a picture-book sun, not the scene's real one.
        private void FollowCamera(Camera view)
        {
            if (tree == null) return;
            Vector3 origin = tree.transform.position;
            Vector3 toCamera = view.transform.position - origin;
            if (toCamera.x * toCamera.x + toCamera.z * toCamera.z < .01f) return;
            float target = Mathf.Atan2(toCamera.x, toCamera.z) * Mathf.Rad2Deg;
            moteYaw = float.IsNaN(moteYaw) ? target :
                Mathf.LerpAngle(moteYaw, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / MoteFollowSeconds * 3f));
            raysSettled = RaysSettled(Mathf.DeltaAngle(moteYaw, target));
            Quaternion turn = Quaternion.Euler(0f, moteYaw, 0f);
            if (moteRenderer != null) moteRenderer.transform.rotation = turn;
            foreach (Shaft shaft in shafts)
            {
                shaft.Axis = turn * shaft.LocalAxis;
                shaft.Transform.position = origin + turn * shaft.LocalThrough - shaft.Axis * shaft.Above;
                Face(shaft, view.transform.position);
            }
        }

        /// <summary>
        /// 1 while the rays are where the view wants them, 0 once they trail it far:
        /// a quick turn dims them instead of sweeping them across the screen, and
        /// they glow back softly when they have caught up. The slow idle drift
        /// stays well inside the first few degrees.
        /// </summary>
        public static float RaysSettled(float degreesBehind) =>
            1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(degreesBehind) - RaysSteadyDegrees) / RaysFadeDegrees);

        public const float RaysSteadyDegrees = 6f, RaysFadeDegrees = 22f;

        /// <summary>Stretches the screen light over this camera's view (previews call it for their own frame).</summary>
        public void FitScreenLight(Camera view)
        {
            if (leak == null) BuildScreenLight();
            if (leak == null) return;
            float distance = view.nearClipPlane + .05f;
            float height = 2f * distance * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad) * 1.04f;
            Vector3 size = new Vector3(height * view.aspect * 1.04f, height, 1f);
            // The layers hang a hand's width in front of the lens, so placing them
            // from the camera's last pose let a quick turn slide the soft corners
            // across the screen like a passing shadow. Riding on the camera itself
            // they move in the same frame as the view, whatever order scripts run in.
            Transform eye = view.transform;
            if (leak.parent != eye)
            {
                leak.SetParent(eye, false);
                vignette.SetParent(eye, false);
            }
            var at = new Vector3(0f, 0f, distance);
            // Called every frame: no array, no garbage.
            leak.SetLocalPositionAndRotation(at, Quaternion.identity);
            leak.localScale = size;
            vignette.SetLocalPositionAndRotation(at, Quaternion.identity);
            vignette.localScale = size;
        }

        private void BuildScreenLight()
        {
            if (shaftSource == null) shaftSource = Resources.Load<Material>("MomentMaterial");
            if (shaftSource == null) return;
            leakMesh = BuildScreenMesh("Light From Above", (x, y) =>
            {
                // Brightest above the top left, falling softly down the view.
                float fromCorner = new Vector2((x + .35f) * 1.3f, (y - .62f) * 1f).magnitude;
                float top = Mathf.SmoothStep(0f, 1f, (y + .05f) / .6f);
                return .15f * (1f - Mathf.SmoothStep(0f, 1f, fromCorner / .95f)) + .03f * top;
            });
            vignetteMesh = BuildScreenMesh("Soft Corners", (x, y) =>
            {
                float r = new Vector2(x / .5f * .95f, y / .5f * .8f).magnitude;
                return .26f * Mathf.SmoothStep(0f, 1f, (r - .6f) / .65f);
            });
            leakMaterial = ScreenMaterial("Runtime Light From Above", UnityEngine.Rendering.BlendMode.One);
            vignetteMaterial = ScreenMaterial("Runtime Soft Corners", UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            vignetteMaterial.SetColor("_Color", Vignette);
            leak = ScreenLayer("Light From Above", leakMesh, leakMaterial);
            vignette = ScreenLayer("Soft Corners", vignetteMesh, vignetteMaterial);
        }

        private Material ScreenMaterial(string name, UnityEngine.Rendering.BlendMode destination)
        {
            var material = new Material(shaftSource) { name = name };
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)destination);
            material.SetColor("_Color", Color.white);
            material.renderQueue = 3900;
            return material;
        }

        private Transform ScreenLayer(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        /// <summary>A grid over the view (-0.5 to 0.5) whose alpha comes from the given shape.</summary>
        public static Mesh BuildScreenMesh(string name, System.Func<float, float, float> alpha)
        {
            const int columns = 9, rows = 15;
            var vertices = new Vector3[columns * rows];
            var colors = new Color[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new List<int>((columns - 1) * (rows - 1) * 6);
            for (int row = 0; row < rows; row++)
                for (int column = 0; column < columns; column++)
                {
                    float x = column / (columns - 1f) - .5f, y = row / (rows - 1f) - .5f;
                    int v = row * columns + column;
                    vertices[v] = new Vector3(x, y, 0f);
                    colors[v] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(x, y)));
                    uvs[v] = Vector2.zero;
                }
            for (int row = 0; row < rows - 1; row++)
                for (int column = 0; column < columns - 1; column++)
                {
                    int a = row * columns + column;
                    // Cells that add nothing are left out: on a phone every
                    // full-screen pixel of a transparent layer costs fill rate.
                    float most = Mathf.Max(Mathf.Max(colors[a].a, colors[a + 1].a),
                        Mathf.Max(colors[a + columns].a, colors[a + columns + 1].a));
                    if (most < .004f) continue;
                    triangles.Add(a); triangles.Add(a + columns); triangles.Add(a + 1);
                    triangles.Add(a + 1); triangles.Add(a + columns); triangles.Add(a + columns + 1);
                }
            var mesh = new Mesh { name = name, vertices = vertices, colors = colors, uv = uvs };
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1f, 1f, 1f));
            return mesh;
        }

        // Standard-shaded fruit takes its light from the scene's sun; the
        // weather and the hour set its colour, and the magic warms it on top.
        private void WarmTheSun()
        {
            Light light = environment != null ? environment.sun : null;
            if (light == null) return;
            if (!sunKnown || light.color != appliedSunColor) baseSunColor = light.color;
            Color warm = baseSunColor * Color.Lerp(Color.white, WarmSun, Level);
            warm.a = baseSunColor.a;
            light.color = warm;
            appliedSunColor = warm;
            sunKnown = true;
        }

        /// <summary>Lays the rays and motes around the tree now on screen.</summary>
        public void Place()
        {
            if (tree == null) return;
            Transform leaves = tree.transform.Find("Merged Leaves");
            Renderer crown = leaves != null ? leaves.GetComponent<Renderer>() : null;
            Bounds bounds = crown != null ? crown.bounds :
                new Bounds(tree.transform.position + Vector3.up * 3f, new Vector3(5f, 4f, 5f));
            PlaceShafts(bounds);
            PlaceMotes(bounds);
            fruitSkins.Clear();
            fruitLevel = -1f;
        }

        private void PlaceShafts(Bounds crown)
        {
            if (shaftSource == null) return;
            if (shaftMesh == null) shaftMesh = BuildShaftMesh();
            while (shafts.Count < ShaftCount)
            {
                var go = new GameObject("Light Ray", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = shaftMesh;
                var material = new Material(shaftSource) { name = "Runtime Light Ray" };
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                material.SetColor("_Color", Color.white);
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                shafts.Add(new Shaft { Transform = go.transform, Material = material });
            }
            float radius = Mathf.Max(crown.extents.x, crown.extents.z);
            Vector3 center = crown.center - tree.transform.position;
            for (int i = 0; i < shafts.Count; i++)
            {
                Shaft shaft = shafts[i];
                // Local +Z faces the camera. Each ray crosses the front of the
                // crown at its own spot, falling right and towards the player,
                // and carries on down to the grass.
                float spread = (i + (float)random.NextDouble() * .7f) / shafts.Count - .5f;
                float angle = Mathf.PI * .5f + spread * Mathf.PI * .9f;
                float reach = radius * Mathf.Lerp(.55f, 1f, (float)random.NextDouble());
                shaft.LocalThrough = center + new Vector3(Mathf.Cos(angle) * reach,
                    crown.extents.y * Mathf.Lerp(-.15f, .5f, (float)random.NextDouble()), Mathf.Sin(angle) * reach);
                // Seen from +Z, the screen's right is local -X.
                shaft.LocalAxis = new Vector3(-Mathf.Lerp(.28f, .46f, (float)random.NextDouble()), -1f, .22f).normalized;
                shaft.Above = crown.extents.y + 3.5f;
                float below = Mathf.Max(1f, (shaft.LocalThrough.y - (crown.min.y - tree.transform.position.y)) / -shaft.LocalAxis.y);
                float width = radius * Mathf.Lerp(.2f, .42f, (float)random.NextDouble());
                shaft.Phase = (float)random.NextDouble() * 6.28f;
                shaft.Transform.localScale = new Vector3(width, shaft.Above + below, 1f);
            }
            moteYaw = float.NaN;
        }

        // A ray is a flat strip that turns about its own length to face the
        // player, so it never shows its thin edge.
        private static void Face(Shaft shaft, Vector3 eye)
        {
            Vector3 toEye = eye - shaft.Transform.position;
            Vector3 across = Vector3.ProjectOnPlane(toEye, shaft.Axis);
            if (across.sqrMagnitude < 1e-4f) return;
            shaft.Transform.rotation = Quaternion.LookRotation(-across.normalized, -shaft.Axis);
        }

        /// <summary>
        /// A strip one unit wide hanging one unit down its local -Y, brightest
        /// a third of the way down and fading out at both ends.
        /// </summary>
        public static Mesh BuildShaftMesh()
        {
            float[] along = { 0f, .12f, .32f, .6f, .82f, 1f };
            float[] alpha = { 0f, .55f, 1f, .75f, .35f, 0f };
            var vertices = new Vector3[along.Length * 2];
            var uvs = new Vector2[vertices.Length];
            var colors = new Color[vertices.Length];
            var triangles = new int[(along.Length - 1) * 6];
            for (int row = 0; row < along.Length; row++)
            {
                for (int side = 0; side < 2; side++)
                {
                    int v = row * 2 + side;
                    vertices[v] = new Vector3(side - .5f, -along[row], 0f);
                    uvs[v] = new Vector2(1f, side);
                    colors[v] = new Color(ShaftColor.r, ShaftColor.g, ShaftColor.b, alpha[row] * .3f);
                }
                if (row == 0) continue;
                int t = (row - 1) * 6, a = (row - 1) * 2;
                triangles[t] = a; triangles[t + 1] = a + 1; triangles[t + 2] = a + 2;
                triangles[t + 3] = a + 1; triangles[t + 4] = a + 3; triangles[t + 5] = a + 2;
            }
            var mesh = new Mesh { name = "Light Ray", vertices = vertices, uv = uvs, colors = colors, triangles = triangles };
            mesh.bounds = new Bounds(new Vector3(0f, -.5f, 0f), new Vector3(1f, 1f, 1f));
            return mesh;
        }

        private void PlaceMotes(Bounds crown)
        {
            if (glowSource == null) return;
            if (moteMaterial == null)
            {
                moteMaterial = new Material(glowSource) { name = "Runtime Motes" };
                moteMaterial.SetColor("_Color", MoteColor);
                // Few, small and steady: soft dust in the light, not twinkling glints.
                moteMaterial.SetVector("_Size", new Vector4(.075f, .075f, 0f, 0f));
                moteMaterial.SetFloat("_Drift", .6f);
                moteMaterial.SetFloat("_Speed", .5f);
                moteMaterial.SetFloat("_Blink", 0f);
                moteMaterial.SetFloat("_Core", .6f);
                moteMaterial.SetFloat("_Halo", 9f);
                var go = new GameObject("Sun Motes", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                moteRenderer = go.GetComponent<MeshRenderer>();
                moteRenderer.sharedMaterial = moteMaterial;
                moteRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                moteRenderer.receiveShadows = false;
            }
            Vector3 origin = tree.transform.position;
            float radius = Mathf.Max(crown.extents.x, crown.extents.z) * 1.35f;
            var homes = new Vector3[MoteCount];
            for (int i = 0; i < homes.Length; i++)
            {
                // Local +Z faces the camera (the object turns after it), so
                // most motes float in front of the crown, where they are seen.
                float angle = Mathf.PI * .5f + ((float)random.NextDouble() - .5f) * Mathf.PI * 1.1f;
                float reach = radius * Mathf.Lerp(.45f, 1f, Mathf.Sqrt((float)random.NextDouble()));
                float height = Mathf.Lerp(.3f, crown.max.y - origin.y + .4f, (float)random.NextDouble());
                homes[i] = new Vector3(Mathf.Cos(angle) * reach, height, Mathf.Sin(angle) * reach);
            }
            Discard(moteMesh);
            moteMesh = DayCycle.BuildGlowMesh(homes, 7411);
            moteRenderer.transform.position = origin;
            moteRenderer.GetComponent<MeshFilter>().sharedMesh = moteMesh;
        }

        private void OnPicked(Apple fruit)
        {
            if (fruit == null || Level < .05f) return;
            Sparkle(fruit.transform.position);
        }

        /// <summary>A handful of golden sparks rises from where a fruit was picked.</summary>
        public void Sparkle(Vector3 at)
        {
            if (glowSource == null) return;
            Burst burst = null;
            foreach (Burst candidate in bursts)
                if (candidate.Age < 0f) { burst = candidate; break; }
            if (burst == null)
            {
                if (bursts.Count >= 4)
                {
                    burst = bursts[0];
                    foreach (Burst candidate in bursts) if (candidate.Age > burst.Age) burst = candidate;
                }
                else burst = NewBurst();
            }
            burst.Origin = at;
            for (int i = 0; i < SparksPerPick; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float out_ = Mathf.Lerp(.12f, .38f, (float)random.NextDouble());
                burst.Velocity[i] = new Vector3(Mathf.Cos(angle) * out_,
                    Mathf.Lerp(.35f, .8f, (float)random.NextDouble()), Mathf.Sin(angle) * out_);
            }
            burst.Age = 0f;
            burst.Renderer.enabled = true;
            MoveSparks(burst);
        }

        private Burst NewBurst()
        {
            var burst = new Burst();
            var homes = new Vector3[SparksPerPick];
            burst.Mesh = DayCycle.BuildGlowMesh(homes, 9001 + bursts.Count);
            burst.Mesh.MarkDynamic();
            burst.Material = new Material(glowSource) { name = "Runtime Sparks" };
            burst.Material.SetColor("_Color", SparkColor);
            burst.Material.SetVector("_Size", new Vector4(.12f, .12f, 0f, 0f));
            burst.Material.SetFloat("_Drift", .04f);
            burst.Material.SetFloat("_Speed", 2f);
            burst.Material.SetFloat("_Blink", .55f);
            burst.Material.SetFloat("_Core", 1f);
            burst.Material.SetFloat("_Halo", 6f);
            var go = new GameObject("Pick Sparks", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = burst.Mesh;
            burst.Renderer = go.GetComponent<MeshRenderer>();
            burst.Renderer.sharedMaterial = burst.Material;
            burst.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            burst.Renderer.receiveShadows = false;
            burst.Renderer.enabled = false;
            bursts.Add(burst);
            return burst;
        }

        private void UpdateBursts(float delta)
        {
            foreach (Burst burst in bursts)
            {
                if (burst.Age < 0f) continue;
                burst.Age += delta;
                if (burst.Age >= SparkSeconds)
                {
                    burst.Age = -1f;
                    burst.Renderer.enabled = false;
                    continue;
                }
                MoveSparks(burst);
            }
        }

        private static void MoveSparks(Burst burst)
        {
            float age = burst.Age;
            // Sparks drift up and slow down as they fade.
            float travel = age * (1f - .35f * age / SparkSeconds);
            for (int i = 0; i < SparksPerPick; i++)
            {
                Vector3 at = burst.Origin + burst.Velocity[i] * travel;
                for (int k = 0; k < 4; k++) burst.Vertices[i * 4 + k] = at;
            }
            burst.Mesh.vertices = burst.Vertices;
            burst.Mesh.bounds = new Bounds(burst.Origin, Vector3.one * 4f);
            burst.Material.SetFloat("_Intensity", SparkLevel(age));
        }

        /// <summary>A spark burst: bright at once, then fading out over its life.</summary>
        public static float SparkLevel(float age)
        {
            if (age < 0f || age >= SparkSeconds) return 0f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - .15f) / (SparkSeconds - .15f)));
        }

        // Fruit a little brighter, with a softer, broader sheen: a sharp
        // white glint on every fruit read as noise across the crown.
        private void ApplyFruit()
        {
            fruitLevel = Level;
            if (tree == null) return;
            if (fruitSkins.Count == 0)
                foreach (Renderer renderer in tree.GetComponentsInChildren<Renderer>(true))
                {
                    Material skin = renderer.sharedMaterial;
                    if (skin == null || !skin.name.StartsWith("Fruit") || fruitSkins.ContainsKey(skin)) continue;
                    float gloss = skin.HasProperty("_Glossiness") ? skin.GetFloat("_Glossiness") : 0f;
                    fruitSkins[skin] = (skin.color, gloss);
                }
            foreach (KeyValuePair<Material, (Color color, float gloss)> pair in fruitSkins)
            {
                if (pair.Key == null) continue;
                Color juicy = pair.Value.color * Color.Lerp(Color.white, JuicyFruit, Level);
                juicy.a = pair.Value.color.a;
                pair.Key.color = juicy;
                if (pair.Key.HasProperty("_Glossiness"))
                    pair.Key.SetFloat("_Glossiness", pair.Value.gloss * (1f - .3f * Level));
            }
        }
    }
}
