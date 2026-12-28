// Glass (Stealth/Glass): URP's transparent lit surface with a reflection of its own. Included after URP's LitInput.hlsl.
// URP lays the room's picture on the walls' box: what stands before a wall came out at the wrong place, and a pane's far
// side, whose normal looks away from the eye, mirrored the whole of it (its grazing term at full). Here the normal turns to
// the eye, and the mirrored ray is walked through the distances the picture's eye saw (GlassMarch.cs, GlassRooms.cs).
// The fragment is URP 17.7's LitPassFragment, less what no glass of ours has: on a URP upgrade compare it with the new one.
#ifndef STEALTH_GLASS_INCLUDED
#define STEALTH_GLASS_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#include "RoomGI.hlsl" // (the ceiling fixtures' list)

float _GlassMaps;            // 1: the house's probes are measured (GlassRooms), 0: the picture on the room's box
Texture3D<float> _GlassDepth;   // how far a probe sees: its ways laid flat (octahedron), a probe a slice
Texture3D<float4> _GlassCells;  // a plan cell (x, storey, z): its probe's place + 1, r + 256 g
Texture2D<float4> _GlassEyes;   // a probe a column: its eye, its room's low and high corner
float4 _GlassPlan;           // cells along x, storeys, along z, floor to floor
float4 _GlassOrigin;         // the plan's corner (x, z), cells a metre, points along a slice's side
float _GlassFull;            // the rooms' pictures are laid out at the style's strength (RoomProbeField.Strength): times this, whole (0: not set)
float _GlassOld;             // dev: 1 — as before 2026-12-27: the picture at the style's strength, its lamps dim, no room light on the dust

#define GLASS_STEPS 24
#define GLASS_HALVINGS 6
#define GLASS_THICK 0.12
#define GLASS_THICK_SHARE 0.03

// GlassMarch.Behind: how far a place is behind what the eye saw that way
float GlassBehind(int probe, float3 v)
{
    float s = length(v);
    float2 uv = saturate(PackNormalOctQuadEncode(v / max(s, 1e-4)) * 0.5 + 0.5);
    int2 at = min((int2)(uv * _GlassOrigin.w), (int)_GlassOrigin.w - 1);
    return s - _GlassDepth.Load(int4(at, probe, 0));
}

// GlassMarch.Meet, line for line
float3 GlassMeet(int probe, float3 eye, float3 from, float3 way, float far, out bool hidden)
{
    float open = 0.0;
    hidden = GlassBehind(probe, from - eye) > 0.0;
    float3 found = from + way * far - eye;
    [loop] for (int i = 1; i <= GLASS_STEPS; i++)
    {
        float u = i / (float)GLASS_STEPS, t = far * u * (0.3 + 0.7 * u);
        if (GlassBehind(probe, from + way * t - eye) <= 0.0) { open = t; hidden = false; continue; }
        if (hidden) continue;
        float a = open, b = t;
        [loop] for (int k = 0; k < GLASS_HALVINGS; k++)
        {
            float m = (a + b) * 0.5;
            if (GlassBehind(probe, from + way * m - eye) > 0.0) b = m; else a = m;
        }
        float3 at = from + way * b - eye;
        if (GlassBehind(probe, at) < GLASS_THICK + GLASS_THICK_SHARE * length(at)) { found = at; break; }
        hidden = true;
    }
    return found;
}

// GlassMarch.Cover: how much of a stretch as wide as "width" round a place d off a face's middle lies on the face
float2 GlassCover(float2 d, float2 halfSide, float2 width)
{
    width = max(width, 1e-3);
    return saturate((min(d + width * 0.5, halfSide) - max(d - width * 0.5, -halfSide)) / width);
}

// The ceiling's fixtures along the mirrored ray as bright as they are: in the picture their faces are drawn far dimmer than
// the light they give (they would dazzle the camera), and a lamp's image is most of what one sees of clean glass.
// "met": how far the ray goes until it meets the room; dPx .. dRy: how the pane's place and the ray change over a pixel.
float3 GlassLamps(float3 seen, float3 P, float3 N, float3 R, float met, float roughness, float3 dPx, float3 dPy, float3 dRx, float3 dRy)
{
    UNITY_BRANCH
    if (_LampBake > 0.5 && _GlassOld < 0.5 && R.y > 0.02)
    {
        int2 run = StealthFixtureRun(P + N * 0.3);
        [loop] for (int listed = run.x; listed < run.x + run.y; listed++)
        {
            int fixture = (int)_LampFixtureCells[listed];
            float4 face = _LampFixtures[fixture * 4], size = _LampFixtures[fixture * 4 + 1];
            float3 light = _LampFixtures[fixture * 4 + 2].rgb;
            float t = (face.y - P.y) / R.y;
            // (what stands well before the lamp hides it; the picture's distances are no finer than this)
            if (t <= 0.0 || light.r + light.g + light.b <= 0.0 || met < t * 0.92 - 0.3) continue;
            float2 slope = R.xz / R.y;
            float3 dx = dPx + dRx * t, dy = dPy + dRy * t;
            float2 width = abs(dx.xz - slope * dx.y) + abs(dy.xz - slope * dy.y) + 2.0 * roughness * t / R.y;
            float2 on = GlassCover(P.xz + R.xz * t - face.xz, size.xy, width);
            // (GlassMarch.Radiance; gone by the edge of its reach, where the cells' lists leave it out)
            float near = saturate(4.0 - 4.0 * dot(P - face.xyz, P - face.xyz) * face.w);
            // (a tall room's lamp shines in a cone: seen from outside it, it is not seen: the picture has no lamps' faces, LightBudget.HideLampFaces)
            float2 cone = _LampFixtures[fixture * 4 + 3].xy;
            float spot = saturate(R.y * cone.x + cone.y);
            seen = lerp(seen, light * (PI / max(4.0 * size.x * size.y, 1e-3)), on.x * on.y * near * spot * spot);
        }
    }
    return seen;
}

// What a pane at P, its normal N towards the eye, mirrors along R.
float3 GlassReflection(float3 P, float3 N, float3 R, float perceptualRoughness, float2 screenUV, float3 dPx, float3 dPy, float3 dRx, float3 dRy)
{
    float3 seen = 0.0;
    // (the style's strength is for a matt floor's veil: clean glass mirrors all of its 4 % a face)
    float full = _GlassFull > 0.0 && _GlassOld < 0.5 ? _GlassFull : 1.0;
#if USE_CLUSTER_LIGHT_LOOP && CLUSTER_HAS_REFLECTION_PROBES
    UNITY_BRANCH
    if (_GlassMaps > 0.5)
    {
        // (the probe of the room the eye looks from; none: the open air, a duct — nothing to mirror there)
        float3 q = P + N * 0.3;
        int3 c = (int3)floor(float3((q.x - _GlassOrigin.x) * _GlassOrigin.z, q.y / _GlassPlan.w, (q.z - _GlassOrigin.y) * _GlassOrigin.z));
        int probe = -1;
        if (all(c >= 0) && all(c < (int3)_GlassPlan.xyz))
        {
            float2 cell = round(_GlassCells.Load(int4(c, 0)).rg * 255.0);
            probe = (int)(cell.x + 256.0 * cell.y) - 1;
        }
        UNITY_BRANCH
        if (probe >= 0)
        {
            float3 eye = _GlassEyes.Load(int3(probe, 0, 0)).xyz, low = _GlassEyes.Load(int3(probe, 1, 0)).xyz, high = _GlassEyes.Load(int3(probe, 2, 0)).xyz;
            // (its picture in URP's atlas: the one taken from there; a probe far from the camera is off, and has none)
            int picture = -1;
            uint index;
            ClusterIterator it = ClusterInit(screenUV, P, 1);
            [loop] while (ClusterNext(it, index))
            {
                index -= URP_FP_PROBES_BEGIN;
                if (all(abs(urp_ReflProbes_ProbePosition[index].xyz - eye) < 0.02)) { picture = (int)index; break; }
            }
            UNITY_BRANCH
            if (picture >= 0)
            {
                float3 toSide = (float3(R.x > 0.0 ? high.x : low.x, R.y > 0.0 ? high.y : low.y, R.z > 0.0 ? high.z : low.z) - P) / (abs(R) > 1e-5 ? R : 1e-5);
                toSide = abs(R) > 1e-5 ? toSide : 1e6;
                bool hidden;
                float3 way = GlassMeet(probe, eye, P, R, max(min(toSide.x, min(toSide.y, toSide.z)), 0.0), hidden);
                // (behind something the eye did not see past: about what is there, blurred)
                float mip = PerceptualRoughnessToMipmapLevel(perceptualRoughness) + (hidden ? 2.5 : 0.0);
                mip = min(mip, abs(urp_ReflProbes_ProbePosition[picture].w) - 1.0);
                float2 uv = saturate(PackNormalOctQuadEncode(normalize(way)) * 0.5 + 0.5);
                float mip0 = floor(mip);
                float4 at0 = urp_ReflProbes_MipScaleOffset[picture * 7 + (uint)mip0], at1 = urp_ReflProbes_MipScaleOffset[picture * 7 + min((uint)mip0 + 1, 6)];
                float3 a = SAMPLE_TEXTURE2D_LOD(urp_ReflProbes_Atlas, sampler_LinearClamp, uv * at0.xy + at0.zw, 0.0).rgb;
                float3 b = SAMPLE_TEXTURE2D_LOD(urp_ReflProbes_Atlas, sampler_LinearClamp, uv * at1.xy + at1.zw, 0.0).rgb;
                seen = SelectProbeExposureMultiplier(urp_ReflProbes_ExposureMultipliers[picture].x) * lerp(a, b, mip - mip0) * full;
                seen = GlassLamps(seen, P, N, R, hidden ? 0.0 : length(way + eye - P), perceptualRoughness * perceptualRoughness, dPx, dPy, dRx, dRy);
            }
            else seen = full * GlossyEnvironmentReflection(R, P, perceptualRoughness, 1.0, screenUV, true); // (off, or its picture not there yet)
        }
    }
    else
#endif
    seen = full * GlossyEnvironmentReflection(R, P, perceptualRoughness, 1.0, screenUV, true);
    return seen;
}

void GlassFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    SurfaceData s;
    InitializeStandardLitSurfaceData(input.uv, s);
    LODFadeCrossFade(input.positionCS);

    InputData inputData;
    InitializeInputData(input, s.normalTS, inputData);
    // (a pane is drawn from both its sides: the far one's normal looks away from the eye)
    if (dot(inputData.normalWS, inputData.viewDirectionWS) < 0.0) inputData.normalWS = -inputData.normalWS;
    InitializeBakedGIData(input, inputData);
    // (the room's light on what little the pane scatters, its dust: with no ceiling fixture an engine light nothing else lights it)
    UNITY_BRANCH
    if (_GlassOld < 0.5) inputData.bakedGI += RoomGIHiddenAt(inputData.positionWS, inputData.normalWS);

    // (its own reflection in place of URP's, which is asked for none; the sky's strength is 0 in the game)
    half4 color = UniversalFragmentPBR(inputData, s, IsSpecularSetup(), UseSpecularHighlights(), UseAlphaPremultiply(),
        UseClearCoat() || UseClearCoatMap(), ReceiveShadows(), IsSurfaceTypeTransparent(), false);
    float3 N = inputData.normalWS, V = inputData.viewDirectionWS, R = reflect(-V, N);
    float3 dPx = ddx(inputData.positionWS), dPy = ddy(inputData.positionWS), dRx = ddx(R), dRy = ddy(R);
    UNITY_BRANCH
    if (UseEnvironmentReflections())
    {
        BRDFData brdf = InitializeBRDFData(s, IsSpecularSetup(), UseAlphaPremultiply());
        float3 seen = GlassReflection(inputData.positionWS, N, R, brdf.perceptualRoughness, inputData.normalizedScreenSpaceUV, dPx, dPy, dRx, dRy);
        color.rgb += seen * EnvironmentBRDFSpecular(brdf, Pow4(1.0 - saturate(dot(N, V))));
    }
    color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.positionCS));
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent());
    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
