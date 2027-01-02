// Stealth/Surface's, Stealth/Lit's and Stealth/Skin's own lighting, in the place of URP's UniversalFragmentPBR.
//
// What URP's mobile formula leaves out, and this puts back:
//  * Fresnel on lamp light: Schlick's F from the half vector (URP folds it into a constant: a lamp's highlight on a wall
//    was as weak seen along the wall as head on);
//  * height-correlated Smith visibility and GGX: highlights with the right shape and fall-off;
//  * energy kept on rough metals (multiple scattering, Fdez-Agüera's compensation from the split-sum terms);
//  * Burley's diffuse, and the diffuse giving up what the specular took (a glossy thing is not lit twice);
//  * reflections that fade where the surface is hidden (specular occlusion from the AO, Lagarde) and lean to the normal
//    on rough surfaces (the dominant direction);
//  * the ceiling fixtures as rectangles (the one light path): their light and their highlight have the shape of
//    their faces, from linearly transformed cosines (Heitz 2016; HDRP's GGX table) — a long soft panel on a glossy floor or
//    worktop instead of a round dot. In the fallback without the baked maps a fixture is an engine light, a point.
// (The engine lights' own panels and the carried fixtures' rectangles, the way before that path, went on 2026-12-27: never
// run beside it, their code alone was a quarter of a wall's pixel — 2.5 of 9.2 ms in a hospital corridor at 1440p.)
// URP's units are kept (no 1/π: a lamp of intensity I lights a white face at it by I).
#ifndef STEALTH_SURFACE_LIGHTING_INCLUDED
#define STEALTH_SURFACE_LIGHTING_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/AreaLighting.hlsl"
#include "RoomGI.hlsl"

// The house's furniture from straight above, a layer a storey (FurnitureHeights.cs): how high it reaches over the floor
// (r) and one minus where its underside is (g), both × how much of the texel it covers (b) — so the mips hold means.
TEXTURE2D_ARRAY(_RoomHeights);          // (read with URP's sampler_LinearClamp)
float4 _RoomHeightGrid;                 // the map's corner in the world (x, z), 1 / its size (x, z)
float4 _RoomHeightScale;                // the tallest height it holds, floor to floor, a texel in metres, storeys (0: no map)
// The bodies near the eye (BodyShades.cs: players, robots), as capsules: the light the room carries has no shadow map, so a
// body took nothing of it and seemed to float over the floor. Per body, three: the axis's lower end (w the radius), its
// upper end (w how much it shades: it fades in with nearness), its room's rectangle (x, z from – to).
#define STEALTH_MAX_BODIES 8
float _StealthBodyCount;
float4 _StealthBodies[STEALTH_MAX_BODIES * 3];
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
    b.f0 = min(lerp(kDielectricSpec.rgb, albedo, metallic), 1.0);     // (a metal's tint times its texture can pass 1: nothing gives back more than it got)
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
float3 StealthDirect(StealthBrdf b, float3 N, float3 V, float3 L, float3 radiance)
{
    float NoL = saturate(dot(N, L));
    if (NoL <= 0.0) return 0.0;
    float3 H = SafeNormalize(L + V);
    float NoH = saturate(dot(N, H)), LoH = saturate(dot(L, H));
    float d = NoH * NoH * (b.a2 - 1.0) + 1.0;
    float D = b.a2 / (d * d);                                          // × 1/π, and × π for URP's units: gone
    float vis = 0.5 / (NoL * sqrt(b.NoV * b.NoV * (1.0 - b.a2) + b.a2) + b.NoV * sqrt(NoL * NoL * (1.0 - b.a2) + b.a2) + 1e-5);
    float3 F = StealthFresnel(b.f0, b.f90, LoH);
    float3 specular = D * vis * F * b.energy;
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

#ifdef STEALTH_SKIN
// Skin (Stealth/Skin): light goes into it and comes out beside where it went in — red some millimetres off, green less, blue least. So the edge of the
// light on a cheek is soft and red, not a grey line, and the pores and folds under a lamp are filled with red first.
#define STEALTH_SKIN_REACH float3(0.28, 0.12, 0.07)     // how far past the edge of the light each colour still gets some, as N·L on a face's curves

// How much nearer the lamp (metres) a shadow is asked for, or the head's own shadow cuts that edge off: nothing where the skin faces the lamp (a cuff's
// and a fringe's shadow stay), a hair's breadth at the edge, and past it the way through a head's round to where the light went in.
float StealthSkinDeep(float NdotL) { return 0.006 * saturate(1.0 - 4.0 * NdotL) + 0.18 * saturate(-NdotL); }

// The normal each colour sees, a row each: one that goes far sees a smoother face (the mapped normal led towards the mesh's own).
float3x3 StealthSkinNormals(float3 N, float3 flatN)
{
    return float3x3(normalize(lerp(N, flatN, 0.7)), normalize(lerp(N, flatN, 0.35)), normalize(lerp(N, flatN, 0.15)));
}

// A lamp's diffuse light on skin, in place of N·L: each colour runs softly to nothing past the edge; facing the lamp it is N·L (the albedo is what a
// flat piece of skin gives back, its scattering in it).
float3 StealthSkinLight(float3x3 normals, float3 L)
{
    float3 nl = mul(normals, L), w = STEALTH_SKIN_REACH, band = saturate((nl + w) / (2.0 * w));
    return lerp(w * band * band, nl, step(w, nl));
}

// A half shade on skin: its red edge is wider (a cast shadow's, a fold's) — a little: a strand's thin shadow is half shade all over, and redder it read as a scratch.
float3 StealthSkinShade(float open) { return 1.0 - pow(saturate(1.0 - open), float3(1.3, 1.1, 1.0)); }

// StealthDirect on skin: that light, and two shines — the skin's own broad one and a thin oily one over it.
float3 StealthDirectSkin(StealthBrdf b, float3 N, float3x3 normals, float3 V, float3 L, float3 light, float open)
{
    float NoL = saturate(dot(N, L));
    float3 H = SafeNormalize(L + V);
    float NoH = saturate(dot(N, H)), LoH = saturate(dot(L, H));
    float2 a2 = float2(b.a2, max(b.a2 * 0.20, HALF_MIN_SQRT * HALF_MIN_SQRT)), d = NoH * NoH * (a2 - 1.0) + 1.0;
    float2 vis = 0.5 / (NoL * sqrt(b.NoV * b.NoV * (1.0 - a2) + a2) + b.NoV * sqrt(NoL * NoL * (1.0 - a2) + a2) + 1e-5);
    float shine = dot(a2 / (d * d) * vis, float2(0.90, 0.10));
    float3 specular = shine * StealthFresnel(b.f0, b.f90, LoH) * b.energy * (NoL * open);
    float3 diffuse = b.diffuse * (1.0 - b.specAlbedo) * StealthSkinLight(normals, L) * StealthSkinShade(open);
    return (diffuse + specular) * light * StealthMicroShadow(max(NoL, 0.35));
}
#define STEALTH_DIRECT(light) StealthDirectSkin(b, N, skinN, V, light.direction, light.color * light.distanceAttenuation, light.shadowAttenuation)
#else
#define STEALTH_DIRECT(light) StealthDirect(b, N, V, light.direction, light.color * (light.distanceAttenuation * light.shadowAttenuation))
#endif

// Whether a lamp that way (L) can light the surface at all: its N·L is over 0 — skin's as far past the edge as its red goes, by the mapped normal or the
// mesh's own, whichever is nearer the lamp (each colour's lies between the two: StealthSkinNormals).
bool StealthFaces(InputData inputData, float3 L)
{
#ifdef STEALTH_SKIN
    return max(dot(inputData.normalWS, L), dot(normalize(inputData.geometricNormalWS), L)) > -STEALTH_SKIN_REACH.r;
#else
    return dot(inputData.normalWS, L) > 0.0;
#endif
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
    float lift = 0.05 + 0.04 * (1.0 - abs(N.y)), perTexel = rcp(_RoomHeightScale.z);
    float3 from = P + N * lift;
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
            // (written out, with everything a step shares with the others outside it: this walk was a fifth of a floor's
            // pixel, 2026-12-17. dir is of length 1, so the way gone is along; N too, so lift and away are the clearance)
            float open = 1.0, ya = h0, far = rise / dir.y, away = dot(dir, N);
            float2 at = (from.xz - _RoomHeightGrid.xy) * _RoomHeightGrid.zw, go = dir.xz * _RoomHeightGrid.zw;
            [unroll] for (int k = 0; k < STEALTH_SKY_STEPS; k++)
            {
                const float u = (k + 0.5) / STEALTH_SKY_STEPS, v = (k + 1.0) / STEALTH_SKY_STEPS;
                float along = far * (u * u), yb = h0 + rise * (v * v);
                float blur = min(0.02 + 0.35 * along, lift + away * along);
                float lod = min(log2(max(blur * perTexel, 1.0)), 5.0);
                float3 m = SAMPLE_TEXTURE2D_ARRAY_LOD(_RoomHeights, sampler_LinearClamp, at + go * along, storey, lod).rgb;
                float2 span = m.rg * (_RoomHeightScale.x / max(m.b, 1e-3));
                float meets = saturate((min(yb, span.x) - max(ya, _RoomHeightScale.x - span.y) + 0.01) * 100.0);
                open = min(open, 1.0 - saturate(m.b * 1.15 - 0.05) * meets);
                ya = yb;
            }
            lit += weight * open;
            all += weight;
        }
    }
    return all > 0.0 ? lerp(1.0, lit / all, STEALTH_SKY_SHARE) : 1.0;
}

// What the bodies near a surface hide of the light the room carries: x of its bounce, from all round (the part of the
// half-space over the surface the nearest ball of the capsule fills), y of what comes straight from the fixtures, along
// toLight — their mean direction weighed by what each gives here; its length says how much they agree (1: one lamp, a
// shadow under the body; many all round: nothing with a shape). A body does not shade itself.
float2 StealthBodyShade(float3 P, float3 N, float3 toLight)
{
    float2 open = 1.0;
    float agree = length(toLight);
    float3 dir = toLight / max(agree, 1e-4);
    int count = min((int)_StealthBodyCount, STEALTH_MAX_BODIES);
    [loop] for (int k = 0; k < count; k++)
    {
        float4 a = _StealthBodies[k * 3], b = _StealthBodies[k * 3 + 1], room = _StealthBodies[k * 3 + 2];
        float3 pa = a.xyz - P;
        // (in its room and on its storey, within the reach of a shadow: no shade through a wall or a slab)
        UNITY_BRANCH
        if (P.x >= room.x && P.z >= room.y && P.x <= room.z && P.z <= room.w && pa.y > -3.0 && pa.y < 1.5 && dot(pa.xz, pa.xz) < 9.0)
        {
            float r = a.w;
            float3 ab = b.xyz - a.xyz;
            float len2 = max(dot(ab, ab), 1e-4);
            float3 d = pa + ab * saturate(-dot(pa, ab) / len2);        // to the nearest point of its axis
            float l = max(length(d), 1e-3), facing = dot(N, d) / l, away = l / r;
            // its own surface: inside the capsule, or just over it and looking out
            float other = smoothstep(0.7, 0.9, away) * (1.0 - (1.0 - smoothstep(1.3, 1.7, away)) * (1.0 - smoothstep(0.1, 0.4, facing))) * b.w;
            float hidden = saturate(saturate(facing) * r * r / (l * l));
            open.x *= 1.0 - other * hidden;
            // the nearest the way to the light comes to the axis, against how far along it that is: a wide soft cone
            float along = dot(dir, ab);
            float t = saturate((dot(-pa, ab) - dot(-pa, dir) * along) / max(len2 - along * along, 1e-4 * len2));
            float3 q = pa + ab * t;
            float x = max(dot(q, dir), 1e-3);
            float lit = smoothstep(0.0, 1.0, (length(q - dir * x) - r) / x + 0.5);
            open.y *= 1.0 - other * agree * agree * (1.0 - lit) * step(2e-3, x) * (1.0 - smoothstep(1.5, 3.0, length(pa.xz))); // (gone by the gate above: no edge on the floor)
        }
    }
    return open;
}

// A lamp's size-aware shadow, as URP's SampleShadow_PCSS_Punctual (URP 17.7, Core's PCSS.hlsl) draws it, for fewer reads.
// URP searches with 24 reads and then always filters with 16 more; but a pixel whose whole search sees nothing in the way is
// lit, and one that sees nothing but blockers over a disc its filter does not outgrow is dark: only the rest is filtered.
// The search reads four depths at a time: 12 gathers on URP's disc and one in its middle (what is thinner than the gaps
// between them). 13 reads for 40 on a floor or a far wall, 29 at a shadow's edge — and on a wall close beside its lamp,
// which lies askew in the shadow map and so shades itself in the search. The soft shadows were 3200 of the 7100 steps of a
// wall's pixel under three lamps (traced in a hospital corridor, 2026-12-16).
#define STEALTH_SHADOW_SEARCH 12
#define STEALTH_SHADOW_FILTER 16 // (URP's reads of the filter, as our quality asks; any other count takes its own loop)

// URP's disc (GetFibonacciSpiralDirection(i) · sqrt((i + 0.5) / count)) for the two counts, two reads to a row.
static const float4 k_StealthSearchDisc[STEALTH_SHADOW_SEARCH / 2] =
{
    float4(0.204124145, 0, -0.260699267, 0.238821884), float4(0.0399042013, -0.454687792, 0.328594541, 0.428593391),
    float4(-0.603011395, -0.106664225, 0.571225035, -0.363366609), float4(-0.191063595, 0.71074705, -0.364378997, -0.701589586),
    float4(0.790556673, 0.288710029, -0.822442486, 0.339492303), float4(0.396471625, -0.847236833, 0.292982446, 0.934074205),
};
static const float4 k_StealthFilterDisc[STEALTH_SHADOW_FILTER / 2] =
{
    float4(0.176776695, 0, -0.225772188, 0.206825818), float4(0.034558052, -0.393771179, 0.28457122, 0.371172764),
    float4(-0.522223187, -0.0923739287, 0.494695392, -0.314684715), float4(-0.165465927, 0.615525001, -0.315561468, -0.607594404),
    float4(0.684642162, 0.250030219, -0.712256086, 0.294008958), float4(0.343354499, -0.73372862, 0.253730241, 0.80893199),
    float4(-0.764745892, -0.443185876, 0.897133984, -0.19723239), float4(-0.547506905, 0.778772232, -0.126486773, -0.976089697),
};

half StealthSoftShadow(int lightIndex, int slice, float4 shadowCoord, float2 positionSS, half strength)
{
#if !defined(SHADER_API_GLES3) && !defined(URP_SHADER_API_GLCORE)
    float3 c = shadowCoord.xyz / shadowCoord.w;
    float4 params = _AdditionalLightsPCSSData[lightIndex];             // (softness, least filter radius, search reads, filter reads)
    float4 zBuffer = _AdditionalLightsPCSSData[MAX_VISIBLE_LIGHTS + lightIndex];
    float4 atlas = _AdditionalLightsPCSSData[2 * MAX_VISIBLE_LIGHTS + slice];
    if (atlas.z <= 0.0 || BEYOND_SHADOW_FAR(c)) return half(1.0); // (a slice never drawn, as URP)

    float angle = InterleavedGradientNoise(positionSS, (uint)_AdditionalShadowFadeParams.z) * 2.0 * PI;
    float2 jitter = float2(sin(angle), cos(angle));
    float2 texel = rcp(_AdditionalShadowmapSize.zw);
    float4 bounds = float4(atlas.x + 0.5 * texel.x, atlas.x + atlas.z - 0.5 * texel.x, atlas.y + 0.5 * texel.y, atlas.y + atlas.w - 0.5 * texel.y);
    float softest = 0.04 * (atlas.z * _AdditionalShadowmapSize.z / 512.0);

    // 1) what stands in the way, over the disc the lamp's size can throw
    float radius = min(params.x + 1e-6, softest) * 4096.0;
    float sum = 0.0, blocked = 0.0, seen = 0.0;
    // (the disc turned by the jitter, in the atlas; a read past the face counts for nothing. Two reads a turn from a table:
    // one costs a dozen steps and no branch — it was 31, and the search with the filter a third of a floor's pixel,
    // 2026-12-17. Not written out whole: that keeps twice the registers)
    float2 turnX = float2(jitter.y, -jitter.x) * texel, turnY = float2(jitter.x, jitter.y) * texel;
    float4 mid = 0.5 * (bounds.xzxz + bounds.ywyw), reach = 0.5 * (bounds.ywyw - bounds.xzxz);
    {
        float4 depth = _AdditionalLightsShadowmapTexture.GatherRed(sampler_PointClamp, c.xy);
        float4 closer = all(abs(c.xy - mid.xy) <= reach.xy) ? float4(COMPARE_DEVICE_DEPTH_CLOSER(depth, c.z)) : 0.0;
        sum = dot(depth, closer);
        blocked = dot(closer, 1.0);
        seen = all(abs(c.xy - mid.xy) <= reach.xy) ? 4.0 : 0.0;
    }
    float2 spanX = turnX * radius, spanY = turnY * radius;
    [loop] for (int i = 0; i < STEALTH_SHADOW_SEARCH / 2; i++)
    {
        float4 o = k_StealthSearchDisc[i];
        float4 uv = c.xyxy + spanX.xyxy * o.xxzz + spanY.xyxy * o.yyww;
        bool4 at = abs(uv - mid) <= reach;
        float2 inside = float2(at.x && at.y, at.z && at.w);
        float4 near = _AdditionalLightsShadowmapTexture.GatherRed(sampler_PointClamp, uv.xy);
        float4 far = _AdditionalLightsShadowmapTexture.GatherRed(sampler_PointClamp, uv.zw);
        float4 nearer = inside.x * float4(COMPARE_DEVICE_DEPTH_CLOSER(near, c.z)), farther = inside.y * float4(COMPARE_DEVICE_DEPTH_CLOSER(far, c.z));
        sum += dot(near, nearer) + dot(far, farther);
        blocked += dot(nearer + farther, 1.0);
        seen += 4.0 * (inside.x + inside.y);
    }
    // 2) how wide its edge is here (URP's fit, word for word)
    float lit = 1.0;
    UNITY_BRANCH
    if (blocked > 0.0)
    {
        float blocker = sum / blocked;
        float dist = min(1.0 / (zBuffer.z * blocker + zBuffer.w), 7.5), dist2 = dist * dist;
        float scale = 3.298300241 - 2.001364639 * dist + 0.4967311427 * dist2 - 0.05464058455 * dist * dist2 + 0.0021974 * dist2 * dist2;
        float width = max(min(params.x * scale, softest) * PenumbraSizePunctual(c.z, blocker), params.y) * 4096.0;
        // 3) the filter, URP's. (Near the lamp it is wider than the search: light reaches in from past the search's disc)
        lit = 0.0;
        UNITY_BRANCH
        if (blocked < seen || width > radius)
        {
            UNITY_BRANCH
            if ((int)params.w == STEALTH_SHADOW_FILTER)
            {
                float2 stepX = turnX * width, stepY = turnY * width;
                float open = 0.0, on = 0.0;
                [loop] for (int j = 0; j < STEALTH_SHADOW_FILTER / 2; j++)
                {
                    float4 o = k_StealthFilterDisc[j];
                    float4 uv = c.xyxy + stepX.xyxy * o.xxzz + stepY.xyxy * o.yyww;
                    bool4 at = abs(uv - mid) <= reach;
                    float2 inside = float2(at.x && at.y, at.z && at.w);
                    open += inside.x * SAMPLE_TEXTURE2D_SHADOW(_AdditionalLightsShadowmapTexture, sampler_LinearClampCompare, float3(uv.xy, c.z)).r
                          + inside.y * SAMPLE_TEXTURE2D_SHADOW(_AdditionalLightsShadowmapTexture, sampler_LinearClampCompare, float3(uv.zw, c.z)).r;
                    on += inside.x + inside.y;
                }
                lit = on > 0.0 ? open / on : 1.0;
            }
            else lit = PCSS_Punctual(c, width, texel, bounds, jitter, _AdditionalLightsShadowmapTexture, sampler_LinearClampCompare, (int)params.w);
        }
    }
    return LerpWhiteTo(half(lit), strength);
#else
    return half(1.0);
#endif
}

// The shadows of what moves under a ceiling fixture (MoverShadows.cs): up to 8
// small maps in a row of one texture, each a view from a fixture's light straight down — a texel keeps how far under the
// light the nearest robot or person is, over the furthest drop kept. MoverShadowRules.Texel and Penumbra, line for line.
TEXTURE2D(_MoverShadowTex);             // r: how far under the light the nearest of what moves is, over the furthest kept; g: 0 where anything is; its coarser copies hold the means
float _MoverShadowCount;                // maps this frame (0: none — the bodies' capsules shade)
float4 _MoverShadowAt[8];               // a map's light (x, y, z) and half the side of a square panel as large as its face
float4 _MoverShadowTune;                // texels a metre at a metre under the light over the map's side, the furthest drop, the map's side, the bias in metres
float4 _MoverShadowSize;                // 1 / the texture's width and height in texels, the coarsest copy read
// What a square of a map holds round a texel place, `lod` copies down (each copy's texel the mean of four of the finer):
// the share of it that something covers, and the mean of how far under the light that is, metres.
float2 StealthMoverRead(int tile, float2 at, float lod, float side, float far)
{
    float edge = 0.5 * exp2(ceil(lod)) + 0.5; // (a look stays inside its own map: the next one lies beside it)
    float2 t = clamp(at, edge, side - edge);
    float2 uv = float2(t.x + tile * side, t.y) * _MoverShadowSize.xy;
    // (between two copies, both: this sampler takes the nearer one alone, and an edge would widen in steps)
    float finer = floor(lod);
    float2 kept = lerp(SAMPLE_TEXTURE2D_LOD(_MoverShadowTex, sampler_LinearClamp, uv, finer).rg,
        SAMPLE_TEXTURE2D_LOD(_MoverShadowTex, sampler_LinearClamp, uv, ceil(lod)).rg, lod - finer);
    float covered = saturate(1.0 - kept.y);
    return float2(covered, covered > 0.002 ? (kept.x - kept.y) / covered * far : far);
}
// What of a fixture's light the things that move leave a place (x), and whether its map — number `tile` of this frame's —
// covers the place (y; MoverShadows): the light is a panel, so a shadow's edge is as wide as the panel is seen past what
// casts it — first the mean drop of what stands over the place as far round as a panel could be hidden, then the share
// covered in a square as wide as the edge that makes (MoverShadowRules.Penumbra, Level, Open: the same lines).
float2 StealthMoverTile(int tile, float3 P)
{
    float2 shade = float2(1.0, 0.0);
    {
        float4 map = _MoverShadowAt[tile];
        float3 d = P - map.xyz;
        float drop = -d.y, side = _MoverShadowTune.z, far = _MoverShadowTune.y;
        UNITY_BRANCH
        if (drop > 0.1 && drop < far)
        {
            float2 at = (0.5 + d.xz * (_MoverShadowTune.x / drop)) * side;
            UNITY_BRANCH
            if (min(min(at.x, at.y), side - max(at.x, at.y)) > 1.0)
            {
                float texels = side * _MoverShadowTune.x / drop; // (a metre at the place, in the map's texels)
                // (what may stand in the way is at most a person's height over the place)
                float high = max(drop - 2.0, 0.3);
                float about = 2.0 * map.w * (drop - high) / high * texels;
                float2 seen = StealthMoverRead(tile, at, clamp(log2(max(about * 0.75, 1.0)), 0.0, _MoverShadowSize.z), side, far);
                float open = 1.0;
                UNITY_BRANCH
                if (seen.x > 0.002)
                {
                    float blocker = clamp(seen.y, 0.1, drop);
                    float wide = 2.0 * map.w * (drop - blocker) / blocker * texels;
                    float2 kept = StealthMoverRead(tile, at, clamp(log2(max(wide * 0.75, 1.0)), 0.0, _MoverShadowSize.z), side, far);
                    open = 1.0 - kept.x * saturate((drop - _MoverShadowTune.w - kept.y) / _MoverShadowTune.w);
                }
                shade = float2(open, 1.0);
            }
        }
    }
    return shade;
}
// URP's AdditionalLightShadow(…, usePCSS: true), but a size-aware lamp's shadow by StealthSoftShadow. (The project bakes no
// shadows; a variant that has them, or a light with another filter, takes URP's own.)
half StealthLampShadow(int lightIndex, float3 positionWS, half3 lightDirection, half4 shadowMask, half4 occlusionProbeChannels, bool receiveShadows, float3 normalWS, float2 positionSS)
{
    half result = half(1.0);
    half4 shadowParams = GetAdditionalLightShadowParams(lightIndex);
    UNITY_BRANCH
    if (ShadowsPCSSAvailable() && AdditionalLightShadowsAvailable() && receiveShadows && !BakedShadowsAvailable()
        && shadowParams.y == SOFT_SHADOW_QUALITY_PCSS)
    {
        int slice = shadowParams.w;
        UNITY_BRANCH
        if (slice >= 0)
        {
            if (shadowParams.z) slice += CubeMapFaceID(-lightDirection);
            float3 from = positionWS;
            if (_SHADOW_RECEIVER_NORMAL_BIAS) from += normalWS * GetAdditionalLightShadowReceiverNormalBias(lightIndex);
            half shadow = StealthSoftShadow(lightIndex, slice, mul(_AdditionalLightsWorldToShadow[slice], float4(from, 1.0)), positionSS, shadowParams.x);
            result = lerp(shadow, half(1.0), GetAdditionalLightShadowFade(positionWS));
        }
    }
    else result = AdditionalLightShadow(lightIndex, positionWS, lightDirection, shadowMask, occlusionProbeChannels, receiveShadows, normalWS, positionSS, true);
    return result;
}

// One lamp of the additional-lights loop as URP's GetAdditionalLight(i, inputData, shadowMask, aoFactor, receiveShadows,
// isSurfaceTypeTransparent) fetches it (RealtimeLights.hlsl, URP 17.7 of Unity 7000.0.0a22) — but its shadow (16 taps of the
// soft-shadow tent) and cookie only where the lamp can add light: false, and the lamp is to be skipped, when it is not on the
// mesh's light layers, its distance attenuation is 0 (past its range, behind a spot's cone) or the surface
// faces away from it (N·L as URP's LightingPhysicallyBased computes it is 0), or its cookie is black. Exact: URP adds brdf · colour · (distance ·
// shadow) · N·L, which is exactly 0 then, whatever the shadow and the cookie say. The clusters know nothing of walls or facing:
// a pixel is handed every lamp near it, and each paid its shadow fetch before (Lossless optimization review, G1).
bool StealthAdditionalLight(uint i, InputData inputData, half4 shadowMask, AmbientOcclusionFactor aoFactor, bool receiveShadows,
    bool isSurfaceTypeTransparent, uint meshRenderingLayers, out Light light)
{
#if USE_CLUSTER_LIGHT_LOOP
    int lightIndex = i;
#else
    int lightIndex = GetPerObjectLightIndex(i);
#endif
    light = GetAdditionalPerObjectLight(lightIndex, inputData.positionWS);
    if (!IsMatchingLightLayer(light, meshRenderingLayers)) return false;
    if (!(light.distanceAttenuation > 0.0) || !StealthFaces(inputData, light.direction)) return false;
    // A short spot with no shadow map (a desk lamp, equipment's working light) is shut in by the plan's walls: standing
    // by one it lit the next room's floor and corner (RoomGI.hlsl, LightGrid.WallBetween). The ifs are nested: the
    // compiler would walk the cells for every lamp otherwise (&& does not stop early).
    UNITY_BRANCH
    if (_LampWallRange > 0.0 && GetAdditionalLightShadowParams(lightIndex).w < 0.0)
    {
#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
        float4 lampAt = _AdditionalLightsBuffer[lightIndex].position;
        float4 lampFade = _AdditionalLightsBuffer[lightIndex].attenuation;
#else
        float4 lampAt = _AdditionalLightsPosition[lightIndex];
        float4 lampFade = _AdditionalLightsAttenuation[lightIndex];
#endif
        // (x is 1 / range² on a desktop; z is a spot's 1 / (cos inner − cos outer), 0 for a point light, asked only in the bunker: _LampWallPoint; a directional light has no place)
        UNITY_BRANCH
        if (lampAt.w > 0.5 && (lampFade.z > 0.0 || (_LampWallPoint > 0.0 && lampFade.x * _LampWallPoint * _LampWallPoint <= 1.001)) && lampFade.x * _LampWallRange * _LampWallRange >= 0.999)
        {
            // (in the bunker the light so cut is a room's, not a desk lamp's: its edge is as soft as the fixture is wide)
            if (_LampWallPoint > 0.0)
                lampAt.xyz = StealthLampSpread(inputData.positionWS, lampAt.xyz, InterleavedGradientNoise(inputData.positionCS.xy, (uint)_AdditionalShadowFadeParams.z));
            UNITY_BRANCH
            if (StealthWallBetween(inputData.positionWS, normalize(inputData.geometricNormalWS), lampAt.xyz)) return false;
        }
    }
    // (the cookie before the shadow: where it is black nothing is lit)
    real3 cookieColor = SampleAdditionalLightCookie(lightIndex, inputData.positionWS);
    UNITY_BRANCH
    if (!(cookieColor.r + cookieColor.g + cookieColor.b > 0.0)) return false;
    half4 occlusionProbeChannels = _AdditionalLightsOcclusionProbes[lightIndex];
    float3 shadeAt = inputData.positionWS;
#ifdef STEALTH_SKIN
    shadeAt += light.direction * StealthSkinDeep(dot(inputData.normalWS, light.direction));
#endif
    light.shadowAttenuation = StealthLampShadow(lightIndex, shadeAt, light.direction, shadowMask, occlusionProbeChannels,
        receiveShadows, inputData.geometricNormalWS, inputData.positionCS.xy);
    light.color *= cookieColor;
    if (!isSurfaceTypeTransparent && ScreenSpaceOcclusionAvailable() && IsLightingFeatureEnabled(DEBUGLIGHTINGFEATUREFLAGS_AMBIENT_OCCLUSION))
        light.color *= aoFactor.directAmbientOcclusion;
    return true;
}

// The moon (URP's GetMainLight) with its shadow read only where it can light the surface: facing it, and burning. Exact:
// elsewhere its term is 0 whatever the shadow says (N·L, or its colour), and its 16 reads were paid by every pixel — the
// ceilings and the far walls of every room among them. (Nothing else takes the shadow: no lightmaps to subtract it from.)
Light StealthMainLight(InputData inputData, half4 shadowMask, AmbientOcclusionFactor aoFactor, bool receiveShadows, bool isSurfaceTypeTransparent)
{
    Light light = GetMainLight();
    UNITY_BRANCH
    if (StealthFaces(inputData, light.direction) && light.color.r + light.color.g + light.color.b > 0.0)
    {
        // (a place the sky's light cannot reach — most of a house: 0.9 ms of a 1440p frame went into that light's shadows, 2026-12-27)
        UNITY_BRANCH
        if (StealthNoSky(inputData.positionWS, normalize(inputData.geometricNormalWS))) light.shadowAttenuation = 0.0;
        else light = GetMainLight(inputData, shadowMask, aoFactor, receiveShadows, isSurfaceTypeTransparent);
    }
    return light;
}

// URP's UniversalFragmentPBR with this lighting in its place: the same lights, shadows, AO, reflections and SSR. The room's
// solved light is added here (inputData.bakedGI comes without it): which of its parts a surface wants is known only here.
half4 StealthFragmentPBR(InputData inputData, SurfaceData surfaceData, float fuzz)
{
    float3 N = inputData.normalWS, V = inputData.viewDirectionWS, P = inputData.positionWS;
    StealthBrdf b = StealthBrdfOf(surfaceData.albedo, surfaceData.metallic, surfaceData.smoothness, N, V, fuzz);
    half4 shadowMask = CalculateShadowMask(inputData);
    AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData, surfaceData);
    uint meshRenderingLayers = GetMeshRenderingLayer();
    Light mainLight = StealthMainLight(inputData, shadowMask, aoFactor, ReceiveShadows(), IsSurfaceTypeTransparent());
    MixRealtimeAndBakedGI(mainLight, N, inputData.bakedGI);

    // what comes from all round: the room's reflection (and SSR), leaning to the normal where rough, fading where hidden
    float ao = aoFactor.indirectAmbientOcclusion;
    float a = sqrt(b.a2);
    float3 R = reflect(-V, N);
    float3 dominant = normalize(lerp(N, R, (1.0 - a) * (sqrt(1.0 - a) + a)));
    float specOcclusion = saturate(pow(abs(b.NoV + ao), exp2(-16.0 * a - 1.0)) - 1.0 + ao);
    // (a reflected ray that a bevel or a normal map turns into the surface itself sees the surface, not the room)
    float horizon = saturate(1.0 + dot(dominant, normalize(inputData.geometricNormalWS)));
    specOcclusion *= horizon * horizon;
#ifdef STEALTH_MIRROR_BY_PIXEL
    // (RoomProbes.MirrorFrom, MirrorMetal, pixel by pixel: on matt ones the room's picture is a veil and grain; what the
    // screen has to mirror stays on all)
    float mirrors = UseEnvironmentReflections() ? max(smoothstep(0.45, 0.6, surfaceData.smoothness), smoothstep(0.3, 0.5, surfaceData.metallic)) : 0.0;
    float3 reflection = GlossyEnvironmentReflection(dominant, P, b.perceptualRoughness, 1.0, inputData.normalizedScreenSpaceUV, mirrors > 0.0);
    UNITY_BRANCH
    if (mirrors > 0.0 && mirrors < 1.0)
        reflection = lerp(GlossyEnvironmentReflection(dominant, P, b.perceptualRoughness, 1.0, inputData.normalizedScreenSpaceUV, false), reflection, mirrors);
#else
    float mirrors = UseEnvironmentReflections() ? 1.0 : 0.0;
    float3 reflection = GlossyEnvironmentReflection(dominant, P, b.perceptualRoughness, 1.0, inputData.normalizedScreenSpaceUV);
#endif
    // (a lift's steel walls mirror each other: no room's picture is taken in the cab, and it was black)
    int cab = StealthLiftCab(P, N);
    UNITY_BRANCH
    if (cab >= 0 && mirrors > 0.0) reflection = max(reflection, mirrors * StealthLiftCabSeen(cab, dominant, b.perceptualRoughness));

    float3x3 basis = 0, invM = 0;
    UNITY_BRANCH
    if (_LampBake > 0.5)
    {
        // the frame round the normal with x towards the eye (the LTC table's), and the matrix for this roughness and view
        float3 t1 = V - N * dot(V, N);
        t1 = dot(t1, t1) > 1e-8 ? normalize(t1) : (abs(N.y) < 0.99 ? normalize(cross(N, float3(0, 1, 0))) : float3(1, 0, 0));
        basis = float3x3(t1, cross(N, t1), N);
        invM = StealthLtcMatrix(b.perceptualRoughness, b.NoV);
    }

    float shadeAll = 0;
    // (what hides the fixtures is weighed by the surface itself, not by its grain: with the mapped normal a bump that turned
    // from every fixture had none to be hidden from and stayed lit, the next one was shaded — salt on every pack and shelf
    // back inside a cupboard, play of 2026-12-22)
    float3 flatN = normalize(inputData.geometricNormalWS);
#ifdef STEALTH_SKIN
    float3x3 skinN = StealthSkinNormals(N, flatN);
#endif
    float3 shadeFrom = 0;                                              // (the fixtures' mean direction, as each lights this surface)
    // the house's baked lamp shadows (LampBake.cs): x the share of the room's own fixtures' light that arrives here,
    // y the room (its colour in the table), z 1 while the house has its maps
    float3 baked = float3(1.0, 0.0, 0.0);
    UNITY_BRANCH
    if (_LampBake > 0.5) baked = float3(StealthLampBakeShare(P, flatN), StealthLampBakeCell(P + flatN * _LampBakeTune.y), 1.0);
    // The one light path (_LampBake 1, LampFixtures.cs): no ceiling fixture is an engine light. The surface walks the
    // fixtures of its own room that reach its cell — every one, whether it had a Light of its own or the room's probes
    // carried it — and takes from each the light of its face (a flat face's form factor near it, four points of the face far off; a
    // spot's as a point in its cone) and its highlight, under the fade to its reach, the room's baked share and what
    // moves: in the fixture's own map where it has one this frame, by the bodies' capsules otherwise (gathered apart).
    // LampFixtureRules.Far holds the far form line for line, Near the fade between the two.
    int2 fixtureRun = 0;
    UNITY_BRANCH
    if (baked.y > 0.5) fixtureRun = StealthFixtureRun(P + flatN * _LampBakeTune.y);
    bool onePath = fixtureRun.y > 0;
    float3 faceLight = 0.0, faceGlint = 0.0, bareLight = 0.0, bareGlint = 0.0;
    UNITY_BRANCH
    if (onePath && baked.x > 0.001)                                    // (where none of their light arrives there is nothing to walk for)
    {
        bool glossyFace = b.perceptualRoughness < 0.8;
        float3 moverAt = P + flatN * 0.03;
        float3x3 identity = float3x3(1, 0, 0, 0, 1, 0, 0, 0, 1);
        int fixtureEnd = fixtureRun.x + fixtureRun.y;
        [loop] for (int listed = fixtureRun.x; listed < fixtureEnd; listed++)
        {
            int fixture = (int)_LampFixtureCells[listed];
            float4 face = _LampFixtures[fixture * 4];
            float4 size = _LampFixtures[fixture * 4 + 1];
            float3 toFace = face.xyz - P;
            float3 toLamp = float3(toFace.x, size.z - P.y, toFace.z);
            float lampD2 = dot(toLamp, toLamp), reach = lampD2 * face.w;
            UNITY_BRANCH
            if (face.w > 0.0 && reach < 1.0 && toFace.y > 1e-3)        // (level with its face or above it: it gives nothing up)
            {
                float4 lamp = _LampFixtures[fixture * 4 + 2];
                float2 cone = _LampFixtures[fixture * 4 + 3].xy;
                float3 Lf = toLamp * rsqrt(max(lampD2, 1e-6));
                float fade = saturate(1.0 - reach * reach);
                float spot = saturate(Lf.y * cone.x + cone.y);
                float lampWindow = fade * fade * spot * spot;
                UNITY_BRANCH
                if (lampWindow > 0.0 && lamp.r + lamp.g + lamp.b > 0.0)
                {
                    float3 halfX = mul(basis, float3(size.x, 0.0, 0.0)), halfZ = mul(basis, float3(0.0, 0.0, size.y));
                    float faceD2 = dot(toFace, toFace), perArea = PI / max(4.0 * size.x * size.y, 1e-3);
                    float falls = 0.0;                                 // (the light on the surface, against the fixture's own)
                    UNITY_BRANCH
                    if (lamp.w < 0.5) falls = saturate(dot(N, Lf)) / max(lampD2, 1e-4);
                    else
                    {
                        // (LampFixtureRules.FarFrom, FarTo, Near: the face walked through its corners close by; from three
                        // of its half diagonals off it fades into four points of it, each a small flat diffuser — all of it
                        // from five on, within 1 % of the light under the face there)
                        float walked = saturate((25.0 - faceD2 / max(size.x * size.x + size.y * size.y, 1e-4)) * 0.0625);
                        UNITY_BRANCH
                        if (walked < 1.0)
                        {
                            float3 ox = float3(size.x * 0.57735, 0.0, 0.0), oz = float3(0.0, 0.0, size.y * 0.57735);
                            float3 r0 = toFace - ox - oz, r1 = toFace + ox - oz, r2 = toFace - ox + oz, r3 = toFace + ox + oz;
                            float4 dd = float4(dot(r0, r0), dot(r1, r1), dot(r2, r2), dot(r3, r3));
                            float4 nn = max(float4(dot(N, r0), dot(N, r1), dot(N, r2), dot(N, r3)), 0.0);
                            falls = toFace.y * 0.25 * dot(nn, 1.0 / (dd * dd));
                        }
                        UNITY_BRANCH
                        if (walked > 0.0) falls = lerp(falls, StealthLtcRect(identity, mul(basis, toFace), halfX, halfZ) * perArea, walked);
                    }
                    float3 soft = 0.0;
#ifdef STEALTH_SKIN
                    // (what skin gives more, or less, than N·L: the lamp as one small flat face)
                    soft = (StealthSkinLight(skinN, Lf) - saturate(dot(N, Lf))) * (lamp.w < 0.5 ? 1.0 / max(lampD2, 1e-2) : Lf.y / max(faceD2, 4.0 * size.x * size.y));
#endif
                    float glint = 0.0;
                    UNITY_BRANCH
                    if (glossyFace) glint = StealthLtcRect(invM, mul(basis, toFace), halfX, halfZ) * perArea;
                    UNITY_BRANCH
                    if (falls + glint + soft.r > 0.0)
                    {
                        float NoLf = saturate(dot(N, Lf)), LoHf = saturate(dot(Lf, SafeNormalize(Lf + V)));
                        float fd90f = 0.5 + 2.0 * b.perceptualRoughness * LoHf * LoHf;
                        float scatterF = (1.0 + (fd90f - 1.0) * pow(1.0 - NoLf, 5.0)) * (1.0 + (fd90f - 1.0) * pow(1.0 - b.NoV, 5.0));
                        float under = lampWindow * baked.x;
                        float3 lightF = lamp.rgb * max(falls * scatterF + soft, 0.0) * (under * StealthMicroShadow(max(NoLf, 0.5)));
                        float3 glintF = lamp.rgb * (glint * under * StealthMicroShadow(NoLf));
                        float2 movers = float2(1.0, 0.0);
                        int tile = (int)size.w - 1;
                        UNITY_BRANCH
                        if (tile >= 0 && tile < (int)min(_MoverShadowCount, 8.0))
                        {
                            float3 off = float3(face.x, size.z, face.z) - _MoverShadowAt[tile].xyz;
                            UNITY_BRANCH
                            if (dot(off, off) < 0.0025) movers = StealthMoverTile(tile, moverAt);
                        }
                        UNITY_BRANCH
                        if (movers.y > 0.5)
                        {
                            faceLight += lightF * movers.x;
                            faceGlint += glintF * movers.x;
                        }
                        else
                        {
                            // (no map: the bodies' capsules shade it, towards where such fixtures' light comes from — below)
                            bareLight += lightF;
                            bareGlint += glintF;
                            float weightF = saturate(dot(flatN, Lf)) * lampWindow / max(lampD2, 0.05) * dot(lamp.rgb, 0.3333);
                            shadeAll += weightF;
                            shadeFrom += Lf * weightF;
                        }
                    }
                }
            }
        }
    }

    // the room's light from its probes: what comes straight from the fixtures keeps the baked share of them; the rest —
    // the bounce off the ceiling and the walls — what the furniture leaves of above. (With the one light path every
    // fixture's straight light is in the probes for what does not walk the list — RoomLight.CarriedNow — and this surface
    // has it from the faces themselves: it reads the bounce alone, which the probes hold apart)
    float3 bounce = inputData.bakedGI + RoomGIAt(P, N, onePath);
    float sky = 1.0;
    UNITY_BRANCH
    // (not in a lift's cab: the height map has its own roof over its floor, and the floor was black)
    if (cab < 0 && _RoomHeightScale.w > 0.5 && dot(bounce, 1.0) > 1e-4) sky = StealthFurnitureSky(P, N);
    float2 bodies = 1.0;
    UNITY_BRANCH
    if (_StealthBodyCount > 0.5 && dot(bounce, 1.0) + shadeAll > 1e-4) // (the bounce or the faces' own light, either is hidden)
    {
        // (without the list the fixtures' straight light is in the probes and says no way it came: from above, a little spread)
        bodies = StealthBodyShade(P, N, onePath ? shadeFrom / max(shadeAll, 1e-5) : float3(0.0, 0.7, 0.0));
        bareLight *= bodies.y;
        bareGlint *= bodies.y;
    }
    // (with the baked map the probes carry their fixtures' light unhidden — RoomRadiosity.Room.Direct — and the map's
    // share hides it)
    float lampOpen = baked.z > 0.5 ? baked.x : 1.0;
    UNITY_BRANCH
    if (onePath) bounce *= sky * bodies.x;
    else
    {
        UNITY_BRANCH
        if (lampOpen < 0.995 || sky < 0.995 || min(bodies.x, bodies.y) < 0.995)
        {
            float3 direct = min(RoomGIDirectAt(P, N), bounce);
            bounce = (bounce - direct) * (sky * bodies.x) + direct * (lampOpen * bodies.y);
        }
    }
    // the light through the room's doorways from the fixtures of the rooms behind them, as their doors stand now (the
    // doors' map: walls, furniture and the doorway's own edges are in it; what moves is not)
    float3 doorLight = 0.0;
    UNITY_BRANCH
    if (baked.z > 0.5)
    {
        doorLight = StealthLampBakeDoorLight(P, flatN, N, baked.y);
        bounce += doorLight;
    }
    float3 open = lerp(ao, StealthMultiBounce(ao, b.diffuse), 0.5);    // (the whole of it lifted a pale floor's corners to nothing)
#ifdef STEALTH_SKIN
    open = StealthSkinShade(ao);
#endif
    float3 color = bounce * b.diffuse * (1.0 - b.specAlbedo) * open
        + reflection * b.specAlbedo * b.energy * specOcclusion;
    // (cloth's fibres in the light from all round: about what the lobe above reflects of an even sky — little head on, a third at the rim)
    float rim = 1.0 - b.NoV;
    color += bounce * b.sheen * ((0.06 + 0.3 * rim * rim * rim) * ao);

#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
#endif
    color += STEALTH_DIRECT(mainLight);

    #if defined(_ADDITIONAL_LIGHTS)
    uint pixelLightCount = GetAdditionalLightsCount();
    #if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
        Light light;
        // (a lamp out of reach or behind the surface skips its shadow and cookie: every term below is 0 for it)
        UNITY_BRANCH
        if (StealthAdditionalLight(lightIndex, inputData, shadowMask, aoFactor, ReceiveShadows(), IsSurfaceTypeTransparent(), meshRenderingLayers, light))
            color += STEALTH_DIRECT(light);
    }
    #endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light;
        UNITY_BRANCH
        if (StealthAdditionalLight(lightIndex, inputData, shadowMask, aoFactor, ReceiveShadows(), IsSurfaceTypeTransparent(), meshRenderingLayers, light))
            color += STEALTH_DIRECT(light);
    LIGHT_LOOP_END
    #endif

    // (with the one light path every fixture's highlight and light, gathered above)
    color += (faceGlint + bareGlint) * aoFactor.directAmbientOcclusion * b.specAlbedo * b.energy;
    color += (faceLight + bareLight) * b.diffuse * ((1.0 - b.specAlbedo) * aoFactor.directAmbientOcclusion);

    color += surfaceData.emission;
    // (look tools: the baked share this surface read, or its room's colour, in place of the picture)
    UNITY_BRANCH
    if (_LampBakeShow > 0.5 && baked.z > 0.5) color = _LampBakeShow > 2.5 ? doorLight : _LampBakeShow > 1.5 ? frac(baked.y * float3(0.37, 0.61, 0.83)) * step(0.5, baked.y) : baked.xxx;
    return half4(min(color, HALF_MAX), surfaceData.alpha);
}

#endif
