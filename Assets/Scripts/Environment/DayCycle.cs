using System;
using UnityEngine;

namespace FruitTree
{
    /// <summary>How one hour of the day looks and sounds.</summary>
    public readonly struct DayLook
    {
        public readonly Color Tint;
        public readonly float SunScale, FogScale, Fireflies, Crickets, BirdRate, Butterflies;

        public DayLook(Color tint, float sunScale, float fogScale, float fireflies, float crickets,
            float birdRate, float butterflies)
        {
            Tint = tint;
            SunScale = sunScale;
            FogScale = fogScale;
            Fireflies = fireflies;
            Crickets = crickets;
            BirdRate = birdRate;
            Butterflies = butterflies;
        }

        public static readonly DayLook Noon = new DayLook(Color.white, 1f, 1f, 0f, 0f, 1f, 1f);

        public static DayLook Lerp(DayLook from, DayLook to, float t)
        {
            return new DayLook(Color.Lerp(from.Tint, to.Tint, t),
                Mathf.Lerp(from.SunScale, to.SunScale, t), Mathf.Lerp(from.FogScale, to.FogScale, t),
                Mathf.Lerp(from.Fireflies, to.Fireflies, t), Mathf.Lerp(from.Crickets, to.Crickets, t),
                Mathf.Lerp(from.BirdRate, to.BirdRate, t), Mathf.Lerp(from.Butterflies, to.Butterflies, t));
        }
    }

    /// <summary>
    /// The orchard follows the phone's clock: a misty dawn with a bird chorus,
    /// plain day, a golden evening, and a soft blue night with fireflies and
    /// crickets. Nothing in play changes; only light and small life do.
    /// Fireflies cost one draw call, only at night.
    /// </summary>
    public sealed class DayCycle : MonoBehaviour
    {
        /// <summary>Previews and store art set a fixed hour instead of the clock.</summary>
        public static float? OverrideHour;

        /// <summary>The look on screen now, blended toward the hour.</summary>
        public static DayLook Current { get; private set; } = DayLook.Noon;

        /// <summary>
        /// How much of each hour sky shows now (PhotoSky.HourSkies values summing
        /// to 1), gliding with the look; the film grade follows it. Plain day
        /// until the cycle runs.
        /// </summary>
        public static readonly float[] CurrentSkies = DaySkies();

        private static float[] DaySkies()
        {
            var skies = new float[PhotoSky.HourSkies];
            skies[(int)SkyKey.Day] = 1f;
            return skies;
        }

        public const int FireflyCount = 40;
        public const float FireflySize = .13f, FireflyDrift = .3f;
        private const float CricketVolume = .07f, BlendSeconds = 2.5f, SwarmFollowSeconds = 2.5f;

        private static readonly Color Night = new Color(.34f, .42f, .72f);
        private static readonly float[] Hours = { 0f, 4.5f, 5.5f, 6.5f, 8.5f, 10f, 17.5f, 19f, 20.5f, 21.5f };
        private static readonly DayLook[] Looks =
        {
            new DayLook(Night, .16f, .85f, 1f, 1f, 0f, 0f),                                  // night
            new DayLook(Night, .16f, .85f, 1f, 1f, 0f, 0f),                                  // 4:30
            new DayLook(new Color(.62f, .60f, .82f), .32f, .56f, .35f, .5f, .6f, 0f),       // first light, mist
            new DayLook(new Color(1.16f, .84f, .65f), .70f, .52f, 0f, .1f, 2.2f, .2f),      // sunrise chorus, mist
            new DayLook(new Color(1.04f, .97f, .89f), .95f, .80f, 0f, 0f, 1.5f, .8f),       // morning
            new DayLook(Color.white, 1f, 1f, 0f, 0f, 1f, 1f),                                // day
            new DayLook(Color.white, 1f, 1f, 0f, 0f, 1f, 1f),                                // 17:30
            new DayLook(new Color(1.18f, .83f, .57f), .90f, .95f, 0f, 0f, 1.2f, .7f),       // golden hour
            new DayLook(new Color(.72f, .58f, .76f), .45f, .85f, .55f, .6f, .3f, 0f),       // dusk
            new DayLook(Night, .16f, .85f, 1f, 1f, 0f, 0f),                                  // 21:30
        };

        // Where the sun (or the moon) stands at each key hour, as the light's
        // pitch and yaw. The game camera starts looking along yaw 20: at
        // sunrise the sun is low behind the tree, so the crown glows against
        // a bright sky; by day it is high behind the player and lights the
        // fruit; in the evening it is low on the right, with long shadows;
        // at night the moon stands high on the right, raking across the side
        // of the crown the player sees (from behind the tree it left that
        // side black).
        // The heights follow the photographed skies (PhotoSky), so the sun
        // and the moon drawn in the sky stand where the light comes from: the
        // moon at 60 degrees, the morning sun at 38 and the day's at 48.
        private static readonly Vector2[] SunAngles =
        {
            new Vector2(60f, -50f),   // night: the moon
            new Vector2(60f, -50f),   // 4:30
            new Vector2(6f, 172f),    // first light
            new Vector2(14f, 168f),   // sunrise, behind the tree
            new Vector2(38f, -150f),  // morning
            new Vector2(48f, -32f),   // day
            new Vector2(46f, -40f),   // 17:30
            new Vector2(10f, -80f),   // golden hour, from the right
            new Vector2(4f, -70f),    // dusk, the last light across the crown
            new Vector2(60f, -50f),   // 21:30
        };

        // The photographed sky of each key hour.
        private static readonly SkyKey[] Skies =
        {
            SkyKey.Night, SkyKey.Night, SkyKey.FirstLight, SkyKey.Sunrise, SkyKey.Morning,
            SkyKey.Day, SkyKey.Day, SkyKey.Golden, SkyKey.Dusk, SkyKey.Night,
        };

        /// <summary>How much of each hour sky (PhotoSky.HourSkies of them) shows at an hour; they sum to 1.</summary>
        public static void SkyWeightsAt(float hour, float[] weights)
        {
            Array.Clear(weights, 0, weights.Length);
            hour = Mathf.Repeat(hour, 24f);
            int count = Hours.Length;
            for (int i = 0; i < count; i++)
            {
                float start = Hours[i];
                float end = i + 1 < count ? Hours[i + 1] : 24f + Hours[0];
                if (hour < start || hour >= end) continue;
                float t = Mathf.SmoothStep(0f, 1f, (hour - start) / (end - start));
                weights[(int)Skies[i]] += 1f - t;
                weights[(int)Skies[(i + 1) % count]] += t;
                return;
            }
            weights[(int)Skies[0]] = 1f;
        }

        /// <summary>The sun's pitch and yaw at any hour, eased between the key hours.</summary>
        public static Vector2 SunAt(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            int count = Hours.Length;
            for (int i = 0; i < count; i++)
            {
                float start = Hours[i];
                float end = i + 1 < count ? Hours[i + 1] : 24f + Hours[0];
                if (hour < start || hour >= end) continue;
                float t = Mathf.SmoothStep(0f, 1f, (hour - start) / (end - start));
                Vector2 from = SunAngles[i], to = SunAngles[(i + 1) % count];
                return new Vector2(Mathf.Lerp(from.x, to.x, t), Mathf.LerpAngle(from.y, to.y, t));
            }
            return SunAngles[0];
        }

        /// <summary>The look of any hour (0-24, wraps), eased between the key hours.</summary>
        public static DayLook LookAt(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
            int count = Hours.Length;
            for (int i = 0; i < count; i++)
            {
                float start = Hours[i];
                float end = i + 1 < count ? Hours[i + 1] : 24f + Hours[0];
                if (hour < start || hour >= end) continue;
                float t = Mathf.SmoothStep(0f, 1f, (hour - start) / (end - start));
                return DayLook.Lerp(Looks[i], Looks[(i + 1) % count], t);
            }
            return Looks[0];
        }

        public static float HourOf(DateTime time) => time.Hour + time.Minute / 60f + time.Second / 3600f;

        public static float NowHour => OverrideHour ?? HourFor(Chosen) ?? HourOf(DateTime.Now);

        /// <summary>Calm panel: follow the clock, or keep one time of day.</summary>
        public enum TimeChoice { Clock, Morning, Day, Evening, Night }
        public const string TimeChoicePref = "FruitTree.CalmTime";
        private static TimeChoice? chosen;

        public static TimeChoice Chosen
        {
            get
            {
                if (chosen == null)
                {
                    int saved = PlayerPrefs.GetInt(TimeChoicePref, 0);
                    chosen = saved >= 0 && saved <= (int)TimeChoice.Night ? (TimeChoice)saved : TimeChoice.Clock;
                }
                return chosen.Value;
            }
        }

        /// <summary>The hour a kept time of day shows; null follows the clock.</summary>
        public static float? HourFor(TimeChoice choice)
        {
            switch (choice)
            {
                case TimeChoice.Morning: return 6.5f;  // misty sunrise, bird chorus
                case TimeChoice.Day: return 12f;
                case TimeChoice.Evening: return 19f;   // golden hour
                case TimeChoice.Night: return 0f;      // fireflies and crickets
                default: return null;
            }
        }

        /// <summary>Remembered between sessions; the light glides there in a few seconds.</summary>
        public static void Choose(TimeChoice choice)
        {
            chosen = choice;
            PlayerPrefs.SetInt(TimeChoicePref, (int)choice);
            PlayerPrefs.Save();
        }

        private EnvironmentController environment;
        private OrchardAudio orchardAudio;
        private WeatherController weather;
        private AudioSource crickets;
        private AudioClip cricketClip;
        private Material fireflyMaterial;
        private Renderer fireflyRenderer;
        private Transform swarm;
        private Mesh fireflyMesh;
        private DayLook shown;
        private Color appliedTint = Color.clear;
        private float appliedSun = -1f, appliedFog = -1f, swarmYaw = float.NaN;
        private Vector2 shownSunAngles, appliedSunAngles = new Vector2(-999f, -999f);
        private readonly float[] shownSky = new float[PhotoSky.HourSkies], targetSky = new float[PhotoSky.HourSkies],
            appliedSky = new float[PhotoSky.HourSkies];
        private float? appliedOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void StartInGameScene()
        {
            var owner = FindFirstObjectByType<EnvironmentController>();
            if (owner == null || owner.skyRenderer == null) return;
            new GameObject("Day Cycle").AddComponent<DayCycle>().environment = owner;
        }

        private void Start()
        {
            orchardAudio = FindFirstObjectByType<OrchardAudio>();
            weather = FindFirstObjectByType<WeatherController>();
            var orchard = FindFirstObjectByType<OrchardGameController>();
            transform.position = orchard != null && orchard.tree != null ? orchard.tree.transform.position : Vector3.zero;

            var source = Resources.Load<Material>("GlowMaterial");
            if (source != null)
            {
                fireflyMaterial = new Material(source) { name = "Runtime Fireflies" };
                fireflyMaterial.SetVector("_Size", new Vector4(FireflySize, FireflySize, 0f, 0f));
                fireflyMaterial.SetFloat("_Drift", FireflyDrift);
                fireflyMesh = BuildGlowMesh(FireflyHomes(FireflyCount, 6271), 6271);
                var go = new GameObject("Fireflies", typeof(MeshFilter), typeof(MeshRenderer));
                swarm = go.transform;
                swarm.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = fireflyMesh;
                fireflyRenderer = go.GetComponent<MeshRenderer>();
                fireflyRenderer.sharedMaterial = fireflyMaterial;
                fireflyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fireflyRenderer.receiveShadows = false;
                fireflyRenderer.enabled = false;
            }

            crickets = gameObject.AddComponent<AudioSource>();
            crickets.playOnAwake = false;
            crickets.loop = true;
            crickets.spatialBlend = 0f;

            // Open on the hour itself, not a slide from noon.
            appliedOverride = OverrideHour;
            shown = LookAt(NowHour);
            shownSunAngles = SunAt(NowHour);
            SkyWeightsAt(NowHour, shownSky);
            Apply(true);
        }

        private void Update()
        {
            DayLook target = LookAt(NowHour);
            // A fixed hour set by a preview shows at once; the clock glides.
            bool jump = OverrideHour != appliedOverride;
            appliedOverride = OverrideHour;
            shown = jump ? target :
                DayLook.Lerp(shown, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / BlendSeconds * 3f));
            Vector2 sunTarget = SunAt(NowHour);
            float glide = 1f - Mathf.Exp(-Time.unscaledDeltaTime / BlendSeconds * 3f);
            shownSunAngles = jump ? sunTarget : new Vector2(Mathf.Lerp(shownSunAngles.x, sunTarget.x, glide),
                Mathf.LerpAngle(shownSunAngles.y, sunTarget.y, glide));
            // The photographed skies dissolve into one another at the same pace.
            SkyWeightsAt(NowHour, targetSky);
            for (int i = 0; i < shownSky.Length; i++)
                shownSky[i] = jump ? targetSky[i] : Mathf.Lerp(shownSky[i], targetSky[i], glide);
            Apply(jump);
        }

        private void LateUpdate()
        {
            // The portrait camera sees a narrow slice past a wide crown, so the
            // swarm lives on the camera's side of the tree. It turns after the
            // camera slowly: an orbit drifts past still fireflies, which then
            // gather in front of the player again.
            Camera view = Camera.main;
            if (swarm == null || view == null || !fireflyRenderer.enabled) { swarmYaw = float.NaN; return; }
            Vector3 toCamera = view.transform.position - transform.position;
            if (toCamera.x * toCamera.x + toCamera.z * toCamera.z < .01f) return;
            float target = Mathf.Atan2(toCamera.x, toCamera.z) * Mathf.Rad2Deg;
            swarmYaw = float.IsNaN(swarmYaw) ? target :
                Mathf.LerpAngle(swarmYaw, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime / SwarmFollowSeconds * 3f));
            swarm.rotation = Quaternion.Euler(0f, swarmYaw, 0f);
        }

        private void Apply(bool force)
        {
            Current = shown;
            Array.Copy(shownSky, CurrentSkies, shownSky.Length);
            if (environment != null && (force || Changed() || SunMoved() || SkyMoved()))
            {
                appliedSunAngles = shownSunAngles;
                environment.SetSunAngles(shownSunAngles);
                Array.Copy(shownSky, appliedSky, shownSky.Length);
                environment.SetSkyWeights(shownSky);
                appliedTint = shown.Tint;
                appliedSun = shown.SunScale;
                appliedFog = shown.FogScale;
                environment.SetTimeOfDayLook(shown.Tint, shown.SunScale, shown.FogScale);
            }

            // Fireflies and crickets shelter from the rain.
            float rain = weather != null ? weather.RainAmount : 0f;
            float fireflies = shown.Fireflies * (1f - rain);
            if (fireflyRenderer != null)
            {
                fireflyRenderer.enabled = fireflies > .02f;
                fireflyMaterial.SetFloat("_Intensity", fireflies);
            }
            UpdateCrickets(shown.Crickets * (1f - rain * .7f));
        }

        private bool SkyMoved()
        {
            for (int i = 0; i < shownSky.Length; i++)
                if (Mathf.Abs(shownSky[i] - appliedSky[i]) > .002f) return true;
            return false;
        }

        private bool SunMoved() =>
            Mathf.Abs(appliedSunAngles.x - shownSunAngles.x) > .05f ||
            Mathf.Abs(Mathf.DeltaAngle(appliedSunAngles.y, shownSunAngles.y)) > .05f;

        private bool Changed()
        {
            const float step = .002f;
            return Mathf.Abs(appliedSun - shown.SunScale) > step || Mathf.Abs(appliedFog - shown.FogScale) > step ||
                Mathf.Abs(appliedTint.r - shown.Tint.r) > step || Mathf.Abs(appliedTint.g - shown.Tint.g) > step ||
                Mathf.Abs(appliedTint.b - shown.Tint.b) > step;
        }

        private void UpdateCrickets(float weight)
        {
            if (crickets == null) return;
            crickets.mute = orchardAudio != null && orchardAudio.IsMuted;
            crickets.volume = CricketVolume * weight * AudioLevels.Gain(AudioChannel.Nature);
            if (weight > .01f && !crickets.isPlaying)
            {
                if (cricketClip == null) cricketClip = CreateCrickets();
                crickets.clip = cricketClip;
                crickets.Play();
            }
            else if (weight <= .01f && crickets.isPlaying) crickets.Stop();
        }

        private void OnDestroy()
        {
            Current = DayLook.Noon;
            Release(fireflyMaterial);
            Release(fireflyMesh);
            Release(cricketClip);
        }

        private static void Release(UnityEngine.Object asset)
        {
            if (asset != null) Destroy(asset);
        }

        /// <summary>
        /// Where each firefly lives, around the tree, with +z toward the camera
        /// (the swarm turns to keep it so). Half float in front of the leaves,
        /// three in ten hover over the grass by the trunk, where the camera
        /// sees under the crown, and two in ten glimmer among the branches.
        /// </summary>
        public static Vector3[] FireflyHomes(int count, int seed)
        {
            var random = new System.Random(seed);
            float Range(float low, float high) => low + (float)random.NextDouble() * (high - low);
            var homes = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                int group = i % 10;
                if (group < 5)
                {
                    float z = Range(2.4f, 4f);
                    // Narrow portrait view: the nearer the camera, the narrower the band.
                    float half = .17f * (5.8f - z);
                    homes[i] = new Vector3(Range(-half, half), Range(1.9f, 3.4f), z);
                }
                else if (group < 8)
                    homes[i] = new Vector3(Range(-.9f, .9f), Range(.2f, 1f), Range(-1.5f, 1f));
                else
                {
                    float angle = Range(0f, Mathf.PI * 2f), radius = Range(.8f, 3f);
                    homes[i] = new Vector3(Mathf.Cos(angle) * radius, Range(2f, 4.5f), Mathf.Sin(angle) * radius);
                }
            }
            return homes;
        }

        /// <summary>
        /// One camera-facing quad per light. The vertex shader turns and
        /// moves them; colour carries each light's phase (r), the share of
        /// the swarm it belongs to (g) and its pace (b).
        /// </summary>
        public static Mesh BuildGlowMesh(Vector3[] homes, int seed)
        {
            var random = new System.Random(seed);
            int count = homes.Length;
            var vertices = new Vector3[count * 4];
            var uvs = new Vector2[count * 4];
            var colors = new Color[count * 4];
            var triangles = new int[count * 6];
            Vector2[] corners = { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            float reach = 1f;
            for (int i = 0; i < count; i++)
            {
                reach = Mathf.Max(reach, homes[i].magnitude);
                var tag = new Color((float)random.NextDouble(), (i + .5f) / count, (float)random.NextDouble(), 1f);
                for (int k = 0; k < 4; k++)
                {
                    vertices[i * 4 + k] = homes[i];
                    uvs[i * 4 + k] = corners[k];
                    colors[i * 4 + k] = tag;
                }
                int v = i * 4, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
            }
            var mesh = new Mesh { name = "Glow Lights", vertices = vertices, uv = uvs, colors = colors, triangles = triangles };
            // The shader moves every light; keep the mesh from being culled.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (reach * 2f + 4f));
            return mesh;
        }

        /// <summary>
        /// Eight seconds of three crickets at different distances, each with
        /// its own pitch and pace; every pace divides the clip so it loops
        /// without a seam.
        /// </summary>
        public static AudioClip CreateCrickets()
        {
            const int rate = 22050;
            const float seconds = 8f, pulseGap = .042f, pulseLength = .024f;
            int length = (int)(rate * seconds);
            var data = new float[length];
            var random = new System.Random(2718);
            float[] pitch = { 4350f, 4820f, 3960f };
            float[] period = { .5f, .8f, 1f };
            float[] level = { .5f, .3f, .2f };
            int[] pulses = { 3, 4, 3 };
            float[] offset = { .07f, .31f, .58f };
            for (int c = 0; c < pitch.Length; c++)
            {
                for (float chirp = offset[c]; chirp + pulses[c] * pulseGap < seconds; chirp += period[c])
                {
                    float loudness = level[c] * (.7f + (float)random.NextDouble() * .3f);
                    for (int p = 0; p < pulses[c]; p++)
                    {
                        int first = (int)((chirp + p * pulseGap) * rate);
                        int count = (int)(pulseLength * rate);
                        for (int s = 0; s < count && first + s < length; s++)
                        {
                            float envelope = Mathf.Sin(Mathf.PI * s / count);
                            envelope *= envelope;
                            float time = (first + s) / (float)rate;
                            data[first + s] += Mathf.Sin(2f * Mathf.PI * pitch[c] * time) * envelope * loudness;
                        }
                    }
                }
            }
            var clip = AudioClip.Create("Night Crickets", length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
