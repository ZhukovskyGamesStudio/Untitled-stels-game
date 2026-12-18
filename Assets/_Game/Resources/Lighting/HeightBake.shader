// Draws furniture from straight above into FurnitureHeights' map of one storey: how high each spot's furniture reaches
// and where its underside is, over the storey's floor. Every triangle is drawn, the highest and the lowest stay
// (BlendOp Max on the height and on one minus it). In Resources: only code asks for it.
Shader "Hidden/Stealth/HeightBake"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off
            BlendOp Max
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _HeightBakeMap;    // the map's corner in the world (x, z), 1 / its size (x, z)
            float4 _HeightBakeStorey; // the storey's floor (y), 1 / the tallest height kept

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float height : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(positionOS);
                float2 uv = (world.xz - _HeightBakeMap.xy) * _HeightBakeMap.zw;
                float2 clip = uv * 2.0 - 1.0;
            #if UNITY_UV_STARTS_AT_TOP
                clip.y = -clip.y; // (drawn with no camera: the texture's first row is the clip space's top)
            #endif
                o.positionCS = float4(clip, 0.5, 1.0);
                o.height = (world.y - _HeightBakeStorey.x) * _HeightBakeStorey.y;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // (the storey below's; what is taller than the map holds counts up to there)
                clip(i.height + 0.02);
                float h = saturate(i.height);
                return half4(h, 1.0 - h, 1.0, 1.0);
            }
            ENDHLSL
        }
    }
}
