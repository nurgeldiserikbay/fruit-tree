Shader "FruitTree/VertexLit"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Wind ("Wind Amount", Range(0,0.1)) = 0
        _Cull ("Cull Back Faces", Float) = 2
        _AmbientLight ("Minimum Light", Range(0,1)) = 0.55
        _LeafTranslucency ("Leaf Backlight", Range(0,0.5)) = 0
        _AlphaCutoff ("Leaf Alpha Cutoff", Range(0,1)) = 0
        _GroundFade ("Fade Ground Into Photo", Float) = 0
        _NeutralVertex ("Ignore Vertex Hue", Float) = 0
        _PickSpringAmount ("Springs Back After A Pick", Float) = 0
        _SwayFromAlpha ("Wind Bend From Vertex Alpha", Float) = 0
        [NoScaleOffset] _SurfaceMap ("Surface Map (normal x, y; roughness in blue)", 2D) = "bump" {}
        _NormalStrength ("Relief Strength (0: no surface map)", Float) = 0
        _RoughnessRange ("Roughness From The Map (min, max)", Vector) = (0,1,0,0)
        _Smoothness ("Smoothness Without A Map", Range(0,1)) = 0.2
        _Specular ("Sun Highlight And Sky Reflection (0: matte)", Range(0,1)) = 0
        _OcclusionFromAlpha ("Sky Seen From Vertex Alpha (crown occlusion)", Float) = 0
        _AlphaToCoverage ("Soft Cutout Edges With MSAA", Float) = 0
        [HideInInspector] _SrcBlend ("Source Blend", Float) = 1
        [HideInInspector] _DstBlend ("Destination Blend", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        LOD 120
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _Color;
            float _Wind;
            float _Cull;
            float _AmbientLight;
            float _LeafTranslucency;
            float _AlphaCutoff;
            float _GroundFade;
            float _NeutralVertex;
            float _PickSpringAmount;
            // Meadow flowers keep their atlas UVs free: how far each vertex bends
            // in the wind comes from the vertex colour's alpha instead of uv.y.
            float _SwayFromAlpha;
            float _NormalStrength;
            float4 _RoughnessRange;
            float _Smoothness;
            float _Specular;
            float _OcclusionFromAlpha;
            float _AlphaToCoverage;
            float _SrcBlend;
            float _DstBlend;
        CBUFFER_END

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        TEXTURE2D(_SurfaceMap);
        SAMPLER(sampler_SurfaceMap);

        // Global from the weather: 0 calm, up to ~3 in a storm. Unset = calm.
        float _WindGust;
        // Global from the scenery: the square meadow melts into the horizon
        // haze from x out to its edge y (metres along the square). Unset = none.
        float4 _MeadowEdge;
        // Up to four recent picks: xyz world point, w seconds since the pick.
        // The branch, freed of the fruit's weight, springs up and settles.
        float _PickSpringActive;
        float4 _PickSprings[4];

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;
            float2 uv : TEXCOORD0;
        };

        // Wind and the spring after a pick move the same vertices in every
        // pass, so shadows and depth follow the swaying leaves exactly.
        float3 FruitTreeWorldPosition(Attributes v)
        {
            float3 local = v.positionOS.xyz;
            float gust = sin(_Time.y * 1.1 + local.x * 3.7 + local.z * 2.6) * 0.6 +
                         sin(_Time.y * 1.9 + local.y * 3.3) * 0.4;
            // Hold stems still while leaf tips gently bend in the breeze.
            float bend = _SwayFromAlpha > .5 ? saturate(v.color.a) : saturate(v.uv.y);
            local.xz += gust * _Wind * (1.0 + _WindGust) * bend;
            float3 world = TransformObjectToWorld(local);
            if (_PickSpringActive > 0.5 && _PickSpringAmount > 0.5)
            {
                float lift = 0;
                for (int k = 0; k < 4; k++)
                {
                    float age = _PickSprings[k].w;
                    float near = saturate(1.0 - distance(world, _PickSprings[k].xyz) / 0.42);
                    float settle = step(0.0, age) * step(age, 1.6) * exp(-age * 4.2);
                    lift += sin(age * 16.0) * settle * near * near;
                }
                world.y += lift * 0.032;
            }
            return world;
        }

        void FruitTreeClip(float2 uv)
        {
            // Optional cutout foliage texture; zero leaves all other
            // opaque wood, grass and scenery materials unchanged.
            if (_AlphaCutoff > 0)
                clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a - _AlphaCutoff);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            AlphaToMask [_AlphaToCoverage]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            // Relief without tangents: the surface's own directions of u and v
            // are found from how position and uv change across the pixel
            // (Schüler's cotangent frame), so no mesh needs tangents.
            float3 PerturbNormal(float3 n, float3 dp1, float3 dp2, float2 duv1, float2 duv2, float3 tangentNormal)
            {
                float3 dp2perp = cross(dp2, n);
                float3 dp1perp = cross(n, dp1);
                float3 t = dp2perp * duv1.x + dp1perp * duv2.x;
                float3 b = dp2perp * duv1.y + dp1perp * duv2.y;
                float scale = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-24));
                return normalize(t * (scale * tangentNormal.x) + b * (scale * tangentNormal.y) + n * tangentNormal.z);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = FruitTreeWorldPosition(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                // Photo ground keeps the baked light and shade but not the green hue.
                float4 vertexColor = v.color;
                if (_NeutralVertex > .5)
                    vertexColor.rgb = dot(v.color.rgb, float3(.3, .59, .11)) / .47;
                // Vertex colours were painted by eye in sRGB; light works in linear.
                #if !defined(UNITY_COLORSPACE_GAMMA)
                vertexColor.rgb = SRGBToLinear(max(vertexColor.rgb, 0));
                #endif
                o.color = vertexColor * _Color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                // Cutout edges: with MSAA, alpha-to-coverage turns the stair
                // steps of a leaf's outline into a smooth edge. The alpha is
                // sharpened to about a pixel, so the edge stays crisp.
                float coverage = saturate((tex.a - _AlphaCutoff) / max(fwidth(tex.a), 1e-4) + .5);
                clip(_AlphaToCoverage > .5 ? coverage - 1e-3 : tex.a - _AlphaCutoff);
                // Some cards (grass tufts) carry no normals: light them from above
                // rather than let a zero vector turn the whole card black.
                float3 n = dot(i.normalWS, i.normalWS) > 1e-8 ? normalize(i.normalWS) : float3(0, 1, 0);
                float3 toEye = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 albedo = tex.rgb * i.color.rgb;

                // The surface map: the bark's plates, the lawn's blades, each
                // leaf's fold and veins, and how rough the surface is.
                // (Screen derivatives are taken here, outside any branch.)
                float3 dp1 = ddx(i.positionWS), dp2 = ddy(i.positionWS);
                float2 duv1 = ddx(i.uv), duv2 = ddy(i.uv);
                float perceptualRoughness = 1.0 - _Smoothness;
                if (_NormalStrength > 0)
                {
                    half3 surface = SAMPLE_TEXTURE2D_GRAD(_SurfaceMap, sampler_SurfaceMap, i.uv, duv1, duv2).rgb;
                    float2 tilt = (surface.rg * 2.0 - 1.0) * _NormalStrength;
                    n = PerturbNormal(n, dp1, dp2, duv1, duv2, float3(tilt, sqrt(saturate(1.0 - dot(tilt, tilt)))));
                    perceptualRoughness = lerp(_RoughnessRange.x, _RoughnessRange.y, surface.b);
                }
                // A thin leaf seen from behind shows its other side.
                float3 ns = dot(n, toEye) < 0.0 ? -n : n;
                float3 dndx = ddx(ns), dndy = ddy(ns);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = sun.shadowAttenuation;
                float facing = dot(n, sun.direction);
                float leaf = step(.001, _LeafTranslucency);

                // Sky light: the spherical-harmonic ambient carries the colour
                // of the sky dome (blue above, warm from the ground) into the
                // shade. Materials keep their old relative brightness.
                float ambientScale = _AmbientLight / .62;
                float3 sky = SampleSH(n) * ambientScale;
                // Inside the crown the sky shows only through the gaps
                // (CrownOcclusion bakes how much into the vertex alpha).
                // A surface turned down sees the meadow's bounce light, which
                // the leaves above do not block: it is dimmed far less.
                float skySeen = _OcclusionFromAlpha > .5 ? saturate(i.color.a) : 1.0;
                skySeen = lerp(sqrt(skySeen), skySeen, saturate(n.y * .5 + .5));
                sky *= skySeen;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                // The grown tree already knows how much sky its crown lets
                // through; the screen-space shade, which sees every leaf as a
                // wall, only deepens its creases a little. Ground, grass and
                // the basket take it whole: their contact with each other.
                float contact = _OcclusionFromAlpha > .5 ? .3 : 1.0;
                float indirectAO = lerp(1.0, ao.indirectAmbientOcclusion, contact);
                sky *= indirectAO;
                shadow *= lerp(1.0, ao.directAmbientOcclusion, contact);
                skySeen *= indirectAO;
                #endif

                // Leaves: their normals bend out of the crown and the clump, so
                // a soft wrapped light rounds every clump, lit on its sunny
                // side and deep green underneath and inside.
                float wrapped = saturate((facing + .45) / 1.45);
                float reverse = saturate(-facing) * _LeafTranslucency;
                float direct = lerp(max(saturate(facing), reverse), wrapped * wrapped, leaf);
                float3 sunLight = sun.color * direct * shadow;

                float3 extra = 0;
                if (_Specular > 0)
                {
                    // A real highlight and the real sky mirrored, as URP Lit
                    // gives the fruit (GGX, dielectric F0 0.04).
                    // Where the relief changes within a pixel, the highlight
                    // widens instead of sparkling (specular anti-aliasing).
                    float widen = min((dot(dndx, dndx) + dot(dndy, dndy)) * .5, .18);
                    float roughness = max(perceptualRoughness * perceptualRoughness, .0078125);
                    float a2 = saturate(roughness * roughness + widen);
                    roughness = sqrt(a2);
                    float3 h = SafeNormalize(sun.direction + toEye);
                    float nh = saturate(dot(ns, h));
                    float lh = saturate(dot(sun.direction, h));
                    float d = nh * nh * (a2 - 1.0) + 1.00001;
                    float highlight = min(a2 / ((d * d) * max(.1, lh * lh) * (roughness * 4.0 + 2.0)), 64.0);
                    float3 directSpecular = .04 * highlight * sun.color * saturate(dot(ns, sun.direction)) * shadow;
                    // In the crown's shade (and in the occlusion) a surface sees
                    // leaves and branches more than sky.
                    float occlusion = lerp(.35, 1.0, shadow) * skySeen;
                    float seenRoughness = sqrt(roughness);
                    half3 mirrored = GlossyEnvironmentReflection(reflect(-toEye, ns), seenRoughness, occlusion);
                    float grazing = saturate(1.04 - seenRoughness);
                    float fresnel = Pow4(1.0 - saturate(dot(ns, toEye)));
                    float3 reflection = mirrored * lerp(.04, grazing, fresnel) / (a2 + 1.0);
                    extra += (directSpecular + reflection) * _Specular;
                }
                if (leaf > .5)
                {
                    // Without a real highlight: a broad sheen on the sunny side
                    // of each clump, one soft patch per clump, never a glint per leaf.
                    if (_Specular <= 0)
                    {
                        float sheen = pow(saturate(dot(n, normalize(sun.direction + toEye))), 6.0);
                        extra += (albedo * .5 + float3(.02, .025, .01)) * sheen * .28 * sun.color * shadow;
                    }
                    // With the sun behind the crown, light shines through the
                    // leaves turned away from it. A leaf in the crown's own
                    // shadow still glows a little: light passes through it.
                    float through = pow(saturate(dot(-toEye, sun.direction)), 3.0) * saturate(.6 - facing);
                    extra += albedo * float3(.9, .8, .3) * through * .5 * sun.color * lerp(.35, 1.0, shadow);
                }

                half4 pixel = half4((albedo * (sky + sunLight) + extra), _AlphaToCoverage > .5 ? coverage : 1);
                // Towards the meadow's edge the ground turns to the haze, so it
                // meets the misty foot of the far land without a cut or a flat
                // band of fog between them.
                if (_MeadowEdge.y > 0)
                {
                    float rim = max(abs(i.positionWS.x), abs(i.positionWS.z));
                    pixel.rgb = lerp(pixel.rgb, unity_FogColor.rgb, smoothstep(_MeadowEdge.x, _MeadowEdge.y, rim));
                }
                pixel.rgb = MixFog(pixel.rgb, i.fogFactor);
                // Beyond the player's orbit the ground melts into the horizon.
                if (_GroundFade > .5)
                    pixel.a = 1.0 - smoothstep(9.0, 22.0, length(i.positionWS.xz));
                return pixel;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 world = FruitTreeWorldPosition(v);
                float3 normal = TransformObjectToWorldNormal(v.normalOS);
                float4 hclip = TransformWorldToHClip(ApplyShadowBias(world, normal, _LightDirection));
                o.positionCS = ApplyShadowClamping(hclip);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                FruitTreeClip(i.uv);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(FruitTreeWorldPosition(v));
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half frag(Varyings i) : SV_Target
            {
                FruitTreeClip(i.uv);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = FruitTreeWorldPosition(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                FruitTreeClip(i.uv);
                float3 n = dot(i.normalWS, i.normalWS) > 1e-8 ? normalize(i.normalWS) : float3(0, 1, 0);
                // A leaf seen from behind faces the camera with its other side;
                // the contact shade must see that side, or it darkens at random.
                if (dot(n, GetWorldSpaceViewDir(i.positionWS)) < 0) n = -n;
                return half4(n, 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
