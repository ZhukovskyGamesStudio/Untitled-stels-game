// The shadow cache's two small passes (Stealth.Level.ShadowCacheFeature): 0 lays a cache tile over a face of the
// pipeline's shadow map keeping the nearer depth; 1 clears a cache tile to "far". Both draw one triangle over the
// viewport the pass has set, write depth only.
Shader "Hidden/Stealth/ShadowCacheMerge"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.CompareFunction)] _MergeZTest("Merge depth test", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ColorMask 0

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        Texture2D<float> _ShadowCacheTex;
        float4 _ShadowCacheMap; // xy the slice's first pixel in the shadow map, zw the tile's in the cache (device origin)

        float4 Vert(uint id : SV_VertexID) : SV_POSITION
        {
            // one triangle over the whole viewport
            float2 uv = float2((id << 1) & 2, id & 2);
            return float4(uv * 2.0 - 1.0, UNITY_NEAR_CLIP_VALUE, 1.0);
        }
        ENDHLSL

        Pass
        {
            Name "Merge"
            ZWrite On
            ZTest [_MergeZTest]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float Frag(float4 pos : SV_POSITION) : SV_Depth
            {
                int2 local = int2(pos.xy) - int2(_ShadowCacheMap.xy);
                return _ShadowCacheTex.Load(int3(int2(_ShadowCacheMap.zw) + local, 0));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Clear"
            ZWrite On
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float Frag(float4 pos : SV_POSITION) : SV_Depth
            {
                return UNITY_RAW_FAR_CLIP_VALUE;
            }
            ENDHLSL
        }
    }
}
