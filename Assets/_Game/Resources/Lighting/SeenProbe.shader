// A measuring tool of the autopilot's "seen" scenario (SeenThings.cs), never part of the game's picture: which
// things end with a pixel on screen (pass 0: a number a thing), and what the frame costs with every surface one flat
// colour (the passes after it: the same geometry in every pass of the frame, next to no pixel work).
Shader "Hidden/Stealth/SeenProbe"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 normalWS : TEXCOORD0;
        };

        Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
        {
            Varyings o;
            o.positionCS = TransformObjectToHClip(positionOS);
            o.normalWS = TransformObjectToWorldNormal(normalOS);
            return o;
        }
        ENDHLSL

        Pass
        {
            Name "Who"
            Tags { "LightMode" = "SeenProbeWho" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 _SeenWho;
            float4 Frag(Varyings i) : SV_Target { return _SeenWho; }
            ENDHLSL
        }
        Pass
        {
            Name "Flat"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target { return float4(0.2, 0.2, 0.2, 1.0); }
            ENDHLSL
        }
        Pass
        {
            Name "FlatNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target { return float4(normalize(i.normalWS), 0.0); }
            ENDHLSL
        }
        Pass
        {
            Name "FlatShadow"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(Varyings i) : SV_Target { return 0.0; }
            ENDHLSL
        }
        Pass // (what is drawn from both sides)
        {
            Name "WhoBothSides"
            Tags { "LightMode" = "SeenProbeWho" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 _SeenWho;
            float4 Frag(Varyings i) : SV_Target { return _SeenWho; }
            ENDHLSL
        }
        Pass // (a number a triangle: how many of them every 2 x 2 pixels hold)
        {
            Name "Triangles"
            Tags { "LightMode" = "SeenProbeWho" }
            Cull Back
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex Vert
            #pragma fragment Frag
            float _SeenDraw;
            float4 Frag(Varyings i, uint id : SV_PrimitiveID) : SV_Target
            {
                uint h = (id + 1) * 2654435761u ^ ((uint)_SeenDraw + 1) * 2246822519u;
                h ^= h >> 15;
                return float4(h & 255, (h >> 8) & 255, (h >> 16) & 255, 255) / 255.0;
            }
            ENDHLSL
        }
        Pass // (the same of what is drawn from both sides)
        {
            Name "TrianglesBothSides"
            Tags { "LightMode" = "SeenProbeWho" }
            Cull Off
            HLSLPROGRAM
            #pragma target 4.0
            #pragma vertex Vert
            #pragma fragment Frag
            float _SeenDraw;
            float4 Frag(Varyings i, uint id : SV_PrimitiveID) : SV_Target
            {
                uint h = (id + 1) * 2654435761u ^ ((uint)_SeenDraw + 1) * 2246822519u;
                h ^= h >> 15;
                return float4(h & 255, (h >> 8) & 255, (h >> 16) & 255, 255) / 255.0;
            }
            ENDHLSL
        }
    }
}
