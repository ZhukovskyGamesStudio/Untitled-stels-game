// (lighting includes as of 2026-12-28 d: RoomGI.hlsl - a line to change when only an include did, so that builds see it)
// Stealth/Hair: hair cards (Tools/Blender/human_pilot/grown.py, hair.py) lit as hair, not as flat strips.
//  - the card's second UV ("Card"): x across it (-1 … 1) rounds its normal into a lock's, y how light it is: each lock
//    of a grown hairdo a little lighter or darker than the next, a brow's roots darker;
//  - the strands' picture (strands.py): red how light a hair is, green a number of the hair's own (its tint, its shine), blue which way
//    it runs across the card — a ringlet, a wave, a braid shine along their hairs, not along the strip they are drawn on;
//  - a hair's three ways of sending light back (Lobes: Marschner's, as Karis fitted them): off its surface (the light's colour with a share of the hair's: _SpecTint; sharp),
//    in and out again (its own colour, wide, nearer the root), and through it (a light behind it: the rim glows its colour);
//  - the same shine from the light that only comes off the room's walls, by the way most of it comes from (AmbientWay, a vertex):
//    in a house lit by its own bounce light there is no lamp for a hair to mirror, and hair without shine is felt;
//  - wrapped diffuse: light goes a little round a lock (hair lets it through);
//  - how many hairs lie between a point and the light (Deep): counted through the finished hairdo when it was made (grown.py), four
//    numbers a vertex in the third and fourth UV — so many, more or fewer by the way the light comes, in the card's own axes: they
//    turn with the head and go with the sliders. Light deep in the hair is dim and has the hair's own colour, its shine is gone first;
//    a shadow map alone has one edge, lit or dark. A hairstyle without them (0 everywhere) is lit as before;
//  - a coat (_ByPoint: Linus's fur, Tools/Blender/linus/fur.py): each wisp its own colour, on the mesh's points (sRGB: they have eight bits), and in
//    their alpha how grizzled it is there: a hair's light is then the strands' blue (its dark root, pale band and black tip), not their red;
//    thinner than a pixel, the hairs come and go with their true cover (_Spread 1: the cut's level spread over all of it) — cut at one level, a
//    coat of fine hairs is left with its thickest clumps alone: stiff flakes;
//  - whiskers (_Thin, blended): a ribbon of the card's own half-width (y, millimetres) turned to the eye, never drawn narrower than a pixel,
//    but paler by as much — narrower, it is a row of dots;
//  - what lies under the cards (the felt on the scalp itself: x 0 everywhere) hardly shines;
//  - cut out by the texture's alpha, both sides drawn; the strands sampled no coarser than 16 texels a pixel (SampleBaseMap); the
//    cut's edge soft: where frames are blended over time (_HairDither, ScreenSmoothing) each pixel cuts at a level of its own, every
//    frame another; where the picture has several samples a pixel (the character editor's stage) by alpha to coverage;
//  - soft (_Soft, with the blend and the queue of a transparent material — HumansBuilder.HairCardMaterial): blended by
//    the alpha instead of cut out — hairs finer than a pixel lying on the skin (stubble, a brow): cut out, they were
//    either black dots or a solid patch; blended, many sparse cards over one another add up to a soft shade of hairs.
Shader "Stealth/Hair"
{
    Properties
    {
        [MainTexture] _BaseMap("Strands", 2D) = "white" {}
        [MainColor] _BaseColor("Colour", Color) = (0.1, 0.08, 0.06, 1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.45
        _SpecColor("Highlight", Color) = (1, 0.95, 0.88, 1)
        _SpecTint("Highlight In Its Own Colour", Range(0, 1)) = 0.45
        _SpecStrength("Shine", Range(0, 4)) = 0.9
        _Roughness("Roughness", Range(0.1, 0.8)) = 0.42
        _Through("Light Through It", Range(0, 4)) = 1.2
        _Ambient("Shine Of The Room's Light", Range(0, 4)) = 2
        _Jitter("Hair By Hair", Range(0, 1)) = 0.30
        _Vary("Tint Hair By Hair", Range(0, 1)) = 0.35
        _Round("Lock Roundness", Range(0, 1)) = 0.75
        _Wrap("Wrap Lighting", Range(0, 1)) = 0.40
        _Depth("Depth Shade", Range(0, 1)) = 0.7
        _Absorb("Shade A Hair Before It Gives", Range(0, 1)) = 0.22
        [Toggle] _ByPoint("Colour On The Points (a coat)", Float) = 0
        _Spread("Cut By True Cover (a coat)", Range(0, 1)) = 0
        [Toggle] _Thin("Ribbons Turned To The Eye (whiskers)", Float) = 0
        [Toggle] _Soft("Soft (blended)", Float) = 0
        _Opacity("Soft Opacity (over 1: each hair firmer)", Range(0, 2)) = 0.8
        [HideInInspector] _SrcBlend("Src", Float) = 1
        [HideInInspector] _DstBlend("Dst", Float) = 0
        [HideInInspector] _ZWrite("ZWrite", Float) = 1
        [HideInInspector] _AlphaToMask("Alpha To Mask", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #define _ALPHATEST_ON 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/NormalMap.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        float4 _BaseMap_TexelSize;
        half4 _BaseColor;
        half4 _SpecColor;
        half _Cutoff;
        half _SpecTint;
        half _SpecStrength;
        half _Roughness;
        half _Through;
        half _Ambient;
        half _Jitter;
        half _Vary;
        half _Round;
        half _Wrap;
        half _Depth;
        half _Absorb;
        half _ByPoint;
        half _Spread;
        half _Thin;
        half _Soft;
        half _Opacity;
        CBUFFER_END

        // URP 17.7: the material owns its textures, and URP's shared passes (shadow caster, depth, depth-normals) read them
        // through these getters, which the including shader defines (see URP's Shaders/LitInput.hlsl)
        TEXTURE2D(_BaseMap);            SAMPLER(sampler_BaseMap);
        UNITY_TEXTURE_STREAMING_DEBUG_VARS_FOR_TEX(_BaseMap);
        float4 _HairDither;             // x: how far the cut's level is spread (0: nothing blends the frames of this camera), y: the frame's number
        static float2 s_Pixel = 0;      // the pixel being drawn (0 in the shadows: they are cut plainly)

        // Every pass cuts by this: the depth prepass cutting away a card that Frag keeps would bald it, for the opaque pass tests
        // Equal against the primed depth. No coarser than 16 texels a pixel: a card seen along its length (hair running back over
        // the crown, seen from the front) took the smallest mips, where a column of the strands is a texel or two and its alpha,
        // blurred with the gaps and the columns beside it, falls under the cutoff — the whole card was cut out: a bald forehead,
        // bald temples, hair thinning away at a distance.
        half4 SampleBaseMap(float2 uv)
        {
            float2 dx = ddx(uv), dy = ddy(uv);
            float span = max(length(dx * _BaseMap_TexelSize.zw), length(dy * _BaseMap_TexelSize.zw));
            float fit = min(1.0, 16.0 / max(span, 1e-5));
            half4 tex = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv, dx * fit, dy * fit);
            if (_HairDither.x > 0 && s_Pixel.x > 0 && _Soft < 0.5h && !IsAlphaToMaskAvailable())
            {
                float noise = frac(52.9829189 * frac(dot(s_Pixel + 5.588238 * _HairDither.y, float2(0.06711056, 0.00583715))));   // (interleaved gradient noise)
                // (each hair at a level of its own too: by the pixel alone, every card lying there was cut away in the same frames — holes through
                // all of them at once, where several thin layers should add up to a dense one)
                // (a coat: seen from a step away the hairs' own numbers are one mean; the place on the strands' picture tells its cards apart)
                noise = frac(noise + tex.g + _Spread * dot(uv, float2(7.7, 5.3)));
                // (a coat: kept as often as it covers the pixel, whatever the cut's level)
                tex.a = lerp(tex.a + (half)((noise - 0.5) * _HairDither.x) * step(0.02h, tex.a), tex.a + _Cutoff - (half)noise * 0.98h - 0.01h, _Spread);
            }
            return tex;
        }
        half4 SampleMetallicGlossMap(float2 uv) { return half4(0, 0, 0, 0); }
        half4 SampleSpecGlossMap(float2 uv)     { return half4(0, 0, 0, 0); }
        half4 GetBaseColor()                    { return _BaseColor; }
        half4 GetSpecColor()                    { return _SpecColor; }
        half GetCutoff()                        { return _Cutoff; }
        half GetMetallic()                      { return 0; }
        half GetSmoothness()                    { return 0; }
        half4 SampleBumpMap(float2 uv)          { return half4(0.5, 0.5, 1, 1); } // (no normal map: strands are cards)
        half GetBumpScale()                     { return 1; }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RoomGI.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 card : TEXCOORD1;
                float2 count : TEXCOORD2;                           // the hairs between here and the light: so many …
                float2 way : TEXCOORD3;                             // … and more or fewer by its way (count.y across the card, way.x along it, way.y its normal)
                half4 colour : COLOR;                               // (a coat's, _ByPoint; a: how grizzled)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 card : TEXCOORD1;                            // (z: 1 on a card, 0 on what lies under them)
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float4 tangentWS : TEXCOORD4;                       // (w: which hand the card's picture lies on)
                half fog : TEXCOORD5;
                half3 roomWay : TEXCOORD6;                          // the way most of the room's light comes from
                half3 roomLight : TEXCOORD7;                        // … and what comes that way
                float4 count : TEXCOORD8;
                half4 tint : TEXCOORD9;                             // (a coat's own colour here, white on a hairdo; w: how grizzled, or how much of a pixel a whisker fills)
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // The light the room's walls send here, as one soft lamp: where it stands and how bright (what falls alike from every side has no way)
            void AmbientWay(float3 p, out half3 way, out half3 light)
            {
                half3 from = 0, all = 0;
                float3 axis = float3(1, 0, 0);
                [unroll] for (int k = 0; k < 3; k++)
                {
                    half3 a = SampleSH(axis) + RoomGIAt(p, axis), b = SampleSH(-axis) + RoomGIAt(p, -axis);
                    from += axis * (Luminance(a) - Luminance(b));
                    all += a + b;
                    axis = axis.zxy;
                }
                half whole = max(Luminance(all), 1e-5h);
                way = from + half3(0, 1e-4h * whole, 0);
                light = all * saturate(1.6h * length(from) / whole);
            }

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, i.tangentOS.w * GetOddNegativeScale());
                if (_Ambient > 0) AmbientWay(p.positionWS, o.roomWay, o.roomLight);   // (six looks at the room's light a point: a coat has tens of thousands)
                o.tint = _ByPoint > 0.5h ? half4(SRGBToLinear(i.colour.rgb), i.colour.a) : half4(1, 1, 1, 0);
                if (_Thin > 0.5h)
                {
                    // (its normal is the way it runs)
                    float3 run = n.normalWS, to = GetWorldSpaceNormalizeViewDir(p.positionWS);
                    float pixel = p.positionCS.w * 2 / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y), thick = i.card.y * 0.001, shown = max(thick, 0.62 * pixel);
                    o.positionWS += SafeNormalize(cross(run, to)) * (i.card.x * shown);
                    o.positionCS = TransformWorldToHClip(o.positionWS);
                    o.normalWS = normalize(to + float3(0, 1, 0));
                    o.tangentWS = float4(cross(run, o.normalWS), 1);
                    o.tint.w = thick / shown;
                    i.card = float2(0.02, 1);
                }
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.card = float3(i.card, step(0.01, abs(i.card.x)));  // (a card's two edges have an x of their own, ropes and patches lying on the skin next to none, the felt 0)
                o.count = float4(i.count, i.way);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            static float4 s_Count = 0;  // the hairs over the point being drawn: xyz by the light's way (world), w whichever way it comes

            // What is left of light that came past `hairs` others: rgb of what they passed on (a fair hair passes much, a dark one little and its blue
            // least), a of what comes straight from the lamp, which is what shines
            half4 Deep(float hairs, half3 pigment)
            {
                return half4(exp(-_Absorb * hairs * (1.0h - 0.75h * pigment)), exp(-1.6h * _Absorb * hairs));
            }
            half4 DeepFrom(half3 l, half3 pigment) { return Deep(max(s_Count.w + dot(s_Count.xyz, l), 0), pigment); }

            static half s_Gloss = 1;    // how much of its shine the hair being drawn has (of what passes through it too: with all of that, what lies on the skin glowed under a lamp behind)

            float Bell(float wide, float x) { return exp(-0.5 * x * x / (wide * wide)) / (2.50663 * wide); }
            float Glass(float c) { c = 1 - c; float c2 = c * c; return 0.0465 + 0.9535 * c2 * c2 * c; }

            // What one hair along t sends from l to v (a hair of glass with a pigment and tilted scales: Marschner's three ways, in the
            // short form of Karis, "Physically based hair shading", 2016). `area`: how large the lamp is; the result goes with URP's light colours.
            float3 Lobes(float3 l, float3 v, float3 t, float3 pigment, float3 sheen, float area, float through)
            {
                float vl = dot(v, l), sl = dot(t, l), sv = dot(t, v);
                float cd = cos(0.5 * abs(FastASin(clamp(sv, -1, 1)) - FastASin(clamp(sl, -1, 1))));
                float3 lp = l - sl * t, vp = v - sv * t;
                float cp = dot(lp, vp) * rsqrt(dot(lp, lp) * dot(vp, vp) + 1e-4), ch = sqrt(saturate(0.5 + 0.5 * cp));
                float r2 = _Roughness * _Roughness;
                const float tilt = 0.035;                                                        // the scales' lean, radians
                // off its surface
                float shift = 2 * sin(-2 * tilt) * (cos(2 * tilt) * ch * sqrt(saturate(1 - sv * sv)) + sin(-2 * tilt) * sv);
                float3 s = sheen * (Bell((area + r2) * 1.41421 * max(ch, 0.2), sl + sv - shift) * 0.25 * ch * Glass(sqrt(saturate(0.5 + 0.5 * vl))));
                // in, off its far side and out again
                float f = Glass(cd * 0.5);
                s += pow(pigment, 0.8 / cd) * (Bell(area + r2 * 2, sl + sv - 4 * tilt) * (1 - f) * (1 - f) * f * exp(17 * cp - 16.78));
                // through it
                float a = rcp(1.19 / cd + 0.36 * cd), h = ch * (1 + a * (0.6 - 0.8 * cp)), e = 1 - Glass(cd * sqrt(saturate(1 - h * h)));
                float3 past = pow(pigment, 0.5 * sqrt(saturate(1 - h * h * a * a)) / cd) * (Bell(area + r2 * 0.5, sl + sv - tilt) * e * e * exp(-3.65 * cp - 3.98) * through);
                s += past / (1 + max(past.r, max(past.g, past.b)));     // (blond hair straight before a lamp was twenty times a white wall in its light: held to about four)
                return s * (PI * s_Gloss);
            }

            half3 Shade(Light light, half3 n, half3 t, half3 v, half3 albedo, half3 pigment, half3 sheen, half rim, half occ)
            {
                half3 l = light.direction;
                half nl = dot(n, l);
                half diffuse = saturate((nl + _Wrap) / (1.0h + _Wrap));
                // (a lamp behind the head reaches the eye through the hair at its outline only: the head is in the way of the rest)
                half3 shine = (half3)Lobes(l, v, t, pigment, sheen, 0.02, _Through * rim) * _SpecStrength * saturate(nl * 2.0h + 0.6h + rim);
                // (the shadow map holds this hair too: the darker of the two, not both)
                half4 deep = min(DeepFrom(l, pigment), light.shadowAttenuation);
                return light.color * (light.distanceAttenuation * occ) * (albedo * diffuse * deep.rgb + shine * deep.a);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                s_Pixel = i.positionCS.xy;
                half4 tex = SampleBaseMap(i.uv);
                half alpha = 1.0h;
                if (_Soft > 0.5h)
                {
                    alpha = saturate(tex.a * _Opacity) * (_Thin > 0.5h ? i.tint.w : 1.0h);
                    clip(alpha - 0.01h);
                }
                else
                {
                    half cut = AlphaDiscard(tex.a * _BaseColor.a, _Cutoff);   // (as the shared passes cut)
                    if (IsAlphaToMaskAvailable()) alpha = cut;
                }
                // (no two hairs of one colour: a little lighter or darker, a little redder or greyer, each)
                half own = tex.g * 2.0h - 1.0h;
                half3 tint = _BaseColor.rgb * i.tint.rgb * (1.0h + _Vary * own * half3(1.15h, 0.95h, 0.70h));
                half3 albedo = (_ByPoint > 0.5h ? lerp(tex.r, tex.b, i.tint.w) : tex.r) * tint;

                // (the normals are the hair's own round, not the card's: turned over on the card's far side, it was lit as if from
                // within the head — a pale or a dark leaf among its neighbours)
                half3 n = normalize(i.normalWS);
                half3 across = normalize(i.tangentWS.xyz);              // (the tangent runs along u: across the card)
                half3 along = normalize(cross(n, across) * i.tangentWS.w);     // (from the root to the tip, on a card with its picture mirrored too)
                s_Count = float4(across * i.count.y + along * i.count.z + n * i.count.w, i.count.x);
                half x = clamp(i.card.x, -1.0h, 1.0h) * _Round;
                half3 lock = normalize(n * sqrt(saturate(1.0h - x * x)) + across * x);   // (a lock's round section, not a flat strip)
                half lean = _ByPoint > 0.5h ? 0.0h : clamp(tex.b * 2.0h - 1.0h, -0.98h, 0.98h);
                half frizzy = 0.5h * own;                               // (each hair lifted off its neighbours a little its own way: the shine breaks up; evens out with distance as `own` does)
                half3 t = normalize(along * sqrt(1.0h - lean * lean) + across * lean + n * (frizzy * _Jitter));

                half occ = lerp(1.0h, saturate(i.card.y), _Depth);
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half rim = 1.0h - saturate(dot(n, v));
                rim *= rim * rim;
                half3 pigment = saturate(tint * 1.6h + 0.004h);         // (what light passing through a hair keeps: brighter than a heap of them)
                // (a hair mirrors white, but a heap of them seen as one pixel is never clean of its colour: all white, brown hair went ashy)
                half3 sheen = _SpecColor.rgb * lerp(1.0h, tint / max(max(tint.r, max(tint.g, tint.b)), 1e-4h), _SpecTint);
                s_Gloss = lerp(0.15h, 1.0h, (half)i.card.z);            // (the felt's faces are the head's own, big and flat: shining like combed hair, each was a pale patch between the locks)
                n = lock;

                // (the room's solved light, less what stands between its lamps and here, or the open sky's; the shine from the same light
                // is hidden by the same share: the vertex summed it as if nothing stood in the way)
                int standsIn = StealthStandsIn(i.positionWS, n);
                half3 open = RoomGIAt(i.positionWS, n), here = RoomGIHidden(i.positionWS, n, open);
                half reaches = saturate(Luminance(here) / max(Luminance(open), 1e-4h));
                half3 colour = (SampleSH(n) + here + StealthOpenSky(standsIn, n)) * albedo * (occ * DeepFrom(0.6h * n, pigment).rgb);
                half3 way = SafeNormalize(i.roomWay);
                colour += i.roomLight * (half3)Lobes(way, v, t, pigment, sheen, 0.16, _Through * rim) * (reaches * _SpecStrength * _Ambient * occ * DeepFrom(way, pigment).a * saturate(dot(n, way) + 0.6h));
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                colour += Shade(GetMainLight(shadowCoord, i.positionWS, half4(1, 1, 1, 1)), n, t, v, albedo, pigment, sheen, rim, occ);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    colour += Shade(GetAdditionalLight(li, i.positionWS, half4(1, 1, 1, 1)), n, t, v, albedo, pigment, sheen, rim, occ);
                #endif
                LIGHT_LOOP_BEGIN(count)
                    colour += Shade(GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1)), n, t, v, albedo, pigment, sheen, rim, occ);
                LIGHT_LOOP_END
                #endif

                colour = MixFog(colour, i.fog) * StealthEyeHeld(standsIn, i.positionWS);
                return half4(colour, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #define DepthOnlyFragment SharedDepthOnly
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            #undef DepthOnlyFragment
            half DepthOnlyFragment(Varyings i) : SV_Target
            {
                s_Pixel = i.positionCS.xy;
                return SharedDepthOnly(i);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
            #define DepthNormalsFragment SharedDepthNormals
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            #undef DepthNormalsFragment
            void DepthNormalsFragment(Varyings i, out half4 normal : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint layers : SV_Target1
            #endif
            )
            {
                s_Pixel = i.positionCS.xy;
                SharedDepthNormals(i, normal
                #ifdef _WRITE_RENDERING_LAYERS
                    , layers
                #endif
                );
                normal.a = -1.0h;   // (hair, for the temporal filter: StealthByHair; as a smoothness: no mirror of the screen)
            }
            ENDHLSL
        }

        // Where each pixel was a frame ago: without it the temporal smoothing took a moving head's hair for standing still and smeared it.
        Pass
        {
            Name "MotionVectors"
            Tags { "LightMode" = "MotionVectors" }
            ColorMask RG

            HLSLPROGRAM
            #define frag SharedMotion
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/Utils/ObjectMotionVectors.hlsl"
            #undef frag
            float4 frag(Varyings i) : SV_Target
            {
                s_Pixel = i.positionCS.xy;
                return SharedMotion(i);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
