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
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 120
        Cull [_Cull]
        Blend [_SrcBlend] [_DstBlend]
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            fixed4 _Color;
            float _Wind;
            float _AmbientLight;
            float _LeafTranslucency;
            float _AlphaCutoff;
            float _GroundFade;
            float _NeutralVertex;
            // Meadow flowers keep their atlas UVs free: how far each vertex bends
            // in the wind comes from the vertex colour's alpha instead of uv.y.
            float _SwayFromAlpha;
            // Global from the weather: 0 calm, up to ~3 in a storm. Unset = calm.
            float _WindGust;
            // Global weather dimming; deliberately not a material property.
            float3 _WeatherDim;
            // Up to four recent picks: xyz world point, w seconds since the pick.
            // The branch, freed of the fruit's weight, springs up and settles.
            float _PickSpringAmount;
            float _PickSpringActive;
            // Global "magic" look, 0 (unset) to 1: warm sunlight, cool shade,
            // a golden rim where light comes through the leaves, a little more colour.
            float _MagicLook;
            float4 _PickSprings[4];
            sampler2D _MainTex;
            float4 _MainTex_ST;
            struct appdata
            {
                float4 vertex: POSITION;
                float3 normal: NORMAL;
                float4 color: COLOR;
                float2 uv: TEXCOORD0;
            };
            struct v2f
            {
                float4 pos: SV_POSITION;
                fixed4 color: COLOR;
                float3 normal: TEXCOORD0;
                float2 uv: TEXCOORD1;
                UNITY_FOG_COORDS(2)
                float3 worldPos: TEXCOORD3;
            };
            v2f vert(appdata v)
            {
                v2f o;
                float3 local = v.vertex.xyz;
                float gust = sin(_Time.y * 1.1 + local.x * 3.7 + local.z * 2.6) * 0.6 +
                             sin(_Time.y * 1.9 + local.y * 3.3) * 0.4;
                // Hold stems still while leaf tips gently bend in the breeze.
                float bend = _SwayFromAlpha > .5 ? saturate(v.color.a) : saturate(v.uv.y);
                local.xz += gust * _Wind * (1.0 + _WindGust) * bend;
                if (_PickSpringActive > 0.5 && _PickSpringAmount > 0.5)
                {
                    float3 world = mul(unity_ObjectToWorld, float4(local, 1)).xyz;
                    float lift = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        float age = _PickSprings[k].w;
                        float near = saturate(1.0 - distance(world, _PickSprings[k].xyz) / 0.42);
                        float settle = step(0.0, age) * step(age, 1.6) * exp(-age * 4.2);
                        lift += sin(age * 16.0) * settle * near * near;
                    }
                    local += mul((float3x3)unity_WorldToObject, float3(0, lift * 0.032, 0));
                }
                o.pos = UnityObjectToClipPos(float4(local,1));
                o.normal = UnityObjectToWorldNormal(v.normal);
                // Photo ground keeps the baked light and shade but not the green hue.
                float4 vertexColor = v.color;
                if (_NeutralVertex > .5)
                    vertexColor.rgb = dot(v.color.rgb, float3(.3, .59, .11)) / .47;
                o.color = vertexColor * _Color;
                o.worldPos = mul(unity_ObjectToWorld, float4(local, 1)).xyz;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 sun = normalize(_WorldSpaceLightPos0.xyz);
                float facing = dot(n, sun);
                float diffuse = saturate(facing);
                // Leaf cards are rendered on both sides, but their mesh
                // normals point in only one direction. Use a gentle diffuse
                // response on the reverse side so half the crown does not
                // become a uniformly dark silhouette. Non-leaf materials
                // have _LeafTranslucency = 0 and retain their original light.
                float reverseDiffuse = saturate(-facing);
                float leaf = step(.001, _LeafTranslucency);
                // Leaves: their normals bend out of the crown and the clump, so
                // a soft, wrapped light rounds every clump like a painted puff,
                // lit on its sunny side and deep green underneath and inside.
                float wrapped = saturate((facing + .45) / 1.45);
                float leafLight = lerp(max(diffuse, reverseDiffuse * _LeafTranslucency),
                    wrapped * wrapped, leaf);
                float light = _AmbientLight + (1.0 - _AmbientLight) *
                    saturate(leafLight);
                fixed4 tex = tex2D(_MainTex, i.uv);
                // Optional cutout foliage texture; zero leaves all other
                // opaque wood, grass and scenery materials unchanged.
                clip(tex.a - _AlphaCutoff);
                float3 albedo = tex.rgb * i.color.rgb;
                float3 extra = 0;
                if (leaf > .5)
                {
                    float3 toEyeLeaf = normalize(_WorldSpaceCameraPos - i.worldPos);
                    // A broad sheen on the sunny side of each clump: glossy
                    // leaves, one soft patch per clump, never a glint per leaf.
                    float sheen = pow(saturate(dot(n, normalize(sun + toEyeLeaf))), 6.0);
                    extra += (albedo * .5 + float3(.05, .06, .03)) * sheen * .32;
                    // With the sun behind the crown, light shines through the
                    // leaves turned away from it: a warm glow, as at sunrise.
                    float through = pow(saturate(dot(-toEyeLeaf, sun)), 3.0) * saturate(.6 - facing);
                    extra += albedo * float3(.95, .85, .35) * through * .55;
                }
                fixed4 pixel = fixed4((albedo * light + extra) * (1.0 - _WeatherDim), 1);
                if (_MagicLook > .001)
                {
                    // Warm where the sun reaches, cool in the shade.
                    float3 lit = _AmbientLight * float3(.84, .93, 1.1) +
                        (1.0 - _AmbientLight) * saturate(leafLight) * float3(1.2, 1.02, .76);
                    float3 dimmed = albedo * (1.0 - _WeatherDim);
                    float3 magic = dimmed * lit + extra * (1.0 - _WeatherDim);
                    // A faint gold edge, mostly with the sun behind. Kept narrow
                    // and weak: thousands of edge-on leaf cards each catching a
                    // bright rim read as glitter all over the crown.
                    float3 toEye = normalize(_WorldSpaceCameraPos - i.worldPos);
                    float edge = pow(saturate(1.0 - abs(dot(n, toEye))), 3.0);
                    float behind = saturate(dot(-toEye, sun) * .5 + .5);
                    magic += float3(1.0, .8, .45) * edge * (.2 + .8 * behind * behind) *
                        lerp(.08, .3, leaf) * (dimmed + .05);
                    // Softer, lighter shadows and richer colour, as in a picture
                    // book; the night keeps most of its darkness.
                    float night = dot(_WeatherDim, float3(.333, .333, .333));
                    magic = lerp(magic, sqrt(max(magic, 0.0)), .1 * saturate(1.0 - night * 1.5));
                    float luma = dot(magic, float3(.3, .59, .11));
                    magic = lerp(luma.xxx, magic, 1.15) * 1.04;
                    pixel.rgb = lerp(pixel.rgb, magic, _MagicLook);
                }
                UNITY_APPLY_FOG(i.fogCoord, pixel);
                // Beyond the player's orbit the ground melts into the 360 photo.
                if (_GroundFade > .5)
                    pixel.a = 1.0 - smoothstep(9.0, 22.0, length(i.worldPos.xz));
                return pixel;
            }
            ENDCG
        }
    }
    Fallback "Diffuse"
}
