// The passes of Stealth/Goo: URP's vertices (LitForwardPass.hlsl) with the goo's own numbers beside them, lit by the game's own
// lighting (SurfaceLighting.hlsl) and the room's bounced light, as everything else that is wet or dry.
#ifndef STEALTH_GOO_FORWARD_INCLUDED
#define STEALTH_GOO_FORWARD_INCLUDED

#include "GooInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
static float s_MicroAo = 1.0;
float _MicroShadowOff;
#include "SurfaceLighting.hlsl"
#include "RoomGI.hlsl"

struct GooAttributes
{
    Attributes lit;
    float4 now : TEXCOORD3;
    float4 before : TEXCOORD5;
};

struct GooVaryings
{
    Varyings lit;
    float4 now : TEXCOORD8;
    float4 before : TEXCOORD9;
};

GooVaryings GooVertex(GooAttributes input)
{
    GooVaryings o;
    o.lit = LitPassVertex(input.lit);
    o.lit.uv = input.lit.texcoord;
    o.now = input.now;
    o.before = input.before;
    return o;
}

void GooFragment(
    GooVaryings v
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    Varyings input = v.lit;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    Goo g = GooAt(input.uv, v.now, v.before);
    clip(g.over);

    SurfaceData s = (SurfaceData)0;
    s.alpha = 1.0;
    s.albedo = lerp(_BaseColor.rgb, _DeepColor.rgb, g.thick);
    s.albedo = lerp(s.albedo, _FrothColor.rgb, g.froth);
    s.smoothness = _Smoothness * (1.0 - 0.45 * g.froth);
    s.occlusion = 1.0;
    s.normalTS = GooNormal(g);

    InputData inputData;
    InitializeInputData(input, s.normalTS, inputData);
    // (far off the ripples are finer than a pixel: rougher instead of sparkling, as Stealth/Surface has it)
    float3 du = ddx(inputData.normalWS), dv = ddy(inputData.normalWS);
    float rough = (1.0 - s.smoothness) * (1.0 - s.smoothness);
    s.smoothness = 1.0 - sqrt(sqrt(saturate(rough * rough + min(0.318 * (dot(du, du) + dot(dv, dv)), 0.09))));
    InitializeBakedGIData(input, inputData);
    // (the room's own light StealthFragmentPBR adds itself; what stands in the open has the sky's, and a brighter room far off
    // is held down with all that is in it: as LitRoom.hlsl)
    int standsIn = StealthStandsIn(inputData.positionWS, inputData.normalWS);
    inputData.bakedGI += StealthOpenSky(standsIn, inputData.normalWS);
    half4 color = StealthFragmentPBR(inputData, s, 0.0);
    color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.positionCS)) * StealthEyeHeld(standsIn, inputData.positionWS);
    outColor = half4(color.rgb, 1.0);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
