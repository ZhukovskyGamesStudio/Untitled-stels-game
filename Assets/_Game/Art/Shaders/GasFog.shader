// The gas outside the house and the sky above it: a full-screen pass before post-processing (so the grading, bloom and
// the style filter apply to it). Where nothing was drawn (the camera clears to black) the sky panorama is added; then
// every pixel is mixed with the gas the view ray crosses on its way (GasCommon.hlsl). Visual only (Stealth.Level.GasView).
Shader "Stealth/GasFog"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "GasFog"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "GasCommon.hlsl"

            // the live mirror's camera stands behind the wall, at the eye's mirror image: its gas starts at the glass
            // (xyz a point of it, w 1 while it films; LiveMirror), or the wall's thickness and what lies beyond it would fog it
            float4 _GasFromGlass;
            float4 _GasGlassNormal;
            float4 _EyeHold; // (x: the share of its light the open air is drawn with while the eye is used to a dim room — RoomGI.hlsl; w 0: all of it)

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float3 col = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).rgb;
                if (_GasOn < 0.5) return half4(col, 1);

                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool sky = raw <= 1e-6;
                #else
                    bool sky = raw >= 1.0 - 1e-6;
                #endif
                float3 world = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 eye = _WorldSpaceCameraPos;
                if (_GasFromGlass.w > 0.5)
                {
                    float3 ray = world - eye;
                    float across = dot(ray, _GasGlassNormal.xyz);
                    if (abs(across) > 1e-5) eye += ray * saturate(dot(_GasFromGlass.xyz - eye, _GasGlassNormal.xyz) / across);
                }
                // (early-out, most of the frame indoors: within the house's bounding box only its pockets of open air hold gas —
                // a way between two points of the box that touches none crosses no gas: tau 0, the colour as is)
                bool eyeIn = all(abs(eye.xz - _GasBox.xy) <= _GasBox.zw);
                bool hitIn = all(abs(world.xz - _GasBox.xy) <= _GasBox.zw);
                if (!sky && eyeIn && hitIn && !GasBetween(eye, world)) return half4(col, 1);
                float3 dir = normalize(world - eye);
                float len = sky ? GasSkyDistance() : distance(world, eye);
                float held = _EyeHold.w > 0.5 ? _EyeHold.x : 1.0;
                if (sky) col += GasSky(dir) * held;

                float tau = GasDepth(eye, dir, len, InterleavedGradientNoise(input.positionCS.xy, 0));
                float t = exp(-tau);
                return half4(col * t + _GasColor.rgb * (held * (1.0 - t)), 1);
            }
            ENDHLSL
        }
    }
}
