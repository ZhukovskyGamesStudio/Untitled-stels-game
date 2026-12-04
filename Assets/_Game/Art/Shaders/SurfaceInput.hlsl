// Inputs of Stealth/Surface: the names URP's own passes use (this file stands in for LitInput.hlsl: same guard), and the
// wear laid over a surface (fingerprints, scratches, stains, streaks; worn edges; dirt in corners and at the floor).
#ifndef UNIVERSAL_LIT_INPUT_INCLUDED
#define UNIVERSAL_LIT_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"
// (URP 17.7: the feature helpers its passes use; each reads the material through the getters defined below)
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
half4 _BaseColor;
half4 _WearColor;
half4 _DirtColor;
half _Cutoff;
half _Smoothness;
half _Metallic;
half _BumpScale;
half _OcclusionStrength;
float _WearTile;
half _Smudges;
half _Scratches;
half _Stains;
half _Streaks;
half _EdgeWear;
half _WearMetal;
half _WearSmooth;
half _Corners;
half _Finish;
half _EdgePolish;
half _SheenVary;
half _Dust;
half _SmudgeSheen;
half _ShapeShade;
half _FloorDirt;
float _FloorHeight;
float _ReliefTile;
half _Relief;
half _Clouds;
half _WallBand;
half _Contact;
float _RoomHeight;
float _ShapeSlice;
float _ShapeUv;
float _ShapeInVertices;
UNITY_TEXTURE_STREAMING_DEBUG_VARS;
CBUFFER_END

// What URP's shared passes read, through getters (URP 17.7: the material owns its bindings). Stealth/Surface has no
// emission, parallax, detail, clear coat or specular-workflow maps: those answer "none".
TEXTURE2D(_BaseMap);            SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap);            SAMPLER(sampler_BumpMap);
TEXTURE2D(_EmissionMap);        SAMPLER(sampler_EmissionMap);
UNITY_TEXTURE_STREAMING_DEBUG_VARS_FOR_TEX(_BaseMap);
static const half _Blend = 0;   // (URP's forward pass, included for its vertices, mixes volumetric fog by it)
static const half4 _SpecColor = half4(0, 0, 0, 0); // (URP 17.7 DepthNormals with _WRITE_SMOOTHNESS names it in the specular-setup branch, which a gloss-map material never takes)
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
float4 GetBaseMapST()           { return _BaseMap_ST; }
float4 GetBaseMapTexelSize()    { return _BaseMap_TexelSize; }
float4 GetDetailAlbedoMapST()   { return float4(1, 1, 0, 0); }

TEXTURE2D(_OcclusionMap);       SAMPLER(sampler_OcclusionMap);
TEXTURE2D(_MetallicGlossMap);   SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_WearMap);            SAMPLER(sampler_WearMap);
TEXTURE2D(_ReliefMap);          SAMPLER(sampler_ReliefMap);
half4 SampleBaseMap(float2 uv)          { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv); }
half4 SampleBumpMap(float2 uv)          { return SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv); }
half4 SampleEmissionMap(float2 uv)      { return half4(0, 0, 0, 0); }
half4 SampleParallaxMap(float2 uv)      { return half4(0, 0, 0, 0); }
half4 SampleOcclusionMap(float2 uv)     { return SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uv); }
half4 SampleDetailMask(float2 uv)       { return half4(0, 0, 0, 0); }
half4 SampleDetailAlbedoMap(float2 uv)  { return half4(0.5, 0.5, 0.5, 0.5); }
half4 SampleDetailNormalMap(float2 uv)  { return half4(0.5, 0.5, 1, 1); }
half4 SampleMetallicGlossMap(float2 uv) { return SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv); }
half4 SampleSpecGlossMap(float2 uv)     { return half4(0, 0, 0, 0); }
half4 SampleClearCoatMap(float2 uv)     { return half4(0, 0, 0, 0); }
// The models' own baked maps (Tools/Blender/shapebake.py), every model a slice of two arrays shared by all (ShapeLibrary
// binds them): normals (RG, tangent space of the second UV set) and masks (occlusion R, outer edges G, cavities B).
float _ShapesOff;               // (global: the player asked for the models as they were — Settings, Look)
float _SpecularAAOff;           // (global, look tools: 1 = without specular anti-aliasing, to compare)
// specular anti-aliasing (SurfaceForward): how much of the pixel's spread of normals counts as roughness, and the most
// roughness it may add (HDRP's defaults)
#define SpecularAAVariance 0.1
#define SpecularAAThreshold 0.2
#define SpecularAATexture 0.3                                          // (the share of the texture's bumps in it: SurfaceForward.hlsl)
float _ShapesBound;             // (global: the arrays are there)
float _FinishWear;              // (global: how worn the style's rooms are — walls, floors, ceilings, trims; 0: clean)
float _SurfaceView;             // (global, with _SURFACE_VIEW: 1 the colour, 2 smoothness, 3 metal, 4 occlusion — as the lighting gets them)
TEXTURE2D_ARRAY(_ShapeNormals); SAMPLER(sampler_ShapeNormals);
TEXTURE2D_ARRAY(_ShapeMasks);   SAMPLER(sampler_ShapeMasks);

// The mask map: metal R, occlusion G, smoothness A × _Smoothness (URP's own SampleMetallicSpecGloss reads it differently).
half4 SurfaceMaskMap(float2 uv)
{
    half4 m = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv);
    m.a *= _Smoothness;
    return m;
}

// The bare surface, without wear (URP's own lit pass, included for its vertices, wants it).
void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)
{
    s = (SurfaceData)0;
    half4 mask = SurfaceMaskMap(uv);
    s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
    s.alpha = 1.0;
    s.metallic = max(mask.r, _Metallic);
    s.smoothness = mask.a;
    s.occlusion = LerpWhiteTo(mask.g, _OcclusionStrength);
    s.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
}

#endif
