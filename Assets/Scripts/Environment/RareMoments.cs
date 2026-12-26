using System;
using UnityEngine;
using UnityEngine.UI;

namespace FruitTree
{
    /// <summary>
    /// Rare small moments in the orchard: a rainbow when rain gives way to sun,
    /// a hedgehog shuffling past the trunk from dusk to dawn, a falling star on
    /// a clear night, an owl calling in the dark. Each comes by chance, minutes
    /// apart, only while the player is in the orchard, and is written in the
    /// diary. Nothing needs doing and nothing is missed for good.
    /// </summary>
    public sealed class RareMoments : MonoBehaviour
    {
        public const float CheckSeconds = 10f, FirstGapSeconds = 45f, MinimumGap = 120f, MaximumGap = 240f;
        public const float RainbowChance = .8f, RainbowDelay = 6f;
        public const float HedgehogSpeed = .19f, HedgehogDepth = 2.35f, HedgehogReach = 2.1f;
        public const float StarSeconds = .9f, StarDistance = 34f;
        private const float RainbowIn = 8f, RainbowOut = 10f, RainbowPeak = .65f, RainbowBehind = 30f;
        private const float RainbowInner = 9.3f, RainbowOuter = 11.3f, RainbowCenter = -2.6f;
        private const float OwlVolume = .2f;

        public static RareMoments Instance { get; private set; }

        private FruitTreeScreenFlow flow;
        private WeatherController weather;
        private OrchardAudio orchardAudio;
        private System.Random random;
        private WeatherKind lastWeather;
        private float gap = FirstGapSeconds, check = CheckSeconds, rainbowDelay = -1f;

        private Material rainbowMaterial, starMaterial, wildlifeMaterial;
        private Mesh rainbowMesh, starMesh, hedgehogMesh;
        private Transform rainbow, star, hedgehog;
        private float rainbowTime = -1f, rainbowHold, rainbowLevel;
        private float starTime = -1f;
        private Vector3 starFrom, starTo;
        private readonly Vector3[] starVertices = new Vector3[4];

        private float hedgehogDistance = -1f, hedgehogPause, hedgehogNextPause;
        private Vector3 hedgehogStart, hedgehogDirection, hedgehogSide;
        private bool hedgehogRecorded;

        private AudioSource owlSource;
        private AudioClip owlClip;

        private RectTransform toast;
        private CanvasGroup toastGroup;
        private Text toastLabel;
        private float toastTime = -1f;

        /// <summary>Which moments may happen in this light and weather.</summary>
        public static bool Fits(MomentKind kind, DayLook look, WeatherKind sky)
        {
            bool wet = sky == WeatherKind.Rain || sky == WeatherKind.Storm;
            switch (kind)
            {
                case MomentKind.Rainbow:
                    return (sky == WeatherKind.Clear || sky == WeatherKind.Cloudy) && look.SunScale > .6f;
                case MomentKind.Hedgehog:
                    return !wet && look.SunScale < .75f;
                case MomentKind.FallingStar:
                    return sky == WeatherKind.Clear && look.Fireflies > .9f;
                default:
                    return !wet && look.Fireflies > .5f;
            }
        }

        /// <summary>A rainbow may follow when rain or a storm gives way to sun.</summary>
        public static bool RainbowAfter(WeatherKind from, WeatherKind to, DayLook look)
        {
            return (from == WeatherKind.Rain || from == WeatherKind.Storm) && Fits(MomentKind.Rainbow, look, to);
        }

        /// <summary>Chance per ten-second look-round, once the quiet gap has passed.</summary>
        public static float Chance(MomentKind kind)
        {
            switch (kind)
            {
                case MomentKind.Hedgehog: return .06f;
                case MomentKind.FallingStar: return .08f;
                case MomentKind.Owl: return .06f;
                default: return 0f;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            var owner = FindFirstObjectByType<EnvironmentController>();
            if (owner == null || owner.skyRenderer == null) return;
            new GameObject("Rare Moments").AddComponent<RareMoments>();
        }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            random = new System.Random(System.Environment.TickCount ^ 0x2b7);
            flow = FindFirstObjectByType<FruitTreeScreenFlow>();
            weather = FindFirstObjectByType<WeatherController>();
            orchardAudio = FindFirstObjectByType<OrchardAudio>();
            var orchard = FindFirstObjectByType<OrchardGameController>();
            transform.position = orchard != null && orchard.tree != null ? orchard.tree.transform.position : Vector3.zero;
            if (weather != null) lastWeather = weather.Current;

            var moment = Resources.Load<Material>("MomentMaterial");
            if (moment != null)
            {
                rainbowMaterial = new Material(moment) { name = "Runtime Rainbow" };
                starMaterial = new Material(moment) { name = "Runtime Falling Star" };
                starMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                starMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                rainbowMesh = BuildRainbow(RainbowInner, RainbowOuter, RainbowCenter);
                rainbow = MakeRenderer("Rainbow", rainbowMesh, rainbowMaterial);
                starMesh = new Mesh { name = "Falling Star" };
                starMesh.MarkDynamic();
                starMesh.vertices = starVertices;
                starMesh.colors = new[] { new Color(1f, .96f, .85f, 0f), new Color(1f, .96f, .85f, 0f),
                    new Color(1f, .98f, .9f, 1f), new Color(1f, .98f, .9f, 1f) };
                starMesh.uv = new[] { new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(1f, 1f) };
                starMesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
                star = MakeRenderer("Falling Star", starMesh, starMaterial);
            }
            var animals = Resources.Load<Material>("WildlifeMaterial");
            if (animals != null)
            {
                wildlifeMaterial = new Material(animals) { name = "Runtime Hedgehog" };
                hedgehogMesh = Wildlife.BuildHedgehog();
                hedgehog = MakeRenderer("Hedgehog", hedgehogMesh, wildlifeMaterial);
                hedgehog.localScale = Vector3.one * 1.6f;
            }
            owlSource = gameObject.AddComponent<AudioSource>();
            owlSource.playOnAwake = false;
            owlSource.spatialBlend = 0f;
        }

        private Transform MakeRenderer(string label, Mesh mesh, Material material)
        {
            var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        private float Between(float low, float high) => low + (float)random.NextDouble() * (high - low);

        private bool Watching => flow != null && flow.IsPlaying && !Garden.GardenController.IsInGarden;

        private void Update()
        {
            float delta = Time.deltaTime;
            WeatherKind sky = weather != null ? weather.Current : WeatherKind.Clear;
            DayLook look = DayCycle.Current;
            if (sky != lastWeather)
            {
                if (Watching && rainbowTime < 0f && RainbowAfter(lastWeather, sky, look) &&
                    random.NextDouble() < RainbowChance)
                    rainbowDelay = RainbowDelay;
                lastWeather = sky;
            }
            if (rainbowDelay >= 0f)
            {
                rainbowDelay -= delta;
                if (rainbowDelay < 0f && Fits(MomentKind.Rainbow, look, sky)) Begin(MomentKind.Rainbow);
            }
            UpdateRainbow(delta, look, sky);
            UpdateStar(delta);
            UpdateHedgehog(delta);
            UpdateToast();

            if (!Watching || delta <= 0f) return;
            gap -= delta;
            check -= delta;
            if (check > 0f) return;
            check = CheckSeconds;
            if (gap > 0f || hedgehogDistance >= 0f || starTime >= 0f || owlSource.isPlaying) return;
            MomentKind[] order = { MomentKind.Hedgehog, MomentKind.FallingStar, MomentKind.Owl };
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            foreach (MomentKind kind in order)
            {
                if (!Fits(kind, look, sky) || random.NextDouble() >= Chance(kind)) continue;
                if (!Begin(kind)) continue;
                gap = Between(MinimumGap, MaximumGap);
                return;
            }
        }

        /// <summary>Starts a moment now; previews use it too. False when it cannot be seen.</summary>
        public bool Begin(MomentKind kind)
        {
            Camera view = Camera.main;
            switch (kind)
            {
                case MomentKind.Rainbow:
                    if (rainbow == null) return false;
                    rainbowTime = 0f;
                    rainbowHold = Between(45f, 70f);
                    rainbow.gameObject.SetActive(true);
                    PlaceRainbow(view);
                    Seen(kind);
                    return true;
                case MomentKind.FallingStar:
                    if (star == null || view == null) return false;
                    float u = Between(.2f, .8f), v = Between(.86f, .95f);
                    float across = (u < .5f ? 1f : -1f) * Between(.28f, .4f);
                    starFrom = view.ViewportToWorldPoint(new Vector3(u, v, StarDistance));
                    starTo = view.ViewportToWorldPoint(new Vector3(u + across, v - Between(.06f, .1f), StarDistance));
                    starTime = 0f;
                    star.gameObject.SetActive(true);
                    UpdateStar(0f);
                    Seen(kind);
                    return true;
                case MomentKind.Hedgehog:
                    return hedgehog != null && view != null && StartHedgehog(view);
                default:
                    // An owl nobody can hear is not written down.
                    if (owlSource == null || (orchardAudio != null && orchardAudio.IsMuted) ||
                        AudioLevels.Gain(AudioChannel.Nature) < .05f) return false;
                    if (owlClip == null) owlClip = CreateOwlCall();
                    owlSource.clip = owlClip;
                    owlSource.panStereo = (random.NextDouble() < .5 ? -1f : 1f) * Between(.35f, .7f);
                    owlSource.volume = OwlVolume * AudioLevels.Gain(AudioChannel.Nature);
                    owlSource.mute = orchardAudio != null && orchardAudio.IsMuted;
                    owlSource.Play();
                    Seen(kind);
                    return true;
            }
        }

        private void Seen(MomentKind kind)
        {
            if (MomentDiary.Record(kind, DateTime.Now))
                ShowToast("New in your diary: " + MomentDiary.Title(kind));
        }

        // ---------- Rainbow ----------

        private void UpdateRainbow(float delta, DayLook look, WeatherKind sky)
        {
            if (rainbowTime < 0f) return;
            rainbowTime += delta;
            // A returning shower or the evening takes it away early.
            if (!Fits(MomentKind.Rainbow, look, sky) && rainbowTime < RainbowIn + rainbowHold)
                rainbowHold = Mathf.Max(0f, rainbowTime - RainbowIn);
            rainbowLevel = RainbowLevel(rainbowTime, rainbowHold);
            rainbowMaterial.SetFloat("_Intensity", rainbowLevel * RainbowPeak);
            PlaceRainbow(Camera.main);
            if (rainbowTime >= RainbowIn + rainbowHold + RainbowOut)
            {
                rainbowTime = -1f;
                rainbow.gameObject.SetActive(false);
            }
        }

        /// <summary>0 to 1: eases in, holds, then fades away.</summary>
        public static float RainbowLevel(float time, float hold)
        {
            if (time < 0f) return 0f;
            if (time < RainbowIn) return Mathf.SmoothStep(0f, 1f, time / RainbowIn);
            if (time < RainbowIn + hold) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, (time - RainbowIn - hold) / RainbowOut);
        }

        // Real rainbows stand opposite the sun and move with the watcher: this
        // one stays behind the tree from wherever the player looks.
        private void PlaceRainbow(Camera view)
        {
            if (rainbow == null || view == null) return;
            Vector3 away = transform.position - view.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < .01f) return;
            away.Normalize();
            rainbow.position = transform.position + away * RainbowBehind + Vector3.up * RainbowCenter;
            rainbow.rotation = Quaternion.LookRotation(away);
        }

        /// <summary>Colour of the band from its inner edge (0, violet) to the outer (1, red).</summary>
        public static Color Spectrum(float t)
        {
            Color[] keys =
            {
                new Color(.56f, .36f, .86f), new Color(.32f, .5f, 1f), new Color(.36f, .88f, .46f),
                new Color(1f, .93f, .42f), new Color(1f, .62f, .28f), new Color(.96f, .3f, .3f)
            };
            float[] at = { 0f, .2f, .42f, .6f, .78f, 1f };
            t = Mathf.Clamp01(t);
            for (int i = 0; i < at.Length - 1; i++)
                if (t <= at[i + 1]) return Color.Lerp(keys[i], keys[i + 1], (t - at[i]) / (at[i + 1] - at[i]));
            return keys[keys.Length - 1];
        }

        /// <summary>
        /// An arc of soft colour bands, red outside. Its feet fade out before
        /// the horizon (<paramref name="centerHeight"/> is where its centre stands
        /// relative to the ground), so it never cuts across the distant scenery.
        /// </summary>
        public static Mesh BuildRainbow(float inner, float outer, float centerHeight, int rings = 12, int segments = 56)
        {
            var vertices = new Vector3[(rings + 1) * (segments + 1)];
            var colors = new Color[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[rings * segments * 6];
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float radius = Mathf.Lerp(inner, outer, t);
                float band = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), .7f);
                for (int s = 0; s <= segments; s++)
                {
                    float angle = Mathf.Lerp(8f, 172f, s / (float)segments) * Mathf.Deg2Rad;
                    var p = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                    int index = r * (segments + 1) + s;
                    vertices[index] = p;
                    Color c = Spectrum(t);
                    c.a = band * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 5.5f, centerHeight + p.y));
                    colors[index] = c;
                }
            }
            int k = 0;
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = r * (segments + 1) + s, b = a + segments + 1;
                triangles[k++] = a; triangles[k++] = b; triangles[k++] = a + 1;
                triangles[k++] = a + 1; triangles[k++] = b; triangles[k++] = b + 1;
            }
            var mesh = new Mesh { name = "Rainbow", vertices = vertices, colors = colors, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------- Falling star ----------

        private void UpdateStar(float delta)
        {
            if (starTime < 0f) return;
            starTime += delta;
            float f = Mathf.Clamp01(starTime / StarSeconds);
            Camera view = Camera.main;
            Vector3 head = Vector3.Lerp(starFrom, starTo, Mathf.SmoothStep(0f, 1f, f) * .7f + f * .3f);
            Vector3 path = starTo - starFrom;
            Vector3 tail = head - path * Mathf.Lerp(.08f, .32f, Mathf.Clamp01(f * 2.5f));
            Vector3 toEye = view != null ? (view.transform.position - head).normalized : Vector3.back;
            Vector3 width = Vector3.Cross(path.normalized, toEye).normalized;
            starVertices[0] = transform.InverseTransformPoint(tail + width * .06f);
            starVertices[1] = transform.InverseTransformPoint(tail - width * .06f);
            starVertices[2] = transform.InverseTransformPoint(head + width * .32f);
            starVertices[3] = transform.InverseTransformPoint(head - width * .32f);
            starMesh.vertices = starVertices;
            starMesh.RecalculateBounds();
            starMaterial.SetFloat("_Intensity", StarLevel(f));
            if (f >= 1f)
            {
                starTime = -1f;
                star.gameObject.SetActive(false);
            }
        }

        /// <summary>Brightness through the star's short life (0 to 1).</summary>
        public static float StarLevel(float f)
        {
            if (f <= 0f || f >= 1f) return 0f;
            return Mathf.SmoothStep(0f, 1f, f / .15f) * (1f - Mathf.SmoothStep(0f, 1f, (f - .65f) / .35f));
        }

        // ---------- Hedgehog ----------

        private bool StartHedgehog(Camera view)
        {
            Vector3 forward = transform.position - view.transform.position;
            forward.y = 0f;
            if (forward.sqrMagnitude < .01f) return false;
            forward.Normalize();
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 middle = transform.position + forward * HedgehogDepth;
            // The portrait view sees the grass just beyond the trunk, under the crown;
            // only when it is in sight, not when zoomed into the leaves.
            Vector3 seen = view.WorldToViewportPoint(middle);
            if (seen.z <= 0f || seen.y < .15f || seen.y > .6f || seen.x < 0f || seen.x > 1f) return false;
            float side = random.NextDouble() < .5 ? -1f : 1f;
            hedgehogStart = middle + right * (side * HedgehogReach);
            hedgehogDirection = -right * side;
            hedgehogSide = forward;
            hedgehogDistance = 0f;
            hedgehogPause = 0f;
            hedgehogNextPause = Between(.6f, 1.2f);
            hedgehogRecorded = false;
            hedgehog.gameObject.SetActive(true);
            UpdateHedgehog(0f);
            return true;
        }

        private void UpdateHedgehog(float delta)
        {
            if (hedgehogDistance < 0f) return;
            float length = HedgehogReach * 2f;
            bool walking = hedgehogPause <= 0f;
            if (!walking) hedgehogPause -= delta;
            else
            {
                hedgehogDistance += HedgehogSpeed * delta;
                if (hedgehogDistance >= hedgehogNextPause && hedgehogDistance < length - .5f)
                {
                    // Stops now and then to sniff the grass.
                    hedgehogPause = Between(1.2f, 2.4f);
                    hedgehogNextPause = hedgehogDistance + Between(.8f, 1.4f);
                }
            }
            Vector3 position = HedgehogPath(hedgehogStart, hedgehogDirection, hedgehogSide, hedgehogDistance);
            Vector3 ahead = HedgehogPath(hedgehogStart, hedgehogDirection, hedgehogSide, hedgehogDistance + .05f);
            float time = Time.time;
            position.y = GroundGenerator.HeightAt(position.x - transform.position.x, position.z - transform.position.z) +
                transform.position.y + (walking ? Mathf.Abs(Mathf.Sin(time * 9f)) * .006f : 0f);
            hedgehog.position = position;
            Vector3 heading = ahead - position;
            heading.y = 0f;
            Quaternion facing = heading.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(heading) : hedgehog.rotation;
            float sniff = walking ? Mathf.Sin(time * 9f) * 3f : Mathf.Sin(time * 5f) * 4f;
            hedgehog.rotation = facing * Quaternion.Euler(walking ? 0f : 4f + Mathf.Sin(time * 3.1f) * 3f,
                walking ? 0f : Mathf.Sin(time * 1.7f) * 12f, sniff * (walking ? 1f : .2f));
            Camera view = Camera.main;
            if (!hedgehogRecorded && view != null)
            {
                Vector3 seen = view.WorldToViewportPoint(position);
                if (seen.z > 0f && seen.x > .05f && seen.x < .95f && seen.y > .05f && seen.y < .95f)
                {
                    hedgehogRecorded = true;
                    Seen(MomentKind.Hedgehog);
                }
            }
            if (hedgehogDistance >= length)
            {
                hedgehogDistance = -1f;
                hedgehog.gameObject.SetActive(false);
            }
        }

        /// <summary>Across the grass beyond the trunk, weaving a little.</summary>
        public static Vector3 HedgehogPath(Vector3 start, Vector3 direction, Vector3 forward, float distance)
        {
            return start + direction * distance + forward * (Mathf.Sin(distance * 2.1f) * .12f);
        }

        // ---------- Owl ----------

        /// <summary>
        /// A soft, distant tawny-owl call: one long hoot, a pause, then a short
        /// pair and a long wavering hoot, with a faint echo from the trees.
        /// </summary>
        public static AudioClip CreateOwlCall()
        {
            const int rate = 22050;
            const float length = 3.4f;
            int count = Mathf.CeilToInt(rate * length);
            var dry = new float[count];
            var random = new System.Random(4127);
            void Hoot(float start, float duration, float pitch, float vibrato)
            {
                int first = Mathf.RoundToInt(start * rate), samples = Mathf.RoundToInt(duration * rate);
                double phase = 0;
                for (int i = 0; i < samples && first + i < count; i++)
                {
                    float t = i / (float)rate, f = t / duration;
                    float envelope = Mathf.Clamp01(t / .05f) * Mathf.Clamp01((duration - t) / .14f);
                    float glide = pitch * (1f + .06f * Mathf.Sin(Mathf.PI * f) - .05f * f) *
                        (1f + vibrato * Mathf.Sin(t * Mathf.PI * 2f * 7f));
                    phase += 2.0 * Math.PI * glide / rate;
                    float breath = ((float)random.NextDouble() * 2f - 1f) * .04f;
                    dry[first + i] += envelope * ((float)Math.Sin(phase) * .8f + (float)Math.Sin(phase * 2.0) * .14f + breath);
                }
            }
            Hoot(.05f, .55f, 372f, 0f);
            Hoot(1.35f, .16f, 380f, 0f);
            Hoot(1.6f, .16f, 384f, 0f);
            Hoot(1.85f, 1.05f, 376f, .025f);
            var data = new float[count];
            int echo = Mathf.RoundToInt(.19f * rate);
            float peak = 0f;
            for (int i = 0; i < count; i++)
            {
                data[i] = dry[i] + (i >= echo ? dry[i - echo] * .22f : 0f);
                peak = Mathf.Max(peak, Mathf.Abs(data[i]));
            }
            if (peak > 0f)
                for (int i = 0; i < count; i++) data[i] *= .9f / peak;
            var clip = AudioClip.Create("Owl Call", count, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---------- First-sighting note ----------

        private void ShowToast(string message)
        {
            if (toast == null) BuildToast();
            toastLabel.text = message;
            toast.gameObject.SetActive(true);
            toastTime = Time.unscaledTime;
        }

        private void UpdateToast()
        {
            if (toastTime < 0f) return;
            const float duration = 4.5f;
            float f = (Time.unscaledTime - toastTime) / duration;
            toastGroup.alpha = f < .1f ? f / .1f : f > .75f ? Mathf.Max(0f, (1f - f) / .25f) : 1f;
            // Never over a menu: the diary itself will tell the rest.
            bool menuOpen = CalmPanel.IsOpen || DiaryPanel.IsOpen || Time.timeScale == 0f;
            if (f < 1f && !menuOpen) return;
            toastTime = -1f;
            toast.gameObject.SetActive(false);
        }

        private void BuildToast()
        {
            var canvasObject = new GameObject("Diary Note", typeof(Canvas));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var go = new GameObject("Note", typeof(RectTransform), typeof(CanvasRenderer), typeof(RoundedPanel),
                typeof(CanvasGroup));
            toast = go.GetComponent<RectTransform>();
            toast.SetParent(canvasObject.transform, false);
            toast.anchorMin = new Vector2(.17f, .775f);
            toast.anchorMax = new Vector2(.83f, .815f);
            toast.offsetMin = toast.offsetMax = Vector2.zero;
            var face = go.GetComponent<RoundedPanel>();
            face.color = new Color(.10f, .22f, .15f, .86f);
            face.CornerRadius = 40f;
            face.raycastTarget = false;
            toastGroup = go.GetComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.interactable = false;
            var label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var rect = label.GetComponent<RectTransform>();
            rect.SetParent(toast, false);
            rect.anchorMin = new Vector2(.05f, .1f);
            rect.anchorMax = new Vector2(.95f, .9f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            toastLabel = label.GetComponent<Text>();
            toastLabel.font = UiPolish.Font != null ? UiPolish.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            toastLabel.fontSize = 40;
            toastLabel.resizeTextForBestFit = true;
            toastLabel.resizeTextMinSize = 12;
            toastLabel.resizeTextMaxSize = 40;
            toastLabel.alignment = TextAnchor.MiddleCenter;
            toastLabel.color = new Color(.98f, .95f, .84f);
            toastLabel.raycastTarget = false;
            go.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (UnityEngine.Object asset in new UnityEngine.Object[]
                         { rainbowMaterial, starMaterial, wildlifeMaterial, rainbowMesh, starMesh, hedgehogMesh, owlClip })
                if (asset != null) Destroy(asset);
        }
    }
}
