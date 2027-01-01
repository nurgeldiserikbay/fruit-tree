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
            float _SrcBlend;
            float _DstBlend;
        CBUFFER_END

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        // Global from the weather: 0 calm, up to ~3 in a storm. Unset = calm.
        float _WindGust;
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
                clip(tex.a - _AlphaCutoff);
                // Some cards (grass tufts) carry no normals: light them from above
                // rather than let a zero vector turn the whole card black.
                float3 n = dot(i.normalWS, i.normalWS) > 1e-8 ? normalize(i.normalWS) : float3(0, 1, 0);
                float3 toEye = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 albedo = tex.rgb * i.color.rgb;

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float shadow = sun.shadowAttenuation;
                float facing = dot(n, sun.direction);
                float leaf = step(.001, _LeafTranslucency);

                // Sky light: the spherical-harmonic ambient carries the colour
                // of the sky dome (blue above, warm from the ground) into the
                // shade. Materials keep their old relative brightness.
                float ambientScale = _AmbientLight / .62;
                float3 sky = SampleSH(n) * ambientScale;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                sky *= ao.indirectAmbientOcclusion;
                shadow *= ao.directAmbientOcclusion;
                #endif

                // Leaves: their normals bend out of the crown and the clump, so
                // a soft wrapped light rounds every clump, lit on its sunny
                // side and deep green underneath and inside.
                float wrapped = saturate((facing + .45) / 1.45);
                float reverse = saturate(-facing) * _LeafTranslucency;
                float direct = lerp(max(saturate(facing), reverse), wrapped * wrapped, leaf);
                float3 sunLight = sun.color * direct * shadow;

                float3 extra = 0;
                if (leaf > .5)
                {
                    // A broad sheen on the sunny side of each clump: glossy
                    // leaves, one soft patch per clump, never a glint per leaf.
                    float sheen = pow(saturate(dot(n, normalize(sun.direction + toEye))), 6.0);
                    extra += (albedo * .5 + float3(.02, .025, .01)) * sheen * .28 * sun.color * shadow;
                    // With the sun behind the crown, light shines through the
                    // leaves turned away from it. A leaf in the crown's own
                    // shadow still glows a little: light passes through it.
                    float through = pow(saturate(dot(-toEye, sun.direction)), 3.0) * saturate(.6 - facing);
                    extra += albedo * float3(.9, .8, .3) * through * .5 * sun.color * lerp(.35, 1.0, shadow);
                }

                half4 pixel = half4((albedo * (sky + sunLight) + extra), 1);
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
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(FruitTreeWorldPosition(v));
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                FruitTreeClip(i.uv);
                return half4(dot(i.normalWS, i.normalWS) > 1e-8 ? normalize(i.normalWS) : float3(0, 1, 0), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
