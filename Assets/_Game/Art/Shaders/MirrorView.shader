// The live mirror's picture (LiveMirror): what the reflection's camera filmed this frame, laid on the mirror part's own
// mesh a hair in front of it. The camera stood at the eye's mirror image as a normal (right-handed) camera, so its picture
// is the reflection flipped left to right: read at the screen point with x turned (1 − x). The values are the room's light
// itself (linear HDR, filmed without exposure or tone mapping — the main camera applies both to the whole frame), times
// the silver's reflectance and the mirror's state picture against its clean level (fog, a wiped arch, specks, cracks: the dressed mirror's sheet).
Shader "Stealth/MirrorView"
{
    Properties
    {
        _BaseMap ("State picture (mirror sheet)", 2D) = "white" {}
        [NoScaleOffset] _MirrorTex ("Reflection (LiveMirror.Target)", 2D) = "black" {}
        _Reflectance ("Reflectance of the silver under glass", Range(0, 1)) = 0.9
        _Clean ("The state picture's clean level (what reflects whole)", Range(0.1, 1)) = 0.8
    }
    SubShader
    {
        // (after the opaque things: in the opaque range the renderer's depth priming tests Equal, and this has no depth of
        // its own; drawn over the mirror's glass, pulled towards the eye so it never fights it)
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }
        Pass
        {
            Name "Mirror"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MirrorTex); SAMPLER(sampler_MirrorTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _Reflectance;
                half _Clean;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                screen.x = 1.0 - screen.x;
                half3 room = SAMPLE_TEXTURE2D(_MirrorTex, sampler_MirrorTex, screen).rgb;
                half3 state = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                // (the sheet was painted as the glass's own look under a probe: grey with sheen, ~0.65–0.85 where clean — read
                // against its clean level, so a clean mirror reflects whole and fog, specks' shadows, cracks and burns darken)
                return half4(room * saturate(state / _Clean) * _Reflectance, 1);
            }
            ENDHLSL
        }
    }
}
