// Stealth/Beam: a laser — a thread of light, the haze round it, a sheet of it, its spot on a wall, its lens. Unlit, and the
// same on the screen whatever the eye is used to: a dark room's picture is brightened by up to 1.8 stops (_EyeLift,
// VisualStyles), and AgX takes a bright red for orange, then for white — there a laser was a white thread and a fan of them
// a solid orange sheet. So the colour is divided by that lift; keep it deep (green and blue next to nothing) and, times the
// style's exposure, round 1: redder than that no tonemapper shows it (FieldBeamTests.EveryLaserIsRedNotWhite).
// Blended over the picture (SrcAlpha, OneMinusSrcAlpha), not added to it: added to a lit wall a red is pink.
// Always in the transparent queue, the solid ones too (_ZWrite 1): they take no part in the depth prepass.
Shader "Stealth/Beam"
{
    Properties
    {
        [MainTexture] _BaseMap("Shape (alpha)", 2D) = "white" {}
        [MainColor][HDR] _BaseColor("Colour, alpha", Color) = (0.36, 0, 0.004, 1)
        [ToggleUI] _ZWrite("Solid", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _ZWrite;
                float _Cull;
            CBUFFER_END
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float _EyeLift; // stops the picture is brightened by now (0 where nobody sets it)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                return half4(c.rgb * exp2(-_EyeLift), saturate(c.a));
            }
            ENDHLSL
        }
    }
}
