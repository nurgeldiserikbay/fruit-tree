using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// The "magic" look, all switched by one value: warm light and golden
    /// leaf edges on the trees (VertexLit), a soft dreamy sky with a sun glow
    /// (SoftSky), motes drifting in the sun and softer-skinned fruit. No drawn
    /// light rays: flat strips turned to the camera read as stripes over the
    /// real sky and the haze of the distance. An enchanting garden, not spells: nothing sparkles
    /// when a fruit is picked, and it is kept quiet on purpose, a few soft
    /// lights rather than a screen full of glints. On by default
    /// with GRAPHICS: HIGH; LOW keeps the plain look for slower phones.
    /// With it off nothing in the scene changes.
    /// </summary>
    public sealed class MagicAtmosphere : MonoBehaviour
    {
        public const string PrefKey = "FruitTree.MagicLook";
        public const int MoteCount = 36;
        public const float FadeSeconds = 1.5f, MoteFollowSeconds = 2.5f;
        private static readonly Color DayLeak = new Color(1f, .86f, .6f, 1f);
        private static readonly Color NightLeak = new Color(.55f, .65f, 1f, 1f);
        private static readonly Color Vignette = new Color(.12f, .09f, .05f, 1f);
        // Light added over the picture reads about twice as strong in linear
        // HDR light as it did in gamma, and the pipeline now draws a real
        // sun glow: the soft leak from the top keeps half.
        private const float LightFx = .5f;
        private static readonly int MagicId = Shader.PropertyToID("_MagicLook");
        private static readonly int SunDirId = Shader.PropertyToID("_MagicSunDir");
        private static readonly Color MoteColor = new Color(1f, .97f, .88f, .55f);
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

        private Material momentSource;

        private Material moteMaterial;
        private MeshRenderer moteRenderer;
        private Mesh moteMesh;
        private float moteYaw = float.NaN;

        private Material leakMaterial, vignetteMaterial;
        private Transform leak, vignette;
        private Mesh leakMesh, vignetteMesh;

        private Material glowSource;

        private readonly Dictionary<Material, (Color color, float gloss)> fruitSkins =
            new Dictionary<Material, (Color, float)>();
        private float fruitLevel = -1f;
        private Color baseSunColor, appliedSunColor;
        private bool sunKnown;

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
            momentSource = Resources.Load<Material>("MomentMaterial");
            glowSource = Resources.Load<Material>("GlowMaterial");
            Level = Wanted ? 1f : 0f;
            if (orchard != null)
            {
                tree = orchard.tree;
                orchard.TreeDisplayed += Place;
            }
            Place();
        }

        private void OnDestroy()
        {
            if (orchard != null) orchard.TreeDisplayed -= Place;
            Shader.SetGlobalFloat(MagicId, 0f);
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
                // A low sun would put the glow on the horizon; keep the light falling from above.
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

            float daylight = Mathf.Clamp01(DayCycle.Current.SunScale * 1.3f - .25f);
            if (moteMaterial != null)
            {
                float rain = weather != null ? weather.RainAmount : 0f;
                // At most about two thirds of the specks show, and fainter.
                float motes = Level * daylight * (1f - rain) * .65f;
                moteMaterial.SetFloat("_Intensity", motes);
                moteRenderer.enabled = motes > .005f;
            }
            if (leakMaterial != null)
            {
                // Soft light from the top of the view: warm by day, moonlight by night.
                Color tint = Color.Lerp(NightLeak, DayLeak, daylight);
                leakMaterial.SetColor("_Color", tint);
                leakMaterial.SetFloat("_Intensity", Level * Mathf.Lerp(.45f, 1f, sun) * LightFx);
                vignetteMaterial.SetFloat("_Intensity", Level);
                leak.gameObject.SetActive(Level > .005f);
                vignette.gameObject.SetActive(Level > .005f);
            }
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
        // live on the player's side of the tree and slowly turn after the camera.
        private void FollowCamera(Camera view)
        {
            if (tree == null) return;
            Vector3 origin = tree.transform.position;
            Vector3 toCamera = view.transform.position - origin;
            if (toCamera.x * toCamera.x + toCamera.z * toCamera.z < .01f) return;
            float target = Mathf.Atan2(toCamera.x, toCamera.z) * Mathf.Rad2Deg;
            moteYaw = float.IsNaN(moteYaw) ? target :
                Mathf.LerpAngle(moteYaw, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / MoteFollowSeconds * 3f));
            Quaternion turn = Quaternion.Euler(0f, moteYaw, 0f);
            if (moteRenderer != null) moteRenderer.transform.rotation = turn;
        }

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
            if (momentSource == null) momentSource = Resources.Load<Material>("MomentMaterial");
            if (momentSource == null) return;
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
            var material = new Material(momentSource) { name = name };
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

        /// <summary>Lays the motes around the tree now on screen.</summary>
        public void Place()
        {
            if (tree == null) return;
            Transform leaves = tree.transform.Find("Merged Leaves");
            Renderer crown = leaves != null ? leaves.GetComponent<Renderer>() : null;
            Bounds bounds = crown != null ? crown.bounds :
                new Bounds(tree.transform.position + Vector3.up * 3f, new Vector3(5f, 4f, 5f));
            PlaceMotes(bounds);
            moteYaw = float.NaN;
            fruitSkins.Clear();
            fruitLevel = -1f;
        }

        private void PlaceMotes(Bounds crown)
        {
            if (glowSource == null) return;
            if (moteMaterial == null)
            {
                moteMaterial = new Material(glowSource) { name = "Runtime Motes" };
                moteMaterial.SetColor("_Color", MoteColor);
                // Pollen and dust catching the sun: tiny pale specks with no halo,
                // drifting slowly. Glowing orbs read as fairy dust or fireflies at
                // noon; the garden should feel enchanting, not cast a spell.
                moteMaterial.SetVector("_Size", new Vector4(.045f, .045f, 0f, 0f));
                moteMaterial.SetFloat("_Drift", .5f);
                moteMaterial.SetFloat("_Speed", .35f);
                moteMaterial.SetFloat("_Blink", 0f);
                moteMaterial.SetFloat("_Core", 1f);
                moteMaterial.SetFloat("_Halo", 40f);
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
                    float gloss = LitShader.GetSmoothness(skin);
                    fruitSkins[skin] = (skin.color, gloss);
                }
            foreach (KeyValuePair<Material, (Color color, float gloss)> pair in fruitSkins)
            {
                if (pair.Key == null) continue;
                Color juicy = pair.Value.color * Color.Lerp(Color.white, JuicyFruit, Level);
                juicy.a = pair.Value.color.a;
                pair.Key.color = juicy;
                LitShader.SetSmoothness(pair.Key, pair.Value.gloss * (1f - .3f * Level));
            }
        }
    }
}
