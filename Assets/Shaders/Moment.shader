Shader "FruitTree/Moment"
{
    // Unlit light for rare sky moments: a rainbow (alpha blended) and a falling
    // star (additive). Colour and opacity come from the mesh. Where uv.x is 1,
    // uv.y running across a strip softens its edges; uv.x 0 leaves them hard.
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Intensity ("Intensity", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 10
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
            float _Intensity;
            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                o.color.rgb = GammaToLinearSpace(v.color.rgb);
                #endif
                o.color *= _Color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float across = 1.0 - abs(i.uv.y * 2.0 - 1.0);
                float soft = lerp(1.0, across * across, i.uv.x);
                fixed4 c = i.color;
                c.a *= soft * _Intensity;
                return c;
            }
            ENDCG
        }
    }
}
