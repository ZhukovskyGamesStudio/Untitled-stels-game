// The detectors' fields over the view (Stealth.Enemies.FieldContours feeds it; the user 2026-12-18: «the contour as smooth as
// can be, the zone itself barely, barely seen»). A full-screen pass before post-processing: every pixel's surface is found
// from the depth, and for each field near the camera it is asked how far inside the field it lies (FieldShape.Inside: a
// cone from a lens, or the thumper's cylinder on the floor) and whether the field's lens sees it — a small map of ray lengths
// the CPU casts (FieldShape.ConeCell / FloorCell), read bilinear. A thin line where that distance is 0 (anti-aliased by its
// own screen-space slope, so it is smooth at any distance), a faint fill inside.
Shader "Stealth/FieldContour"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "FieldContour"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            #define MAX_FIELDS 16

            float _FieldCount;
            float4 _FieldPos[MAX_FIELDS];     // the lens (feet) now, w: range
            float4 _FieldDir[MAX_FIELDS];     // the axis now, w: half the opening, radians
            float4 _FieldColor[MAX_FIELDS];   // rgb, a: 0 a cone, 1 a floor field
            float4 _FieldMapPos[MAX_FIELDS];  // the lens when its map was cast, w: tan of half the opening then
            float4 _FieldMapDir[MAX_FIELDS];  // the axis then, w: where its map starts in _FieldMaps
            float4 _FieldLook;                // x: the line's alpha, y: the fill's, z: colour dim, w: the cone grid's size
            StructuredBuffer<float> _FieldMaps;

            #define RING_OF(res) ((res) * 2.0)

            void Basis(float3 axis, out float3 side, out float3 up)
            {
                side = normalize(cross(axis, abs(axis.y) > 0.95 ? float3(0, 0, 1) : float3(0, 1, 0)));
                up = cross(side, axis);
            }

            // how far inside the field, metres (FieldShape.Inside; a floor field: inside its circle, cut by its ring map)
            float Inside(int i, float3 p, float reach)
            {
                float3 apex = _FieldPos[i].xyz;
                float range = _FieldPos[i].w;
                if (_FieldColor[i].a > 0.5)
                {
                    float2 to = p.xz - apex.xz;
                    return min(range, reach) - length(to);
                }
                float3 to = p - apex;
                float dist = max(length(to), 1e-4);
                float angle = acos(clamp(dot(to / dist, _FieldDir[i].xyz), -1.0, 1.0));
                float side = dist * sin(clamp(_FieldDir[i].w - angle, -1.5707, 1.5707));
                return min(side, range - dist);
            }

            float Map(int at) { return _FieldMaps[at]; }

            // a cone: is the point seen from the lens, 0..1 (the bilinear ray length against its distance)
            float SeenInCone(int i, float3 p)
            {
                float res = _FieldLook.w;
                float3 apex = _FieldMapPos[i].xyz, axis = _FieldMapDir[i].xyz;
                float tanHalf = _FieldMapPos[i].w;
                int start = (int)_FieldMapDir[i].w;
                float3 to = p - apex;
                float dist = length(to);
                float3 dir = to / max(dist, 1e-4);
                float3 side, up;
                Basis(axis, side, up);
                float z = max(dot(dir, axis), 1e-4);
                float2 uv = float2(dot(dir, side), dot(dir, up)) / z / tanHalf * 0.5 + 0.5;
                float2 t = clamp(uv * res - 0.5, 0.0, res - 1.0);
                int2 c0 = (int2)floor(t);
                int2 c1 = min(c0 + 1, (int)res - 1);
                float2 f = t - c0;
                float h00 = Map(start + c0.y * (int)res + c0.x), h10 = Map(start + c0.y * (int)res + c1.x);
                float h01 = Map(start + c1.y * (int)res + c0.x), h11 = Map(start + c1.y * (int)res + c1.x);
                float hit = lerp(lerp(h00, h10, f.x), lerp(h01, h11, f.x), f.y);
                return saturate((hit * 1.03 + 0.25 - dist) / 0.2);
            }

            // a floor field: how far its flat ray reaches towards the point (walls stop it)
            float RingReach(int i, float3 p)
            {
                float ring = RING_OF(_FieldLook.w);
                int start = (int)_FieldMapDir[i].w;
                float2 to = p.xz - _FieldMapPos[i].xz;
                float u = atan2(to.y, to.x) / (2.0 * PI);
                u = u < 0 ? u + 1 : u;
                float t = u * ring - 0.5;
                float k0 = floor(t);
                float f = t - k0;
                int a = (int)(k0 < 0 ? ring - 1 : k0), b = (int)(k0 + 1 >= ring ? 0 : k0 + 1);
                return lerp(Map(start + a), Map(start + b), f);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float3 col = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).rgb;
                int count = (int)_FieldCount;
                if (count <= 0) return half4(col, 1);
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if (raw <= 1e-6) return half4(col, 1);
                #else
                    if (raw >= 1.0 - 1e-6) return half4(col, 1);
                #endif
                float3 p = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                // the surface's step to the next pixel either way: the line's width and its anti-aliasing come from how fast
                // the distance changes across the screen (taken once, outside the loop: no derivatives in varying flow)
                float3 dx = ddx(p), dy = ddy(p);
                float3 total = 0;
                float alpha = 0;
                for (int i = 0; i < MAX_FIELDS; i++)
                {
                    if (i >= count) break;
                    float range = _FieldPos[i].w;
                    float3 apex = _FieldPos[i].xyz;
                    bool floorField = _FieldColor[i].a > 0.5;
                    if (floorField)
                    {
                        // the thumper's field is drawn on the floor round its feet only
                        if (p.y > apex.y + 0.25 || p.y < apex.y - 0.6) continue;
                        if (length(p.xz - apex.xz) > range + 0.5) continue;
                    }
                    else if (distance(p, apex) > range + 0.5) continue;
                    float reach = floorField ? RingReach(i, p) : range;
                    float s = Inside(i, p, reach);
                    float sx = Inside(i, p + dx, reach) - s, sy = Inside(i, p + dy, reach) - s;
                    float fw = clamp(abs(sx) + abs(sy), 1e-5, 0.08);
                    float seen = floorField ? 1.0 : SeenInCone(i, p);
                    if (seen <= 0.0) continue;
                    float half_ = clamp(0.9 * fw, 0.01, 0.05);
                    float line_ = saturate((half_ - abs(s)) / fw + 0.5);
                    float fill = saturate(s / fw + 0.5);
                    float a = saturate(line_ * _FieldLook.x + fill * _FieldLook.y) * seen;
                    total += _FieldColor[i].rgb * _FieldLook.z * a;
                    alpha += a;
                }
                if (alpha <= 0.0) return half4(col, 1);
                float3 tint = total / alpha;
                return half4(lerp(col, tint, saturate(alpha)), 1);
            }
            ENDHLSL
        }
    }
}
