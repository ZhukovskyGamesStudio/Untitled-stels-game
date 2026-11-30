// Inputs of Stealth/Surface: the names URP's own passes use (this file stands in for LitInput.hlsl: same guard), and the
// wear laid over a surface (fingerprints, scratches, stains, streaks; worn edges; dirt in corners and at the floor).
#ifndef UNIVERSAL_LIT_INPUT_INCLUDED
#define UNIVERSAL_LIT_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"
#include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/SurfaceType.hlsl"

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

TEXTURE2D(_OcclusionMap);       SAMPLER(sampler_OcclusionMap);
TEXTURE2D(_MetallicGlossMap);   SAMPLER(sampler_MetallicGlossMap);
TEXTURE2D(_WearMap);            SAMPLER(sampler_WearMap);
TEXTURE2D(_ReliefMap);          SAMPLER(sampler_ReliefMap);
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

half4 SampleMetallicSpecGloss(float2 uv, half albedoAlpha)
{
    half4 m = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv);
    m.a *= _Smoothness;
    return m;
}

// The bare surface, without wear (URP's own lit pass, included for its vertices, wants it).
void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)
{
    s = (SurfaceData)0;
    half4 mask = SampleMetallicSpecGloss(uv, 1.0);
    s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
    s.alpha = 1.0;
    s.metallic = max(mask.r, _Metallic);
    s.smoothness = mask.a;
    s.occlusion = LerpWhiteTo(mask.g, _OcclusionStrength);
    s.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
}

#endif
