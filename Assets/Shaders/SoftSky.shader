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
        // Painted backdrop: a bank of far cumulus, soft clouds overhead and up
        // to three distant silhouettes (hills, tree lines, peaks, roofs, karst),
        // all drawn here from one small tiling noise texture, so no photograph
        // is needed.
        _Painted ("Painted Backdrop", Range(0,1)) = 0
        [NoScaleOffset] _PaintNoise ("Paint Noise (tiling)", 2D) = "gray" {}
        _CloudLit ("Cloud Light", Color) = (1,1,1,1)
        _CloudShade ("Cloud Shade", Color) = (0.8,0.86,0.95,1)
        _Clouds ("Clouds: cover, softness, scale, drift", Vector) = (0.4,0.12,0.35,0.004)
        _CloudBank ("Cloud bank: height, towers, cover, base", Vector) = (0,18,0.5,0.012)
        _Aerial ("Air over far, middle, near land", Vector) = (0.42,0.18,0.05,0)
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
        // A realistic strip of far land wrapped round the horizon, drawn in
        // place of the silhouettes above when the theme has one. It holds no
        // sky: the clouds, the hour and the weather stay live around it.
        _BackdropOn ("Backdrop Strip", Range(0,1)) = 0
        [NoScaleOffset] _Backdrop ("Backdrop Strip (wraps sideways)", 2D) = "black" {}
        _BackdropBand ("Strip: foot, height, copies, turn", Vector) = (-0.05,0.18,4,0)
        _BackdropLook ("Strip: air far, air near, mist at the foot", Vector) = (0.22,0.06,0.2,0)
        _BackdropTint ("Strip Tint", Color) = (1,1,1,1)
        // A real photographed sky (Poly Haven pure-sky HDRIs, CC0) in place
        // of the gradient and the painted clouds: two skies of the hour
        // blended, then overcast and mist laid over by the weather. Each
        // panorama holds the sky from 11.25 degrees below the horizon to the
        // zenith and is turned so its sun stands where the scene's sun is.
        _PhotoOn ("Photo Sky", Range(0,1)) = 0
        [NoScaleOffset] _PhotoA ("Photo Sky (hour)", 2D) = "black" {}
        [NoScaleOffset] _PhotoB ("Photo Sky (next hour)", 2D) = "black" {}
        [NoScaleOffset] _PhotoO ("Photo Sky (overcast)", 2D) = "black" {}
        [NoScaleOffset] _PhotoM ("Photo Sky (mist)", 2D) = "black" {}
        _PhotoMix ("Photo: next hour, overcast, mist, lowest elevation", Vector) = (0,0,0,-11.25)
        _PhotoTurn ("Photo turn in turns: hour, next, overcast, mist", Vector) = (0,0,0,0)
        _PhotoTintA ("Photo light (hour)", Vector) = (1,1,1,0)
        _PhotoTintB ("Photo light (next hour)", Vector) = (1,1,1,0)
        _PhotoTintO ("Photo light (overcast)", Vector) = (1,1,1,0)
        _PhotoTintM ("Photo light (mist)", Vector) = (1,1,1,0)
        _PhotoHorizon ("Photo air at the horizon", Vector) = (.7,.75,.8,0)
        _PhotoSun ("Sun disc light", Vector) = (0,0,0,0)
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
            float4 _CloudLit, _CloudShade, _Clouds, _CloudBank, _Aerial;
            float _LandTop;
            float4 _FarColor, _FarShape, _FarCrowns, _FarExtra, _FarForm;
            float4 _MidColor, _MidShape, _MidCrowns, _MidExtra, _MidForm;
            float4 _NearColor, _NearShape, _NearCrowns, _NearExtra, _NearForm;
            float4 _SnowColor;
            float _Water;
            float _BackdropOn;
            sampler2D _Backdrop;
            float4 _BackdropBand, _BackdropLook, _BackdropTint;
            float _PhotoOn;
            sampler2D _PhotoA, _PhotoB, _PhotoO, _PhotoM;
            float4 _PhotoMix, _PhotoTurn, _PhotoTintA, _PhotoTintB, _PhotoTintO, _PhotoTintM;
            float4 _PhotoHorizon, _PhotoSun;
            // Global from the scenery: the direction towards the sun, and in w
            // how strongly it shines (weather and hour). Unset (zero) falls back
            // to a sun high on one side.
            float4 _SkySunDir;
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

            // Sharp ridges: every octave folded into a crest, the broad ones
            // strongest, so peaks stand apart with valleys between (a plain fold of
            // the averaged noise sat near its middle and gave flat-topped walls).
            float Peaks(float u, float waves, float seed)
            {
                float sum = 0.0, weight = 1.0, total = 0.0, period = waves;
                for (int k = 0; k < 4; k++)
                {
                    float crest = 1.0 - abs(WrapNoise(u * period, period, seed + k * 23.0) * 2.0 - 1.0);
                    sum += crest * crest * weight;
                    total += weight;
                    weight *= .45;
                    period *= 2.0;
                }
                return sum / total;
            }

            // The rolling hill line under a layer: soft waves, or sharp ridges
            // with peaks (shape.w).
            float RidgeHeight(float u, float4 shape, float seed)
            {
                float n = Ridgeline(u, shape.z, seed);
                float peaks = shape.w > 0.0 ? Peaks(u, shape.z, seed) : 0.0;
                return shape.x + shape.y * lerp(n, peaks, shape.w);
            }

            // Which way the broad face of a peak turns: the slope of the first,
            // widest crest only, so whole faces light or shade together.
            float FaceSlope(float u, float4 shape, float seed)
            {
                float e = .5 / (shape.z * 8.0);
                float a = 1.0 - abs(WrapNoise((u + e) * shape.z, shape.z, seed) * 2.0 - 1.0);
                float b = 1.0 - abs(WrapNoise((u - e) * shape.z, shape.z, seed) * 2.0 - 1.0);
                return (a * a - b * b) * shape.y / (2.0 * e * 6.2831853);
            }

            // One crown in cell i, nudged off the cell's middle and each its own
            // width and height, so a tree line never repeats. x: height (0-1 of
            // the layer's crown height), y: place across the crown (-1..1).
            float2 Crown(float cell, float i, float count, float4 crowns, float4 form, float seed, float widthScale)
            {
                float wrapped = i - count * floor(i / count);
                float r1 = Hash11(wrapped * 1.37 + seed);
                float r2 = Hash11(wrapped * 2.41 + seed * 1.7);
                float r3 = Hash11(wrapped * 3.73 + seed * .3);
                float centre = i + .5 + (r2 - .5) * .5;
                // Kept under 1.6 cells, so the neighbours checked hold every crown that reaches here.
                float width = clamp(crowns.z * widthScale * (.7 + .6 * r3), .05, 1.6);
                float across = (cell - centre) / width * 2.0;
                float s = abs(across);
                float size = lerp(.55, .35, form.y) + lerp(.45, .65, form.y) * r1;
                // Round crowns; firs taper straight (form.x); towers (form.y:
                // karst, umbrella pines) rise steep with rounded tops out of a
                // wide, flared foot, like bells, never like fingers.
                float dome = sqrt(saturate(1.0 - s * s));
                float cone = saturate(1.0 - s);
                float column = sqrt(saturate(1.0 - pow(saturate(s * 1.15), 3.0)));
                float skirt = saturate(1.0 - s * .5) * .42;
                float shape = lerp(lerp(dome, max(column, skirt), form.y), cone, form.x);
                return float2(size * shape, across);
            }

            // The silhouette's height; also the top of its front row of crowns (the
            // back row shows above it), the place across a building (-1..1), what
            // is there (0 hill, 1 crowns, 2 building) and which building.
            float LandHeight(float u, float4 shape, float4 crowns, float4 extra, float4 form, float seed,
                out float frontTop, out float side, out float kind, out float id)
            {
                float h = RidgeHeight(u, shape, seed);
                frontTop = h;
                side = 0.0; kind = 0.0; id = 0.0;
                if (crowns.y > 0.0)
                {
                    float cell = u * crowns.x;
                    float index = floor(cell);
                    float backCell = cell + .5;
                    float backIndex = floor(backCell);
                    float front = 0.0, back = 0.0;
                    [unroll] for (int k = -1; k <= 1; k++)
                    {
                        front = max(front, Crown(cell, index + k, crowns.x, crowns, form, seed, 1.0).x);
                        // A second, lower row behind, filling between the front crowns.
                        back = max(back, Crown(backCell, backIndex + k, crowns.x, crowns, form, seed + 17.0, .8).x * lerp(.72, .5, form.y));
                    }
                    // Leafy, ragged edges (rocky ones on towers).
                    float rag = (WrapNoise(u * crowns.x * 6.0, crowns.x * 6.0, seed + 9.0) - .5) * lerp(.16, .1, form.y);
                    float crown = max(0.0, max(front, back) + rag * step(.03, max(front, back)));
                    front = max(0.0, front + rag * step(.03, front));
                    // Gaps: crowns come in clumps with open ground between.
                    float groups = max(1.0, floor(crowns.x * .125));
                    float standing = smoothstep(crowns.w - .1, crowns.w + .1, WrapNoise(u * groups, groups, seed + 5.0));
                    frontTop = h + crowns.y * front * standing;
                    h += crowns.y * crown * standing;
                    kind = 1.0;
                }
                if (extra.y > 0.0)
                {
                    // A skyline: each block holds two buildings of their own
                    // width and height; some lots stay low, tall ones step back
                    // near the top and now and then one ends in a slim spire.
                    float x = u * extra.x;
                    float block = floor(x);
                    float local = x - block;
                    float wrapped = block - extra.x * floor(block / extra.x);
                    float split = .3 + .4 * Hash11(wrapped * 3.17 + seed);
                    float right = step(split, local);
                    float across = right > .5 ? (local - split) / (1.0 - split) : local / split;
                    id = wrapped * 2.0 + right;
                    float r = Hash11(id * 2.71 + seed);
                    float centred = abs(across - .5);
                    float top = r > .25 ? .25 + .75 * r : .06;
                    top *= r > .72 && centred > .3 ? .8 : 1.0;
                    top += Hash11(id * 9.13 + seed) > .88 && centred < .05 ? .22 : 0.0;
                    h += extra.y * top;
                    side = across * 2.0 - 1.0;
                    kind = 2.0;
                    frontTop = h;
                }
                return h;
            }

            float3 PaintLand(float3 sky, float y, float u, float aa, float4 color, float4 shape,
                float4 crowns, float4 extra, float4 form, float seed, float3 light, float aerial,
                float sideToSun, float3 air)
            {
                if (color.a <= 0.0) return sky;
                float frontTop, side, kind, id;
                float h = LandHeight(u, shape, crowns, extra, form, seed, frontTop, side, kind, id);
                float cover = saturate((h - y) / aa + .5);
                // Beside a lake the land stops at the water's edge.
                cover *= 1.0 - _Water * (1.0 - smoothstep(-.004, 0.0, y));
                if (cover <= 0.0) return sky;
                // Brush strokes: long and level on hills, upright on towers.
                float2 stroke = lerp(float2(u * 16.0, y * 14.0), float2(u * 110.0, y * 2.5), form.y);
                float brush = tex2Dlod(_PaintNoise, float4(stroke + seed, 0, 1)).g;
                float3 land = color.rgb * (.92 + .16 * brush);
                float below = h - y;
                if (kind > 1.5)
                {
                    // Buildings: each its own pale stone, the side face lit or
                    // shaded by where the sun is, thin dark seams between.
                    land *= .88 + .22 * Hash11(id * 5.13 + seed);
                    land *= lerp(1.0, sideToSun > 0.0 ? 1.07 : .85, step(.4, side));
                    land *= 1.0 - .14 * smoothstep(.86, .98, abs(side));
                }
                else if (kind > .5)
                {
                    // Crowns: deeper into the canopy darker; the back row, where
                    // it shows above the front one, in shade.
                    land *= lerp(1.0, .84, saturate(below / max(crowns.y, .004)));
                    land *= lerp(1.0, .88, saturate((y - frontTop) / aa + .5));
                }
                else if (shape.w > .3)
                {
                    // Peaks: faces turned to the sun light, the others in shade,
                    // strongest just under the crest and fading down the slope.
                    float face = clamp(FaceSlope(u, shape, seed) * 1.5, -1.0, 1.0) * sideToSun;
                    land *= 1.0 - .28 * face * (1.0 - saturate(below / max(shape.y * .7, .004)));
                }
                // Sky light catches the top edge of every silhouette.
                land = lerp(land, land * 1.1 + .035, saturate(1.0 - below / .006) * .5);
                if (extra.z > 0.0)
                {
                    float snowAt = shape.x + shape.y * extra.z;
                    land = lerp(land, _SnowColor.rgb,
                        smoothstep(snowAt - .006, snowAt + .006, y + (brush - .5) * .03));
                }
                land *= light;
                // The further the land, the more it takes on the colour of the air.
                land = lerp(land, air, aerial);
                // Mist lies in the valleys (extra.w), and every layer rises out
                // of the ground mist: fog-coloured where the fogged 3D ground
                // ends, a little below the horizon, so the two meet seamlessly.
                float valley = 1.0 - saturate((y - shape.x) / max(h - shape.x, .004));
                float groundMist = 1.0 - smoothstep(-.058, -.03 + .03 * extra.w, y);
                land = lerp(land, unity_FogColor.rgb, max(extra.w * valley * valley, groundMist));
                return lerp(sky, land, cover * color.a);
            }

            // The realistic strip of far land: lit by the hour and the weather,
            // its far top taking on more of the air than its near foot, which
            // dissolves into the mist the fogged ground ends in.
            float3 PhotoTap(sampler2D tex, float azimuth, float v, float turn, float2 dx, float2 dy)
            {
                return tex2Dgrad(tex, float2(frac(azimuth - turn + .5), v), dx, dy).rgb;
            }

            // The photographed sky in this direction, in the scene's light
            // (the tints carry each panorama's white point, the hour and the
            // weather), with the sun's disc where the scene's sun stands.
            float3 PhotoSky(float3 dir, float3 sunDir)
            {
                // Azimuth in turns, clockwise from +Z like a Unity yaw.
                float azimuth = atan2(dir.x, dir.z) * (0.5 / UNITY_PI);
                float elevation = asin(clamp(dir.y, -1.0, 1.0)) * (180.0 / UNITY_PI);
                float v = saturate((elevation - _PhotoMix.w) / (90.0 - _PhotoMix.w));
                // Mip level from whichever azimuth is continuous here, so the
                // jump behind the view leaves no seam.
                float other = frac(azimuth + 1.0);
                float2 ga = float2(ddx(azimuth), ddy(azimuth));
                float2 gb = float2(ddx(other), ddy(other));
                if (abs(gb.x) + abs(gb.y) < abs(ga.x) + abs(ga.y)) ga = gb;
                float2 dx = float2(ga.x, ddx(v)), dy = float2(ga.y, ddy(v));
                float3 sky = PhotoTap(_PhotoA, azimuth, v, _PhotoTurn.x, dx, dy) * _PhotoTintA.rgb;
                if (_PhotoMix.x > .002)
                    sky = lerp(sky, PhotoTap(_PhotoB, azimuth, v, _PhotoTurn.y, dx, dy) * _PhotoTintB.rgb, _PhotoMix.x);
                if (_PhotoMix.y > .002)
                    sky = lerp(sky, PhotoTap(_PhotoO, azimuth, v, _PhotoTurn.z, dx, dy) * _PhotoTintO.rgb, _PhotoMix.y);
                if (_PhotoMix.z > .002)
                    sky = lerp(sky, PhotoTap(_PhotoM, azimuth, v, _PhotoTurn.w, dx, dy) * _PhotoTintM.rgb, _PhotoMix.z);
                // The disc (about half a degree across) was taken out of the
                // photograph; it is drawn here, exactly where the light comes from.
                sky += _PhotoSun.rgb * smoothstep(.99994, .99998, dot(dir, sunDir));
                return sky;
            }

            // The strips' feet were set for an eye 1.7 m up beside the trunk,
            // where the meadow's far edge, 35 m out, lies just under the horizon.
            // The game camera is higher and off to one side: it sees the edge of
            // the square meadow lower, and nearer or further in each direction,
            // so a strip left where it was floated over a band of bare mist (the
            // sky below the horizon) or was cut off by the fogged meadow. The foot
            // follows the edge in every direction, so the far land stands on the
            // meadow and its misty foot meets the fog. HorizonPhoto.FootFor does the same sum.
            float StripFoot(float eye, float reach)
            {
                return _BackdropBand.x + .05008 - eye / sqrt(eye * eye + reach * reach);
            }

            // How far off the square meadow's edge lies along this flat direction.
            float EdgeReach(float2 look)
            {
                float2 toEdge = (35.0 - _WorldSpaceCameraPos.xz * sign(look)) / max(abs(look), 1e-4);
                return max(min(toEdge.x, toEdge.y), 1.0);
            }

            // How much fog already lies over the meadow's edge here (linear fog by
            // eye depth, as on the 3D ground), so the far land is never clearer
            // than the ground in front of it: on a grey or misty day its foot rises
            // out of the same fog the meadow ends in; on a clear day, a thin haze.
            float EdgeFog(float2 look, float eye, float reach)
            {
                if (unity_FogParams.z == 0.0 && unity_FogParams.w == 0.0) return 0.0;
                float3 forward = -UNITY_MATRIX_V[2].xyz;
                float depth = max(dot(float3(look.x * reach, -eye, look.y * reach), forward), 1.0);
                return 1.0 - saturate(depth * unity_FogParams.z + unity_FogParams.w);
            }

            float3 PaintStrip(float3 sky, float3 dir, float u, float3 light, float3 air)
            {
                float y = dir.y;
                float eye = max(_WorldSpaceCameraPos.y + .055, .1);
                float2 look = normalize(dir.xz + float2(1e-5, 0.0));
                float reach = EdgeReach(look);
                float foot = StripFoot(eye, reach);
                float v = (y - foot) / _BackdropBand.y;
                if (v <= 0.0 || v >= 1.0) return sky;
                // Looking out, u grows to the left: run the strip the other way so it reads unmirrored.
                // No mipmaps (the strip is always seen near 1:1), so the jump in u behind the view is not a seam.
                float x = (1.0 - u) * _BackdropBand.z + _BackdropBand.w;
                float4 strip = tex2Dlod(_Backdrop, float4(x, v, 0.0, 0.0));
                if (strip.a <= 0.0) return sky;
                float3 land = strip.rgb * _BackdropTint.rgb * light;
                land = lerp(land, air, lerp(_BackdropLook.y, _BackdropLook.x, v));
                // A thin haze hides the seam on the meadow's hazy rim; the fog over
                // that rim covers the foot of the land and thins out with height.
                float seam = max(1.0 - smoothstep(0.0, _BackdropLook.z * .35, v), 1.0 - smoothstep(foot - .004, foot + .008, y));
                float fog = EdgeFog(look, eye, reach) * (1.0 - smoothstep(0.0, .45, v));
                land = lerp(land, unity_FogColor.rgb, max(seam, fog));
                return lerp(sky, land, strip.a);
            }

            // One puff of a cumulus tower, an ellipse: keeps the deepest puff's
            // depth (1 in its middle, 0 on its edge) and its outward direction.
            void Puff(float2 p, float2 centre, float2 radius, inout float depth, inout float2 normal)
            {
                float2 q = (p - centre) / radius;
                float d = 1.0 - length(q);
                if (d > depth) { depth = d; normal = q; }
            }

            // Far cumulus standing on the horizon behind the hills: rounded
            // towers of three puffs on flat, cooler bases, lit on the sun's side.
            float3 CloudBank(float3 sky, float u, float y, float sideToSun, float facingSun,
                float3 light, float3 air)
            {
                float count = _CloudBank.y;
                float cell = u * count;
                float index = floor(cell);
                float toAngle = 6.2831853 / count;
                float base = _CloudBank.w;
                float cover = saturate(_CloudBank.z + _Overcast * .35);
                float depth = -1.0;
                float2 normal = float2(0.0, 1.0);
                [unroll] for (int k = -1; k <= 1; k++)
                {
                    float i = index + k;
                    float wrapped = i - count * floor(i / count);
                    if (Hash11(wrapped * 1.73 + 4.1) < cover)
                    {
                        float r2 = Hash11(wrapped * 2.97 + 8.3);
                        float r3 = Hash11(wrapped * 5.11 + 1.7);
                        float r4 = Hash11(wrapped * 7.31 + 2.2);
                        float height = _CloudBank.x * (.45 + .55 * r2);
                        // Wider than tall, and never past the neighbouring cells.
                        float width = min(height * lerp(1.7, 2.8, r3), toAngle * 1.3);
                        float2 p = float2((cell - (i + .5 + (r4 - .5) * .5)) * toAngle, y - base);
                        // A wide, low body with round billows heaped on it, the tallest
                        // off-centre: a cauliflower top, never a smooth pillow.
                        float lean = (r3 - .5) * width * .25;
                        float flip = r4 > .5 ? 1.0 : -1.0;
                        float puff = height * .34;
                        Puff(p, float2(0.0, height * .26), float2(width * .5, height * .28), depth, normal);
                        Puff(p, float2(lean + flip * width * .08, height * .66), float2(puff, puff), depth, normal);
                        Puff(p, float2(lean - flip * width * .2, height * .5), float2(puff * .8, puff * .8), depth, normal);
                        Puff(p, float2(flip * width * .3, height * .4), float2(puff * .62, puff * .62), depth, normal);
                        Puff(p, float2(-flip * width * .36, height * .3), float2(puff * .5, puff * .5), depth, normal);
                    }
                }
                if (depth <= -.5) return sky;
                // Billows: the paint noise wobbles every edge.
                depth += (tex2Dlod(_PaintNoise, float4(u * count * 2.0, y * 16.0, 0, 0)).g - .5) * .3;
                float alpha = smoothstep(0.0, .06, depth) * smoothstep(-.002, .006, y - base);
                if (alpha <= 0.0) return sky;
                float2 n = normalize(normal + float2(0.0, 1e-3));
                float lambert = dot(n, normalize(float2(sideToSun * .9, .6))) * .5 + .5;
                float3 color = lerp(_CloudShade.rgb, _CloudLit.rgb, smoothstep(.3, .85, lambert));
                // Flat, cooler undersides.
                color = lerp(color, _CloudShade.rgb * .93, (1.0 - smoothstep(0.0, .018, y - base)) * .6);
                // Looking towards the sun the towers are backlit: duller bodies, bright rims.
                float toward = saturate(facingSun);
                color *= 1.0 - .14 * toward;
                color += (1.0 - smoothstep(0.0, .2, depth)) * toward * .16;
                color = lerp(color, _CloudShade.rgb * .95, _Overcast * .55);
                // So far away, they take on the colour of the air.
                color = lerp(color * light, air, .28);
                return lerp(sky, color, alpha);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                float y = dir.y;
                float3 light = _WeatherTint.rgb;
                float sunSet = dot(_SkySunDir.xyz, _SkySunDir.xyz);
                float3 sunDir = sunSet > .25 ? normalize(_SkySunDir.xyz) : normalize(float3(.45, .5, .7));
                float sunAmount = sunSet > .25 ? saturate(_SkySunDir.w) : 1.0;

                bool photo = _PhotoOn > .5;
                float3 sky;
                if (photo)
                {
                    sky = PhotoSky(dir, sunDir);
                }
                else
                {
                    // Pale air along the horizon rising quickly into clear blue.
                    float up = saturate(y);
                    float rise = 1.0 - pow(1.0 - up, 3.2);
                    sky = lerp(_Horizon.rgb, _Zenith.rgb, rise);
                    // A thin, soft glow right on the horizon.
                    float horizonBand = exp2(-abs(y) * 30.0);
                    sky = lerp(sky, lerp(_Horizon.rgb, float3(1, 1, 1), .25), saturate(horizonBand * _HazeStrength * .5));
                    // The sun's side of the sky is a little warmer and brighter.
                    float towardSun = saturate(dot(dir, sunDir));
                    sky += float3(1.0, .86, .62) * (pow(towardSun, 8.0) * .07 + pow(towardSun, 64.0) * .1) *
                        sunAmount * sunAmount * (1.0 - .8 * _Overcast);
                    sky *= light;
                }

                if (_Painted > .5)
                {
                    float u = atan2(dir.z, dir.x) * (0.5 / UNITY_PI) + .5;
                    float uSun = atan2(sunDir.z, sunDir.x) * (0.5 / UNITY_PI) + .5;
                    float turn = (uSun - u) * 6.2831853;
                    // > 0: the sun lies towards growing u; 1: looking straight towards it.
                    float sideToSun = sin(turn);
                    float facingSun = cos(turn);
                    // The air the far land fades into: the photograph's own horizon when there is one.
                    float3 air = photo ? _PhotoHorizon.rgb : _Horizon.rgb * light;

                    // The painted clouds only belong to the painted sky.
                    if (!photo)
                    {
                        if (_CloudBank.x > 0.0 && y > _CloudBank.w - .01 && y < _CloudBank.w + _CloudBank.x * 1.05)
                            sky = CloudBank(sky, u, y, sideToSun, facingSun, light, air);

                        // Fair-weather clouds on a flat layer overhead, drifting
                        // slowly: crisp painted shapes, their sunward edges lit and
                        // thick middles a soft blue-grey, gone near the horizon.
                        float2 plane = dir.xz / max(y + .3, .02);
                        float2 uv = plane * _Clouds.z + _Time.y * _Clouds.w * float2(1.0, .35);
                        uv += (tex2D(_PaintNoise, uv * .37 + .21).rg - .5) * .22;
                        float body = tex2D(_PaintNoise, uv).r;
                        float density = body * .62 + tex2D(_PaintNoise, uv * 2.1 + .37).g * .26 +
                            tex2D(_PaintNoise, uv * 4.7 + .71).r * .12;
                        float sunward = tex2D(_PaintNoise, uv + normalize(sunDir.xz + 1e-4) * .045).r;
                        float start = 1.0 - saturate(_Clouds.x + _Overcast * .4);
                        float cloud = smoothstep(start, start + _Clouds.y, density) * smoothstep(.02, .12, y);
                        float thick = smoothstep(start + .04, start + .32, density);
                        float3 cloudColor = lerp(_CloudLit.rgb, _CloudShade.rgb, thick * .55);
                        cloudColor = lerp(cloudColor * .95, cloudColor * 1.04 + .02, saturate(.5 + (body - sunward) * 6.0));
                        // Thin edges take on the sky; the body is solid paint.
                        cloudColor = lerp(sky / max(light, .001), cloudColor,
                            smoothstep(start, start + _Clouds.y * 2.5, density) * .3 + .7);
                        cloudColor = lerp(cloudColor, _CloudShade.rgb * .95, _Overcast * .5);
                        // Low clouds pale into the distance.
                        cloudColor = lerp(cloudColor, _Horizon.rgb, (1.0 - smoothstep(.02, .25, y)) * .35);
                        sky = lerp(sky, cloudColor * light, cloud);
                    }

                    // Below the horizon the sky becomes the scene's mist, so
                    // the fogged 3D ground meets it without an edge.
                    sky = lerp(sky, unity_FogColor.rgb, 1.0 - smoothstep(-.03, .015, y));
                    // (A strip of far land brings its own lake.)
                    if (_Water > 0.0 && _BackdropOn < .5 && y < .002)
                    {
                        // A calm lake: the sky's colour in long soft ripples.
                        float ripple = tex2Dlod(_PaintNoise,
                            float4(u * 24.0, y * 70.0 + _Time.y * .01, 0, 1)).g;
                        float3 reflection = lerp(_Horizon.rgb, _Zenith.rgb,
                            saturate(.65 - y * 8.0)) * light;
                        float3 water = reflection * (.8 + .16 * ripple);
                        // The far shore and its trees mirrored just below the horizon.
                        water = lerp(water, lerp(_MidColor.rgb * light * .85, air, _Aerial.y),
                            .55 * smoothstep(-.014, -.002, y));
                        // Only the nearest water, at the misty shore, pales.
                        water = lerp(water, unity_FogColor.rgb, 1.0 - smoothstep(-.07, -.045, y));
                        sky = lerp(sky, water, _Water * smoothstep(.002, -.004, y));
                    }
                    float aa = max(fwidth(y) * 1.5, .0004);
                    if (_BackdropOn > .5)
                        sky = PaintStrip(sky, dir, u, light, air);
                    else if (y < _LandTop)
                    {
                        sky = PaintLand(sky, y, u, aa, _FarColor, _FarShape, _FarCrowns,
                            _FarExtra, _FarForm, 3.1, light, _Aerial.x, sideToSun, air);
                        sky = PaintLand(sky, y, u, aa, _MidColor, _MidShape, _MidCrowns,
                            _MidExtra, _MidForm, 7.3, light, _Aerial.y, sideToSun, air);
                        sky = PaintLand(sky, y, u, aa, _NearColor, _NearShape, _NearCrowns,
                            _NearExtra, _NearForm, 11.9, light, _Aerial.z, sideToSun, air);
                    }
                }
                // Weather veil (mist most of all): the distance dissolves into
                // the scene's pale fog colour, fully at the horizon and about
                // half way up the sky, so a misty day reads at a glance.
                float veilShape = .5 + .5 * exp(-abs(y) * 3.0);
                sky = lerp(sky, unity_FogColor.rgb, saturate(_WeatherVeil * veilShape));
                // Magic: a soft warm glow on the side of the sky the sun is on.
                float towardMagicSun = saturate(dot(dir, _MagicSunDir.xyz));
                sky += float3(1.0, .84, .58) * light *
                    (pow(towardMagicSun, 5.0) * .16 + pow(towardMagicSun, 48.0) * .2) * _MagicLook * _MagicSunDir.w;
                return float4(sky, 1.0);
            }
            ENDCG
        }
    }
}
