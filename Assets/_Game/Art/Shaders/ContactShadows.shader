// Contact shadows (ContactShadows.cs): one full-screen pass after the opaque things and before the transparent ones and the
// gas. From every pixel a short walk towards each of the nearest ceiling lamps over the screen's depth; where something
// stands in the way close by — a box on a desk, too thin for the lamp's shadow map — the pixel loses that lamp's share of
// its light. No noise: the same steps for every pixel. A picture only. Strength: StyleGrade.Contact (_ContactStrength).
Shader "Stealth/ContactShadows"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "ContactShadows"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            #define CONTACT_LAMPS 8
            #define CONTACT_STEPS 12
            // (0.12 / 0.06 until 2026-12-12: a chair leg or a cabinet foot shaded a finger's width of floor and furniture floated)
            #define CONTACT_REACH 0.2 // (0.3 drew ragged false shadows on cabinet sides - see the styles skill)
            #define CONTACT_THICK 0.08
            #define CONTACT_LEAST 0.02 // (of the light on the point: a lamp under it is left out)
            float4 _ContactLamps[CONTACT_LAMPS]; // where a lamp hangs (world), how bright it burns
            int _ContactCount;
            float _ContactStrength;

            // the share of the lamps' light on this point that something close by stands in the way of
            float ContactShade(float3 p, float3 n, float eye)
            {
                float bias = 0.008 + 0.004 * eye;
                if (bias >= CONTACT_THICK) return 0; // (18 m off nothing is both past the bias and near enough)
                float lit = 1e-4, shaded = 0;
                float3 from = p + n * (0.012 + 0.002 * eye);
                // the walk in clip space, where it is a straight line too, and the eye's depth of a point of the screen as one
                // quotient (the third row of view x inverse view-projection over the fourth of the inverse): four matrices
                // a step before, 2026-12-27
                float4 fromClip = TransformWorldToHClip(from);
                float4 depthRow = mul(UNITY_MATRIX_V[2], UNITY_MATRIX_I_VP), wRow = UNITY_MATRIX_I_VP[3];
                // (each lamp's share first: one that gives the point next to nothing is not walked to - whatever stood in
                // its way would darken the point by less than an eye can tell)
                int count = min(_ContactCount, CONTACT_LAMPS);
                float weights[CONTACT_LAMPS];
                int i;
                for (i = 0; i < CONTACT_LAMPS; i++)
                {
                    float3 to = _ContactLamps[i].xyz - p;
                    float d2 = dot(to, to), facing = dot(n, to) * rsqrt(max(d2, 1e-6));
                    // (not a lamp of another storey, nor one behind the surface)
                    weights[i] = i < count && to.y >= 0.05 && to.y <= 3.4 && facing > 0.05 ? _ContactLamps[i].w * facing / (d2 + 1.0) : 0.0;
                    lit += weights[i];
                }
                [loop] for (i = 0; i < count; i++)
                {
                    float weight = weights[i];
                    if (weight < CONTACT_LEAST * lit) continue;
                    float3 to = _ContactLamps[i].xyz - p;
                    float dist = length(to);
                    float3 dir = to / dist;
                    float facing = dot(n, dir);
                    // (a lamp that only skims the surface: its ray runs along it and hits the surface itself)
                    if (facing <= 0.3) continue;
                    float reach = min(CONTACT_REACH, dist * 0.8);
                    float4 dirClip = mul(UNITY_MATRIX_VP, float4(dir, 0.0));
                    float hit = 0;
                    for (int k = 1; k <= CONTACT_STEPS; k++)
                    {
                        float t = (float)k / CONTACT_STEPS;
                        float4 clip = fromClip + dirClip * (reach * t * t); // (denser near the surface: thin things)
                        if (clip.w <= 0.05) break;
                        float2 cs = clip.xy / clip.w;
                        float2 at = cs * 0.5 + 0.5;
                    #if UNITY_UV_STARTS_AT_TOP
                        at.y = 1.0 - at.y;
                    #endif
                        if (any(at < 0.001) || any(at > 0.999)) break;
                        // (the eye's depth of what is there from its own place, not from _ZBufferParams: a mirror's camera
                        // draws through an oblique near plane, whose depth those sums do not read)
                        float4 there = float4(cs, SampleSceneDepth(at), 1.0);
                        float behind = clip.w + dot(depthRow, there) / dot(wRow, there);
                        // (only what stands right there: a thing a hand's width in front of the ray is in front of it, not on it)
                        if (behind > bias && behind < CONTACT_THICK) { float f = 1.0 - t; hit = f * f; break; } // (nearer things shade harder, at the reach nothing)
                    }
                    shaded += weight * hit;
                }
                return shaded / lit;
            }

            float3 WorldAt(float2 uv, float depth)
            {
            #if !UNITY_REVERSED_Z
                depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
            #endif
                return ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
            }

            bool IsSky(float depth)
            {
            #if UNITY_REVERSED_Z
                return depth < 0.00001;
            #else
                return depth > 0.99999;
            #endif
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float3 colour = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                float depth = SampleSceneDepth(uv);
                if (_ContactStrength <= 0.001 || _ContactCount <= 0 || IsSky(depth)) return half4(colour, 1);

                float3 p = WorldAt(uv, depth);
                float3 n = SampleSceneNormals(uv);
                // what glows of itself (a lamp's glass, a screen) is not lit by the lamps: nothing to take away
                float own = saturate((1.6 - dot(colour, float3(0.299, 0.587, 0.114))) * 2.5);
                return half4(colour * (1.0 - _ContactStrength * own * ContactShade(p, n, -TransformWorldToView(p).z)), 1);
            }
            ENDHLSL
        }
    }
}
