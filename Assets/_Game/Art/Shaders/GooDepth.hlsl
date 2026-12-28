// The depth, normals and motion passes of Stealth/Goo: cut out exactly as it is lit.
#ifndef STEALTH_GOO_DEPTH_INCLUDED
#define STEALTH_GOO_DEPTH_INCLUDED

#include "GooInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MotionVectorsCommon.hlsl"

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    float4 now : TEXCOORD3;
    float4 before : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float4 now : TEXCOORD1;
    float4 before : TEXCOORD2;
    float3 normalWS : TEXCOORD3;
    float4 tangentWS : TEXCOORD4;
#ifdef GOO_MOTION
    float4 here : TEXCOORD5;
    float4 was : TEXCOORD6;
#endif
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

Varyings GooDepthVertex(Attributes input)
{
    Varyings o = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionCS = GetVertexPositionInputs(input.positionOS.xyz).positionCS; // (as the lit pass has it, to the last bit)
    o.uv = input.uv;
    o.now = input.now;
    o.before = input.before;
    VertexNormalInputs n = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    o.normalWS = n.normalWS;
    o.tangentWS = float4(n.tangentWS, input.tangentOS.w * GetOddNegativeScale());
#ifdef GOO_MOTION
    o.here = mul(_NonJitteredViewProjMatrix, mul(UNITY_MATRIX_M, input.positionOS));
    o.was = mul(_PrevViewProjMatrix, mul(UNITY_PREV_MATRIX_M, input.positionOS));
#endif
    return o;
}

#ifdef GOO_MOTION
float4 GooMotionFragment(Varyings input) : SV_Target
{
    clip(GooAt(input.uv, input.now, input.before).over);
    return float4(CalcNdcMotionVectorFromCsPositions(input.here, input.was), 0, 0);
}
#else
half GooDepthFragment(Varyings input) : SV_Target
{
    clip(GooAt(input.uv, input.now, input.before).over);
    return input.positionCS.z;
}

void GooNormalsFragment(
    Varyings input
    , out half4 outNormalWS : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    Goo g = GooAt(input.uv, input.now, input.before);
    clip(g.over);
    float3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
    half3 n = TransformTangentToWorld(GooNormal(g), half3x3(input.tangentWS.xyz, bitangent, input.normalWS));
    outNormalWS = half4(PackNormalWSToTexture(normalize(n)), 0.0);
#ifdef _WRITE_SMOOTHNESS
    outNormalWS.a = _Smoothness * (1.0 - 0.45 * g.froth);
#endif
#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}
#endif

#endif
