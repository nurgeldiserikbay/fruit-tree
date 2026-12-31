// Film light over the finished picture (CinematicLight), before the menus.
// The glow is a soft-focus filter: bright sky and a low sun spread a little
// light over the leaves at their edges, as on a film camera; it is added with
// a screen blend, so nothing ever burns past white and no small spark flares.
// The grade calms neon greens, gives the picture a gentle S-curve, and tints
// shade slightly cool and light slightly warm.
Shader "Hidden/FruitTree/Cinematic"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;
    sampler2D _BloomBase;
    // x: threshold minus knee, y: twice the knee, z: 0.25 / knee, w: threshold (linear light)
    half4 _Curve;
    // x: glow, y: saturation, z: S-curve, w: how much saturated greens calm down
    half4 _Look;
    // x: how far the glow spreads (0 tight, 1 wide)
    half4 _Spread;
    half4 _Shade;
    half4 _Light;

    struct v2f
    {
        float4 pos : SV_POSITION;
        float2 uv : TEXCOORD0;
    };

    v2f vert(appdata_img v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord;
        return o;
    }

    // The picture is stored gamma-encoded; light adds up in linear terms.
    // Squaring is close to the display curve and exactly undone by sqrt.
    half3 ToLinear(half3 c) { return c * c; }
    half3 ToGamma(half3 c) { return sqrt(c); }

    half3 Bright(half3 c)
    {
        half peak = max(c.r, max(c.g, c.b));
        half knee = clamp(peak - _Curve.x, 0.0, _Curve.y);
        knee = _Curve.z * knee * knee;
        return c * (max(knee, peak - _Curve.w) / max(peak, 1e-4));
    }

    // A quarter-size copy of only the bright light. The four bilinear taps
    // average a whole 4x4 block, so one bright pixel between leaves cannot
    // flicker on its own as the view turns.
    half4 FragPrefilter(v2f i) : SV_Target
    {
        float2 d = _MainTex_TexelSize.xy;
        half3 c = ToLinear(tex2D(_MainTex, i.uv + d * float2(-1.0, -1.0)).rgb);
        c += ToLinear(tex2D(_MainTex, i.uv + d * float2(1.0, -1.0)).rgb);
        c += ToLinear(tex2D(_MainTex, i.uv + d * float2(-1.0, 1.0)).rgb);
        c += ToLinear(tex2D(_MainTex, i.uv + d * float2(1.0, 1.0)).rgb);
        return half4(Bright(c * 0.25), 1.0);
    }

    // Half size again (dual filter: five taps).
    half4 FragDown(v2f i) : SV_Target
    {
        float2 d = _MainTex_TexelSize.xy;
        half3 s = tex2D(_MainTex, i.uv).rgb * 4.0;
        s += tex2D(_MainTex, i.uv - d).rgb;
        s += tex2D(_MainTex, i.uv + d).rgb;
        s += tex2D(_MainTex, i.uv + float2(d.x, -d.y)).rgb;
        s += tex2D(_MainTex, i.uv - float2(d.x, -d.y)).rgb;
        return half4(s * 0.125, 1.0);
    }

    // Back up one size with a soft tent, mixed with that size's own copy:
    // the wider the spread, the more of the broad, soft halo.
    half4 FragUp(v2f i) : SV_Target
    {
        float2 d = _MainTex_TexelSize.xy * 0.5;
        half3 s = tex2D(_MainTex, i.uv + float2(-d.x * 2.0, 0.0)).rgb;
        s += tex2D(_MainTex, i.uv + float2(-d.x, d.y)).rgb * 2.0;
        s += tex2D(_MainTex, i.uv + float2(0.0, d.y * 2.0)).rgb;
        s += tex2D(_MainTex, i.uv + float2(d.x, d.y)).rgb * 2.0;
        s += tex2D(_MainTex, i.uv + float2(d.x * 2.0, 0.0)).rgb;
        s += tex2D(_MainTex, i.uv + float2(d.x, -d.y)).rgb * 2.0;
        s += tex2D(_MainTex, i.uv + float2(0.0, -d.y * 2.0)).rgb;
        s += tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb * 2.0;
        half3 wide = s / 12.0;
        half3 tight = tex2D(_BloomBase, i.uv).rgb;
        return half4(lerp(tight, wide, _Spread.x), 1.0);
    }

    half3 Grade(half3 c)
    {
        half luma = dot(c, half3(0.299, 0.587, 0.114));
        // Neon greens read as a game; film keeps foliage softer.
        half green = saturate((c.g - max(c.r, c.b)) * 3.0);
        c = luma + (c - luma) * (_Look.y - _Look.w * green);
        c = saturate(c);
        // A gentle S-curve: deeper shade inside the crown, softer highlights,
        // and never a clipped end.
        c = lerp(c, c * c * (3.0 - 2.0 * c), _Look.z);
        c *= lerp(_Shade.rgb, _Light.rgb, smoothstep(0.05, 0.85, luma));
        return c;
    }

    // Less than one step of 8-bit colour, so the long sky gradients do not band.
    half Dither(float2 pixel)
    {
        return (frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715)))) - 0.5) / 255.0;
    }

    half4 FragFilm(v2f i) : SV_Target
    {
        half3 c = tex2D(_MainTex, i.uv).rgb;
        half3 glow = saturate(tex2D(_BloomTex, i.uv).rgb * _Look.x);
        c = ToGamma(1.0 - (1.0 - ToLinear(c)) * (1.0 - glow));
        c = Grade(c);
        return half4(saturate(c + Dither(i.pos.xy)), 1.0);
    }

    half4 FragColour(v2f i) : SV_Target
    {
        half3 c = Grade(tex2D(_MainTex, i.uv).rgb);
        return half4(saturate(c + Dither(i.pos.xy)), 1.0);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // 0: bright light, quarter size
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragPrefilter
            ENDCG
        }

        // 1: half size again
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragDown
            ENDCG
        }

        // 2: back up one size
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragUp
            ENDCG
        }

        // 3: the picture with its glow and grade (full)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragFilm
            ENDCG
        }

        // 4: the grade alone, one pass (phones with less memory)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment FragColour
            ENDCG
        }
    }
    Fallback Off
}
