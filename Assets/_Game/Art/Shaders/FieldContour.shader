// The detectors' fields over the view (Stealth.Enemies.FieldContours feeds it; the user 2026-12-18: «the zone
// barely, barely seen», 2026-12-19: no line round it). A full-screen pass before post-processing: every pixel's surface is found
// from the depth, and for each field near the camera it is asked how far inside the field it lies (FieldShape.Inside: a
// cone from a lens, or the thumper's cylinder on the floor) and whether the field's lens sees it — a small map of what the
// CPU's rays met (FieldShape.ConeCell / FloorCell), read bilinear: for a cone the plane each ray met (a point in front of it
// or on it is seen: lengths alone left dark holes along every corner of a room), for a floor field the rays' lengths. A faint fill inside, its edge
// anti-aliased by the distance's own screen-space slope, so it is smooth at any distance. A third shape, the ceiling vacuum's
// wedge (FieldShape.InsideWedge): a thin flat pyramid straight down — its light, a strip over what it falls on, and the
// light itself faint in the air between the lens and the strip (AirInWedge; the user 2026-12-26: where it comes from is seen).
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
            float4 _FieldColor[MAX_FIELDS];   // rgb, a: 0 a cone, 1 a floor field, 2 a wedge
            float4 _FieldMapPos[MAX_FIELDS];  // the lens when its map was cast, w: tan of half the opening then (a wedge: its half thickness a metre off)
            float4 _FieldMapDir[MAX_FIELDS];  // the axis then, w: where its map starts in _FieldMaps
            float4 _FieldLook;                // x: the fill's alpha, y: colour dim, z: a wedge's alpha, w: the cone grid's size
            float _FieldAir;                  // a wedge's light in the air looked at square on (FieldContours.AirAlpha)
            StructuredBuffer<float4> _FieldMaps; // a cone's: the plane the ray met (its normal, its offset from the lens); a floor field's: w — the ray's length

            #define RING_OF(res) ((res) * 2.0)

            void Basis(float3 axis, out float3 side, out float3 up)
            {
                side = normalize(cross(axis, abs(axis.y) > 0.95 ? float3(0, 0, 1) : float3(0, 1, 0)));
                up = cross(side, axis);
            }

            // how far inside a wedge (FieldShape.InsideWedge)
            float InsideWedge(int i, float3 p)
            {
                float3 to = p - _FieldPos[i].xyz, along = _FieldDir[i].xyz;
                float x = dot(to, along), across = abs(to.x * along.z - to.z * along.x);
                float dist = length(float2(x, to.y));
                float ends = dist * sin(clamp(_FieldDir[i].w - atan2(abs(x), -to.y), -1.5707, 1.5707));
                return min(dist * _FieldMapPos[i].w - across, min(ends, _FieldPos[i].w - dist));
            }

            // how far inside the field, metres (FieldShape.Inside; a floor field: inside its circle, cut by its ring map)
            float Inside(int i, float3 p, float reach)
            {
                float3 apex = _FieldPos[i].xyz;
                float range = _FieldPos[i].w;
                if (_FieldColor[i].a > 1.5) return InsideWedge(i, p);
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

            // in front of the plane a ray met, or on it, 0..1 (FieldShape.Seen)
            float Before(int at, float3 to) { float4 m = _FieldMaps[at]; return saturate((dot(m.xyz, to) - m.w + 0.16) / 0.08); }

            // the same for the air, with no slack behind the plane: the light in it ends at a table's top, not under it
            float AirBefore(int at, float3 to) { float4 m = _FieldMaps[at]; return saturate((dot(m.xyz, to) - m.w) / 0.04); }

            // a cone: is the point seen from the lens, 0..1 (of the four rays round it)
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
                float h00 = Before(start + c0.y * (int)res + c0.x, to), h10 = Before(start + c0.y * (int)res + c1.x, to);
                float h01 = Before(start + c1.y * (int)res + c0.x, to), h11 = Before(start + c1.y * (int)res + c1.x, to);
                return lerp(lerp(h00, h10, f.x), lerp(h01, h11, f.x), f.y);
            }

            // a wedge: is the point lit from the lens, 0..1 (of the two rays beside it: FieldShape.WedgeU)
            float SeenInWedge(int i, float3 p, bool air)
            {
                float rays = RING_OF(_FieldLook.w);
                int start = (int)_FieldMapDir[i].w;
                float3 to = p - _FieldMapPos[i].xyz;
                float u = atan2(dot(to, _FieldMapDir[i].xyz), -to.y) / _FieldDir[i].w * 0.5 + 0.5;
                float t = clamp(u * rays - 0.5, 0.0, rays - 1.0);
                int a = (int)floor(t), b = min(a + 1, (int)rays - 1);
                return air ? lerp(AirBefore(start + a, to), AirBefore(start + b, to), t - a) : lerp(Before(start + a, to), Before(start + b, to), t - a);
            }

            // A wedge's light in the air on the way from the eye to the surface p: the sheet is thin, so it is met at one point,
            // where the way crosses its plane; the more along the sheet one looks, the longer the way in it and the brighter it is
            // (up to four times). Only where the lens lights: it ends at what stops the light, as the strip does.
            float AirInWedge(int i, float3 p)
            {
                float3 eye = _WorldSpaceCameraPos, way = p - eye;
                float far = max(length(way), 1e-4);
                float3 dir = way / far;
                float3 across = float3(_FieldDir[i].z, 0.0, -_FieldDir[i].x); // (off the sheet, level)
                float slope = dot(dir, across);
                if (abs(slope) < 1e-4) return 0.0;
                float t = dot(_FieldPos[i].xyz - eye, across) / slope;
                if (t <= 0.0 || t >= far) return 0.0;
                float3 q = eye + dir * t, to = q - _FieldPos[i].xyz;
                float dist = length(to);
                if (dist >= _FieldPos[i].w || to.y >= 0.0) return 0.0;
                float ends = dist * sin(clamp(_FieldDir[i].w - atan2(abs(dot(to, _FieldDir[i].xyz)), -to.y), -1.5707, 1.5707));
                float edge = saturate(ends / 0.06);
                if (edge <= 0.0) return 0.0;
                // thinner towards the floor, and none right at the eye and at the surface behind it: no hard cut where they meet
                float fade = lerp(1.0, 0.3, dist / _FieldPos[i].w) * saturate((t - 0.1) / 0.5) * saturate((far - t) / 0.08) * saturate((_FieldPos[i].w - dist) / 0.05);
                return edge * fade * min(1.0 / abs(slope), 4.0) * SeenInWedge(i, q, true);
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
                return lerp(_FieldMaps[start + a].w, _FieldMaps[start + b].w, f);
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
                    bool open = raw <= 1e-6; // (the sky: no surface to lie on, only the light in the air before it)
                    raw = max(raw, 1e-6);
                #else
                    bool open = raw >= 1.0 - 1e-6;
                    raw = min(raw, 1.0 - 1e-6);
                #endif
                float3 p = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                // the surface's step to the next pixel either way: the edge's anti-aliasing comes from how fast
                // the distance changes across the screen (taken once, outside the loop: no derivatives in varying flow)
                float3 dx = ddx(p), dy = ddy(p);
                float3 facing = normalize(cross(dx, dy) + 1e-9);
                if (dot(facing, _WorldSpaceCameraPos - p) < 0) facing = -facing;
                float3 total = 0, air = 0;
                float alpha = 0;
                for (int i = 0; i < MAX_FIELDS; i++)
                {
                    if (i >= count) break;
                    float range = _FieldPos[i].w;
                    float3 apex = _FieldPos[i].xyz;
                    bool wedge = _FieldColor[i].a > 1.5;
                    bool floorField = !wedge && _FieldColor[i].a > 0.5;
                    if (wedge && _FieldAir > 0.0) air += _FieldColor[i].rgb * _FieldLook.y * _FieldAir * AirInWedge(i, p);
                    if (open) continue;
                    if (floorField)
                    {
                        // the thumper's field is drawn on the floor round its feet only
                        if (p.y > apex.y + 0.25 || p.y < apex.y - 0.6) continue;
                        if (length(p.xz - apex.xz) > range + 0.5) continue;
                    }
                    else if (distance(p, apex) > range + 0.5) continue;
                    float reach = floorField ? RingReach(i, p) : range;
                    float s = Inside(i, p, reach);
                    if (s <= -0.1) continue; // (outside by more than the widest soft edge, half of 0.2: nothing to draw, so nothing to ask the map)
                    float sx = Inside(i, p + dx, reach) - s, sy = Inside(i, p + dy, reach) - s;
                    // (a wedge is a thin strip: soft at its sides, and far off — fainter, not broken into dots)
                    float fw = wedge ? clamp(abs(sx) + abs(sy), 0.02, 0.2) : clamp(abs(sx) + abs(sy), 1e-5, 0.08);
                    float seen = floorField ? 1.0 : wedge ? SeenInWedge(i, p, false) : SeenInCone(i, p);
                    if (seen <= 0.0) continue;
                    float a = saturate(s / fw + 0.5) * (wedge ? _FieldLook.z : _FieldLook.x) * seen;
                    // light falls on what is turned to the lens: not on the far side of a leg or a box
                    if (wedge) a *= saturate(dot(facing, normalize(apex - p)) * 3.0);
                    total += _FieldColor[i].rgb * _FieldLook.y * a;
                    alpha += a;
                }
                if (alpha > 0.0) col = lerp(col, total / alpha, saturate(alpha));
                return half4(col + air, 1);
            }
            ENDHLSL
        }
    }
}
