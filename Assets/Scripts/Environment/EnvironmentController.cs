using System;
using System.Collections;
using UnityEngine;

namespace FruitTree
{
    /// <summary>
    /// Switches eight low-cost environments in one scene, with no extra cameras,
    /// colliders, particle systems or per-frame allocation.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public sealed class EnvironmentController : MonoBehaviour
    {
        private const string PreferenceKey = "FruitTree.EnvironmentTheme";
        public GroundGenerator ground;
        public Renderer skyRenderer;
        public Light sun;
        [Tooltip("Optional 2:1 equirectangular textures in theme order. Empty entries use the procedural sky.")]
        public Texture2D[] panoramas = new Texture2D[EnvironmentThemes.Count];
        [Tooltip("Enable only with verified distant-horizon 360-degree panoramas. Off by default: ordinary photos produce giant nearby objects and clash with the 3D landscape.")]
        public bool usePhotoPanoramas = false;

        private Material sceneryMaterial;
        private Material skyMaterial;
        private Mesh sceneryMesh;
        private readonly Mesh[] themeMeshes = new Mesh[EnvironmentThemes.Count];
        private readonly Texture2D[] cachedPanoramas = new Texture2D[EnvironmentThemes.Count];
        private readonly bool[] panoramaLookedUp = new bool[EnvironmentThemes.Count];
        public event Action<EnvironmentTheme> ThemeChanged;
        private MeshFilter sceneryFilter;
        private int treeIndex;
        private int overrideIndex = -1;
        private Coroutine paletteTransition;
        private Palette displayedPalette;
        private bool paletteInitialized;

        // This immutable value bundle changes only when a theme is selected.
        private struct Palette
        {
            public Color ground, grass, horizon, zenith, sun, ambient;
            public float sunIntensity, hazeStrength;

            public static Palette FromTheme(EnvironmentTheme theme)
            {
                Color horizon = EnvironmentThemes.Horizon(theme);
                return new Palette
                {
                    ground = EnvironmentThemes.GroundTint(theme),
                    grass = EnvironmentThemes.GrassTint(theme),
                    horizon = horizon,
                    zenith = EnvironmentThemes.Zenith(theme),
                    sun = EnvironmentThemes.Sun(theme),
                    ambient = Color.Lerp(horizon, Color.white, .14f),
                    hazeStrength = theme == EnvironmentTheme.Mountains ? .20f :
                        theme == EnvironmentTheme.EveningGarden ? .55f : .35f,
                    sunIntensity = theme == EnvironmentTheme.EveningGarden ? .66f :
                        theme == EnvironmentTheme.CityPark ? .96f : 1.08f
                };
            }

            public static Palette Lerp(Palette from, Palette to, float t)
            {
                return new Palette
                {
                    ground = Color.Lerp(from.ground, to.ground, t),
                    grass = Color.Lerp(from.grass, to.grass, t),
                    horizon = Color.Lerp(from.horizon, to.horizon, t),
                    zenith = Color.Lerp(from.zenith, to.zenith, t),
                    sun = Color.Lerp(from.sun, to.sun, t),
                    ambient = Color.Lerp(from.ambient, to.ambient, t),
                    sunIntensity = Mathf.Lerp(from.sunIntensity, to.sunIntensity, t),
                    hazeStrength = Mathf.Lerp(from.hazeStrength, to.hazeStrength, t)
                };
            }
        }

        public EnvironmentTheme CurrentTheme { get; private set; }
        public bool IsAutomatic => overrideIndex < 0;
        public int CurrentSceneryVertices => sceneryMesh != null ? sceneryMesh.vertexCount : 0;
        public int CurrentSceneryTriangles => sceneryMesh != null ? sceneryMesh.triangles.Length / 3 : 0;

        private void Awake()
        {
            if (ground == null) ground = GetComponent<GroundGenerator>();
            if (skyRenderer != null && skyRenderer.sharedMaterial != null)
            {
                skyMaterial = new Material(skyRenderer.sharedMaterial) { name = "Runtime Theme Sky" };
                skyRenderer.sharedMaterial = skyMaterial;
                if (skyMaterial.HasProperty("_PanoramaHorizonHeight"))
                    defaultPanoramaHorizon = skyMaterial.GetFloat("_PanoramaHorizonHeight");
                if (skyMaterial.HasProperty("_PanoramaGroundFade"))
                    defaultPanoramaGroundFade = skyMaterial.GetFloat("_PanoramaGroundFade");
            }
            Shader shader = Shader.Find("FruitTree/VertexLit") ?? Shader.Find("Standard");
            sceneryMaterial = new Material(shader) { name = "Merged Background Landmarks" };
            if (sceneryMaterial.HasProperty("_Wind")) sceneryMaterial.SetFloat("_Wind", 0f);
            if (sceneryMaterial.HasProperty("_AmbientLight"))
                sceneryMaterial.SetFloat("_AmbientLight", .76f);
            if (sceneryMaterial.HasProperty("_Cull")) sceneryMaterial.SetFloat("_Cull", 0f);

            var scenery = new GameObject("Merged Theme Scenery", typeof(MeshFilter),
                typeof(MeshRenderer));
            scenery.transform.SetParent(transform, false);
            sceneryFilter = scenery.GetComponent<MeshFilter>();
            var renderer = scenery.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = sceneryMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            int stored = PlayerPrefs.GetInt(PreferenceKey, -1);
            overrideIndex = EnvironmentThemes.IsValid(stored) ? stored : -1;
            // GroundGenerator.Awake may not have run yet: wait until all Awake
            // calls finish before applying material tints or building decoration.
        }

        private void Start()
        {
            if (sceneryMesh == null) Apply();
        }

        // Current weather, layered over whichever theme palette is displayed.
        private Color weatherTint = Color.white;
        private float weatherSun = 1f, weatherFog = 1f, weatherFlash, weatherVeil;
        private static readonly Color LightningColor = new Color(1.25f, 1.28f, 1.4f);
        /// <summary>The pale air a veiled distance fades into (before the light of the hour).</summary>
        public static readonly Color VeilAir = new Color(.86f, .89f, .9f);
        public static readonly int WeatherDimId = Shader.PropertyToID("_WeatherDim");

        /// <summary>Applies weather light over the theme without rebuilding anything.</summary>
        public void SetWeatherLook(Color tint, float sunScale, float fogScale, float flash, float veil = 0f)
        {
            weatherTint = tint;
            weatherSun = sunScale;
            weatherFog = fogScale;
            weatherFlash = Mathf.Clamp01(flash);
            weatherVeil = Mathf.Clamp01(veil);
            if (paletteInitialized) ApplyWeatherLighting(displayedPalette);
        }

        /// <summary>The fog colour with a veil of pale air laid over it (mist is light, not murky).</summary>
        public static Color VeiledFog(Color fog, Color light, float veil)
        {
            Color veiled = Color.Lerp(fog, VeilAir * light, .5f * Mathf.Clamp01(veil));
            veiled.a = 1f;
            return veiled;
        }

        /// <summary>The weather and hour light now on the sky and the trees (white at a clear noon).</summary>
        public Color CurrentLight { get; private set; } = Color.white;

        // Time of day from the phone clock, layered with the weather.
        private Color dayTint = Color.white;
        private float daySun = 1f, dayFog = 1f;

        /// <summary>Applies the light of the hour (night, dawn, golden evening) without rebuilding anything.</summary>
        public void SetTimeOfDayLook(Color tint, float sunScale, float fogScale)
        {
            dayTint = tint;
            daySun = sunScale;
            dayFog = fogScale;
            if (paletteInitialized) ApplyWeatherLighting(displayedPalette);
        }

        /// <summary>
        /// Weather light times the light of the hour, kept bright enough that
        /// fruit can still be found in a storm at night.
        /// </summary>
        public static Color CombineLight(Color weather, Color day)
        {
            const float floor = .24f;
            Color light = new Color(weather.r * day.r, weather.g * day.g, weather.b * day.b, 1f);
            float luminance = light.r * .3f + light.g * .59f + light.b * .11f;
            if (luminance < floor && luminance > .0001f)
            {
                float lift = floor / luminance;
                light = new Color(light.r * lift, light.g * lift, light.b * lift, 1f);
            }
            return light;
        }

        private void ApplyWeatherLighting(Palette palette)
        {
            Color light = Color.Lerp(CombineLight(weatherTint, dayTint), LightningColor, weatherFlash);
            light.a = 1f;
            CurrentLight = light;
            if (skyMaterial != null && skyMaterial.HasProperty("_WeatherTint"))
                skyMaterial.SetColor("_WeatherTint", light);
            // Trees and ground use an unlit-style shader that ignores the sun, so
            // they get the weather as a global. Zero (the unset default) changes nothing.
            Color surface = Color.Lerp(Color.white, light, .85f);
            Shader.SetGlobalVector(WeatherDimId,
                new Vector4(1f - surface.r, 1f - surface.g, 1f - surface.b, 0f));
            if (sun != null)
            {
                sun.color = palette.sun;
                sun.intensity = palette.sunIntensity * (weatherSun * daySun + weatherFlash * 1.2f);
            }
            // Photo themes: distance dissolves into a colour taken from the photo.
            Color fog = (photoSceneActive ? photoScene.Fog : palette.horizon) * light;
            RenderSettings.fogColor = VeiledFog(fog, light, weatherVeil);
            // Mist and rain hide the far distance of the sky as well.
            if (skyMaterial != null && skyMaterial.HasProperty("_WeatherVeil"))
                skyMaterial.SetFloat("_WeatherVeil", weatherVeil);
            ApplyFogRange();
            Color ambient = palette.ambient * light;
            ambient.a = palette.ambient.a;
            RenderSettings.ambientLight = ambient;
        }

        public void UseForTree(int index)
        {
            treeIndex = Mathf.Max(0, index);
            Apply();
        }

        public void CycleScenery()
        {
            // Automatic -> eight themes -> Automatic; old saved values retain meaning.
            overrideIndex = overrideIndex == EnvironmentThemes.Count - 1 ?
                -1 : overrideIndex + 1;
            PlayerPrefs.SetInt(PreferenceKey, overrideIndex);
            PlayerPrefs.Save();
            Apply();
        }

        public void ApplyThemeDirect(EnvironmentTheme theme)
        {
            // For diagnostics and scene tests; does not write player preferences.
            BuildTheme(theme);
        }

        private void Apply()
        {
            EnvironmentTheme chosen = overrideIndex < 0 ?
                EnvironmentThemes.DefaultForTree(treeIndex) : (EnvironmentTheme)overrideIndex;
            BuildTheme(chosen);
        }

        private void BuildTheme(EnvironmentTheme theme)
        {
            if (!EnvironmentThemes.IsValid((int)theme))
                throw new ArgumentOutOfRangeException(nameof(theme));
            if (sceneryMesh != null && CurrentTheme == theme) return;
            CurrentTheme = theme;
            ApplyPanorama(theme);
            if (paletteTransition != null)
            {
                StopCoroutine(paletteTransition);
                paletteTransition = null;
            }
            Palette destination = Palette.FromTheme(theme);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            // Ground mesh ends at 35m along its nearest edges. Full fog must
            // take effect before that edge or the panorama shows a sharp,
            // horizontal green cut-off on portrait devices.
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 33f;
            // Initial scene preparation must be immediate (including Editor tests).
            // Subsequent theme selections gently blend color over one second.
            if (!paletteInitialized || !Application.isPlaying || !isActiveAndEnabled ||
                PlayerPrefs.GetInt("FruitTree.ReducedMotion", 0) == 1)
                ApplyPalette(destination);
            else
                paletteTransition = StartCoroutine(BlendPalette(displayedPalette, destination));

            int index = (int)theme;
            // Generate only on first visit; later switching reuses the same small
            // GPU/CPU buffers. Only one theme is displayed by the single renderer.
            if (themeMeshes[index] == null)
                themeMeshes[index] = CreateSceneryMesh(theme);
            sceneryMesh = themeMeshes[index];
            if (sceneryFilter != null) sceneryFilter.sharedMesh = sceneryMesh;
            ThemeChanged?.Invoke(theme);
        }

        /// <summary>
        /// A gentle change of light, sky, fog and grass without new meshes.
        /// Always uses unscaled time: Settings can be open while the game is paused.
        /// </summary>
        private IEnumerator BlendPalette(Palette beginning, Palette ending)
        {
            const float duration = 1f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed = Mathf.Min(duration, elapsed + Time.unscaledDeltaTime);
                if (PlayerPrefs.GetInt("FruitTree.ReducedMotion", 0) == 1)
                    break;
                ApplyPalette(Palette.Lerp(beginning, ending,
                    TransitionWeight(elapsed / duration)));
                yield return null;
            }
            ApplyPalette(ending);
            paletteTransition = null;
        }

        public static float TransitionWeight(float progress)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
        }

        public static bool IsValidPanorama(Texture2D texture)
        {
            return texture != null && texture.height > 0 &&
                texture.width == texture.height * 2;
        }

        // A 2:1 image is not necessarily a seamless 360-degree panorama.
        // Reject visibly discontinuous seams when CPU pixels are available.
        // Non-readable compressed Android textures cannot be inspected here.
        public static bool HasAcceptablePanoramaSeam(Texture2D texture)
        {
            if (!IsValidPanorama(texture)) return false;
            if (!texture.isReadable) return true;
            float difference = 0f;
            const int samples = 16;
            for (int i = 0; i < samples; i++)
            {
                int y = Mathf.Min(texture.height - 1,
                    Mathf.FloorToInt((i + .5f) * texture.height / samples));
                // Sample the actual edge texels: bilinear sampling at U=1
                // can wrap back to U=0 when the texture uses Repeat.
                Color left = texture.GetPixel(0, y);
                Color right = texture.GetPixel(texture.width - 1, y);
                difference += (Mathf.Abs(left.r - right.r) +
                    Mathf.Abs(left.g - right.g) +
                    Mathf.Abs(left.b - right.b)) / 3f;
            }
            return difference / samples < .12f;
        }

        private void ApplyPanorama(EnvironmentTheme theme)
        {
            if (skyMaterial == null || !skyMaterial.HasProperty("_PanoramaBlend"))
                return;
            // A deliberately imported Meadow.png acts as an opt-in preview,
            // even for scenes serialized before usePhotoPanoramas existed.
            // Other themes remain off unless enabled explicitly.
            // (OrchardTest.png from 1e666d6 was a corrupted 93-byte upload.)
            Texture2D meadowPreview = theme == EnvironmentTheme.Meadow
                ? Resources.Load<Texture2D>("Panoramas/Meadow") : null;
            if (!usePhotoPanoramas && meadowPreview == null)
            {
                skyMaterial.SetTexture("_Panorama", Texture2D.whiteTexture);
                skyMaterial.SetFloat("_PanoramaBlend", 0f);
                ApplyPhotoScene(false, theme);
                return;
            }
            int index = (int)theme;
            Texture2D panorama = panoramas != null && index < panoramas.Length
                ? panoramas[index] : null;
            if (meadowPreview != null && !usePhotoPanoramas)
                panorama = meadowPreview;
            if (panorama == null)
            {
                // Missing Resources lookups are cached too; cycling biomes
                // must not hit the Resources index on every selection.
                if (!panoramaLookedUp[index])
                {
                    cachedPanoramas[index] = Resources.Load<Texture2D>(
                        "Panoramas/" + theme);
                    panoramaLookedUp[index] = true;
                }
                panorama = cachedPanoramas[index];
            }
            if (panorama != null && !IsValidPanorama(panorama))
            {
                Debug.LogWarning("Fruit Tree: " + theme +
                    " panorama requires a 2:1 equirectangular image.");
                panorama = null;
            }
            if (panorama != null && !HasAcceptablePanoramaSeam(panorama) &&
                (usePhotoPanoramas || meadowPreview == null))
            {
                Debug.LogWarning("Fruit Tree: " + theme +
                    " panorama has a visible 360-degree seam; using gradient sky.");
                panorama = null;
            }
            if (panorama != null)
            {
                // Equirectangular longitude must join without a visible seam
                // when the camera rotates through 360 degrees.
                if (panorama.wrapModeU != TextureWrapMode.Repeat)
                    panorama.wrapModeU = TextureWrapMode.Repeat;
                if (panorama.wrapModeV != TextureWrapMode.Clamp)
                    panorama.wrapModeV = TextureWrapMode.Clamp;
                skyMaterial.SetTexture("_Panorama", panorama);
                // A 4K panorama is large: keep only the one on screen in memory.
                bool fromResources = panoramas == null || index >= panoramas.Length ||
                    panoramas[index] != panorama;
                if (loadedPanorama != null && loadedPanorama != panorama)
                {
                    Resources.UnloadAsset(loadedPanorama);
                    Array.Clear(cachedPanoramas, 0, cachedPanoramas.Length);
                    Array.Clear(panoramaLookedUp, 0, panoramaLookedUp.Length);
                    cachedPanoramas[index] = panorama;
                    panoramaLookedUp[index] = true;
                }
                loadedPanorama = fromResources ? panorama : null;
            }
            else
                skyMaterial.SetTexture("_Panorama", Texture2D.whiteTexture);
            skyMaterial.SetFloat("_PanoramaBlend", panorama == null ? 0f : 1f);
            ApplyPhotoScene(panorama != null, theme);
        }

        // Photo themes: a real horizon and ground replace the low-poly scenery.
        private float defaultPanoramaHorizon = .12f;
        private float defaultPanoramaGroundFade = 1f;
        private Texture2D loadedPanorama;

        private bool photoSceneActive;
        private PhotoScene photoScene;
        public bool PhotoSceneActive => photoSceneActive;
        public PhotoScene CurrentPhotoScene => photoScene;

        /// <summary>How clear the air is: 1 in clear weather, 0 in mist, cloud, rain and storm.</summary>
        public static float ClearAir(float weatherFog) => Mathf.Clamp01((weatherFog - 1f) / .25f);

        /// <summary>
        /// How far the fog sits for the weather and the hour together. Clear
        /// weather lifts most of the dawn and night haze and moves the fog
        /// further out, so choosing CLEAR visibly clears the air.
        /// </summary>
        public static float FogFactor(float weatherFog, float dayFog)
        {
            float clear = ClearAir(weatherFog);
            return weatherFog * Mathf.Lerp(dayFog, 1f, .75f * clear) * (1f + .35f * clear);
        }

        private void ApplyFogRange()
        {
            // Never past 33 m: the ground mesh edge must stay hidden in any weather.
            float factor = FogFactor(weatherFog, dayFog);
            RenderSettings.fogStartDistance = Mathf.Min(30f,
                (photoSceneActive ? photoScene.FogStart : 16f) * factor);
            RenderSettings.fogEndDistance = Mathf.Min(33f,
                (photoSceneActive ? photoScene.FogEnd : 33f) * factor);
            if (!photoSceneActive || skyMaterial == null) return;
            // Clear air also thins the haze laid over the photo (a misty photo
            // keeps the mist it was taken in).
            float clear = ClearAir(weatherFog);
            if (skyMaterial.HasProperty("_PanoramaMist"))
                skyMaterial.SetFloat("_PanoramaMist", photoScene.Mist * (1f - .65f * clear));
            if (skyMaterial.HasProperty("_PanoramaSoftness"))
                skyMaterial.SetFloat("_PanoramaSoftness", photoScene.Softness * (1f - .45f * clear));
        }

        private void ApplyPhotoScene(bool enabled, EnvironmentTheme theme)
        {
            photoSceneActive = enabled;
            photoScene = PhotoScene.For(theme);
            if (skyMaterial.HasProperty("_PanoramaHorizonHeight"))
                skyMaterial.SetFloat("_PanoramaHorizonHeight",
                    enabled ? -.11f : defaultPanoramaHorizon);
            // A narrow portrait camera magnifies the photo; keep its objects distant.
            if (skyMaterial.HasProperty("_PanoramaScale"))
                skyMaterial.SetFloat("_PanoramaScale", enabled ? 2f : 1f);
            if (skyMaterial.HasProperty("_PanoramaSoftness"))
                skyMaterial.SetFloat("_PanoramaSoftness", enabled ? photoScene.Softness : 0f);
            if (skyMaterial.HasProperty("_PanoramaMist"))
                skyMaterial.SetFloat("_PanoramaMist", enabled ? photoScene.Mist : 0f);
            ApplyFogRange(); // after the photo's own values: clear air thins its haze
            // The photo's own ground continues the terrain past its far edge.
            if (skyMaterial.HasProperty("_PanoramaGroundFade"))
                skyMaterial.SetFloat("_PanoramaGroundFade",
                    enabled ? 0f : defaultPanoramaGroundFade);
            if (ground != null)
                ground.SetPhotoGround(
                    enabled ? Resources.Load<Texture2D>("Ground/" + photoScene.Ground) : null,
                    photoScene.GroundTint, photoScene.FadeGroundToPhoto, photoScene.ShowGrass,
                    photoScene.GrassLight);
            if (sceneryFilter != null)
                sceneryFilter.GetComponent<MeshRenderer>().enabled = !enabled;
        }

        private void ApplyPalette(Palette palette)
        {
            displayedPalette = palette;
            paletteInitialized = true;
            if (ground != null) ground.SetPalette(palette.ground, palette.grass);
            if (skyMaterial != null)
            {
                if (skyMaterial.HasProperty("_Horizon"))
                    skyMaterial.SetColor("_Horizon", palette.horizon);
                if (skyMaterial.HasProperty("_Zenith"))
                    skyMaterial.SetColor("_Zenith", palette.zenith);
                if (skyMaterial.HasProperty("_HazeStrength"))
                    skyMaterial.SetFloat("_HazeStrength", palette.hazeStrength);
            }
            ApplyWeatherLighting(palette);
        }

        public static Mesh CreateSceneryMesh(EnvironmentTheme theme)
        {
            var mesh = new EnvironmentMeshBuilder();
            switch (theme)
            {
                case EnvironmentTheme.Park: BuildPark(mesh); break;
                case EnvironmentTheme.CityPark: BuildCityPark(mesh); break;
                case EnvironmentTheme.Mountains: BuildMountains(mesh); break;
                case EnvironmentTheme.JapaneseGarden: EnvironmentGardenBuilder.Japanese(mesh); break;
                case EnvironmentTheme.ChineseGarden: EnvironmentGardenBuilder.Chinese(mesh); break;
                case EnvironmentTheme.Lakeside: EnvironmentGardenBuilder.Lakeside(mesh); break;
                case EnvironmentTheme.EveningGarden: EnvironmentGardenBuilder.Evening(mesh); break;
                default: BuildMeadow(mesh); break;
            }
            return mesh.Build("Merged Scenery - " + theme);
        }

        private static void Wildflowers(EnvironmentMeshBuilder mesh, int count, int seed,
            float innerRadius, float outerRadius, Color color)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Lerp(innerRadius, outerRadius,
                    Mathf.Sqrt((float)random.NextDouble()));
                Vector3 center = new Vector3(Mathf.Cos(angle) * radius, .035f,
                    Mathf.Sin(angle) * radius);
                mesh.FlowerPatch(center, .085f + .055f * (float)random.NextDouble(),
                    5, color * (.82f + .2f * (float)random.NextDouble()),
                    new Color(.48f, .60f, .28f));
            }
        }

        private static void BackgroundTree(EnvironmentMeshBuilder mesh, float x, float z,
            float size, Color foliage)
        {
            mesh.Box(new Vector3(x, .6f * size, z),
                new Vector3(.17f * size, 1.2f * size, .17f * size),
                new Color(.44f, .36f, .25f));
            mesh.Cone(new Vector3(x, 1.04f * size, z), size * .51f,
                size * 1.65f, 6, foliage);
        }

        // Small clustered shrubs break up the empty flat lawn without
        // introducing separate renderers, colliders or texture allocations.
        // Keep them outside the player orbit and fruit-picking zone.
        private static void MeadowShrubs(EnvironmentMeshBuilder mesh)
        {
            var random = new System.Random(731);
            for (int i = 0; i < 44; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Lerp(7.0f, 15f,
                    (float)random.NextDouble());
                Vector3 basePoint = new Vector3(Mathf.Cos(angle) * radius,
                    -.04f, Mathf.Sin(angle) * radius);
                float scale = .72f + .74f * (float)random.NextDouble();
                Color green = Color.Lerp(new Color(.30f, .51f, .30f),
                    new Color(.52f, .68f, .35f),
                    (float)random.NextDouble());
                // Three interlocked tapered mounds read as a leafy shrub
                // from any camera angle at a very small triangle cost.
                mesh.Cone(basePoint + new Vector3(-.24f * scale, 0f, 0f),
                    .51f * scale, .67f * scale, 7, green);
                mesh.Cone(basePoint + new Vector3(.23f * scale, 0f, .13f * scale),
                    .48f * scale, .75f * scale, 7, green * .93f);
                mesh.Cone(basePoint + new Vector3(0f, 0f, -.22f * scale),
                    .42f * scale, .86f * scale, 7, green * 1.05f);
            }
        }

        private static void BuildMeadow(EnvironmentMeshBuilder mesh)
        {
            // Keep meadow hills low and muted: tall silhouette ridges and
            // cone-shaped trees used to read as arbitrary cut-out geometry
            // against the sky, not a continuous landscape.
            mesh.RidgeBand(27f, -.12f, .52f, 48, .3f,
                new Color(.55f, .68f, .53f));
            mesh.RidgeBand(32f, -.12f, .78f, 48, 1.5f,
                new Color(.65f, .76f, .64f));
            MeadowShrubs(mesh);
            // Close-to-midground petals are visible in portrait framing.
            // Keep the trunk clearing open and all decor collider-free.
            Wildflowers(mesh, 160, 171, 5.3f, 12f, new Color(.96f, .83f, .56f));
            Wildflowers(mesh, 105, 208, 5.3f, 13f, new Color(.90f, .84f, .92f));
            Wildflowers(mesh, 65, 360, 5.4f, 15f, new Color(.91f, .92f, .73f));
            // The old nine isolated triangular 'trees' broke the illusion
            // of a natural horizon. Midground shrubs provide the vegetation
            // without disconnected icon-shaped silhouettes.
        }

        private static void Bench(EnvironmentMeshBuilder mesh, float x, float z, float rotation)
        {
            // A readable silhouette made from four cuboids, far outside the fruit radius.
            mesh.Box(new Vector3(x, .53f, z), new Vector3(1.55f, .14f, .54f),
                new Color(.58f, .42f, .31f));
            mesh.Box(new Vector3(x, .88f, z + .28f), new Vector3(1.55f, .58f, .13f),
                new Color(.66f, .48f, .35f));
            mesh.Box(new Vector3(x - .54f, .26f, z), new Vector3(.16f, .53f, .15f),
                new Color(.39f, .40f, .36f));
            mesh.Box(new Vector3(x + .54f, .26f, z), new Vector3(.16f, .53f, .15f),
                new Color(.39f, .40f, .36f));
        }

        private static void ParkLantern(EnvironmentMeshBuilder mesh, float x, float z)
        {
            // Static silhouette: narrow pillar and one pale lantern head.
            // It is deliberately away from the central picking/orbit space.
            mesh.Box(new Vector3(x, 1.25f, z), new Vector3(.09f, 2.5f, .09f),
                new Color(.39f, .43f, .38f));
            mesh.Box(new Vector3(x, 2.53f, z), new Vector3(.27f, .30f, .27f),
                new Color(.93f, .89f, .71f));
            mesh.Cone(new Vector3(x, 2.69f, z), .19f, .16f, 5,
                new Color(.42f, .46f, .39f));
        }

        private static void BuildPark(EnvironmentMeshBuilder mesh)
        {
            mesh.RidgeBand(28f, -.11f, 1.15f, 36, 1f,
                new Color(.58f, .73f, .58f));
            mesh.RingPath(9.6f, .65f, 48, new Color(.78f, .73f, .59f));
            Bench(mesh, -12.2f, 2.5f, 0f);
            Bench(mesh, 12.2f, -2.5f, 0f);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 2f * Mathf.PI / 6f + .35f;
                ParkLantern(mesh, Mathf.Cos(a) * 13.8f,
                    Mathf.Sin(a) * 13.8f);
            }
            Wildflowers(mesh, 46, 992, 10.6f, 17f, new Color(.94f, .74f, .75f));
            for (int i = 0; i < 12; i++)
            {
                float a = (i + .3f) * Mathf.PI * 2f / 12f;
                BackgroundTree(mesh, Mathf.Cos(a) * 19f, Mathf.Sin(a) * 19f,
                    .78f + (i % 4) * .13f, new Color(.34f, .62f, .42f));
            }
        }

        private static void BuildCityPark(EnvironmentMeshBuilder mesh)
        {
            mesh.RidgeBand(33f, -.15f, 1.45f, 40, .15f,
                new Color(.73f, .77f, .75f));
            mesh.RingPath(9.8f, .7f, 48, new Color(.72f, .71f, .67f));
            Wildflowers(mesh, 24, 285, 10.7f, 16f, new Color(.92f, .84f, .65f));
            Bench(mesh, -12.2f, 3.3f, 0f);
            var blocks = new Color[]
            {
                new Color(.74f, .79f, .82f), new Color(.79f, .75f, .72f),
                new Color(.63f, .72f, .75f)
            };
            for (int i = 0; i < 17; i++)
            {
                float a = (i + .1f) * Mathf.PI * 2f / 17f;
                float radius = 24f + (i % 3) * .5f;
                float height = 3f + (i % 5) * 1.05f;
                Vector3 basePosition = new Vector3(Mathf.Cos(a) * radius,
                    0f, Mathf.Sin(a) * radius);
                mesh.Box(basePosition + Vector3.up * (height * .5f),
                    new Vector3(1.8f, height, 1.85f), blocks[i % blocks.Length]);
                // Three decorative windows on the wall facing the park;
                // vertices are part of the same mesh as the skyline.
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 inside = new Vector3(-Mathf.Cos(a), 0f, -Mathf.Sin(a));
                for (int floor = 0; floor < 3; floor++)
                {
                    float y = .9f + floor * .85f;
                    if (y >= height - .25f) continue;
                    Vector3 window = basePosition + inside * 1.35f +
                        Vector3.up * y;
                    float halfWidth = .22f, halfHeight = .16f;
                    mesh.Quad(window - tangent * halfWidth - Vector3.up * halfHeight,
                        window + tangent * halfWidth - Vector3.up * halfHeight,
                        window + tangent * halfWidth + Vector3.up * halfHeight,
                        window - tangent * halfWidth + Vector3.up * halfHeight,
                        floor % 2 == 0 ? new Color(.84f, .88f, .79f) :
                            new Color(.67f, .78f, .84f));
                }
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                BackgroundTree(mesh, Mathf.Cos(a) * 17.5f,
                    Mathf.Sin(a) * 17.5f, .7f, new Color(.33f, .59f, .41f));
            }
        }

        private static void BuildMountains(EnvironmentMeshBuilder mesh)
        {
            mesh.RidgeBand(33f, -.2f, 7.2f, 44, .6f,
                new Color(.69f, .79f, .80f));
            mesh.RidgeBand(28f, -.15f, 4.45f, 40, 1.3f,
                new Color(.56f, .71f, .69f));
            Wildflowers(mesh, 45, 439, 5.9f, 16f, new Color(.92f, .84f, .68f));
            // Distant peaks come from layered 360-degree ridge bands, not
            // twenty oversized low-sided cone props. Their triangular edges
            // previously projected into the foreground and obscured the tree.
            // Keep real geometry near the player limited to low decoration.
            for (int i = 0; i < 12; i++)
            {
                float a = (i + .4f) * Mathf.PI * 2f / 12f;
                BackgroundTree(mesh, Mathf.Cos(a) * 18f,
                    Mathf.Sin(a) * 18f, .67f + (i % 3) * .16f,
                    new Color(.33f, .54f, .48f));
            }
        }

        private void OnDestroy()
        {
            if (paletteTransition != null) StopCoroutine(paletteTransition);
            for (int i = 0; i < themeMeshes.Length; i++)
            {
                if (themeMeshes[i] == null) continue;
                if (Application.isPlaying) Destroy(themeMeshes[i]);
                else DestroyImmediate(themeMeshes[i]);
                themeMeshes[i] = null;
            }
            sceneryMesh = null;
            if (sceneryMaterial != null)
            {
                if (Application.isPlaying) Destroy(sceneryMaterial);
                else DestroyImmediate(sceneryMaterial);
            }
            if (skyMaterial != null)
            {
                if (Application.isPlaying) Destroy(skyMaterial);
                else DestroyImmediate(skyMaterial);
            }
        }
    }
}
