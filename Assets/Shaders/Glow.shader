Shader "FruitTree/Glow"
{
    // Soft camera-facing lights animated entirely on the GPU, such as fireflies
    // (additive). The blend is a property so other soft lights can use premultiplied alpha.
    Properties
    {
        _Color ("Glow Color", Color) = (0.86,1,0.42,1)
        _Intensity ("Intensity", Range(0,1)) = 0
        _Size ("Size (width, height)", Vector) = (0.13,0.13,0,0)
        _Drift ("Drift", Float) = 0.3
        _Speed ("Speed", Float) = 1
        _Blink ("Blink", Range(0,1)) = 1
        _Core ("Bright Core", Range(0,1)) = 1
        _Halo ("Halo Falloff", Float) = 4
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        Cull Off
        Blend [_SrcBlend] [_DstBlend]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color;
            float4 _Size;
            float _Intensity, _Drift, _Speed, _Blink, _Core, _Halo;
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR; // r: phase, g: share of the swarm shown, b: pace
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float glow : TEXCOORD1;
            };
            v2f vert(appdata v)
            {
                v2f o;
                float t = _Time.y * lerp(.18, .34, v.color.b) * _Speed + v.color.r * 37.0;
                float3 wander = float3(sin(t * 1.3) + sin(t * .47 + 2.1) * .6,
                    sin(t * .9 + 1.7) * .45,
                    cos(t * 1.1) + sin(t * .61 + .4) * .6) * _Drift;
                float3 center = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1)).xyz + wander;
                float2 corner = v.uv - .5;
                float3 world = center + (UNITY_MATRIX_V[0].xyz * corner.x * _Size.x +
                    UNITY_MATRIX_V[1].xyz * corner.y * _Size.y);
                o.pos = UnityWorldToClipPos(world);
                // Lights past the current intensity collapse and draw nothing.
                o.pos *= step(v.color.g, _Intensity);
                // Slow, uneven flashes with long dark gaps, like real fireflies.
                float cycle = frac(_Time.y * lerp(.11, .19, v.color.b) + v.color.r);
                float flash = smoothstep(0, .1, cycle) * (1 - smoothstep(.35, .7, cycle));
                o.glow = lerp(1, .18 + .82 * flash, _Blink) * _Intensity;
                // A light drifting up to the lens fades instead of filling the screen.
                o.glow *= saturate((distance(center, _WorldSpaceCameraPos) - .7) / .9);
                o.uv = corner * 2;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float r2 = dot(i.uv, i.uv);
                float shape = (exp(-r2 * 22.0) * _Core + exp(-r2 * _Halo) * .5) * saturate(1 - r2);
                float a = shape * i.glow * _Color.a;
                return fixed4(_Color.rgb * a, a);
            }
            ENDCG
        }
    }
}
