Shader "FruitTree/SoftSky"
{
    Properties
    {
        _Horizon ("Horizon", Color) = (0.88,0.94,0.95,1)
        _Zenith ("Upper Sky", Color) = (0.43,0.68,0.86,1)
        _HazeStrength ("Horizon Atmosphere", Range(0,1)) = 0.35
        _WeatherTint ("Weather Light", Color) = (1,1,1,1)
        _WeatherVeil ("Weather Veil", Range(0,1)) = 0
        _Overcast ("Overcast", Range(0,1)) = 0
        // Painted backdrop: soft clouds and up to three distant silhouettes
        // (hills, tree lines, peaks, roofs), all drawn here from one small
        // tiling noise texture, so no photograph is needed.
        _Painted ("Painted Backdrop", Range(0,1)) = 0
        [NoScaleOffset] _PaintNoise ("Paint Noise (tiling)", 2D) = "gray" {}
        _CloudLit ("Cloud Light", Color) = (1,1,1,1)
        _CloudShade ("Cloud Shade", Color) = (0.8,0.86,0.95,1)
        _Clouds ("Clouds: cover, softness, scale, drift", Vector) = (0.4,0.12,0.35,0.004)
        _LandTop ("Highest Silhouette", Float) = 0
        _FarColor ("Far Land", Color) = (0.62,0.78,0.8,0)
        _FarShape ("Far: base, height, waves, peaks", Vector) = (0,0,12,0)
        _FarCrowns ("Far: crowns, height, width, gaps", Vector) = (0,0,1,0)
        _FarExtra ("Far: roofs, roof height, snow line, mist", Vector) = (0,0,0,0.6)
        _FarForm ("Far: pointed, pillar", Vector) = (0,0,0,0)
        _MidColor ("Middle Land", Color) = (0.5,0.68,0.55,0)
        _MidShape ("Middle: base, height, waves, peaks", Vector) = (0,0,12,0)
        _MidCrowns ("Middle: crowns, height, width, gaps", Vector) = (0,0,1,0)
        _MidExtra ("Middle: roofs, roof height, snow line, mist", Vector) = (0,0,0,0.5)
        _MidForm ("Middle: pointed, pillar", Vector) = (0,0,0,0)
        _NearColor ("Near Land", Color) = (0.4,0.6,0.45,0)
        _NearShape ("Near: base, height, waves, peaks", Vector) = (0,0,12,0)
        _NearCrowns ("Near: crowns, height, width, gaps", Vector) = (0,0,1,0)
        _NearExtra ("Near: roofs, roof height, snow line, mist", Vector) = (0,0,0,0.4)
        _NearForm ("Near: pointed, pillar", Vector) = (0,0,0,0)
        _SnowColor ("Snow", Color) = (0.96,0.97,1,1)
        _Water ("Lake Below The Horizon", Range(0,1)) = 0
    }
    SubShader
    {
        // Drawn after every opaque object, like Unity's own skybox: the sky sits
        // on the far plane, so the depth test skips every pixel the tree and
        // the ground already cover, and the painted clouds and hills are only
        // worked out where the sky really shows. Drawn first, it was shaded
        // over the whole screen every frame and then painted over.
        Tags { "Queue"="AlphaTest+51" "RenderType"="Opaque" }
        Cull Front ZWrite Off ZTest LEqual
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float4 _Horizon;
            float4 _Zenith;
            float _HazeStrength;
            float4 _WeatherTint;
            float _WeatherVeil;
            float _Overcast;
            float _Painted;
            sampler2D _PaintNoise;
            float4 _CloudLit, _CloudShade, _Clouds;
            float _LandTop;
            float4 _FarColor, _FarShape, _FarCrowns, _FarExtra, _FarForm;
            float4 _MidColor, _MidShape, _MidCrowns, _MidExtra, _MidForm;
            float4 _NearColor, _NearShape, _NearCrowns, _NearExtra, _NearForm;
            float4 _SnowColor;
            float _Water;
            // Globals for the "magic" look (unset = 0 = off): how much of it,
            // and the direction towards the sun with how bright it shines in w.
            float _MagicLook;
            float4 _MagicSunDir;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos: SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert(appdata v)
            {
                v2f o;
                // Render the sky sphere centered on the viewer, while the
                // look-up direction stays fixed in world space: no parallax
                // while orbiting or zooming, and no sky wall to approach.
                float3 worldDirection = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                float3 cameraCentered = _WorldSpaceCameraPos + worldDirection;
                o.pos = mul(UNITY_MATRIX_VP, float4(cameraCentered, 1.0));
                // Sky stays at the far plane in conventional and reversed-Z
                // rendering, behind all gameplay geometry.
                #if defined(UNITY_REVERSED_Z)
                    o.pos.z = 0.001 * o.pos.w;
                #else
                    o.pos.z = 0.999 * o.pos.w;
                #endif
                o.dir = normalize(worldDirection);
                return o;
            }

            float Hash11(float p)
            {
                p = frac(p * .1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            // Value noise around the horizon whose lattice wraps every
            // `period` cells, so a whole number of waves joins seamlessly.
            float WrapNoise(float x, float period, float seed)
            {
                float i = floor(x);
                float f = x - i;
                float i0 = i - period * floor(i / period);
                float i1 = i0 + 1.0;
                i1 -= period * floor(i1 / period);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(Hash11(i0 + seed), Hash11(i1 + seed), f);
            }

            float Ridgeline(float u, float waves, float seed)
            {
                float sum = 0.0, weight = .5, total = 0.0, period = waves;
                for (int k = 0; k < 4; k++)
                {
                    sum += WrapNoise(u * period, period, seed + k * 19.0) * weight;
                    total += weight;
                    weight *= .5;
                    period *= 2.0;
                }
                return sum / total;
            }

            // One rounded crown per cell; the neighbour is checked too so
            // crowns wider than their cell overlap like a real tree line.
            float Crown(float cell, float index, float count, float4 crowns, float4 form, float seed)
            {
                float wrapped = index - count * floor(index / count);
                // Pillars (karst) vary more in height than tree crowns.
                float size = lerp(.55, .3, form.y) + lerp(.45, .7, form.y) * Hash11(wrapped * 1.37 + seed);
                float s = abs(cell - index - .5) / max(crowns.z, .05) * 2.0;
                // Round by default; pillars get steep sides and flat tops,
                // pointed crowns (firs) a straight taper.
                float dome = sqrt(saturate(1.0 - pow(min(s, 1.0), 2.0 + 6.0 * form.y)));
                return size * lerp(dome, saturate(1.0 - s), form.x);
            }

            float LandHeight(float u, float4 shape, float4 crowns, float4 extra, float4 form, float seed)
            {
                float n = Ridgeline(u, shape.z, seed);
                float ridge = 1.0 - abs(n * 2.0 - 1.0);
                float h = shape.x + shape.y * lerp(n, ridge * ridge, shape.w);
                if (crowns.y > 0.0)
                {
                    float cell = u * crowns.x;
                    float index = floor(cell);
                    float side = frac(cell) < .5 ? -1.0 : 1.0;
                    float crown = max(Crown(cell, index, crowns.x, crowns, form, seed),
                        Crown(cell, index + side, crowns.x, crowns, form, seed));
                    // Gaps: crowns come in clumps with open ground between.
                    float groups = max(1.0, floor(crowns.x * .125));
                    float clump = WrapNoise(u * groups, groups, seed + 5.0);
                    h += crowns.y * crown * smoothstep(crowns.w - .1, crowns.w + .1, clump);
                }
                if (extra.y > 0.0)
                {
                    // Flat roofs: one height per block, some lots left low.
                    float block = floor(u * extra.x);
                    float r = Hash11(block * 2.71 + seed);
                    h += extra.y * (r > .22 ? .3 + .7 * r : .08);
                }
                return h;
            }

            float3 PaintLand(float3 sky, float y, float u, float aa, float4 color,
                float4 shape, float4 crowns, float4 extra, float4 form, float seed, float3 light)
            {
                if (color.a <= 0.0) return sky;
                float h = LandHeight(u, shape, crowns, extra, form, seed);
                float cover = saturate((h - y) / aa + .5);
                // Beside a lake the land stops at the water's edge.
                cover *= 1.0 - _Water * (1.0 - smoothstep(-.004, 0.0, y));
                if (cover <= 0.0) return sky;
                // Brush strokes: long and level on hills, upright on pillars.
                float2 stroke = lerp(float2(u * 16.0, y * 14.0), float2(u * 110.0, y * 2.5), form.y);
                float brush = tex2Dlod(_PaintNoise, float4(stroke + seed, 0, 1)).g;
                float3 land = color.rgb * (.93 + .14 * brush);
                if (extra.y > 0.0)
                {
                    // Each building its own shade of pale stone.
                    land *= .9 + .2 * Hash11(floor(u * extra.x) * 5.13 + seed);
                }
                // Sky light catches the top edge of every silhouette.
                land = lerp(land, land * 1.1 + .035, saturate(1.0 - (h - y) / .007) * .55);
                if (extra.z > 0.0)
                {
                    float snowAt = shape.x + shape.y * extra.z;
                    land = lerp(land, _SnowColor.rgb,
                        smoothstep(snowAt - .006, snowAt + .006, y + (brush - .5) * .03));
                }
                land *= light;
                // Mist lies in the valleys (extra.w), and every layer rises out
                // of the ground mist: fog-coloured where the fogged 3D ground
                // ends, a little below the horizon, so the two meet seamlessly.
                float valley = 1.0 - saturate((y - shape.x) / max(h - shape.x, .004));
                float groundMist = 1.0 - smoothstep(-.058, -.03 + .03 * extra.w, y);
                land = lerp(land, unity_FogColor.rgb, max(extra.w * valley * valley, groundMist));
                return lerp(sky, land, cover * color.a);
            }

            float CloudDensity(float2 uv)
            {
                return tex2D(_PaintNoise, uv).r * .65 + tex2D(_PaintNoise, uv * 2.3 + .37).g * .35;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float y = dir.y;
                float h = saturate(y * .65 + .45);
                h = h * h * (3 - 2 * h);
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, h);
                // Soft atmospheric scattering close to the horizon.
                float horizonBand = exp2(-abs(y) * 17.0);
                float3 hazeColor = lerp(_Horizon.rgb, float3(1, 1, 1), .16);
                sky = lerp(sky, hazeColor, saturate(horizonBand * _HazeStrength));
                float3 light = _WeatherTint.rgb;
                sky *= light;

                if (_Painted > .5)
                {
                    // Painted clouds on a flat layer overhead, drifting slowly:
                    // light tops, soft blue-grey undersides, gone near the horizon.
                    float2 plane = dir.xz / max(y + .3, .02);
                    float2 uv = plane * _Clouds.z + _Time.y * _Clouds.w * float2(1.0, .35);
                    float2 outward = normalize(dir.xz + 1e-4) * .05;
                    float density = CloudDensity(uv);
                    float below = CloudDensity(uv + outward);
                    float start = 1.0 - saturate(_Clouds.x + _Overcast * .4);
                    float cloud = smoothstep(start, start + _Clouds.y, density) *
                        smoothstep(.0, .1, y);
                    float3 cloudColor = lerp(_CloudShade.rgb, _CloudLit.rgb,
                        saturate(.55 + (below - density) * 8.0));
                    // Thin edges take on the sky; the body is solid paint.
                    cloudColor = lerp(sky / max(light, .001), cloudColor,
                        smoothstep(start, start + _Clouds.y * 2.5, density) * .35 + .65);
                    cloudColor = lerp(cloudColor, _CloudShade.rgb * .95, _Overcast * .5);
                    sky = lerp(sky, cloudColor * light, cloud);

                    // Below the horizon the sky becomes the scene's mist, so
                    // the fogged 3D ground meets it without an edge.
                    sky = lerp(sky, unity_FogColor.rgb, 1.0 - smoothstep(-.03, .015, y));
                    float u = atan2(dir.z, dir.x) * (0.5 / UNITY_PI) + .5;
                    if (_Water > 0.0 && y < .002)
                    {
                        // A calm lake: the sky's colour in long soft ripples.
                        float ripple = tex2Dlod(_PaintNoise,
                            float4(u * 24.0, y * 70.0 + _Time.y * .01, 0, 1)).g;
                        float3 reflection = lerp(_Horizon.rgb, _Zenith.rgb,
                            saturate(.65 - y * 8.0)) * light;
                        float3 water = reflection * (.8 + .16 * ripple);
                        // The far shore and its trees mirrored just below the horizon.
                        water = lerp(water, _MidColor.rgb * light * .85,
                            .55 * smoothstep(-.014, -.002, y));
                        // Only the nearest water, at the misty shore, pales.
                        water = lerp(water, unity_FogColor.rgb, 1.0 - smoothstep(-.07, -.045, y));
                        sky = lerp(sky, water, _Water * smoothstep(.002, -.004, y));
                    }
                    float aa = max(fwidth(y) * 2.0, .0004);
                    if (y < _LandTop)
                    {
                        sky = PaintLand(sky, y, u, aa, _FarColor, _FarShape, _FarCrowns,
                            _FarExtra, _FarForm, 3.1, light);
                        sky = PaintLand(sky, y, u, aa, _MidColor, _MidShape, _MidCrowns,
                            _MidExtra, _MidForm, 7.3, light);
                        sky = PaintLand(sky, y, u, aa, _NearColor, _NearShape, _NearCrowns,
                            _NearExtra, _NearForm, 11.9, light);
                    }
                }
                // Weather veil (mist most of all): the distance dissolves into
                // the scene's pale fog colour, fully at the horizon and about
                // half way up the sky, so a misty day reads at a glance.
                float veilShape = .5 + .5 * exp(-abs(y) * 3.0);
                sky = lerp(sky, unity_FogColor.rgb, saturate(_WeatherVeil * veilShape));
                // Magic: a soft warm glow on the side of the sky the sun is on.
                float towardSun = saturate(dot(dir, _MagicSunDir.xyz));
                sky += float3(1.0, .84, .58) * light *
                    (pow(towardSun, 5.0) * .16 + pow(towardSun, 48.0) * .2) * _MagicLook * _MagicSunDir.w;
                return float4(sky, 1.0);
            }
            ENDCG
        }
    }
}
