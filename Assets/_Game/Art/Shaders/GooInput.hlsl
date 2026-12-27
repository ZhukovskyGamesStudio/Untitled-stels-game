// Inputs of Stealth/Goo (the names URP's own passes use; this file stands in for LitInput.hlsl, same guard) and the liquid
// itself: where on its sheet the goo is, how thick, and how its surface lies there. All of it is made here, no textures.
#ifndef UNIVERSAL_LIT_INPUT_INCLUDED
#define UNIVERSAL_LIT_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/NormalMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/DetailMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/ParallaxMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/MetallicSpecGloss.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/AlphaBlend.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/OcclusionMap.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/ClearCoat.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/Emission.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/SurfaceType.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.deprecated.hlsl"

CBUFFER_START(UnityPerMaterial)
float4 _BaseMap_ST;
float4 _BaseMap_TexelSize;
half4 _BaseColor;       // where it is thin
half4 _DeepColor;       // where it is thick
half4 _FrothColor;
half _Cutoff;
half _Smoothness;
half _Metallic;
half _BumpScale;
half _OcclusionStrength;
half _Froth;
float _Kind;            // 0 on the floor (GooSheet), 1 the film down a wall, 2 a falling stream, 3 a pool
float _Head;            // film and stream: how far it has run down its sheet, metres
float _Tail;            // ... and from where on it still runs
float _Stir;            // 0..1: how much it moves
float _Clock;           // seconds, its own
float _Between;         // on the floor: from the step before (0) to this one (1)
UNITY_TEXTURE_STREAMING_DEBUG_VARS;
CBUFFER_END

TEXTURE2D(_BaseMap);            SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap);            SAMPLER(sampler_BumpMap);
UNITY_TEXTURE_STREAMING_DEBUG_VARS_FOR_TEX(_BaseMap);
static const half _Blend = 0;
static const half4 _SpecColor = half4(0, 0, 0, 0);
half4 GetBaseColor()            { return _BaseColor; }
half4 GetSpecColor()            { return half4(0, 0, 0, 0); }
half4 GetEmissionColor()        { return half4(0, 0, 0, 0); }
half GetCutoff()                { return _Cutoff; }
half GetSmoothness()            { return _Smoothness; }
half GetMetallic()              { return _Metallic; }
half GetBumpScale()             { return _BumpScale; }
half GetParallax()              { return 0; }
half GetOcclusionStrength()     { return _OcclusionStrength; }
half GetClearCoatMask()         { return 0; }
half GetClearCoatSmoothness()   { return 0; }
half GetDetailAlbedoMapScale()  { return 1; }
half GetDetailNormalMapScale()  { return 1; }
float4 GetBaseMapST()           { return float4(1, 1, 0, 0); }
float4 GetBaseMapTexelSize()    { return _BaseMap_TexelSize; }
float4 GetDetailAlbedoMapST()   { return float4(1, 1, 0, 0); }
half4 SampleBaseMap(float2 uv)          { return half4(1, 1, 1, 1); }
half4 SampleBumpMap(float2 uv)          { return half4(0.5, 0.5, 1, 1); }
half4 SampleEmissionMap(float2 uv)      { return half4(0, 0, 0, 0); }
half4 SampleParallaxMap(float2 uv)      { return half4(0, 0, 0, 0); }
half4 SampleOcclusionMap(float2 uv)     { return half4(1, 1, 1, 1); }
half4 SampleDetailMask(float2 uv)       { return half4(0, 0, 0, 0); }
half4 SampleDetailAlbedoMap(float2 uv)  { return half4(0.5, 0.5, 0.5, 0.5); }
half4 SampleDetailNormalMap(float2 uv)  { return half4(0.5, 0.5, 1, 1); }
half4 SampleMetallicGlossMap(float2 uv) { return half4(0, 0, 0, 1); }
half4 SampleSpecGlossMap(float2 uv)     { return half4(0, 0, 0, 0); }
half4 SampleClearCoatMap(float2 uv)     { return half4(0, 0, 0, 0); }

void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)    // (URP's own lit pass, included for its vertices, wants it)
{
    s = (SurfaceData)0;
    s.albedo = _BaseColor.rgb;
    s.alpha = 1.0;
    s.smoothness = _Smoothness;
    s.occlusion = 1.0;
    s.normalTS = half3(0, 0, 1);
}

// ---------------------------------------------------------------------------------- noise

float GooHash(float2 p)
{
    uint2 q = uint2(int2(p) + 32768);
    uint h = q.x * 1597334677u ^ q.y * 3812015801u;
    h = (h ^ (h >> 15)) * 2246822519u;
    return float((h ^ (h >> 13)) & 0xFFFFFFu) / 16777215.0;
}

// Smooth noise -1..1 and how it changes along both axes (x, the slope yz).
float3 GooNoise(float2 p)
{
    float2 i = floor(p), f = p - i;
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0), du = 30.0 * f * f * (f * (f - 2.0) + 1.0);
    float a = GooHash(i), b = GooHash(i + float2(1, 0)), c = GooHash(i + float2(0, 1)), d = GooHash(i + float2(1, 1));
    float k = a - b - c + d;
    return float3(a + (b - a) * u.x + (c - a) * u.y + k * u.x * u.y, du * (float2(b - a, c - a) + k * u.yx)) * 2.0 - float3(1, 0, 0);
}

// ---------------------------------------------------------------------------------- the liquid

struct Goo
{
    float over;         // how far inside its edge this is, metres (under 0: no goo)
    float thick;        // 0..1: how deep, for its colour
    float2 slope;       // how its surface rises along the sheet's two axes
    float froth;
};

// Two shapes grown into one where they meet (k: how round the crook between them is, metres).
float GooJoin(float a, float b, float k)
{
    float h = max(k - abs(a - b), 0.0) / k;
    return max(a, b) + h * h * k * 0.25;
}

// One set of streaks: the sheet is cut into columns, in some of them one streak wanders down at a pace of its own and as far
// as there is goo for it, narrower as it goes, with a drop at its lower end.
float GooStreaks(float2 uv, float column, float wideFrom, float wideTo, float share, float salt, float best)
{
    float at = floor(uv.x / column);
    UNITY_UNROLL
    for (int k = -1; k <= 1; k++)
    {
        float n = at + k;
        if (GooHash(float2(n, salt)) > share) continue;
        float a = GooHash(float2(n, salt + 3.0)), b = GooHash(float2(n, salt + 11.0)), c = GooHash(float2(n, salt + 23.0));
        float reach = 0.07 + 0.95 * b * b;                              // (many dry up on the way, few reach the floor)
        float run = _Head * (0.40 + 0.75 * b), head = run < reach ? run : reach + (run - reach) * 0.06;
        float tail = _Tail * (0.75 + 0.5 * c);
        float middle = (n + 0.5 + 0.7 * (a - 0.5)) * column + 0.006 * GooNoise(float2(uv.y * 7.0, n * 7.7 + salt)).x;
        float wide = lerp(wideFrom, wideTo * (0.45 + 0.9 * c), smoothstep(0.02, 0.10 + 0.16 * a, uv.y));
        wide *= 1.0 + 0.22 * GooNoise(float2(uv.y * 26.0 - _Clock * 1.1, n * 3.1)).x;
        float toHead = head - uv.y;
        wide += 0.0035 * smoothstep(0.045, 0.012, toHead);              // (the drop it ends in)
        wide *= smoothstep(-0.004, 0.10, uv.y - tail);                  // (running dry it thins out from above)
        float off = abs(uv.x - middle);
        best = GooJoin(best, toHead > wide ? wide - off : wide - length(float2(off, wide - toHead)), 0.012);
    }
    return best;
}

// The film: a sheet that comes over the rim, here longer, there shorter, and what runs on out of it — few broad tongues, more
// thin threads. How far inside of it this is, metres.
float FilmInside(float2 uv)
{
    float hem = 0.068 + 0.034 * GooNoise(float2(uv.x * 9.0, 2.0)).x + 0.012 * GooNoise(float2(uv.x * 31.0, 5.0)).x;
    float gone = _Tail * 1.2 - 0.02 + 0.03 * GooNoise(float2(uv.x * 17.0, 8.0)).x;
    float best = 0.6 * min(min(_Head * 0.6, hem) - uv.y, uv.y - gone);
    if (_Tail <= 0.0) best = 0.6 * (min(_Head * 0.6, hem) - uv.y);
    best = GooStreaks(uv, 0.105, 0.030, 0.0135, 0.80, 3.0, best);
    return GooStreaks(uv, 0.037, 0.011, 0.0052, 0.50, 51.0, best);
}

float StreamInside(float2 uv)
{
    float n = GooNoise(float2(uv.x * 40.0, 1.0)).x;
    return min(_Head + 0.03 * n - uv.y, uv.y - _Tail - 0.03 * n);
}

// A bubble now and then: swells, stands, is gone. Its slope and how much of it is here.
float3 GooBubbles(float2 p, float share)
{
    const float Room = 0.055;
    float2 cell = floor(p / Room);
    float r1 = GooHash(cell), r2 = GooHash(cell + 71.0), r3 = GooHash(cell + 137.0);
    float t = frac(_Clock * (0.10 + 0.12 * r2) + r3);
    if (GooHash(cell + floor(_Clock * (0.10 + 0.12 * r2) + r3) * 13.0) > share) return 0;
    float radius = (0.004 + 0.008 * r1) * smoothstep(0.0, 0.5, t) * step(t, 0.93);
    float2 d = p - (cell + 0.3 + 0.4 * float2(r2, r3)) * Room;
    float q = length(d) / max(radius, 1e-5);
    if (q >= 1.0) return 0;
    return float3(-d / max(radius, 1e-5) * 1.1, 1.0 - q * q);
}

// Small bubbles side by side: the slope of the one here and how pale it is (its rim more than its top). Finer than a pixel
// they are only pale. w: a number of its own for each, 0..1.
float4 GooFoam(float2 p, float pixel)
{
    const float Size = 0.0125;
    float2 q = p / Size, cell = floor(q);
    float near = 9.0;
    float2 to = 0.0, whose = 0.0;
    UNITY_UNROLL
    for (int y = -1; y <= 1; y++)
        UNITY_UNROLL
        for (int x = -1; x <= 1; x++)
        {
            float2 n = cell + float2(x, y);
            float2 d = q - n - 0.15 - 0.7 * float2(GooHash(n), GooHash(n + 57.0));
            float size = 0.55 + 0.75 * GooHash(n + 113.0), far = dot(d, d) / (size * size);
            if (far < near) { near = far; to = d / size; whose = n; }
        }
    float seen = saturate(1.6 - pixel / Size * 1.6);
    return float4(to * 0.9 * seen, lerp(0.62, 0.35 + 0.65 * smoothstep(0.15, 0.75, near), seen), GooHash(whose + 191.0));
}

// What is under this pixel. `now`, `before`: the floor's depth and slope (GooMesh).
Goo GooAt(float2 uv, float4 now, float4 before)
{
    Goo g = (Goo)0;
    float pixel = length(fwidth(uv));                                   // (how far apart two pixels are on the sheet)
    if (_Kind > 0.5) { now = 0.0; before = 0.0; }                       // (only the floor's mesh has them)
    float2 grad = 0.0, ropes = 0.0;
    float edge = 0.010, high = 0.0045;                                  // (its rounded edge: how wide, how high)
    if (_Kind < 0.5)
    {
        float3 h = lerp(before.xyz, now.xyz, _Between);
        const float Film = 0.0012;
        if (now.w > 0.5)
        {
            // what hangs down a step: streaks, the more of them the deeper it stands above
            float3 n = GooNoise(float2(uv.x * 21.0, uv.y * 2.2)), m = GooNoise(float2(uv.x * 55.0, uv.y * 3.0 + _Clock * 0.25));
            g.over = (h.x - Film) * 1.5 - 0.0026 + 0.0034 * n.x + 0.0011 * m.x;
            grad = float2(0.0034 * 21.0 * n.y + 0.0011 * 55.0 * m.y, 0.0034 * 2.2 * n.z);
        }
        else
        {
            float3 n = GooNoise(uv * 7.0), m = GooNoise(uv * 19.0 + 5.3);
            g.over = h.x - Film + 0.0010 * n.x + 0.0005 * m.x;
            grad = h.yz + 0.0070 * n.yz + 0.0095 * m.yz;
        }
        g.thick = saturate((h.x - Film) / 0.006);
        if (now.w > 0.5)
        {
            // (it comes down in ropes, one thicker than the next)
            float3 rope = GooNoise(float2(uv.x * 34.0, uv.y * 3.0 + _Clock * 0.9)), knot = GooNoise(float2(uv.x * 15.0 + 40.0, uv.y * 11.0 + _Clock * 3.2));
            ropes = float2(0.0065 * 34.0 * rope.y + 0.005 * 15.0 * knot.y, 0.005 * 11.0 * knot.z);
            g.thick = saturate(g.thick + 0.35 * rope.x + 0.2 * knot.x);
        }
        // from how deep to how far inside the edge
        float steep = length(grad);
        g.over /= max(steep, 0.012);
        grad /= max(steep, 1e-5);
    }
    else if (_Kind < 1.5)
    {
        const float E = 0.0008;
        g.over = FilmInside(uv);
        grad = float2(FilmInside(uv + float2(E, 0)), FilmInside(uv + float2(0, E))) - g.over;
        grad /= max(length(grad), 1e-6);
        g.thick = saturate(g.over / 0.010);
        edge = 0.009;
    }
    else if (_Kind < 2.5)
    {
        g.over = StreamInside(uv);
        grad = float2(0, 1) * (uv.y - _Tail < _Head - uv.y ? 1.0 : -1.0);
        // (ropes of it twist round each other as it falls)
        float3 rope = GooNoise(float2(uv.x * 55.0, uv.y * 5.0 - _Clock * 5.0)), knot = GooNoise(float2(uv.x * 24.0, uv.y * 17.0 - _Clock * 15.0));
        g.thick = saturate(0.55 + 0.45 * rope.x + 0.25 * knot.x);
        ropes = float2(0.0050 * 55.0 * rope.y + 0.0045 * 24.0 * knot.y, 0.0045 * 17.0 * knot.z);
        edge = 0.006;
        high = 0.003;
    }
    else
    {
        g.over = 1.0;
        g.thick = 0.9;
    }

    // the edge is round, like a drop's
    float t = saturate(g.over / edge), rest = 1.0 - t;
    g.slope = grad * (high / edge) * rest / max(sqrt(1.0 - rest * rest), 0.22) + ropes;
    // its skin is never quite still
    float2 run = _Kind < 0.5 ? (now.w > 0.5 ? float2(0, 0.10) : float2(0.004, 0.003)) * _Clock : _Kind < 1.5 ? float2(0, -0.16) * _Clock : _Kind < 2.5 ? float2(0, -1.3) * _Clock : float2(0.02, 0.03) * _Clock;
    float2 p = uv + run;
    float2 stretch = _Kind < 0.5 ? (now.w > 0.5 ? float2(1.6, 0.35) : 1.0) : _Kind < 2.5 ? float2(2.2, 0.55) : 1.0;
    float3 w1 = GooNoise(p * 16.0 * stretch), w2 = GooNoise(p * 41.0 * stretch + 3.7);
    float lively = (_Kind < 0.5 ? 0.35 : _Kind < 2.5 ? 1.0 : 0.3 + 0.9 * _Stir);
    g.slope += (w1.yz * 0.05 + w2.yz * 0.03) * stretch * lively * saturate(g.over / 0.02);
    if ((_Kind < 0.5 && now.w < 0.5) || _Kind > 2.5)
    {
        float3 b = GooBubbles(uv, (_Kind < 0.5 ? 0.10 : 0.12 + 0.5 * _Stir) * saturate(g.over / 0.03 - 0.4));
        g.slope += b.xy;
        // washing-powder froth: rafts of small bubbles, along its edge and here and there further in
        float raft = GooNoise(uv * 5.0 + 9.1).x * 0.75 + GooNoise(uv * 23.0).x * 0.45 - saturate(g.over / 0.05) * 0.42;
        if (raft > 0.02 && now.w < 0.5 && g.over > 0.004)
        {
            float4 f = GooFoam(uv, pixel);
            float here = smoothstep(0.0, 0.05, raft - 0.12 - 0.34 * f.w) * _Froth;       // (bubble by bubble it thins out)
            g.froth = here * f.z;
            g.slope = lerp(g.slope, f.xy, here * 0.8);
        }
    }
    return g;
}

half3 GooNormal(Goo g) { return normalize(half3(-g.slope, 1.0)); }

#endif
