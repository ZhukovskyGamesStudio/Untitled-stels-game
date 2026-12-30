// What is printed on a hospital's signs (their world canvases: WayfindingBuilder): letters, colour strips, a paper card, and
// what time left on them — a plate's shade on the wall, dust, cracks, paint. Lit as the plate under it is, by the
// room's own lamps (SurfaceLighting.hlsl): drawn over the finished picture in one even brightness, as the game's other world
// texts are, the letters did not belong to the building. A canvas hands over a texture (a font's has coverage alone), a
// colour a vertex and, asked to, its normals. No depth is written; the plate's hides what lies behind it.
Shader "Stealth/SignInk"
{
    Properties
    {
        [PerRendererData] _MainTex("Font or sprite", 2D) = "white" {}
        [NoScaleOffset] _WearMap("Wear (fingerprints R, scratches G, stains B, runs A)", 2D) = "black" {}
        _Worn("How much of the ink is scratched off", Range(0, 1)) = 0.5
        _InkGloss("Gloss", Range(0, 0.45)) = 0.3
        // (URP's lit input asks for these; nothing here reads them)
        [HideInInspector] _BaseMap("", 2D) = "white" {}
        [HideInInspector] _BaseColor("", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SignVertex
            #pragma fragment SignFragment
            #pragma dynamic_branch_local _ _NORMALMAP
            #pragma dynamic_branch_local _ _DETAIL_MULX2 _DETAIL_SCALED
            // (LitRoom.hlsl's own pass, compiled along and never called, asks for these two)
            #pragma dynamic_branch_local_fragment _ _STEALTH_CUTOUT
            #pragma dynamic_branch_local_fragment _ _STEALTH_LAYER
            #pragma dynamic_branch_local_fragment _ _EMISSION
            #pragma dynamic_branch_local_fragment _ _METALLICSPECGLOSSMAP
            #pragma dynamic_branch_local_fragment _ _OCCLUSIONMAP
            #pragma dynamic_branch_local_fragment _ _ENVIRONMENTREFLECTIONS_OFF
            // (as Stealth/Lit's, less what a see-through surface takes nothing of: screen reflections and occlusion; nor the light layers: a canvas
            // has no mask of its own, and every lamp lights it)
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SHADOWS_PCSS
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #define STEALTH_LIT_OWN 1
            #define STEALTH_MIRROR_BY_PIXEL
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "LitRoom.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_WearMap); SAMPLER(sampler_WearMap);
            float4 _TextureSampleAdd; // (the canvas: white for a font's texture, which holds coverage alone)
            float _Worn, _InkGloss;

            struct SignAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float4 ink : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct SignVaryings
            {
                Varyings lit;
                half4 ink : COLOR;
            };

            SignVaryings SignVertex(SignAttributes input)
            {
                Attributes a = (Attributes)0;
                a.positionOS = input.positionOS;
                a.normalOS = input.normalOS;
                a.tangentOS = input.tangentOS;
                a.texcoord = input.texcoord;
                SignVaryings o;
                o.lit = LitPassVertex(a);
                o.lit.uv = input.texcoord;
                o.ink = input.ink;
                return o;
            }

            half4 SignFragment(SignVaryings input) : SV_Target0
            {
                half4 ink = (SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.lit.uv) + _TextureSampleAdd) * input.ink;
                clip(ink.a - 0.004);

                InputData inputData;
                InitializeInputData(input.lit, half3(0, 0, 1), inputData);
                InitializeBakedGIData(input.lit, inputData);
                float3 P = inputData.positionWS, N = inputData.normalWS;
                // the scratches run over the wall as they do over the plate: by the place in the world
                float2 at = float2(dot(P.xz, float2(N.z, -N.x)), P.y) * 1.9;
                half scratched = SAMPLE_TEXTURE2D(_WearMap, sampler_WearMap, at).g;
                ink.a *= 1.0 - _Worn * smoothstep(0.3, 0.75, scratched);

                SurfaceData s = (SurfaceData)0;
                s.albedo = ink.rgb;
                s.alpha = ink.a;
                s.smoothness = _InkGloss;
                s.occlusion = 1.0;
                s.normalTS = half3(0, 0, 1);
                int standsIn = StealthStandsIn(P, N);
                inputData.bakedGI += StealthOpenSky(standsIn, N);
                half4 color = StealthFragmentPBR(inputData, s, 0.0);
                color.rgb = ClampExposed(inputData.preExposureMultiplier * BlendDistanceFog(color.rgb, input.lit.positionCS)) * StealthEyeHeld(standsIn, P);
                return half4(color.rgb * ink.a, ink.a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
