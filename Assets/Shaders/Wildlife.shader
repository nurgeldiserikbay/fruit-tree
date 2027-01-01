Shader "FruitTree/Wildlife"
{
    Properties
    {
        _Brightness ("Brightness", Range(0.5, 1.5)) = 1
        _MainTex ("Plumage", 2D) = "white" {}
        _Soft ("Soft Feather Light", Float) = 0
    }
    SubShader
    {
        // Wing phase comes from each animal's own transform, so no batching.
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" "RenderPipeline"="UniversalPipeline" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _Brightness;
            float _Soft;
            float4 _MainTex_ST;
        CBUFFER_END

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 color : COLOR;
            // Painted animals only; the rest read the white default.
            float2 uv : TEXCOORD0;
            // x: wing beats per second (radians), y: wingtip travel in metres.
            float2 flap : TEXCOORD1;
        };

        float3 WildlifeWorldPosition(Attributes v)
        {
            float3 local = v.positionOS.xyz;
            float3 origin = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
            float phase = dot(origin, float3(1.7, .3, 2.9));
            // Vertex alpha marks the wing: 0 at the body, 1 at the tip.
            // Animals that never flap (travel 0) use it for gloss instead.
            local.y += sin(_Time.y * v.flap.x + phase) * v.flap.y * v.color.a;
            return TransformObjectToWorld(local);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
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
                o.positionWS = WildlifeWorldPosition(v);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                o.color.rgb = SRGBToLinear(max(v.color.rgb, 0));
                #endif
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = dot(i.normalWS, i.normalWS) > 1e-8 ? normalize(i.normalWS) : float3(0, 1, 0);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 sunColor = sun.color * sun.shadowAttenuation;
                float3 albedo = i.color.rgb * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                float3 light;
                float3 extra = 0;
                if (_Soft > .5)
                {
                    // Feathers: the sun wraps softly round the body, the sky
                    // lights the back and the belly sits in its own soft shade,
                    // like the meadow round it.
                    float ndl = dot(n, sun.direction);
                    float wrap = saturate((ndl + .4) / 1.4);
                    light = SampleSH(n) + wrap * wrap * sunColor;
                    // Plumage scatters a little light at its outline; the eye
                    // and the bill (gloss in vertex alpha) catch one small glint.
                    float3 toEye = normalize(GetWorldSpaceViewDir(i.positionWS));
                    float rim = pow(1.0 - saturate(abs(dot(n, toEye))), 3.0);
                    extra += albedo * rim * .18 * (SampleSH(float3(0, 1, 0)) + .5 * sunColor);
                    float glint = pow(saturate(dot(n, normalize(sun.direction + toEye))), 40.0);
                    extra += i.color.a * glint * .45 * sunColor;
                }
                else
                {
                    // Thin wings and flat props: lit from either side.
                    light = SampleSH(n) + abs(dot(n, sun.direction)) * sunColor;
                }
                half4 pixel = half4((albedo * light + extra) * _Brightness, 1);
                pixel.rgb = MixFog(pixel.rgb, i.fogFactor);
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

            float4 vert(Attributes v) : SV_POSITION
            {
                float3 world = WildlifeWorldPosition(v);
                float3 normal = TransformObjectToWorldNormal(v.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, normal, _LightDirection)));
            }

            half4 frag() : SV_Target { return 0; }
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

            float4 vert(Attributes v) : SV_POSITION
            {
                return TransformWorldToHClip(WildlifeWorldPosition(v));
            }

            half frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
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
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(WildlifeWorldPosition(v));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(dot(i.normalWS, i.normalWS) > 1e-8 ? normalize(i.normalWS) : float3(0, 1, 0), 0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
