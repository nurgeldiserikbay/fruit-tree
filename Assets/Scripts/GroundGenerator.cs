using System;
using System.Collections.Generic;
using UnityEngine;

namespace FruitTree
{
    /// <summary>A quiet low-poly meadow; two meshes and no individual grass GameObjects.</summary>
    public sealed class GroundGenerator : MonoBehaviour
    {
        private readonly List<UnityEngine.Object> generated = new List<UnityEngine.Object>();
        private Material meadowMaterial;
        private Material bladesMaterial;
        private Color appliedGroundTint = Color.white;
        private Color appliedGrassTint = Color.white;

        public void SetPalette(Color meadowTint, Color grassTint)
        {
            // Theme may arrive before GroundGenerator.Awake. Cache it so the
            // runtime materials always receive the same chosen palette.
            appliedGroundTint = meadowTint;
            appliedGrassTint = grassTint;
            ApplyStoredPalette();
        }

        // Muted undergrowth that sits inside the photographed light.
        private static readonly Color PhotoGrassShade = new Color(.62f, .66f, .55f, 1f);
        private const float PhotoGroundTiles = 18f;
        // A meadow is matte: a faint sheen of sky at a low angle, never a grey film.
        public const float GroundRelief = 1f, GroundSpecular = .3f;
        public static readonly Vector2 GroundRoughness = new Vector2(.75f, 1f);
        private const int FadedTerrainQueue = 1900, FadedGrassQueue = 1950;
        private Texture2D photoGround;
        private Color photoGroundTint = Color.white;
        private bool fadeToPhoto, showGrass = true;
        private float photoGrassLight = 1f;
        private readonly List<Material> grassMaterials = new List<Material>();
        private readonly List<Renderer> grassRenderers = new List<Renderer>();

        /// <summary>Uses a tiling photo for the terrain; null restores the plain ground.</summary>
        public void SetPhotoGround(Texture2D texture, Color tint, bool fadeIntoPhoto,
            bool grassVisible, float grassLight = 1f)
        {
            photoGrassLight = texture != null ? grassLight : 1f;
            photoGround = texture;
            photoGroundTint = tint;
            fadeToPhoto = texture != null && fadeIntoPhoto;
            showGrass = texture == null || grassVisible;
            ApplyPhotoState();
        }

        private void ApplyPhotoState()
        {
            if (meadowMaterial == null) return;
            meadowMaterial.mainTexture = photoGround != null ? photoGround : Texture2D.whiteTexture;
            meadowMaterial.mainTextureScale = Vector2.one * (photoGround != null ? PhotoGroundTiles : 1f);
            // The photographed lawn's own blades in relief; its map was shot
            // glossier than a dry meadow, so the roughness is lifted.
            Texture2D relief = photoGround != null
                ? Resources.Load<Texture2D>(SurfaceMaps.For("Ground/" + photoGround.name)) : null;
            if (!SurfaceMaps.Apply(meadowMaterial, relief, GroundRelief, GroundRoughness, GroundSpecular))
                SurfaceMaps.Clear(meadowMaterial);
            ConfigureFade(meadowMaterial, FadedTerrainQueue);
            if (meadowMaterial.HasProperty("_NeutralVertex"))
                meadowMaterial.SetFloat("_NeutralVertex", fadeToPhoto ? 1f : 0f);
            foreach (Material material in grassMaterials)
                ConfigureFade(material, FadedGrassQueue);
            foreach (Renderer renderer in grassRenderers)
                renderer.enabled = showGrass;
            ApplyStoredPalette();
        }

        private void ConfigureFade(Material material, int fadedQueue)
        {
            if (!material.HasProperty("_GroundFade")) return;
            material.SetFloat("_GroundFade", fadeToPhoto ? 1f : 0f);
            material.SetFloat("_SrcBlend", (float)(fadeToPhoto ?
                UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.One));
            material.SetFloat("_DstBlend", (float)(fadeToPhoto ?
                UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : UnityEngine.Rendering.BlendMode.Zero));
            material.renderQueue = fadeToPhoto ? fadedQueue : -1;
        }

        private void ApplyStoredPalette()
        {
            if (meadowMaterial != null && meadowMaterial.HasProperty("_Color"))
                meadowMaterial.SetColor("_Color",
                    photoGround != null ? photoGroundTint : appliedGroundTint);
            Color bladeTint = photoGround != null
                ? appliedGrassTint * PhotoGrassShade * photoGrassLight : appliedGrassTint;
            if (bladesMaterial != null && bladesMaterial.HasProperty("_Color"))
                bladesMaterial.SetColor("_Color", bladeTint);
            // The tall blades carry their own muted greens and stand in the
            // photo's light: only the theme and the photo's brightness tint them.
            if (meadowBladesMaterial != null && meadowBladesMaterial.HasProperty("_Color"))
                meadowBladesMaterial.SetColor("_Color", photoGround != null
                    ? appliedGrassTint * photoGrassLight : appliedGrassTint);
            // Grass cards are drawn from art, so only their brightness follows the photo.
            Color cardLight = new Color(photoGrassLight, photoGrassLight, photoGrassLight, 1f);
            foreach (Material material in grassMaterials)
                if (material != bladesMaterial && material != meadowBladesMaterial && material.HasProperty("_Color"))
                    material.SetColor("_Color", cardLight);
        }

        private void Awake()
        {
            var shader = Shader.Find("FruitTree/VertexLit") ?? LitShader.Find();
            var material = new Material(shader) { name = "Meadow" };
            var grassMaterial = new Material(shader) { name = "Grass Blades" };
            if (grassMaterial.HasProperty("_Wind")) grassMaterial.SetFloat("_Wind", .018f);
            if (material.HasProperty("_AmbientLight")) material.SetFloat("_AmbientLight", .67f);
            if (grassMaterial.HasProperty("_AmbientLight")) grassMaterial.SetFloat("_AmbientLight", .70f);
            if (grassMaterial.HasProperty("_Cull")) grassMaterial.SetFloat("_Cull", 0f);
            meadowMaterial = material;
            bladesMaterial = grassMaterial;
            ApplyStoredPalette();
            generated.Add(material);
            generated.Add(grassMaterial);
            Create("Meadow Terrain", CreateTerrainMesh(), material);
            Create("Merged Grass", CreateGrassMesh(), grassMaterial);
            CreateIllustratedGrass();
            CreateMeadowBlades(shader);
            CreateWildflowers(shader);
            ApplyPhotoState();
            GraphicsQuality.Changed += BuildWildflowers;
            GraphicsQuality.Changed += BuildMeadowBlades;
            FrameBudget.Changed += BuildMeadowBlades;
        }

        private Material meadowBladesMaterial;
        private readonly List<MeshRenderer> bladeRenderers = new List<MeshRenderer>();
        private int bladeClumps = -1;

        /// <summary>Blades of real grass now growing round the tree (none on GRAPHICS: LOW).</summary>
        public int MeadowBladeVertices
        {
            get
            {
                int total = 0;
                foreach (MeshRenderer renderer in bladeRenderers)
                    if (renderer != null) total += renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount;
                return total;
            }
        }

        private void CreateMeadowBlades(Shader shader)
        {
            meadowBladesMaterial = new Material(shader) { name = "Meadow Blades" };
            if (meadowBladesMaterial.HasProperty("_Wind")) meadowBladesMaterial.SetFloat("_Wind", MeadowBlades.Wind);
            if (meadowBladesMaterial.HasProperty("_AmbientLight")) meadowBladesMaterial.SetFloat("_AmbientLight", .70f);
            if (meadowBladesMaterial.HasProperty("_Cull")) meadowBladesMaterial.SetFloat("_Cull", 0f);
            // Thin blades glow when the low sun shines through them.
            if (meadowBladesMaterial.HasProperty("_LeafTranslucency")) meadowBladesMaterial.SetFloat("_LeafTranslucency", .22f);
            generated.Add(meadowBladesMaterial);
            grassMaterials.Add(meadowBladesMaterial);
            BuildMeadowBlades();
        }

        private void BuildMeadowBlades()
        {
            if (this == null || meadowBladesMaterial == null) return;
            int clumps = Mathf.RoundToInt(MeadowBlades.ClumpsFor(CinematicLight.Wanted) * FrameBudget.GrassAllowed);
            if (clumps == bladeClumps) return;
            bladeClumps = clumps;
            foreach (MeshRenderer old in bladeRenderers)
            {
                if (old == null) continue;
                grassRenderers.Remove(old);
                Mesh mesh = old.GetComponent<MeshFilter>().sharedMesh;
                generated.Remove(mesh);
                if (Application.isPlaying) { Destroy(mesh); Destroy(old.gameObject); }
                else { DestroyImmediate(mesh); DestroyImmediate(old.gameObject); }
            }
            bladeRenderers.Clear();
            if (clumps <= 0) return;
            foreach (Mesh sector in MeadowBlades.Create(clumps, MeadowBlades.Seed, false))
            {
                generated.Add(sector);
                var child = new GameObject(sector.name);
                child.transform.SetParent(transform, false);
                child.AddComponent<MeshFilter>().sharedMesh = sector;
                var renderer = child.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = meadowBladesMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
                renderer.enabled = showGrass;
                bladeRenderers.Add(renderer);
                grassRenderers.Add(renderer);
            }
        }

        private Material flowerMaterial;
        private MeshFilter flowerFilter;
        private int flowerCount = -1;

        /// <summary>The flowers now growing round the tree (fewer on GRAPHICS: LOW).</summary>
        public int WildflowerVertices => flowerFilter != null && flowerFilter.sharedMesh != null ?
            flowerFilter.sharedMesh.vertexCount : 0;

        // Flowers belong to the grass: they show and fade with it, so gravel
        // gardens and the lake shore stay as the photo shows them.
        private void CreateWildflowers(Shader shader)
        {
            flowerMaterial = new Material(shader) { name = "Wildflowers" };
            if (flowerMaterial.HasProperty("_Wind")) flowerMaterial.SetFloat("_Wind", Wildflowers.Wind);
            if (flowerMaterial.HasProperty("_AmbientLight")) flowerMaterial.SetFloat("_AmbientLight", .74f);
            if (flowerMaterial.HasProperty("_LeafTranslucency")) flowerMaterial.SetFloat("_LeafTranslucency", .3f);
            if (flowerMaterial.HasProperty("_Cull")) flowerMaterial.SetFloat("_Cull", 0f);
            // Painted heads, leaves and buds; the wind reads its bend from the vertex alpha.
            if (flowerMaterial.HasProperty("_SwayFromAlpha")) flowerMaterial.SetFloat("_SwayFromAlpha", 1f);
            var atlas = Resources.Load<Texture2D>(Wildflowers.AtlasResource);
            if (atlas != null && flowerMaterial.HasProperty("_MainTex"))
            {
                flowerMaterial.SetTexture("_MainTex", atlas);
                if (flowerMaterial.HasProperty("_AlphaCutoff")) flowerMaterial.SetFloat("_AlphaCutoff", Wildflowers.Cutoff);
            }
            else Debug.LogWarning("FruitTree: the flower atlas is missing; the meadow flowers draw as plain cards.");
            generated.Add(flowerMaterial);
            BuildWildflowers();
        }

        private void BuildWildflowers()
        {
            if (this == null || flowerMaterial == null) return;
            int count = GraphicsQuality.High ? Wildflowers.FullCount : Wildflowers.LowCount;
            if (count == flowerCount) return;
            flowerCount = count;
            Mesh mesh = Wildflowers.Create(count);
            if (flowerFilter == null)
            {
                flowerFilter = Create("Merged Wildflowers", mesh, flowerMaterial);
                return;
            }
            Mesh old = flowerFilter.sharedMesh;
            generated.Add(mesh);
            flowerFilter.sharedMesh = mesh;
            if (old == null) return;
            generated.Remove(old);
            if (Application.isPlaying) Destroy(old);
            else DestroyImmediate(old);
        }

        // Art pack path: Assets/Art/Vegetation/Grass/grass_01.png ...
        // Resources copies are preferred for player builds. In Editor Play Mode
        // load the original Art folder directly, so merely importing the ZIP
        // immediately changes the scene without rebuilding serialized scenes.
        private void CreateIllustratedGrass()
        {
            // A packed 4x3 atlas turns ten grass renderers into one.
            // The individual sprites remain a safe fallback until the
            // Editor atlas has been built from the complete PNG pack.
            Texture2D atlas = Resources.Load<Texture2D>(
                "Vegetation/Grass/GrassAtlas");
            if (atlas != null)
            {
                var meshes = new List<Mesh>(10);
                var combined = new List<CombineInstance>(10);
                for (int variant = 0; variant < 10; variant++)
                {
                    Mesh part = CreateGrassCards(variant);
                    Vector2[] uv = part.uv;
                    int column = variant % 4;
                    int row = variant / 4;
                    for (int i = 0; i < uv.Length; i++)
                    {
                        uv[i] = new Vector2(
                            (column + uv[i].x) * .25f,
                            (2 - row + uv[i].y) / 3f);
                    }
                    part.uv = uv;
                    meshes.Add(part);
                    combined.Add(new CombineInstance {
                        mesh = part, transform = Matrix4x4.identity
                    });
                }
                var mesh = new Mesh { name = "Merged Illustrated Grass Atlas" };
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.CombineMeshes(combined.ToArray(), true, false);
                foreach (var part in meshes)
                {
                    if (Application.isPlaying) Destroy(part);
                    else DestroyImmediate(part);
                }
                var shader = Shader.Find("FruitTree/VertexLit");
                if (shader == null) shader = LitShader.Find();
                if (shader != null)
                {
                    var material = new Material(shader) { name = "Grass Atlas Material" };
                    material.mainTexture = atlas;
                    if (material.HasProperty("_AlphaCutoff"))
                        material.SetFloat("_AlphaCutoff", .4f);
                    if (material.HasProperty("_Cutoff"))
                        material.SetFloat("_Cutoff", .4f);
                    if (material.HasProperty("_AmbientLight"))
                        material.SetFloat("_AmbientLight", .72f);
                    if (material.HasProperty("_Cull"))
                        material.SetFloat("_Cull", 0f);
                    generated.Add(material);
                    Create("Illustrated Grass Atlas", mesh, material);
                    return;
                }
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            }
            const int variants = 10;
            for (int variant = 0; variant < variants; variant++)
            {
                string filename = "grass_" + (variant + 1).ToString("00");
                Texture2D texture = Resources.Load<Texture2D>(
                    "Vegetation/Grass/" + filename);
#if UNITY_EDITOR
                if (texture == null)
                    texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                        "Assets/Art/Vegetation/Grass/" + filename + ".png");
#endif
                if (texture == null) continue;
                // Use the same fog and sunlight as the terrain. The old
                // Unlit cards were disconnected from the meadow lighting.
                var shader = Shader.Find("FruitTree/VertexLit");
                if (shader == null) shader = LitShader.Find();
                if (shader == null) continue;
                var material = new Material(shader) { name = "Grass Card " + filename };
                material.mainTexture = texture;
                if (material.HasProperty("_AlphaCutoff"))
                    material.SetFloat("_AlphaCutoff", .40f);
                if (material.HasProperty("_Cutoff"))
                    material.SetFloat("_Cutoff", .40f);
                if (material.HasProperty("_AmbientLight"))
                    material.SetFloat("_AmbientLight", .72f);
                if (material.HasProperty("_Cull"))
                    material.SetFloat("_Cull", 0f);
                if (material.HasProperty("_Wind"))
                    material.SetFloat("_Wind", .006f);
                generated.Add(material);
                Create("Illustrated " + filename,
                    CreateGrassCards(variant), material);
            }
        }

        private static Mesh CreateGrassCards(int variant)
        {
            var rng = new System.Random(2400 + variant * 31);
            // Dense, smaller tufts create ground cover rather than isolated bushes.
            const int count = 105;
            var vertices = new List<Vector3>(count * 8);
            var uvs = new List<Vector2>(count * 8);
            var triangles = new List<int>(count * 12);
            for (int i = 0; i < count; i++)
            {
                // Organic clusters separated by short clearings. Most
                // grass is low ground cover; occasional taller accents avoid
                // the previous look of evenly scattered miniature bushes.
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Lerp(2.0f, 17f,
                    Mathf.Sqrt((float)rng.NextDouble()));
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float patch = Mathf.PerlinNoise(x * .18f + 27f,
                    z * .18f + 39f);
                // Reposition points in bare patches into their neighbours,
                // keeping the exact vertex and draw-call budget unchanged.
                if (patch < .39f)
                {
                    x += 1.25f * Mathf.Cos(angle + 1.1f);
                    z += 1.25f * Mathf.Sin(angle + 1.1f);
                }
                float heightVariation = (float)rng.NextDouble();
                float scale = Mathf.Lerp(.14f, .36f, heightVariation);
                if (variant == 4 || variant == 6 || variant == 7 ||
                    variant == 8) scale *= .78f;
                // Reserve a subtle open patch around the main trunk.
                float rootDistance = Mathf.Sqrt(x * x + z * z);
                if (rootDistance < 2.0f) scale *= .55f;
                float y = -.055f + (Mathf.PerlinNoise(
                    x * .33f + 34f, z * .33f + 12f) - .5f) * .13f *
                    Mathf.Clamp01((radius - 1f) / 3f);
                // Two perpendicular cutout cards produce a full tuft
                // from every orbit angle without a billboard Update().
                for (int card = 0; card < 2; card++)
                {
                    float orientation = angle + card * Mathf.PI * .5f;
                    Vector3 sideways = new Vector3(
                        Mathf.Cos(orientation), 0f, Mathf.Sin(orientation));
                    Vector3 basePoint = new Vector3(x, y, z);
                    int start = vertices.Count;
                    vertices.Add(basePoint - sideways * scale * .5f);
                    vertices.Add(basePoint + sideways * scale * .5f);
                    vertices.Add(basePoint - sideways * scale * .5f + Vector3.up * scale);
                    vertices.Add(basePoint + sideways * scale * .5f + Vector3.up * scale);
                    uvs.Add(new Vector2(0f, 0f));
                    uvs.Add(new Vector2(1f, 0f));
                    uvs.Add(new Vector2(0f, 1f));
                    uvs.Add(new Vector2(1f, 1f));
                    // Double-sided triangles; reliable on mobile cutout shaders.
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
                    triangles.Add(start + 1); triangles.Add(start + 2); triangles.Add(start + 3);
                    triangles.Add(start + 1); triangles.Add(start + 2); triangles.Add(start);
                    triangles.Add(start + 3); triangles.Add(start + 2); triangles.Add(start + 1);
                }
            }
            var mesh = new Mesh { name = "Illustrated Grass Cards " + variant };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private MeshFilter Create(string label, Mesh mesh, Material material)
        {
            generated.Add(mesh);
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var filter = child.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = child.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            if (material != meadowMaterial)
            {
                grassMaterials.Add(material);
                grassRenderers.Add(renderer);
            }
            return filter;
        }

        private void OnDestroy()
        {
            GraphicsQuality.Changed -= BuildWildflowers;
            GraphicsQuality.Changed -= BuildMeadowBlades;
            FrameBudget.Changed -= BuildMeadowBlades;
            foreach (var asset in generated)
            {
                if (asset == null) continue;
                if (Application.isPlaying) Destroy(asset);
                else DestroyImmediate(asset);
            }
            generated.Clear();
        }

        // Soft baked canopy footprint: no shadow map or extra renderer.
        // Kept close to the trunk so it reads naturally across all biomes.
        public static float OrchardContactShade(float x, float z)
        {
            float trunk = Mathf.Sqrt(x * x + z * z);
            // Mathf.SmoothStep(a, b, t) interpolates a..b; it is not GLSL smoothstep.
            float core = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.25f, 2.2f, trunk));
            // A faint offset penumbra suggests low-angle sun without a hard disk.
            float dx = (x + .65f) / 3.0f;
            float dz = (z - .42f) / 2.15f;
            float canopy = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(.35f, 1.0f, Mathf.Sqrt(dx * dx + dz * dz)));
            float noise = Mathf.PerlinNoise(x * 1.6f + 13f, z * 1.6f + 19f);
            return Mathf.Clamp01(.17f * core + .075f * canopy * (.65f + .35f * noise));
        }

        /// <summary>Terrain height at a point, matching the generated ground mesh.</summary>
        public static float HeightAt(float x, float z)
        {
            float distance = Mathf.Sqrt(x * x + z * z);
            float outerBump = Mathf.Clamp01((distance - 1f) / 3f);
            float noise = Mathf.PerlinNoise(x * .33f + 34f, z * .33f + 12f);
            return -.055f + (noise - .5f) * .13f * outerBump;
        }

        public static Mesh CreateTerrainMesh()
        {
            const int divisions = 64;
            const float size = 70f;
            var vertices = new List<Vector3>((divisions + 1) * (divisions + 1));
            var colors = new List<Color>(vertices.Capacity);
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>(divisions * divisions * 6);
            for (int z = 0; z <= divisions; z++)
                for (int x = 0; x <= divisions; x++)
                {
                    float px = (x / (float)divisions - .5f) * size;
                    float pz = (z / (float)divisions - .5f) * size;
                    float distance = Mathf.Sqrt(px * px + pz * pz);
                    float outerBump = Mathf.Clamp01((distance - 1f) / 3f);
                    float noise = Mathf.PerlinNoise(px * .33f + 34f, pz * .33f + 12f);
                    vertices.Add(new Vector3(px, -.055f + (noise - .5f) * .13f * outerBump, pz));
                    float variation = Mathf.PerlinNoise(px * .24f + 91f, pz * .24f + 16f);
                    float fine = Mathf.PerlinNoise(px * .91f + 57f, pz * .91f + 43f);
                    float shade = .82f + variation * .12f + fine * .06f;
                    // A soft built-in contact shade grounds the trunk even on
                    // Android tiers without real-time shadow mapping.
                    float contact = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.5f, 3.3f, distance));
                    shade *= 1f - OrchardContactShade(px, pz);
                    float clearing = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.1f, 3.8f, distance));
                    // Broad warm/cool patches read as real turf instead of
                    // a perfectly uniform green floor. Vertex colors keep
                    // this texture-free and cost nothing per frame.
                    float earth = Mathf.PerlinNoise(px * .12f + 7f, pz * .12f + 51f);
                    float dry = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.48f, .84f, earth)) * .24f;
                    Color turf = Color.Lerp(
                        new Color(.38f, .58f, .30f),
                        new Color(.54f, .54f, .30f), dry);
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 33f, distance));
                    Color farTurf = new Color(.55f, .65f, .49f);
                    Color groundColor = Color.Lerp(turf * shade,
                        farTurf * (.88f + variation * .10f), edge * .55f);
                    colors.Add(Color.Lerp(groundColor,
                        new Color(.48f, .61f, .37f) * (1f - contact * .12f),
                        clearing * .20f));
                    uv.Add(new Vector2(x / (float)divisions, z / (float)divisions));
                }
            for (int z = 0; z < divisions; z++)
                for (int x = 0; x < divisions; x++)
                {
                    int a = z * (divisions + 1) + x;
                    int b = a + 1, c = a + divisions + 1, d = c + 1;
                    triangles.Add(a); triangles.Add(c); triangles.Add(b);
                    triangles.Add(b); triangles.Add(c); triangles.Add(d);
                }
            var mesh = new Mesh { name = "Rolling Meadow" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateGrassMesh()
        {
            // Dense but short grass avoids the sparse sharp spikes seen in the
            // first Unity screenshots. Still one merged mesh/renderer.
            var random = new System.Random(902);
            const int bladeCount = 900;
            var vertices = new List<Vector3>(bladeCount * 5);
            var colors = new List<Color>(bladeCount * 5);
            var uv = new List<Vector2>(bladeCount * 5);
            var triangles = new List<int>(bladeCount * 12);
            for (int i = 0; i < bladeCount; i++)
            {
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float radius = Mathf.Sqrt((float)random.NextDouble()) * 8.7f;
                if (radius < .8f) continue;
                float x = Mathf.Cos(angle) * radius;
                float z = Mathf.Sin(angle) * radius;
                float noise = Mathf.PerlinNoise(x * .33f + 34f, z * .33f + 12f);
                float y = -.055f + (noise - .5f) * .13f *
                    Mathf.Clamp01((radius - 1f) / 3f);
                float height = .038f + .052f * (float)random.NextDouble();
                float width = .013f + .018f * (float)random.NextDouble();
                float rot = (float)random.NextDouble() * Mathf.PI * 2f;
                Vector3 side = new Vector3(Mathf.Cos(rot), 0f, Mathf.Sin(rot));
                Vector3 lean = new Vector3(-side.z, 0f, side.x) * height * .30f;
                Vector3 basePos = new Vector3(x, y, z);
                Vector3 middle = basePos + Vector3.up * (height * .52f) + lean * .32f;
                int first = vertices.Count;
                vertices.Add(basePos - side * width);
                vertices.Add(basePos + side * width);
                vertices.Add(middle - side * width * .61f);
                vertices.Add(middle + side * width * .61f);
                vertices.Add(basePos + Vector3.up * height + lean);
                float tone = (float)random.NextDouble();
                var leaf = new Color(.34f + .09f * tone,
                    .53f + .12f * tone, .25f + .08f * tone);
                colors.Add(leaf * .80f);
                colors.Add(leaf * .80f);
                colors.Add(leaf * .95f);
                colors.Add(leaf * .95f);
                colors.Add(leaf * 1.12f);
                uv.Add(new Vector2(0f, 0f));
                uv.Add(new Vector2(1f, 0f));
                uv.Add(new Vector2(.2f, .52f));
                uv.Add(new Vector2(.8f, .52f));
                uv.Add(new Vector2(.5f, 1f));
                triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 1);
                triangles.Add(first + 1); triangles.Add(first + 2); triangles.Add(first + 3);
                triangles.Add(first + 2); triangles.Add(first + 4); triangles.Add(first + 3);
                triangles.Add(first + 3); triangles.Add(first + 4); triangles.Add(first + 2);
            }
            var mesh = new Mesh { name = "Soft Curved Grass" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
