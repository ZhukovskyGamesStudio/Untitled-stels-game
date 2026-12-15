// The colour-mad eyes on robots and people (Stealth.Level.HauntedSight): the renderer's RenderObjects passes "HauntRobots"
// and "HauntPeople" draw them once more over themselves with this material — their own depth, no depth written — blended
// in by _Hallucinate. Robots lie that they are harmless: soft pastel, their status lamps and glow covered. Teammates lie
// that they are a threat: chrome with a red alarm rim. Lit by the house's lamps like anything else, so a robot in the dark
// stays dark (the lie is in the colour, not in being seen).
Shader "Stealth/HauntedActors"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Haunted.hlsl"

        struct HauntAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct HauntVaryings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS : TEXCOORD1;
            float fog : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        HauntVaryings HauntVert(HauntAttributes a)
        {
            HauntVaryings v = (HauntVaryings)0;
            UNITY_SETUP_INSTANCE_ID(a);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);
            VertexPositionInputs p = GetVertexPositionInputs(a.positionOS.xyz);
            v.positionCS = p.positionCS;
            v.positionWS = p.positionWS;
            v.normalWS = TransformObjectToWorldNormal(a.normalOS);
            v.fog = ComputeFogFactor(p.positionCS.z);
            return v;
        }

        // lit by the lamps (main, the clustered ones, their shadows) as URP lights any surface; alpha is how mad the eyes are
        half4 HauntLit(HauntVaryings v, half3 albedo, half metallic, half smoothness, half3 emission)
        {
            InputData d = (InputData)0;
            d.positionWS = v.positionWS;
            d.positionCS = v.positionCS;
            d.normalWS = normalize(v.normalWS);
            d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(v.positionWS);
            d.shadowCoord = TransformWorldToShadowCoord(v.positionWS);
            d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(v.positionCS);
            d.bakedGI = SampleSH(d.normalWS);
            d.shadowMask = half4(1, 1, 1, 1);
            d.fogCoord = v.fog;
            SurfaceData s = (SurfaceData)0;
            s.albedo = albedo;
            s.metallic = metallic;
            s.smoothness = smoothness;
            s.occlusion = 1.0;
            s.alpha = 1.0;
            s.emission = emission;
            s.normalTS = half3(0, 0, 1);
            half4 c = UniversalFragmentPBR(d, s);
            c.rgb = MixFog(c.rgb, v.fog);
            return half4(c.rgb, saturate(_Hallucinate));
        }
        ENDHLSL

        // 0: robots and devices — harmless pastel, baby pink to mint up the body, drifting slowly
        Pass
        {
            Name "HauntRobots"
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex HauntVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_instancing
            half4 Frag(HauntVaryings v) : SV_Target
            {
                half k = 0.5 + 0.5 * sin(_HallucinateTime * 0.4 + v.positionWS.y * 2.2);
                half3 pastel = lerp(half3(1.0, 0.6, 0.75), half3(0.55, 1.0, 0.8), k);
                return HauntLit(v, pastel, 0.0, 0.6, half3(0, 0, 0));
            }
            ENDHLSL
        }

        // 1: people — chrome, with a red alarm rim that throbs like a robot in a chase
        Pass
        {
            Name "HauntPeople"
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex HauntVert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_instancing
            half4 Frag(HauntVaryings v) : SV_Target
            {
                half facing = saturate(dot(normalize(v.normalWS), GetWorldSpaceNormalizeViewDir(v.positionWS)));
                half rim = pow(1.0 - facing, 2.5) * (0.7 + 0.3 * sin(_HallucinateTime * 6.0));
                return HauntLit(v, half3(0.62, 0.63, 0.66), 0.9, 0.78, half3(1.0, 0.08, 0.05) * rim * 2.5);
            }
            ENDHLSL
        }
    }
}
