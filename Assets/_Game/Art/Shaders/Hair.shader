// (lighting includes as of 2026-12-27: RoomGI.hlsl - a line to change when only an include did, so that builds see it)
// Stealth/Hair: hair cards (humanlib/cards.py) lit as hair, not as flat strips.
//  - the card's second UV ("Card"): x across it (-1 … 1) rounds its normal into a lock's, y how much light reaches it
//    (a card deep at the scalp, a root: darker) — without them every card was lit alike and a hairdo had no depth;
//  - two highlights along the hairs (Kajiya-Kay), shifted per hair by the strand texture's brightness: a sheen that
//    breaks up strand by strand instead of a plastic shine;
//  - wrapped diffuse: light goes a little round a lock (hair lets it through);
//  - cut out by the texture's alpha, both sides drawn; the strands sampled no coarser than 16 texels a pixel (see Frag);
//  - soft (_Soft, with the blend and the queue of a transparent material — AssetBuilder.HairCardMaterial): blended by
//    the alpha instead of cut out — hairs finer than a pixel lying on the skin (stubble, a brow): cut out, they were
//    either black dots or a solid patch; blended, many sparse cards over one another add up to a soft shade of hairs.
Shader "Stealth/Hair"
{
    Properties
    {
        [MainTexture] _BaseMap("Strands", 2D) = "white" {}
        [MainColor] _BaseColor("Colour", Color) = (0.1, 0.08, 0.06, 1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.45
        _SpecColor("Highlight", Color) = (1, 0.95, 0.88, 1)
        _SpecPower("Highlight Sharpness", Range(8, 400)) = 120
        _SpecStrength("Highlight Strength", Range(0, 2)) = 0.30
        _Shift("Highlight Shift", Range(-1, 1)) = 0.12
        _Round("Lock Roundness", Range(0, 1)) = 0.75
        _Wrap("Wrap Lighting", Range(0, 1)) = 0.40
        _Depth("Depth Shade", Range(0, 1)) = 0.85
        [Toggle] _Soft("Soft (blended)", Float) = 0
        _Opacity("Soft Opacity", Range(0, 1)) = 0.8
        [HideInInspector] _SrcBlend("Src", Float) = 1
        [HideInInspector] _DstBlend("Dst", Float) = 0
        [HideInInspector] _ZWrite("ZWrite", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" "IgnoreProjector" = "True" }
        Cull Off

        HLSLINCLUDE
        #define _ALPHATEST_ON 1
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/Shaders/Utils/NormalMap.hlsl"

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        float4 _BaseMap_TexelSize;
        half4 _BaseColor;
        half4 _SpecColor;
        half _Cutoff;
        half _SpecPower;
        half _SpecStrength;
        half _Shift;
        half _Round;
        half _Wrap;
        half _Depth;
        half _Soft;
        half _Opacity;
        CBUFFER_END

        // URP 17.7: the material owns its textures, and URP's shared passes (shadow caster, depth, depth-normals) read them
        // through these getters, which the including shader defines (see URP's Shaders/LitInput.hlsl)
        TEXTURE2D(_BaseMap);            SAMPLER(sampler_BaseMap);
        UNITY_TEXTURE_STREAMING_DEBUG_VARS_FOR_TEX(_BaseMap);
        // (the shared passes' clip samples the strands as Frag does — no coarser than 16 texels a pixel: the depth prepass
        // cutting away a card that Frag keeps would bald it again, for the opaque pass tests Equal against the primed depth)
        half4 SampleBaseMap(float2 uv)
        {
            float2 dx = ddx(uv), dy = ddy(uv);
            float span = max(length(dx * _BaseMap_TexelSize.zw), length(dy * _BaseMap_TexelSize.zw));
            float fit = min(1.0, 16.0 / max(span, 1e-5));
            return SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, uv, dx * fit, dy * fit);
        }
        half4 SampleMetallicGlossMap(float2 uv) { return half4(0, 0, 0, 0); }
        half4 SampleSpecGlossMap(float2 uv)     { return half4(0, 0, 0, 0); }
        half4 GetBaseColor()                    { return _BaseColor; }
        half4 GetSpecColor()                    { return _SpecColor; }
        half GetCutoff()                        { return _Cutoff; }
        half GetMetallic()                      { return 0; }
        half GetSmoothness()                    { return 0; }
        half4 SampleBumpMap(float2 uv)          { return half4(0.5, 0.5, 1, 1); } // (no normal map: strands are cards)
        half GetBumpScale()                     { return 1; }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "RoomGI.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 card : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 card : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                float3 tangentWS : TEXCOORD4;
                half fog : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes i)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(i.normalOS, i.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = n.tangentWS;
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.card = i.card;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Kajiya-Kay: a hair reflects in a cone round itself, brightest where the half vector is across it
            half Strand(half3 along, half3 h, half power)
            {
                half th = dot(along, h);
                return pow(max(sqrt(saturate(1.0h - th * th)), 1e-4h), power);
            }

            half3 Shade(Light light, half3 n, half3 along, half3 v, half3 albedo, half shift, half occ)
            {
                half3 l = light.direction;
                half atten = light.distanceAttenuation * light.shadowAttenuation;
                half nl = dot(n, l);
                half diffuse = saturate((nl + _Wrap) / (1.0h + _Wrap));
                half3 h = SafeNormalize(l + v);
                // the primary highlight (the light's colour, sharp) and the secondary one (through the hair: its colour, wide, further down)
                half s1 = Strand(SafeNormalize(along + n * shift), h, _SpecPower);
                half s2 = Strand(SafeNormalize(along + n * (shift - 0.3h)), h, _SpecPower * 0.3h);
                half3 spec = (_SpecColor.rgb * s1 + albedo * s2 * 2.0h) * _SpecStrength * saturate(nl * 2.0h + 0.6h);
                return light.color * atten * (albedo * diffuse + spec) * occ;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                // no coarser than 16 texels a pixel: a card seen along its length (hair running back over the crown,
                // seen from the front) took the smallest mips, where a column of the strands is a texel or two and its
                // alpha, blurred with the gaps and the columns beside it, falls under the cutoff — the whole card was cut
                // out: a bald forehead, bald temples, hair thinning away at a distance
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                float span = max(length(dx * _BaseMap_TexelSize.zw), length(dy * _BaseMap_TexelSize.zw));
                float fit = min(1.0, 16.0 / max(span, 1e-5));
                half4 tex = SAMPLE_TEXTURE2D_GRAD(_BaseMap, sampler_BaseMap, i.uv, dx * fit, dy * fit);
                half alpha = 1.0h;
                if (_Soft > 0.5h)
                {
                    alpha = tex.a * _Opacity;
                    clip(alpha - 0.01h);
                }
                else clip(tex.a - _Cutoff);
                half3 albedo = tex.rgb * _BaseColor.rgb;

                half3 n = normalize(i.normalWS) * IS_FRONT_VFACE(face, 1.0h, -1.0h);
                half3 across = normalize(i.tangentWS);                  // (the tangent runs along u: across the card)
                half3 along = normalize(cross(n, across));
                half x = clamp(i.card.x, -1.0h, 1.0h) * _Round;
                n = normalize(n * sqrt(saturate(1.0h - x * x)) + across * x);   // (a lock's round section, not a flat strip)

                half occ = lerp(1.0h, saturate(i.card.y), _Depth);
                half shift = _Shift + (tex.r - 0.8h) * 0.6h;           // (each hair its own: the sheen breaks up)
                half3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);

                int standsIn = StealthStandsIn(i.positionWS, n);
                half3 colour = (SampleSH(n) + RoomGIHiddenAt(i.positionWS, n) + StealthOpenSky(standsIn, n)) * albedo * occ; // (and the room's solved bounce light, or the open sky's)
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                colour += Shade(GetMainLight(shadowCoord, i.positionWS, half4(1, 1, 1, 1)), n, along, v, albedo, shift, occ);

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    colour += Shade(GetAdditionalLight(li, i.positionWS, half4(1, 1, 1, 1)), n, along, v, albedo, shift, occ);
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    // (with the doors' map a ceiling fixture draws no shadow map: its own room's baked share, nothing next door)
                #if USE_CLUSTER_LIGHT_LOOP
                    int lampIndex = lightIndex;
                #else
                    int lampIndex = GetPerObjectLightIndex(lightIndex);
                #endif
                #if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
                    lamp.shadowAttenuation *= StealthLampBakeOpen(_AdditionalLightsBuffer[lampIndex].position, i.positionWS, n);
                #else
                    lamp.shadowAttenuation *= StealthLampBakeOpen(_AdditionalLightsPosition[lampIndex], i.positionWS, n);
                #endif
                    colour += Shade(lamp, n, along, v, albedo, shift, occ);
                LIGHT_LOOP_END
                #endif

                colour = MixFog(colour, i.fog) * StealthEyeHeld(standsIn, i.positionWS);
                return half4(colour, alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _WRITE_RENDERING_LAYERS
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
