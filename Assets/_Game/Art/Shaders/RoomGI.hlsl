// The room's solved bounce light (RoomRadiosity.cs, experiment 2026-12-08): every cell of the plan holds, at three heights,
// the light falling on a surface facing each of the six axes (an ambient cube). A surface reads the cell it is in, asked a
// little off itself along its normal (as the room fill: a wall's face answers for the room it looks into), blended with its
// neighbours only where nothing shut stands between (RoomFill's cells: the same shut sides), and between the heights.
// Added to the surface's indirect light, so it takes the material's colour and occlusion. Strength: _RoomGIStrength.
#ifndef STEALTH_ROOM_GI_INCLUDED
#define STEALTH_ROOM_GI_INCLUDED

StructuredBuffer<uint> _RoomFillCells;  // RoomFill.Pack: two shut sides, open above, the level
StructuredBuffer<uint> _RoomGIProbes;   // RoomRadiosity.Pack: six per probe (+x, −x, +y, −y, +z, −z)
StructuredBuffer<uint> _RoomGIDirect;   // the same, only the part that comes straight from the fixtures the room carries
float4 _RoomFillGrid;    // cells along x, along z, floors, cells per metre
float4 _RoomFillHeights; // floor to floor, a room's height, the step off the surface, the brightest level
float4 _RoomFillOrigin;  // the plan's corner in the world (x, z)
float4 _RoomGILayers;    // the three probe heights over a storey's floor, the brightest value
float _RoomGIStrength;

#define GI_BLOCK_X 0x80000000u
#define GI_BLOCK_Z 0x40000000u

bool GIInside(int f, int2 c)
{
    return f >= 0 && f < (int)_RoomFillGrid.z && c.x >= 0 && c.y >= 0 && c.x < (int)_RoomFillGrid.x && c.y < (int)_RoomFillGrid.y;
}

uint GICell(int f, int2 c)
{
    return _RoomFillCells[(f * (int)_RoomFillGrid.y + c.y) * (int)_RoomFillGrid.x + c.x];
}

// nothing shut stands between a cell and its neighbour one step along x (or z); cells outside the house have every side shut
bool GIOpen(int f, int2 c, int2 step)
{
    int2 to = c + step;
    if (!GIInside(f, c) || !GIInside(f, to)) return false;
    int2 low = min(c, to);
    return (GICell(f, low) & (step.x != 0 ? GI_BLOCK_X : GI_BLOCK_Z)) == 0u;
}

float3 GIUnpack(uint c)
{
    float3 v = float3((c >> 21) & 2047u, (c >> 10) & 2047u, c & 1023u) / float3(2047.0, 2047.0, 1023.0);
    return v * v * _RoomGILayers.w;
}

// the light on a surface facing n at one probe (the ambient cube: each axis weighed by the normal's square along it)
float3 GIProbe(int f, int layer, int2 c, float3 n, bool direct)
{
    int probe = ((f * 3 + layer) * (int)_RoomFillGrid.y + c.y) * (int)_RoomFillGrid.x + c.x;
    float3 sq = n * n;
    uint base = (uint)probe * 6u;
    uint ix = base + (n.x >= 0 ? 0u : 1u), iy = base + (n.y >= 0 ? 2u : 3u), iz = base + (n.z >= 0 ? 4u : 5u);
    if (direct) return sq.x * GIUnpack(_RoomGIDirect[ix]) + sq.y * GIUnpack(_RoomGIDirect[iy]) + sq.z * GIUnpack(_RoomGIDirect[iz]);
    return sq.x * GIUnpack(_RoomGIProbes[ix]) + sq.y * GIUnpack(_RoomGIProbes[iy]) + sq.z * GIUnpack(_RoomGIProbes[iz]);
}

float3 GILayer(int f, int layer, int2 home, int2 s, bool openX, bool openZ, bool openD, float2 t, float3 n, bool direct)
{
    float3 c = GIProbe(f, layer, home, n, direct);
    float3 cx = openX ? GIProbe(f, layer, home + int2(s.x, 0), n, direct) : c;
    float3 cz = openZ ? GIProbe(f, layer, home + int2(0, s.y), n, direct) : c;
    float3 cd = openD ? GIProbe(f, layer, home + s, n, direct) : (cx + cz) * 0.5;
    return lerp(lerp(c, cx, t.x), lerp(cz, cd, t.x), t.y);
}

float3 RoomGIRead(float3 p, float3 n, bool direct)
{
    if (_RoomGIStrength <= 0.0 || _RoomFillGrid.z < 0.5) return 0;
    float3 q = p + n * _RoomFillHeights.z;
    int f = (int)floor(q.y / _RoomFillHeights.x);
    // A face standing in a wall (a window's frame, a jamb, a door's lining): asked off itself along its normal it can land
    // on the wall's far side or outside the house — a frame seen from a lit corridor went black. There it reads the side
    // the eye looks from: a seen point has nothing between it and the eye, so a step that way stays where the eye is.
    // (Only the read point moves, before the cell is found once; the direct read, `direct` a constant, has no use for it.)
    if (!direct)
    {
        float2 g0 = (q.xz - _RoomFillOrigin.xy) * _RoomFillGrid.w;
        int2 c0 = (int2)floor(g0);
        float2 fr = g0 - c0;
        int2 edge = int2(fr.x < 0.3 ? -1 : (fr.x > 0.7 ? 1 : 0), fr.y < 0.3 ? -1 : (fr.y > 0.7 ? 1 : 0));
        bool inWall = !GIInside(f, c0) || (edge.x != 0 && !GIOpen(f, c0, int2(edge.x, 0))) || (edge.y != 0 && !GIOpen(f, c0, int2(0, edge.y)));
        float2 toEye = _WorldSpaceCameraPos.xz - p.xz;
        float len = length(toEye);
        float2 eyeSide = p.xz + toEye / max(len, 1e-4) * min(len, 0.3);
        bool moved = inWall && len > 0.05 && GIInside(f, (int2)floor((eyeSide - _RoomFillOrigin.xy) * _RoomFillGrid.w));
        q.xz = moved ? eyeSide : q.xz;
    }
    float2 g = (q.xz - _RoomFillOrigin.xy) * _RoomFillGrid.w;
    int2 home = (int2)floor(g);
    if (!GIInside(f, home)) return 0;
    float h = q.y - f * _RoomFillHeights.x;
    if (h > _RoomFillHeights.y + 0.1 && (GICell(f, home) & 0x20000000u) == 0u) return 0; // (in the slab, unless an atrium goes on up)
    float2 t = g - home - 0.5;
    int2 s = int2(t.x >= 0 ? 1 : -1, t.y >= 0 ? 1 : -1);
    t = abs(t);
    bool openX = GIOpen(f, home, int2(s.x, 0)), openZ = GIOpen(f, home, int2(0, s.y));
    bool openD = (openX && GIOpen(f, home + int2(s.x, 0), int2(0, s.y))) || (openZ && GIOpen(f, home + int2(0, s.y), int2(s.x, 0)));
    // between which two heights
    int lo = h < _RoomGILayers.y ? 0 : 1;
    float a = lo == 0 ? _RoomGILayers.x : _RoomGILayers.y, b = lo == 0 ? _RoomGILayers.y : _RoomGILayers.z;
    float k = saturate((h - a) / (b - a));
    float3 e0 = GILayer(f, lo, home, s, openX, openZ, openD, t, n, direct);
    float3 e1 = GILayer(f, lo + 1, home, s, openX, openZ, openD, t, n, direct);
    return lerp(e0, e1, k) * _RoomGIStrength;
}

float3 RoomGIAt(float3 p, float3 n) { return RoomGIRead(p, n, false); }
// (of that, the light straight from the fixtures the room carries)
float3 RoomGIDirectAt(float3 p, float3 n) { return RoomGIRead(p, n, true); }

#endif
