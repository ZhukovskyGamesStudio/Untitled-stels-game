// Draws what moves (robots, people) from a ceiling fixture's light straight down into that fixture's map of
// MoverShadows: how far under the light the nearest of it is, over the furthest drop kept (red), and 0 where anything
// is at all (green; the map is cleared to 1) — a texel a direction, the column growing with the world's x, the row
// with the world's z (MoverShadowRules.Texel). Every triangle is drawn and the nearest stays (BlendOp Min; no depth
// buffer). The map's coarser copies, made after, then hold means: 1 − green the share covered, (red − green) over it
// the mean drop of what covers. In Resources: only code asks for it.
Shader "Hidden/Stealth/MoverDepth"
{
    SubShader
    {
        Pass
        {
            Cull Off
            ZTest Always
            ZWrite Off
            BlendOp Min
            Blend One One

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 _MoverAt;   // the light (x, y, z), 1 / the tangent of half the view
            float4 _MoverView; // the nearest and the furthest drop under the light that is drawn, metres

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float drop : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                float3 d = TransformObjectToWorld(positionOS) - _MoverAt.xyz;
                float drop = -d.y;
                // A view straight down written out by hand (drawn with no camera): the clip space's x is the world's x; its
                // top is the texture's first row, so the world's z goes down it; w is the drop, and z runs 0 … w from the
                // nearest drop to the furthest (what is over the light or past them is cut).
                float2 clip = d.xz * _MoverAt.w;
            #if UNITY_UV_STARTS_AT_TOP
                clip.y = -clip.y;
            #endif
                o.positionCS = float4(clip, (drop - _MoverView.x) * _MoverView.y / (_MoverView.y - _MoverView.x), drop);
                o.drop = drop;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                return float4(saturate(i.drop / _MoverView.y), 0.0, 0.0, 0.0);
            }
            ENDHLSL
        }
    }
}
