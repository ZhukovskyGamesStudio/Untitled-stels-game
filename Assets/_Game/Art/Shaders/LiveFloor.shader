// A floor laid with sensors (Stealth.Enemies.LiveFloor, the mesh — LiveFloorMesh): at rest only its sensor studs are seen, faint
// violet dots in rows; as it comes on a red light strip runs along the walls and round the furniture, a web of red light
// drifts over the floor and a thin mist stands over it (three veils of the same mesh). Laid over the picture, not added to
// it: the red stays red in a dark room and in a lit one (as Stealth/Beam).
Shader "Stealth/LiveFloor"
{
    Properties
    {
        _BaseColor("On", Color) = (0.55, 0.012, 0.008, 1)
        _RestColor("At rest", Color) = (0.36, 0.16, 0.72, 1)
        _Glow("How brightly it shines", Range(0, 1)) = 0
        _Armed("Armed", Range(0, 1)) = 1
        _Alarm("Tripped", Range(0, 1)) = 0
        _Clock("Its clock, seconds", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "LiveFloor"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _RestColor;
                float _Glow, _Armed, _Alarm, _Clock;
            CBUFFER_END

            struct Attributes { float4 place : POSITION; float2 edge : TEXCOORD0; };
            struct Varyings { float4 clip : SV_POSITION; float3 at : TEXCOORD0; float2 edge : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.at = TransformObjectToWorld(v.place.xyz);
                o.clip = TransformWorldToHClip(o.at);
                o.edge = v.edge;
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = p - i;
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float Cloud(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.1 + 7.3) * 0.3 + Noise(p * 4.3 + 1.7) * 0.15; }

            // thin bright lines where two drifting clouds are level with each other
            float Web(float2 p, float t)
            {
                p += 0.35 * float2(Noise(p * 1.3 + t * 0.21), Noise(p * 1.3 + 19 - t * 0.17));
                float a = abs(Noise(p * 2.3 + float2(t * 0.16, 0)) - Noise(p * 2.3 + float2(31, 17 - t * 0.19)));
                float b = abs(Noise(p * 4.1 - float2(0, t * 0.23)) - Noise(p * 4.1 + float2(5, 43 + t * 0.2)));
                float patches = smoothstep(0.3, 0.7, Noise(p * 0.9 - t * 0.06)); // (never one long line: it comes and goes)
                return (pow(saturate(1 - a * 1.5), 5) * 0.8 + 0.6 * pow(saturate(1 - b * 1.6), 5)) * (0.25 + 0.75 * patches);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.at.xz;
                float glow = _Glow * _Armed * lerp(1, 0.75 + 0.35 * sin(_Clock * 14), _Alarm);
                float d = i.edge.x;
                if (i.edge.y > 0.01) // a veil of mist
                {
                    float2 q = p * 0.9 + i.edge.y * float2(23, 41) + _Clock * float2(0.10, 0.07) * (1 + i.edge.y * 3);
                    float mist = smoothstep(0.42, 0.85, Cloud(q)) * saturate(1 - i.edge.y * 2.2) * smoothstep(-0.02, 0.35, d);
                    float a = mist * glow * 0.34;
                    return half4(_BaseColor.rgb * a, a);
                }
                float wide = max(fwidth(d), 1e-4);
                float strip = smoothstep(-wide, wide, d - 0.012) * smoothstep(wide, -wide, d - 0.055);
                float wash = exp(-max(d, 0) * 5.5);
                float web = Web(p, _Clock);
                float cloud = Cloud(p * 0.7 + _Clock * float2(-0.05, 0.08));
                // the sensors: a stud every half a metre, a ring round it while it senses
                float2 cell = (frac(p * 2) - 0.5) * 0.5;
                float r = length(cell), rw = max(fwidth(r), 1e-4);
                float stud = smoothstep(rw, -rw, r - 0.014);
                float ring = smoothstep(rw, -rw, abs(r - 0.045) - 0.003);
                float far = saturate(1 - rw * 30); // (far off the studs would only flicker)

                float on = saturate(strip * 1.0 + wash * 0.4 + web * 0.42 * smoothstep(0, 0.2, d) + 0.24 + cloud * 0.34 + (stud + ring * 0.6) * 0.7 * far) * glow;
                float rest = (stud * 0.95 * far + strip * 0.4) * _Armed * (1 - glow);
                float hot = saturate(strip + stud * far) * glow;
                float3 colour = _BaseColor.rgb * on * (1 + hot * 0.25) + _RestColor.rgb * rest;
                return half4(colour, saturate(on * 0.92 + rest));
            }
            ENDHLSL
        }
    }
}
