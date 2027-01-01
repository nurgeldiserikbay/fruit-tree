#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FruitTree.Editor
{
    /// <summary>
    /// Sets the project up for the universal pipeline: three pipeline assets,
    /// one per render tier, each with its own renderer, linear colour and the
    /// quality levels pointing at them. Safe to run again; it only fills in
    /// what is missing and then re-applies the tier settings.
    /// <list type="bullet">
    /// <item>High (computers and phones with plenty of memory): HDR, soft
    /// sun shadows in two cascades, room for the film glow.</item>
    /// <item>Medium (GRAPHICS: HIGH on phones with less memory, Galaxy A51):
    /// one hard shadow cascade at a lower resolution, no HDR.</item>
    /// <item>Low (GRAPHICS: LOW): no shadow map, no HDR, no post.</item>
    /// </list>
    /// </summary>
    public static class UrpSetup
    {
        public const string Folder = "Assets/Resources/Rendering";

        [MenuItem("Fruit Tree/Rendering/Set Up URP")]
        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Resources", "Rendering");

            UniversalRenderPipelineAsset high = Ensure(RenderTier.High);
            UniversalRenderPipelineAsset medium = Ensure(RenderTier.Medium);
            UniversalRenderPipelineAsset low = Ensure(RenderTier.Low);
            Configure(high, hdr: true, msaa: 2, shadows: true, shadowMap: 2048, cascades: 2, soft: true, distance: 20f);
            Configure(medium, hdr: false, msaa: 2, shadows: true, shadowMap: 1024, cascades: 1, soft: false, distance: 14f);
            Configure(low, hdr: false, msaa: 2, shadows: false, shadowMap: 256, cascades: 1, soft: false, distance: 0f);
            // Contact shade where wood meets wood and the trunk meets the grass.
            EnsureAmbientOcclusion(RenderTier.High, true);
            EnsureAmbientOcclusion(RenderTier.Medium, false);
            EnsureAmbientOcclusion(RenderTier.Low, false);

            GraphicsSettings.defaultRenderPipeline = high;
            AssignQualityLevels(low, medium, high);
            KeepLitShaderInBuilds();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();
            Debug.Log("Fruit Tree URP set up: High, Medium and Low pipeline assets, linear colour.");
        }

        private static string AssetPath(string tier) => Folder + "/" + Path.GetFileName(tier) + ".asset";
        private static string RendererPath(string tier) => Folder + "/" + Path.GetFileName(tier) + "-Renderer.asset";

        private static UniversalRenderPipelineAsset Ensure(string tier)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath(tier));
            if (asset != null) return asset;
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath(tier));
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                AssetDatabase.CreateAsset(renderer, RendererPath(tier));
                ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
            }
            asset = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(asset, AssetPath(tier));
            return asset;
        }

        private static void Configure(UniversalRenderPipelineAsset asset, bool hdr, int msaa, bool shadows,
            int shadowMap, int cascades, bool soft, float distance)
        {
            var so = new SerializedObject(asset);
            Set(so, "m_SupportsHDR", hdr);
            Set(so, "m_HDRColorBufferPrecision", 0);
            Set(so, "m_MSAA", msaa);
            Set(so, "m_RenderScale", 1f);
            Set(so, "m_RequireDepthTexture", false);
            Set(so, "m_RequireOpaqueTexture", false);
            Set(so, "m_SupportsTerrainHoles", false);
            Set(so, "m_EnableLODCrossFade", false);
            Set(so, "m_MainLightRenderingMode", (int)LightRenderingMode.PerPixel);
            Set(so, "m_MainLightShadowsSupported", shadows);
            Set(so, "m_MainLightShadowmapResolution", shadowMap);
            // The game has one light, the sun (and the moon standing in for it).
            Set(so, "m_AdditionalLightsRenderingMode", (int)LightRenderingMode.Disabled);
            Set(so, "m_AdditionalLightShadowsSupported", false);
            Set(so, "m_ShadowDistance", distance);
            Set(so, "m_ShadowCascadeCount", cascades);
            // The near cascade covers the tree and the player's orbit.
            Set(so, "m_Cascade2Split", .4f);
            Set(so, "m_CascadeBorder", .2f);
            Set(so, "m_ShadowDepthBias", 1f);
            Set(so, "m_ShadowNormalBias", 1f);
            Set(so, "m_SoftShadowsSupported", soft);
            Set(so, "m_SoftShadowQuality", 2);
            Set(so, "m_UseSRPBatcher", true);
            Set(so, "m_SupportsDynamicBatching", false);
            Set(so, "m_MixedLightingSupported", false);
            Set(so, "m_SupportsLightCookies", false);
            Set(so, "m_SupportsLightLayers", false);
            Set(so, "m_ReflectionProbeBlending", false);
            Set(so, "m_ReflectionProbeBoxProjection", false);
            Set(so, "m_UseAdaptivePerformance", false);
            Set(so, "m_SupportDataDrivenLensFlare", false);
            Set(so, "m_SupportScreenSpaceLensFlare", false);
            // HDR grading keeps the bright sky and the sun's glow smooth on
            // High; the others grade in the cheaper LDR mode.
            Set(so, "m_ColorGradingMode", hdr ? 1 : 0);
            Set(so, "m_ColorGradingLutSize", 32);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        public const string AmbientOcclusionName = "Contact Shade (SSAO)";

        /// <summary>
        /// Screen-space ambient occlusion on the tier's renderer, or none: the
        /// shade in the fork, under the limbs, round the trunk's foot and in
        /// the grass. Soft and half-resolution; the crown's own shade is baked.
        /// </summary>
        private static void EnsureAmbientOcclusion(string tier, bool wanted)
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath(tier));
            if (renderer == null) return;
            ScreenSpaceAmbientOcclusion feature = null;
            foreach (ScriptableRendererFeature existing in renderer.rendererFeatures)
                if (existing is ScreenSpaceAmbientOcclusion ssao) feature = ssao;
            if (!wanted)
            {
                if (feature == null) return;
                renderer.rendererFeatures.Remove(feature);
                AssetDatabase.RemoveObjectFromAsset(feature);
                Object.DestroyImmediate(feature, true);
                SyncFeatureMap(renderer);
                return;
            }
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                feature.name = AmbientOcclusionName;
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
            }
            var so = new SerializedObject(feature);
            Set(so, "m_Settings.Intensity", .8f);
            Set(so, "m_Settings.Radius", .35f);
            Set(so, "m_Settings.DirectLightingStrength", .15f);
            Set(so, "m_Settings.Falloff", 35f);
            Set(so, "m_Settings.Downsample", true);
            Set(so, "m_Settings.AfterOpaque", false);
            Set(so, "m_Settings.Source", 1); // depth and normals: the leaves write both
            Set(so, "m_Settings.NormalSamples", 1);
            Set(so, "m_Settings.Samples", 1);
            Set(so, "m_Settings.BlurQuality", 0); // high: no blotches on the bark
            so.ApplyModifiedPropertiesWithoutUndo();
            feature.SetActive(true);
            SyncFeatureMap(renderer);
        }

        // The renderer keeps each feature's file id beside the list.
        private static void SyncFeatureMap(UniversalRendererData renderer)
        {
            var so = new SerializedObject(renderer);
            SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize = renderer.rendererFeatures.Count;
            for (int i = 0; i < renderer.rendererFeatures.Count; i++)
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i], out string _, out long id);
                map.GetArrayElementAtIndex(i).longValue = id;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
        }

        private static void Set(SerializedObject so, string name, bool value)
        {
            SerializedProperty property = so.FindProperty(name);
            if (property == null) { Debug.LogWarning("URP setting not found: " + name); return; }
            property.boolValue = value;
        }

        private static void Set(SerializedObject so, string name, int value)
        {
            SerializedProperty property = so.FindProperty(name);
            if (property == null) { Debug.LogWarning("URP setting not found: " + name); return; }
            property.intValue = value;
        }

        private static void Set(SerializedObject so, string name, float value)
        {
            SerializedProperty property = so.FindProperty(name);
            if (property == null) { Debug.LogWarning("URP setting not found: " + name); return; }
            property.floatValue = value;
        }

        // Fruit materials are made at run time with Shader.Find, so a material in
        // Resources has to reference the Lit shader or players strip it. The old
        // Standard reference becomes this one, keeping its file identity.
        private static void KeepLitShaderInBuilds()
        {
            const string oldPath = "Assets/Resources/StandardReference.mat";
            const string path = "Assets/Resources/LitReference.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) == null &&
                AssetDatabase.LoadAssetAtPath<Material>(oldPath) != null)
            {
                string moved = AssetDatabase.MoveAsset(oldPath, path);
                if (!string.IsNullOrEmpty(moved)) Debug.LogWarning("Could not rename the Standard reference: " + moved);
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find(LitShader.Universal));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find(LitShader.Universal);
            material.name = "LitReference";
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        // Very Low and Low: Low. Medium (the phones' default): Medium. The
        // rest (computers): High. The game then picks its tier at start.
        private static void AssignQualityLevels(RenderPipelineAsset low, RenderPipelineAsset medium,
            RenderPipelineAsset high)
        {
            Object quality = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
            var so = new SerializedObject(quality);
            SerializedProperty levels = so.FindProperty("m_QualitySettings");
            for (int i = 0; i < levels.arraySize; i++)
            {
                SerializedProperty pipeline = levels.GetArrayElementAtIndex(i).FindPropertyRelative("customRenderPipeline");
                pipeline.objectReferenceValue = i <= 1 ? low : i == 2 ? medium : high;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
