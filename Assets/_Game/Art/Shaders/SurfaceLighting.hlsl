// Stealth/Surface's own lighting (switched by the globals below; off, URP's own UniversalFragmentPBR draws as before).
//
// What URP's mobile formula leaves out, and this puts back:
//  * Fresnel on lamp light: Schlick's F from the half vector (URP folds it into a constant: a lamp's highlight on a wall
//    was as weak seen along the wall as head on);
//  * height-correlated Smith visibility and GGX: highlights with the right shape and fall-off;
//  * energy kept on rough metals (multiple scattering, Fdez-Agüera's compensation from the split-sum terms);
//  * Burley's diffuse, and the diffuse giving up what the specular took (a glossy thing is not lit twice);
//  * reflections that fade where the surface is hidden (specular occlusion from the AO, Lagarde) and lean to the normal
//    on rough surfaces (the dominant direction);
//  * the ceiling panels as rectangles: their highlight is the shape of the two diffusers, from linearly transformed cosines
//    (Heitz 2016; HDRP's GGX table) — a long soft panel on a glossy floor or worktop instead of a round dot.
// URP's units are kept (no 1/π: a lamp of intensity I lights a white face at it by I).
#ifndef STEALTH_SURFACE_LIGHTING_INCLUDED
#define STEALTH_SURFACE_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/AreaLighting.hlsl"
#include "RoomGI.hlsl"

// _StealthBrdf and _StealthArea are set by the style (StyleGrade.PanelLamps, VisualStyles) and by the look tools (the
// "look" scenario, LookDev); the panels, their count and the table by PanelLights. Never set, they are 0: URP's own lighting.
float _StealthBrdf;            // 1: this lighting
float _StealthArea;            // 1: the ceiling panels are rectangles (with _StealthBrdf)
float _StealthPanelCount;      // how many lamps the array holds
float _StealthProbeGI;         // > 0: the room's probe lights the diffuse too (its strength; 1 is as the probe saw it)
#define STEALTH_MAX_PANELS 16
// per lamp, five: the light's position (w 1) · panel A's middle (w the panels' facing x) · panel B's (w facing y) ·
// half of a panel's width (w facing z) · half of a panel's depth
float4 _StealthPanels[STEALTH_MAX_PANELS * 5];
// the burning fixtures of the ceiling grids (PanelLights.PackRect): face (w reach), half x (w the light's height), half z,
// light, the room's rectangle; the first _StealthRectKeys are lights of their own
#define STEALTH_MAX_RECTS 32
float _StealthRectCount, _StealthRectKeys;
float _StealthRectsOff;         // (global, look tools: 1 = the grids' fixtures have no highlight of their shape, to compare)
float _StealthRectDiffuseOff;  // (global, look tools: 1 = a grid fixture with a light of its own lights as a point, as before 2026-12-15)
float4 _StealthRects[STEALTH_MAX_RECTS * 5];
// The house's furniture from straight above, a layer a storey (FurnitureHeights.cs): how high it reaches over the floor
// (r) and one minus where its underside is (g), both × how much of the texel it covers (b) — so the mips hold means.
TEXTURE2D_ARRAY(_RoomHeights);          // (read with URP's sampler_LinearClamp)
float4 _RoomHeightGrid;                 // the map's corner in the world (x, z), 1 / its size (x, z)
float4 _RoomHeightScale;                // the tallest height it holds, floor to floor, a texel in metres, storeys (0: no map)
float _StealthShadeOff;                 // (global, look tools: 1 = furniture shades nothing of the carried fixtures, to compare)
float _StealthSkyOff;                   // (global, look tools: 1 = furniture hides nothing of the room's bounced light, to compare)
TEXTURE2D(_StealthLtc);                 // (read with URP's sampler_LinearClamp: the shader is near its sixteen samplers)

struct StealthBrdf
{
    float3 diffuse;            // what the diffuse reflects (albedo, none for metal)
    float3 f0;                 // reflectance head on
    float f90;                 // …and at grazing (less on what reflects next to nothing)
    float perceptualRoughness;
    float a2;                  // GGX alpha squared
    float NoV;
    float3 specAlbedo;         // how much of the light the specular takes, seen from here (split-sum E(μ))
    float3 energy;             // multiple scattering: what one bounce of GGX loses, given back
    float2 dfg;                // split-sum terms A, B
    float3 sheen;              // cloth: what its fibres send back at a grazing look and light (none: 0)
};

// The split-sum terms for GGX (Karis's fit of the integrated BRDF: scale and bias of F0).
float2 StealthDfg(float perceptualRoughness, float NoV)
{
    const float4 c0 = float4(-1.0, -0.0275, -0.572, 0.022);
    const float4 c1 = float4(1.0, 0.0425, 1.04, -0.04);
    float4 r = perceptualRoughness * c0 + c1;
    float a004 = min(r.x * r.x, exp2(-9.28 * NoV)) * r.x + r.y;
    return float2(-1.04, 1.04) * a004 + r.zw;
}

StealthBrdf StealthBrdfOf(float3 albedo, float metallic, float smoothness, float3 N, float3 V, float fuzz)
{
    StealthBrdf b;
    b.sheen = fuzz * sqrt(saturate(albedo)) * (1.0 - metallic);       // (the fibres' own colour, paler than the weave's: Filament's default for cloth)
    b.diffuse = albedo * (1.0 - metallic);
    b.f0 = lerp(kDielectricSpec.rgb, albedo, metallic);
    b.f90 = saturate(50.0 * dot(b.f0, float3(0.33, 0.33, 0.33)));
    b.perceptualRoughness = max(1.0 - smoothness, 0.02);
    float a = max(b.perceptualRoughness * b.perceptualRoughness, HALF_MIN_SQRT);   // (URP's floor: a mirror's highlight is not a sub-pixel spark)
    b.a2 = a * a;
    b.NoV = clamp(dot(N, V), 1e-4, 1.0);                               // (a hair over 1 where the normal looks at the eye: sqrt and pow of a negative)
    b.dfg = StealthDfg(b.perceptualRoughness, b.NoV);
    b.specAlbedo = b.f0 * b.dfg.x + b.f90 * b.dfg.y;
    b.energy = 1.0 + b.f0 * (1.0 / max(b.dfg.x + b.dfg.y, 0.05) - 1.0);
    return b;
}

float3 StealthFresnel(float3 f0, float f90, float u)
{
    float k = 1.0 - u, k2 = k * k;
    return f0 + (f90 - f0) * (k2 * k2 * k);
}

// A cavity of the surface's texture (a grout joint, a fissure, a pore) under a lamp: its occlusion read as a cone round
// the normal — light from outside the cone does not reach its bottom (Chan 2018, "Material Advances in Call of Duty:
// WWII", Listing 4). Straight under a lamp nothing changes; a tiled wall lit along itself gets its joints back.
float StealthMicroShadow(float NoL)
{
    float cosCone = sqrt(max(1.0 - s_MicroAo, 1e-4));
    float vis = saturate(NoL / cosCone);
    return (_MicroShadowOff > 0.5 || s_MicroAo > 0.999) ? 1.0 : vis * vis;   // (no cavity: nothing to shade, even from behind)
}

// Occlusion of the light from all round on a pale surface: what its neighbours bounce back into the corner fills it
// again, in the surface's colour (Jimenez et al. 2016, "Practical Real-Time Strategies for Accurate Indirect
// Occlusion", Eq. 10): white walls keep clean corners, dark ones the plain occlusion.
float3 StealthMultiBounce(float ao, float3 albedo)
{
    float3 a = 2.0404 * albedo - 0.3324, b = 4.7951 * albedo - 0.6417, c = 2.7552 * albedo + 0.6903;
    return max(ao, ((ao * a - b) * ao + c) * ao);
}

// One lamp's light reflected to the eye: what reaches the surface (colour × fall-off × shadow) times the BRDF × N·L.
// spec: 0 leaves the specular out (a panel lamp's comes from its rectangles).
float3 StealthDirect(StealthBrdf b, float3 N, float3 V, float3 L, float3 radiance, float spec)
{
    float NoL = saturate(dot(N, L));
    if (NoL <= 0.0) return 0.0;
    float3 H = SafeNormalize(L + V);
    float NoH = saturate(dot(N, H)), LoH = saturate(dot(L, H));
    float d = NoH * NoH * (b.a2 - 1.0) + 1.0;
    float D = b.a2 / (d * d);                                          // × 1/π, and × π for URP's units: gone
    float vis = 0.5 / (NoL * sqrt(b.NoV * b.NoV * (1.0 - b.a2) + b.a2) + b.NoV * sqrt(NoL * NoL * (1.0 - b.a2) + b.a2) + 1e-5);
    float3 F = StealthFresnel(b.f0, b.f90, LoH);
    float3 specular = D * vis * F * b.energy * spec;
    // cloth: fibres standing off the weave catch the light at the thing's rim (Estevez & Kulla's "Charlie" distribution
    // with Neubelt's visibility, as Filament's cloth model) — a curtain's folds and a chair's edges are paler, not darker
    UNITY_BRANCH
    if (b.sheen.x + b.sheen.y + b.sheen.z > 0.0)
    {
        float inv = 1.0 / max(sqrt(b.a2), 0.2);
        float Dc = (2.0 + inv) * pow(max(1.0 - NoH * NoH, 1e-4), 0.5 * inv) * 0.5;    // × 1/2π, and × π for URP's units
        specular += b.sheen * (Dc / (4.0 * (NoL + b.NoV - NoL * b.NoV) + 1e-4));
    }
    // Burley: a rough thing is brighter at grazing light and view, a smooth one darker; less of it where the specular took more
    float fd90 = 0.5 + 2.0 * b.perceptualRoughness * LoH * LoH;
    float lightScatter = 1.0 + (fd90 - 1.0) * pow(1.0 - NoL, 5.0);
    float viewScatter = 1.0 + (fd90 - 1.0) * pow(1.0 - b.NoV, 5.0);
    float3 diffuse = b.diffuse * (lightScatter * viewScatter) * (1.0 - b.specAlbedo);
    return (diffuse + specular) * radiance * (NoL * StealthMicroShadow(NoL));
}

// The LTC matrix M^-1 for this roughness and view (transposed for mul(invM, v), as HDRP's EvaluateLTC_Area wants it).
float3x3 StealthLtcMatrix(float perceptualRoughness, float NoV)
{
    float2 uv = float2(perceptualRoughness, sqrt(1.0 - NoV)) * (63.0 / 64.0) + 0.5 / 64.0;
    float4 t = SAMPLE_TEXTURE2D_LOD(_StealthLtc, sampler_LinearClamp, uv, 0);
    float3x3 m = 0;
    m._m22 = 1.0;
    m._m00_m02_m11_m20 = t;
    return transpose(m);
}

// The specular share of a rectangle (centre, half axes; in the frame round the normal) under the transformed cosine:
// the integral of the GGX lobe over it, 0..1 (× the panel's radiance × the split-sum E).
float StealthLtcRect(float3x3 invM, float3 c, float3 hx, float3 hy)
{
    if (c.z + abs(hx.z) + abs(hy.z) <= 0.0) return 0.0;               // all of it below the surface
    float3 C = mul(invM, c), A = mul(invM, hx), B = mul(invM, hy);
    if (C.z + abs(A.z) + abs(B.z) <= 0.0) return 0.0;
    float4x3 q;
    q[0] = C - A - B;
    q[1] = C - A + B;
    q[2] = C + A + B;
    q[3] = C + A - B;
    float3 F;
    return PolygonIrradiance(q, F);
}

// The light's position and colour as URP holds them (the colour without the cookie: a panel's rectangles are their own).
void StealthLightData(uint lightIndex, out float4 position, out float3 color)
{
#if USE_CLUSTER_LIGHT_LOOP
    int i = lightIndex;
#else
    int i = GetPerObjectLightIndex(lightIndex);
#endif
#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
    position = _AdditionalLightsBuffer[i].position;
    color = _AdditionalLightsBuffer[i].color.rgb;
#else
    position = _AdditionalLightsPosition[i];
    color = _AdditionalLightsColor[i].rgb;
#endif
}

// Which lamp of the array this light is (−1: not a ceiling panel).
int StealthPanelOf(float3 lightPos)
{
    int count = min((int)_StealthPanelCount, STEALTH_MAX_PANELS);
    [loop] for (int k = 0; k < count; k++)
    {
        float3 d = _StealthPanels[k * 5].xyz - lightPos;
        if (dot(d, d) < 1e-4) return k;
    }
    return -1;
}

// The two diffusers of lamp k as seen from the surface: their GGX share, times π / their area (a lamp of intensity I
// gives off as much as a point lamp of I would: URP's units, from the light's own colour).
float StealthPanelsShare(int k, float3 positionWS, float3x3 basis, float3x3 invM)
{
    float4 a = _StealthPanels[k * 5 + 1], b = _StealthPanels[k * 5 + 2], hx = _StealthPanels[k * 5 + 3], hy = _StealthPanels[k * 5 + 4];
    float3 facing = float3(a.w, b.w, hx.w);
    float3 ca = a.xyz - positionWS, cb = b.xyz - positionWS;
    float3 x = mul(basis, hx.xyz), y = mul(basis, hy.xyz);
    float share = 0.0;
    UNITY_BRANCH
    if (dot(ca, facing) < 0.0) share += StealthLtcRect(invM, mul(basis, ca), x, y);   // the surface is in front of it
    UNITY_BRANCH
    if (dot(cb, facing) < 0.0) share += StealthLtcRect(invM, mul(basis, cb), x, y);
    float area = 8.0 * length(hx.xyz) * length(hy.xyz);              // two panels of (2 hx) × (2 hy)
    return share * PI / max(area, 1e-3);
}

// Fixture k of the ceiling grids as seen from the surface: its GGX share × π / its area (URP's units, as the panels
// above) under its reach's window; 0 outside its room, over it or out of its reach.
float StealthRectShare(int k, float3 positionWS, float3x3 basis, float3x3 invM, bool own)
{
    float4 c = _StealthRects[k * 5], hx = _StealthRects[k * 5 + 1], hy = _StealthRects[k * 5 + 2], room = _StealthRects[k * 5 + 4];
    float3 d = c.xyz - positionWS;
    // (a light of its own has its shadow to keep it in; a carried one keeps to its storey — the next floor is 4.1 m
    // down — and to its part of its room)
    bool inside = own || (d.y < 3.0 && positionWS.x >= room.x && positionWS.z >= room.y && positionWS.x <= room.z && positionWS.z <= room.w);
    float f = dot(d, d) / (c.w * c.w);
    float window = saturate(1.0 - f * f);
    float share = 0.0;
    UNITY_BRANCH
    if (inside && d.y > 0.02 && f < 1.0) share = StealthLtcRect(invM, mul(basis, d), mul(basis, hx.xyz), mul(basis, hy.xyz));
    return share * (window * window) * PI / max(4.0 * hx.x * hy.z, 1e-3);
}

// The light a grid fixture with a light of its own puts on a surface, against what its light's colour says of a point
// lamp straight below: its face's cosine-weighted form factor × π / its area (a Lambertian face of that intensity on
// its axis). Far off it is the point lamp's cosine over d² × the flat diffuser's cosine, which its cookie draws;
// close by — a wall's top beside it, the top of a tall cabinet — it stays finite and turns with the face's edge.
float StealthRectIrradiance(int k, float3 positionWS, float3x3 basis)
{
    float4 c = _StealthRects[k * 5], hx = _StealthRects[k * 5 + 1], hy = _StealthRects[k * 5 + 2];
    float3 d = c.xyz - positionWS;
    if (d.y <= 1e-3) return 0.0;                                       // level with its face or above: it gives nothing up
    float3x3 identity = float3x3(1, 0, 0, 0, 1, 0, 0, 0, 1);
    return StealthLtcRect(identity, mul(basis, d), mul(basis, hx.xyz), mul(basis, hy.xyz)) * PI / max(4.0 * hx.x * hy.z, 1e-3);
}

// How much of a ceiling fixture (its middle at target, size metres across) a surface sees past the furniture: the storey's
// height map walked from the surface towards it, in steps that start short (what stands on the surface, right beside it).
// A step is hidden where the furniture's span of heights there meets the ray's; the map is read the blurrier the farther
// the furniture is from the surface against its distance to the fixture — a wide lamp's half shadow — and never wider
// than the ray has cleared the surface it left (its own piece of furniture is in the map too).
float StealthFurnitureShade(float3 P, float3 N, float3 target, float size)
{
    float storey = floor((P.y + 0.3) / _RoomHeightScale.y);
    float3 from = P + N * (0.05 + 0.04 * (1.0 - abs(N.y)));
    float h0 = from.y - storey * _RoomHeightScale.y;
    float3 d = target - from;
    if (storey < 0.0 || storey >= _RoomHeightScale.w || d.y < 0.1 || h0 >= _RoomHeightScale.x) return 1.0;
    float tEnd = min((_RoomHeightScale.x - h0) / d.y, 0.9);
    float open = 1.0, ya = h0;
    const int steps = 8;
    [loop] for (int k = 0; k < steps; k++)
    {
        float u = (k + 0.5) / steps, v = (k + 1.0) / steps;
        float t = tEnd * u * u;
        float3 q = from + d * t;
        float yb = h0 + d.y * tEnd * v * v;
        float blur = 0.5 * min(size * t / (1.0 - t), dot(q - P, N));
        float lod = clamp(log2(max(blur / _RoomHeightScale.z, 1.0)), 0.0, 5.0);
        float3 m = SAMPLE_TEXTURE2D_ARRAY_LOD(_RoomHeights, sampler_LinearClamp, (q.xz - _RoomHeightGrid.xy) * _RoomHeightGrid.zw, storey, lod).rgb;
        float cover = max(m.b, 1e-3);
        float top = m.r / cover * _RoomHeightScale.x, bottom = (1.0 - m.g / cover) * _RoomHeightScale.x;
        float meets = saturate((min(yb, top) - max(ya, bottom) + 0.01) * 100.0); // (a single sheet shades too)
        open = min(open, 1.0 - saturate(m.b * 1.15 - 0.05) * meets);
        ya = yb;
    }
    return open;
}

// How much of the room's bounced light a surface sees past the furniture. That light comes down from the ceiling and
// the upper walls, so the storey's height map is walked from the surface straight up and along six leaning ways (45°),
// each weighed by how it meets the surface, a few steps each up to the tallest furniture; the map is read the blurrier
// the farther the ray has gone (the source is the whole ceiling) and never wider than the ray has cleared its surface.
// The floor under a bed or a chair, the wall beside a cabinet, a shelf under another: the screen's occlusion is too
// wide and too faint for these, and off the screen's edge knows nothing.
#define STEALTH_SKY_WAYS 7
#define STEALTH_SKY_STEPS 5
static const float3 k_StealthSkyWays[STEALTH_SKY_WAYS] =
{
    float3(0.0, 1.0, 0.0),
    float3(0.7071, 0.7071, 0.0), float3(0.3536, 0.7071, 0.6124), float3(-0.3536, 0.7071, 0.6124),
    float3(-0.7071, 0.7071, 0.0), float3(-0.3536, 0.7071, -0.6124), float3(0.3536, 0.7071, -0.6124),
};
// (the light that comes from the sides and from below — the lit floor, the low walls — is not walked: this much of the
// bounce is taken to come from above)
// (0.75 until 2026-12-12: a quarter of the bounce reached the floor under a cabinet whatever stood on it — under a
// ceiling that is the room's lamp, nearly all of the light comes from above)
#define STEALTH_SKY_SHARE 0.88

float StealthFurnitureSky(float3 P, float3 N)
{
    float storey = floor((P.y + 0.3) / _RoomHeightScale.y);
    float3 from = P + N * (0.05 + 0.04 * (1.0 - abs(N.y)));
    float h0 = from.y - storey * _RoomHeightScale.y;
    if (storey < 0.0 || storey >= _RoomHeightScale.w || h0 >= _RoomHeightScale.x || N.y < -0.7) return 1.0;
    float rise = _RoomHeightScale.x - h0;
    float lit = 0.0, all = 0.0;
    [loop] for (int w = 0; w < STEALTH_SKY_WAYS; w++)
    {
        float3 dir = k_StealthSkyWays[w];
        float weight = saturate(dot(N, dir));
        UNITY_BRANCH
        if (weight > 0.03)
        {
            float open = 1.0, ya = h0;
            [loop] for (int k = 0; k < STEALTH_SKY_STEPS; k++)
            {
                float u = (k + 0.5) / STEALTH_SKY_STEPS, v = (k + 1.0) / STEALTH_SKY_STEPS;
                float3 q = from + dir * (rise * u * u / dir.y);
                float yb = h0 + rise * v * v;
                float blur = min(0.02 + 0.35 * length(q - from), dot(q - P, N));
                float lod = clamp(log2(max(blur / _RoomHeightScale.z, 1.0)), 0.0, 5.0);
                float3 m = SAMPLE_TEXTURE2D_ARRAY_LOD(_RoomHeights, sampler_LinearClamp, (q.xz - _RoomHeightGrid.xy) * _RoomHeightGrid.zw, storey, lod).rgb;
                float cover = max(m.b, 1e-3);
                float top = m.r / cover * _RoomHeightScale.x, bottom = (1.0 - m.g / cover) * _RoomHeightScale.x;
                float meets = saturate((min(yb, top) - max(ya, bottom) + 0.01) * 100.0);
                open = min(open, 1.0 - saturate(m.b * 1.15 - 0.05) * meets);
                ya = yb;
            }
            lit += weight * open;
            all += weight;
        }
    }
    return all > 0.0 ? lerp(1.0, lit / all, STEALTH_SKY_SHARE) : 1.0;
}

// Which light of its own among the grids' fixtures this light is (−1: none): it hangs under its fixture's middle.
int StealthRectKeyOf(float3 lightPos)
{
    int count = min((int)_StealthRectKeys, STEALTH_MAX_RECTS);
    [loop] for (int k = 0; k < count; k++)
    {
        float3 d = float3(_StealthRects[k * 5].x, _StealthRects[k * 5 + 1].w, _StealthRects[k * 5].z) - lightPos;
        if (dot(d, d) < 1e-3) return k;
    }
    return -1;
}

// The light that comes back from the room, round the normal: the room's reflection probe (a picture of the lit room)
// at its blurriest — the walls, floor and furniture with their own colours, from where they are. Real light (no
// ambient, no veil): a dark room's probe saw nothing, and a face turned to a dark corner gets little. In URP's units the
// probe's radiance × albedo is the diffuse it gives.
float3 StealthProbeDiffuse(float3 N, float3 P, float2 screenUv)
{
    if (_REFLECTION_PROBE_BLENDING) return CalculateIrradianceFromReflectionProbes(N, P, 1.0, screenUv);
    float3 dir = N;
    if (_REFLECTION_PROBE_BOX_PROJECTION)
        dir = BoxProjectedCubemapDirection(N, P, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
    half4 e = half4(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, dir, PerceptualRoughnessToMipmapLevel(1.0)));
    return DecodeHDREnvironment(e, unity_SpecCube0_HDR);
}

// One lamp of the additional-lights loop as URP's GetAdditionalLight(i, inputData, shadowMask, aoFactor, receiveShadows,
// isSurfaceTypeTransparent) fetches it (RealtimeLights.hlsl, URP 17.7 of Unity 7000.0.0a22) — but its shadow (16 taps of the
// soft-shadow tent) and cookie only where the lamp can add light: false, and the lamp is to be skipped, when it is not on the
// mesh's light layers, its distance attenuation is 0 (past its range, behind a spot's cone) or, with needFacing, the surface
// faces away from it (N·L as URP's LightingPhysicallyBased computes it is 0). Exact: URP adds brdf · colour · (distance ·
// shadow) · N·L, which is exactly 0 then, whatever the shadow and the cookie say. The clusters know nothing of walls or facing:
// a pixel is handed every lamp near it, and each paid its shadow fetch before (Lossless optimization review, G1).
bool StealthAdditionalLight(uint i, InputData inputData, half4 shadowMask, AmbientOcclusionFactor aoFactor, bool receiveShadows,
    bool isSurfaceTypeTransparent, uint meshRenderingLayers, bool needFacing, out Light light)
{
#if USE_CLUSTER_LIGHT_LOOP
    int lightIndex = i;
#else
    int lightIndex = GetPerObjectLightIndex(i);
#endif
    light = GetAdditionalPerObjectLight(lightIndex, inputData.positionWS);
    if (!IsMatchingLightLayer(light, meshRenderingLayers)) return false;
    half NdotL = saturate(dot((half3)inputData.normalWS, light.direction)); // (as LightingPhysicallyBased: a half3 normal)
    if (!(light.distanceAttenuation > 0.0) || (needFacing && !(NdotL > 0.0))) return false;
    half4 occlusionProbeChannels = _AdditionalLightsOcclusionProbes[lightIndex];
    light.shadowAttenuation = AdditionalLightShadow(lightIndex, inputData.positionWS, light.direction, shadowMask, occlusionProbeChannels,
        receiveShadows, inputData.geometricNormalWS, inputData.positionCS.xy, true);
    real3 cookieColor = SampleAdditionalLightCookie(lightIndex, inputData.positionWS);
    light.color *= cookieColor;
    if (!isSurfaceTypeTransparent && ScreenSpaceOcclusionAvailable() && IsLightingFeatureEnabled(DEBUGLIGHTINGFEATUREFLAGS_AMBIENT_OCCLUSION))
        light.color *= aoFactor.directAmbientOcclusion;
    return true;
}

// URP's UniversalFragmentPBR(inputData, surfaceData) — copied line for line from URP 17.7 (Unity 7000.0.0a22, Lighting.hlsl
// and the two-argument overload in Lighting.deprecated.hlsl) — except that the additional lights are fetched by
// StealthAdditionalLight: a lamp that adds nothing to this pixel skips its shadow and cookie. On a URP upgrade compare it
// with the new UniversalFragmentPBR (the Meta Quest branches are left out: not a platform of ours).
URP_LIGHT_ACCUM4 StealthUniversalPBR(InputData inputData, SurfaceData surfaceData)
{
    bool isSpecularSetup = IsSpecularSetup(), useSpecularHighlights = UseSpecularHighlights(), useAlphaPremultiply = UseAlphaPremultiply();
    bool useClearCoat = UseClearCoat() || UseClearCoatMap(), receiveShadows = ReceiveShadows(), isSurfaceTypeTransparent = IsSurfaceTypeTransparent();
    bool useEnvironmentReflections = UseEnvironmentReflections();

    BRDFData brdfData = InitializeBRDFData(surfaceData, isSpecularSetup, useAlphaPremultiply);

#if defined(DEBUG_DISPLAY)
    float4 debugColor;

    if (CanDebugOverrideOutputColor(inputData, surfaceData, brdfData, debugColor))
    {
        return CompensateDebugColorForPreExposure(debugColor);
    }
    #endif

    BRDFData brdfDataClearCoat = CreateEmptyBRDFData();
    if (useClearCoat)
    {
        brdfDataClearCoat = InitializeBRDFDataClearCoat(surfaceData.clearCoatMask, surfaceData.clearCoatSmoothness, brdfData);
    }
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData, surfaceData, isSurfaceTypeTransparent);
    uint meshRenderingLayers = GetMeshRenderingLayer();

    Light mainLight = GetMainLight(inputData, shadowMask, aoFactor, receiveShadows, isSurfaceTypeTransparent);

    MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);

    LightingData lightingData = CreateLightingData(inputData, surfaceData);

    lightingData.giColor = GlobalIllumination(brdfData, brdfDataClearCoat, surfaceData.clearCoatMask,
                                              inputData.bakedGI, aoFactor.indirectAmbientOcclusion, inputData.positionWS,
                                              inputData.normalWS, inputData.viewDirectionWS, inputData.normalizedScreenSpaceUV, useClearCoat, useEnvironmentReflections);

    if (IsMatchingLightLayer(mainLight, meshRenderingLayers))
    {
        lightingData.mainLightColor = LightingPhysicallyBased(brdfData, brdfDataClearCoat,
                                                              mainLight,
                                                              inputData.normalWS, inputData.viewDirectionWS,
                                                              surfaceData.clearCoatMask, useSpecularHighlights, useClearCoat);
    }

    #if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();

    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK

        Light light;
        UNITY_BRANCH
        if (StealthAdditionalLight(lightIndex, inputData, shadowMask, aoFactor, receiveShadows, isSurfaceTypeTransparent, meshRenderingLayers, true, light))
        {
            lightingData.additionalLightsColor += LightingPhysicallyBased(brdfData, brdfDataClearCoat, light,
                                                                          inputData.normalWS, inputData.viewDirectionWS,
                                                                          surfaceData.clearCoatMask, useSpecularHighlights, useClearCoat);
        }
    }
    #endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light;
        UNITY_BRANCH
        if (StealthAdditionalLight(lightIndex, inputData, shadowMask, aoFactor, receiveShadows, isSurfaceTypeTransparent, meshRenderingLayers, true, light))
        {
            lightingData.additionalLightsColor += LightingPhysicallyBased(brdfData, brdfDataClearCoat, light,
                                                                          inputData.normalWS, inputData.viewDirectionWS,
                                                                          surfaceData.clearCoatMask, useSpecularHighlights, useClearCoat);
        }
    LIGHT_LOOP_END
    #endif

    #if defined(_ADDITIONAL_LIGHTS_VERTEX)
    lightingData.vertexLightingColor += inputData.vertexLighting * brdfData.diffuse;
    #endif

#if !defined(_EXPOSURE) && REAL_IS_HALF
    return min(CalculateFinalColor(lightingData, surfaceData.alpha), HALF_MAX);
#else
    return CalculateFinalColor(lightingData, surfaceData.alpha);
#endif
}

// URP's UniversalFragmentPBR with this lighting in its place: the same lights, shadows, AO, reflections and SSR.
half4 StealthFragmentPBR(InputData inputData, SurfaceData surfaceData, float fuzz)
{
    float3 N = inputData.normalWS, V = inputData.viewDirectionWS, P = inputData.positionWS;
    StealthBrdf b = StealthBrdfOf(surfaceData.albedo, surfaceData.metallic, surfaceData.smoothness, N, V, fuzz);
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData, surfaceData);
    uint meshRenderingLayers = GetMeshRenderingLayer();
    Light mainLight = GetMainLight(inputData, shadowMask, aoFactor);
    MixRealtimeAndBakedGI(mainLight, N, inputData.bakedGI);

    // what comes from all round: the room's reflection (and SSR), leaning to the normal where rough, fading where hidden
    float ao = aoFactor.indirectAmbientOcclusion;
    float a = sqrt(b.a2);
    float3 R = reflect(-V, N);
    float3 dominant = normalize(lerp(N, R, (1.0 - a) * (sqrt(1.0 - a) + a)));
    float specOcclusion = saturate(pow(abs(b.NoV + ao), exp2(-16.0 * a - 1.0)) - 1.0 + ao);
    float3 reflection = GlossyEnvironmentReflection(dominant, P, b.perceptualRoughness, 1.0, inputData.normalizedScreenSpaceUV);

    // (_StealthRectsOff, look and frame tools: 1 none of the fixtures' part; 4 their shade without their highlights —
    // the highlights are 2.5–3 ms of a 1440p frame in a big hall, the walks through the height map under 1, 2026-12-12)
    bool rects = _StealthArea > 0.5 && _StealthRectCount > 0.5 && (_StealthRectsOff < 0.5 || _StealthRectsOff > 3.5);
    bool panels = _StealthArea > 0.5 && _StealthPanelCount > 0.5;
    float3x3 basis = 0, invM = 0;
    if (panels || rects)
    {
        // the frame round the normal with x towards the eye (the LTC table's), and the matrix for this roughness and view
        float3 t1 = V - N * dot(V, N);
        t1 = dot(t1, t1) > 1e-8 ? normalize(t1) : (abs(N.y) < 0.99 ? normalize(cross(N, float3(0, 1, 0))) : float3(1, 0, 0));
        basis = float3x3(t1, cross(N, t1), N);
        invM = StealthLtcMatrix(b.perceptualRoughness, b.NoV);
    }

    // the grids' fixtures whose light the room carries: no light of their own, so no shadow map. Each one's light is in
    // the room's probes; here its highlight of its own shape (matt surfaces have theirs in the room's light already) and,
    // of both, how much the furniture between hides (the height map: the share lit, weighed as each fixture lights this
    // surface — a point's cosine over its distance squared; the weight only shares the shade out)
    float3 carried = 0;
    float shadeLit = 0, shadeAll = 0;
    UNITY_BRANCH
    if (rects)
    {
        bool shade = _RoomHeightScale.w > 0.5 && _StealthShadeOff < 0.5;
        bool glossy = b.perceptualRoughness < 0.8;
        int rectCount = min((int)_StealthRectCount, STEALTH_MAX_RECTS);
        [loop] for (int r = min((int)_StealthRectKeys, rectCount); r < rectCount; r++)
        {
            float4 rc = _StealthRects[r * 5], rroom = _StealthRects[r * 5 + 4];
            float3 rd = rc.xyz - P;
            float d2 = dot(rd, rd), rf = d2 / (rc.w * rc.w);
            UNITY_BRANCH
            if (rd.y > 0.02 && rd.y < 3.0 && rf < 1.0 && P.x >= rroom.x && P.z >= rroom.y && P.x <= rroom.z && P.z <= rroom.w)
            {
                float3 toRect = rd * rsqrt(max(d2, 1e-6));
                float NoL = saturate(dot(N, toRect));
                float window = saturate(1.0 - rf * rf);
                float weight = NoL * window * window / max(d2, 0.05);
                float share = 0.0;
                UNITY_BRANCH
                if (glossy && _StealthRectsOff < 3.5) share = StealthRectShare(r, P, basis, invM, false);
                float open = 1.0;
                UNITY_BRANCH
                if (shade && (weight > 0.02 || share > 1e-3)) open = StealthFurnitureShade(P, N, rc.xyz, 2.0 * _StealthRects[r * 5 + 1].x);
                float3 rgb = _StealthRects[r * 5 + 3].rgb;
                weight *= dot(rgb, 0.3333);
                shadeAll += weight;
                shadeLit += weight * open;
                carried += rgb * (share * open * StealthMicroShadow(NoL));
            }
        }
    }

    // the room's light from its probes: what comes straight from the carried fixtures keeps the share of them the
    // furniture leaves in sight; the rest — the bounce off the ceiling and the walls — what the furniture leaves of above
    float3 bounce = inputData.bakedGI;
    float sky = 1.0;
    UNITY_BRANCH
    if (_RoomHeightScale.w > 0.5 && _StealthSkyOff < 0.5 && dot(bounce, 1.0) > 1e-4) sky = StealthFurnitureSky(P, N);
    UNITY_BRANCH
    if (shadeLit < shadeAll * 0.995 || sky < 0.995)
    {
        float3 direct = min(RoomGIDirectAt(P, N), bounce);
        bounce = (bounce - direct) * sky + direct * (shadeAll > 0.0 ? shadeLit / shadeAll : 1.0);
    }
    UNITY_BRANCH
    if (_StealthProbeGI > 0.0) bounce += StealthProbeDiffuse(N, P, inputData.normalizedScreenSpaceUV) * _StealthProbeGI;
    float3 color = bounce * b.diffuse * (1.0 - b.specAlbedo) * lerp(ao, StealthMultiBounce(ao, b.diffuse), 0.5) // (the whole of it lifted a pale floor's corners to nothing)
        + reflection * b.specAlbedo * b.energy * specOcclusion;
    // (cloth's fibres in the light from all round: about what the lobe above reflects of an even sky — little head on, a third at the rim)
    float rim = 1.0 - b.NoV;
    color += bounce * b.sheen * ((0.06 + 0.3 * rim * rim * rim) * ao);

#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
#endif
    color += StealthDirect(b, N, V, mainLight.direction, mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation), 1.0);

    #if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light;
        // (a lamp out of reach here skips its shadow and cookie: every term below is × its distance attenuation, 0)
        UNITY_BRANCH
        if (StealthAdditionalLight(lightIndex, inputData, shadowMask, aoFactor, ReceiveShadows(), IsSurfaceTypeTransparent(), meshRenderingLayers, false, light))
            color += StealthDirect(b, N, V, light.direction, light.color * (light.distanceAttenuation * light.shadowAttenuation), 1.0);
    }
    #endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light;
        UNITY_BRANCH
        if (StealthAdditionalLight(lightIndex, inputData, shadowMask, aoFactor, ReceiveShadows(), IsSurfaceTypeTransparent(), meshRenderingLayers, false, light))
        {
            int k = -1;
            float4 lightPos = 0;
            float3 rawColor = 0;
            // (a lamp whose light does not reach this pixel — out of its range, or all in shadow — is not looked up:
            // the clusters do not know of walls, and a pixel is handed every lamp near it)
            float reach = light.distanceAttenuation * light.shadowAttenuation;
            int rk = -1;
            UNITY_BRANCH
            if ((panels || rects) && reach > 1e-5)
            {
                StealthLightData(lightIndex, lightPos, rawColor);
                if (panels) k = StealthPanelOf(lightPos.xyz);
                if (rects && k < 0) rk = StealthRectKeyOf(lightPos.xyz);
            }
            float3 radiance = light.color * reach;
            UNITY_BRANCH
            if (rk >= 0 && _StealthRectDiffuseOff < 0.5)
            {
                // its diffuse light from its face, not from a point: under the light's fall-off window, shadow and the
                // screen's occlusion (not its 1/d² or cookie, which the face has of itself). Diffuse only (its highlight
                // is below), with the face's own N·L: a wall's top beside it that sees only an edge gets that edge's light
                // (the point form's N·L there is 0, and its micro-shadow would take the rest)
                float3 toLight = lightPos.xyz - P;
                float window = light.distanceAttenuation * dot(toLight, toLight);
                float irradiance = StealthRectIrradiance(rk, P, basis) * window * light.shadowAttenuation * aoFactor.directAmbientOcclusion;
                float3 Ld = light.direction;
                float NoL = saturate(dot(N, Ld));
                float fd90 = 0.5 + 2.0 * b.perceptualRoughness * saturate(dot(Ld, SafeNormalize(Ld + V))) * saturate(dot(Ld, SafeNormalize(Ld + V)));
                float scatter = (1.0 + (fd90 - 1.0) * pow(1.0 - NoL, 5.0)) * (1.0 + (fd90 - 1.0) * pow(1.0 - b.NoV, 5.0));
                color += b.diffuse * (scatter * (1.0 - b.specAlbedo)) * rawColor * (irradiance * StealthMicroShadow(max(NoL, 0.5)));
            }
            else color += StealthDirect(b, N, V, light.direction, radiance, (k < 0 && rk < 0) ? 1.0 : 0.0);
            UNITY_BRANCH
            if (rk >= 0)
            {
                // a grid's fixture that is a light of its own: its face's highlight under the light's shadow
                float share = StealthRectShare(rk, P, basis, invM, true);
                color += rawColor * (share * light.shadowAttenuation * aoFactor.directAmbientOcclusion * StealthMicroShadow(saturate(dot(N, light.direction)))) * b.specAlbedo * b.energy;
            }
            UNITY_BRANCH
            if (k >= 0)
            {
                // the panels' highlight: their rectangles under the lamp's own fall-off window and shadow (not its
                // 1/d², which the rectangles have of themselves)
                float3 toLight = lightPos.xyz - P;
                float window = light.distanceAttenuation * dot(toLight, toLight);
                float share = StealthPanelsShare(k, P, basis, invM);
                color += rawColor * (share * window * light.shadowAttenuation * aoFactor.directAmbientOcclusion * StealthMicroShadow(saturate(dot(N, light.direction)))) * b.specAlbedo * b.energy;
            }
        }
    LIGHT_LOOP_END
    #endif

    // (the carried fixtures' highlights, gathered above)
    color += carried * aoFactor.directAmbientOcclusion * b.specAlbedo * b.energy;

    color += surfaceData.emission;
    return half4(min(color, HALF_MAX), surfaceData.alpha);
}

#endif
