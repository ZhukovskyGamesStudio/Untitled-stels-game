// URP's own lit pass with the room's solved bounce light in it (RoomGI.hlsl), for what is not a Stealth/Surface: included
// after an input file (URP's LitInput.hlsl or one of its stead). Stealth/Lit draws with the game's own lighting
// (STEALTH_LIT_OWN: SurfaceLighting.hlsl), Stealth/Skin with URP's. The fragment is URP 17.7's LitPassFragment, less what no
// material of ours has (parallax, decals, clear coat): on a URP upgrade compare it with the new one.
#ifndef STEALTH_LIT_ROOM_INCLUDED
#define STEALTH_LIT_ROOM_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#ifdef STEALTH_LIT_OWN
// (what SurfaceLighting asks of a surface: its texture's cavities, which shade lamp light)
static float s_MicroAo = 1.0;
float _MicroShadowOff;
#include "SurfaceLighting.hlsl"
#endif
#include "RoomGI.hlsl"

void LitRoomFragment(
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
#ifdef STEALTH_LIT_OWN
    // (the cutout as a runtime switch: Lit.shader)
    if (_STEALTH_CUTOUT) clip(s.alpha - GetCutoff());
    s_MicroAo = s.occlusion;
#endif
    LODFadeCrossFade(input.positionCS);

    InputData inputData;
    InitializeInputData(input, s.normalTS, inputData);
    InitializeBakedGIData(input, inputData);
#ifdef STEALTH_LIT_OWN
    inputData.bakedGI += RoomGIAt(inputData.positionWS, inputData.normalWS); // (StealthFragmentPBR hides the fixtures' part itself)
#else
    inputData.bakedGI += RoomGIHiddenAt(inputData.positionWS, inputData.normalWS);
#endif
    int standsIn = StealthStandsIn(inputData.positionWS, inputData.normalWS);
    inputData.bakedGI += StealthOpenSky(standsIn, inputData.normalWS);

#ifdef STEALTH_LIT_OWN
    half4 color = StealthFragmentPBR(inputData, s, 0.0);
#else
    half4 color = UniversalFragmentPBR(inputData, s, IsSpecularSetup(), UseSpecularHighlights(), UseAlphaPremultiply(),
        UseClearCoat() || UseClearCoatMap(), ReceiveShadows(), IsSurfaceTypeTransparent(), UseEnvironmentReflections());
    #if defined(_ADDITIONAL_LIGHTS)
    // With the doors' map a ceiling fixture draws no shadow map, and URP's loop knows no rooms: what a fixture of another
    // room put on this, and of its own room's what the baked share hides, is taken back — counted as URP counted it.
    UNITY_BRANCH
    if (_LampBake > 2.5)
    {
        BRDFData brdf = InitializeBRDFData(s, IsSpecularSetup(), UseAlphaPremultiply());
        BRDFData coat = CreateEmptyBRDFData();
        half4 shadowMask = CalculateShadowMask(inputData);
        AmbientOcclusionFactor ao = CreateAmbientOcclusionFactor(inputData, s, IsSurfaceTypeTransparent());
        uint layers = GetMeshRenderingLayer();
        half3 back = 0.0;
        uint lamps = GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(lamps)
        #if USE_CLUSTER_LIGHT_LOOP
            int lampIndex = lightIndex;
        #else
            int lampIndex = GetPerObjectLightIndex(lightIndex);
        #endif
        #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
            float4 lampAt = _AdditionalLightsBuffer[lampIndex].position;
        #else
            float4 lampAt = _AdditionalLightsPosition[lampIndex];
        #endif
            float open = StealthLampBakeOpen(lampAt, inputData.positionWS, inputData.normalWS);
            UNITY_BRANCH
            if (open < 0.999)
            {
                Light lamp = GetAdditionalLight(lightIndex, inputData, shadowMask, ao, ReceiveShadows(), IsSurfaceTypeTransparent());
                if (IsMatchingLightLayer(lamp, layers))
                    back += (1.0 - open) * LightingPhysicallyBased(brdf, coat, lamp, inputData.normalWS, inputData.viewDirectionWS,
                        s.clearCoatMask, UseSpecularHighlights(), UseClearCoat() || UseClearCoatMap());
            }
        LIGHT_LOOP_END
        color.rgb = max(color.rgb - back, 0.0);
    }
    #endif
#endif
    color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.positionCS)) * StealthEyeHeld(standsIn, inputData.positionWS);
#ifdef STEALTH_LIT_OWN
    // (a see-through layer of ours — a stain on a floor, a web, MaterialGloss.Layer: lit as the surface under it is, then
    // all of it under its coverage, which is what its blend asks, One and OneMinusSrcAlpha)
    float cover = 1.0;
    if (_STEALTH_LAYER) cover = saturate(s.alpha);
    color = half4(color.rgb * cover, cover);
#else
    color.a = OutputAlpha(color.a, IsSurfaceTypeTransparent());
#endif
    outColor = color;

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
