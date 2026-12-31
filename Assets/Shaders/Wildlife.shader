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
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            float _Brightness;
            float _Soft;
            sampler2D _MainTex;
            float3 _WeatherDim;
            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 color : COLOR;
                // Painted animals only; the rest read the white default.
                float2 uv : TEXCOORD0;
                // x: wing beats per second (radians), y: wingtip travel in metres.
                float2 flap : TEXCOORD1;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float3 normal : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };
            v2f vert(appdata v)
            {
                v2f o;
                float3 local = v.vertex.xyz;
                float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13,
                    unity_ObjectToWorld._m23);
                float phase = dot(origin, float3(1.7, .3, 2.9));
                // Vertex alpha marks the wing: 0 at the body, 1 at the tip.
                // Animals that never flap (travel 0) use it for gloss instead.
                local.y += sin(_Time.y * v.flap.x + phase) * v.flap.y * v.color.a;
                o.pos = UnityObjectToClipPos(float4(local, 1));
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.uv = v.uv;
                o.worldPos = mul(unity_ObjectToWorld, float4(local, 1)).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 sun = normalize(_WorldSpaceLightPos0.xyz);
                float3 albedo = i.color.rgb * tex2D(_MainTex, i.uv).rgb;
                float3 light;
                float3 extra = 0;
                if (_Soft > .5)
                {
                    // Feathers: the sun wraps softly round the body, the sky
                    // lights the back and the belly sits in its own soft shade,
                    // like the meadow round it. Warm where the sun reaches.
                    float ndl = dot(n, sun);
                    float wrap = saturate((ndl + .4) / 1.4);
                    float sky = lerp(.47, .63, saturate(n.y * .5 + .5));
                    light = sky * float3(.9, .96, 1.06) +
                        wrap * wrap * .38 * _LightColor0.rgb * float3(1.04, 1.0, .9);
                    // Plumage scatters a little light at its outline; the eye
                    // and the bill (gloss in vertex alpha) catch one small glint.
                    float3 toEye = normalize(_WorldSpaceCameraPos - i.worldPos);
                    float rim = pow(1.0 - saturate(abs(dot(n, toEye))), 3.0);
                    extra += albedo * rim * .22 * (.5 + .5 * _LightColor0.rgb);
                    float glint = pow(saturate(dot(n, normalize(sun + toEye))), 40.0);
                    extra += i.color.a * glint * .6 * _LightColor0.rgb;
                }
                else
                {
                    float facing = abs(dot(n, sun));
                    light = .55 + .45 * facing * _LightColor0.rgb;
                }
                fixed4 pixel = fixed4((albedo * light + extra) * _Brightness * (1.0 - _WeatherDim), 1);
                UNITY_APPLY_FOG(i.fogCoord, pixel);
                return pixel;
            }
            ENDCG
        }
    }
}
