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

// _StealthBrdf and _StealthArea are set by whoever turns this lighting on (today only the look tools: the "look"
// scenario, LookDev); the panels, their count and the table by PanelLights. Never set, they are 0: URP's own lighting.
float _StealthBrdf;            // 1: this lighting
float _StealthArea;            // 1: the ceiling panels are rectangles (with _StealthBrdf)
float _StealthPanelCount;      // how many lamps the array holds
float _StealthProbeGI;         // > 0: the room's probe lights the diffuse too (its strength; 1 is as the probe saw it)
#define STEALTH_MAX_PANELS 16
// per lamp, five: the light's position (w 1) · panel A's middle (w the panels' facing x) · panel B's (w facing y) ·
// half of a panel's width (w facing z) · half of a panel's depth
float4 _StealthPanels[STEALTH_MAX_PANELS * 5];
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

StealthBrdf StealthBrdfOf(float3 albedo, float metallic, float smoothness, float3 N, float3 V)
{
    StealthBrdf b;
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
    // Burley: a rough thing is brighter at grazing light and view, a smooth one darker; less of it where the specular took more
    float fd90 = 0.5 + 2.0 * b.perceptualRoughness * LoH * LoH;
    float lightScatter = 1.0 + (fd90 - 1.0) * pow(1.0 - NoL, 5.0);
    float viewScatter = 1.0 + (fd90 - 1.0) * pow(1.0 - b.NoV, 5.0);
    float3 diffuse = b.diffuse * (lightScatter * viewScatter) * (1.0 - b.specAlbedo);
    return (diffuse + specular) * radiance * NoL;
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
half4 StealthFragmentPBR(InputData inputData, SurfaceData surfaceData)
{
    float3 N = inputData.normalWS, V = inputData.viewDirectionWS, P = inputData.positionWS;
    StealthBrdf b = StealthBrdfOf(surfaceData.albedo, surfaceData.metallic, surfaceData.smoothness, N, V);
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
    float3 bounce = inputData.bakedGI;
    UNITY_BRANCH
    if (_StealthProbeGI > 0.0) bounce += StealthProbeDiffuse(N, P, inputData.normalizedScreenSpaceUV) * _StealthProbeGI;
    float3 color = bounce * b.diffuse * (1.0 - b.specAlbedo) * ao
        + reflection * b.specAlbedo * b.energy * specOcclusion;

#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
#endif
    color += StealthDirect(b, N, V, mainLight.direction, mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation), 1.0);

    bool panels = _StealthArea > 0.5 && _StealthPanelCount > 0.5;
    float3x3 basis = 0, invM = 0;
    if (panels)
    {
        // the frame round the normal with x towards the eye (the LTC table's), and the matrix for this roughness and view
        float3 t1 = V - N * dot(V, N);
        t1 = dot(t1, t1) > 1e-8 ? normalize(t1) : (abs(N.y) < 0.99 ? normalize(cross(N, float3(0, 1, 0))) : float3(1, 0, 0));
        basis = float3x3(t1, cross(N, t1), N);
        invM = StealthLtcMatrix(b.perceptualRoughness, b.NoV);
    }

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
            UNITY_BRANCH
            if (panels && reach > 1e-5)
            {
                StealthLightData(lightIndex, lightPos, rawColor);
                k = StealthPanelOf(lightPos.xyz);
            }
            float3 radiance = light.color * reach;
            color += StealthDirect(b, N, V, light.direction, radiance, k < 0 ? 1.0 : 0.0);
            UNITY_BRANCH
            if (k >= 0)
            {
                // the panels' highlight: their rectangles under the lamp's own fall-off window and shadow (not its
                // 1/d², which the rectangles have of themselves)
                float3 toLight = lightPos.xyz - P;
                float window = light.distanceAttenuation * dot(toLight, toLight);
                float share = StealthPanelsShare(k, P, basis, invM);
                color += rawColor * (share * window * light.shadowAttenuation * aoFactor.directAmbientOcclusion) * b.specAlbedo * b.energy;
            }
        }
    LIGHT_LOOP_END
    #endif

    color += surfaceData.emission;
    return half4(min(color, HALF_MAX), surfaceData.alpha);
}

#endif
