// The room's solved bounce light (RoomRadiosity.cs, experiment 2026-12-08): every cell of the plan holds, at three heights,
// the light falling on a surface facing each of the six axes (an ambient cube). A surface reads the cell it is in, asked a
// little off itself along its normal (a wall's face answers for the room it looks into), blended with its
// neighbours only where nothing shut stands between (LightGrid's cells), and between the heights.
// Added to the surface's indirect light, so it takes the material's colour and occlusion. Strength: _RoomGIStrength.
#ifndef STEALTH_ROOM_GI_INCLUDED
#define STEALTH_ROOM_GI_INCLUDED

StructuredBuffer<uint> _RoomGICells;  // LightGrid.Cells: two shut sides, open above
StructuredBuffer<uint> _RoomGIProbes;   // RoomRadiosity.Pack: six per probe (+x, −x, +y, −y, +z, −z); after the whole house's, the same again without the fixtures' straight light
StructuredBuffer<uint> _RoomGIDirect;   // the same, only the part that comes straight from the fixtures the room carries
float4 _RoomGIGrid;    // cells along x, along z, floors, cells per metre
float4 _RoomGIHeights; // floor to floor, a room's height, the step off the surface
float4 _RoomGIOrigin;  // the plan's corner in the world (x, z), its lowest floor's height (z: 0 a house's, the bunker's far below)
float4 _RoomGILayers;    // the three probe heights over a storey's floor, the brightest value
float _RoomGIStrength;

#define GI_BLOCK_X 0x80000000u
#define GI_BLOCK_Z 0x40000000u

bool GIInside(int f, int2 c)
{
    return f >= 0 && f < (int)_RoomGIGrid.z && c.x >= 0 && c.y >= 0 && c.x < (int)_RoomGIGrid.x && c.y < (int)_RoomGIGrid.y;
}

uint GICell(int f, int2 c)
{
    return _RoomGICells[(f * (int)_RoomGIGrid.y + c.y) * (int)_RoomGIGrid.x + c.x];
}

// nothing shut stands between a cell and its neighbour one step along x (or z); cells outside the house have every side shut
bool GIOpen(int f, int2 c, int2 step)
{
    int2 to = c + step;
    if (!GIInside(f, c) || !GIInside(f, to)) return false;
    int2 low = min(c, to);
    return (GICell(f, low) & (step.x != 0 ? GI_BLOCK_X : GI_BLOCK_Z)) == 0u;
}

#define GI_OPEN_UP 0x20000000u
#define GI_INSIDE 0x10000000u
#define GI_SLANTED 0x08000000u
#define GI_NO_SKY 0x02000000u
#define GI_HEAD_X_AT 12
#define GI_HEAD_Z_AT 17
#define GI_HEAD_BITS 31u
#define GI_WALK_STEPS 40
#define GI_IN_WALL 0.12

float _LampWallRange; // metres: a lamp with no shadow map and a range up to this is shut in by the plan's walls (0: none is) — RoomLightMap.WallRange
float _LampWallPoint; // metres: so is a point light with a range from this on (0: none is: the glow at the player's eyes hangs behind the head) — the bunker's stove, strings and screens

// the +x or +z side of a cell is shut (off the plan: shut)
bool GISideShut(int f, int2 c, uint side) { return !GIInside(f, c) || (GICell(f, c) & side) != 0u; }

// A wall or a slab of the plan stands between a surface's point and a lamp — LightGrid.WallBetween, line for line (the tests
// hold the rule there): the cells are walked from the point's, asked a little off the surface along its normal, to the
// lamp's, along the straight line on the plan. For the short spots without a shadow map (a desk lamp, equipment's working
// light): by a wall they lit the next room's floor and corner. Nothing is said where either end is off the plan or outside
// the rooms, by a slanted wall, and of a lamp that hangs in a wall itself (the exit sign over a door lights both rooms).
bool StealthWallBetween(float3 p, float3 n, float3 lamp)
{
    if (_RoomGIGrid.z < 0.5) return false;
    float3 q = p + n * _RoomGIHeights.z;
    q.y -= _RoomGIOrigin.z;
    lamp.y -= _RoomGIOrigin.z;
    int f = (int)floor(q.y / _RoomGIHeights.x), fl = (int)floor(lamp.y / _RoomGIHeights.x);
    float2 a = (q.xz - _RoomGIOrigin.xy) * _RoomGIGrid.w, b = (lamp.xz - _RoomGIOrigin.xy) * _RoomGIGrid.w;
    int2 c = (int2)floor(a), to = (int2)floor(b);
    if (!GIInside(f, c) || !GIInside(fl, to)) return false;
    uint from = GICell(f, c), goal = GICell(fl, to);
    if ((from & goal & GI_INSIDE) == 0u || ((from | goal) & GI_SLANTED) != 0u) return false;
    float2 u = b - to;
    if ((u.x < GI_IN_WALL && GISideShut(fl, to - int2(1, 0), GI_BLOCK_X)) || (u.x > 1.0 - GI_IN_WALL && GISideShut(fl, to, GI_BLOCK_X))
        || (u.y < GI_IN_WALL && GISideShut(fl, to - int2(0, 1), GI_BLOCK_Z)) || (u.y > 1.0 - GI_IN_WALL && GISideShut(fl, to, GI_BLOCK_Z))) return false;
    if (f != fl)
    {
        if (abs(f - fl) > 1 || (GICell(min(f, fl), c) & GI_OPEN_UP) == 0u) return true;
        f = fl;
    }
    int2 dir = int2(b.x >= a.x ? 1 : -1, b.y >= a.y ? 1 : -1);
    float2 inv = 1.0 / max(abs(b - a), 1e-5);
    float2 next = float2(dir.x > 0 ? c.x + 1 - a.x : a.x - c.x, dir.y > 0 ? c.y + 1 - a.y : a.y - c.y) * inv;
    [loop] for (int i = 0; i < GI_WALK_STEPS && (c.x != to.x || c.y != to.y) && min(next.x, next.y) < 0.999; i++)
    {
        bool alongX = next.x < next.y;
        int2 step = alongX ? int2(dir.x, 0) : int2(0, dir.y);
        if (!GIInside(f, c + step)) return false;
        if ((GICell(f, c + step) & GI_SLANTED) != 0u) return false;
        uint side = GICell(f, min(c, c + step));
        if ((side & (alongX ? GI_BLOCK_X : GI_BLOCK_Z)) != 0u) return true;
        float head = ((side >> (alongX ? GI_HEAD_X_AT : GI_HEAD_Z_AT)) & GI_HEAD_BITS) * 0.1; // (the passage's height; 0: to the ceiling)
        if (head > 0.0 && lerp(q.y, lamp.y, min(next.x, next.y)) - f * _RoomGIHeights.x > head) return true;
        c += step;
        next += alongX ? float2(inv.x, 0.0) : float2(0.0, inv.y);
    }
    return false;
}

// A place on the lamp as its light reaches this pixel (noise 0..1): a fixture is GI_LAMP_HALF wide each way, so what a wall
// cuts of its light ends softly — asked of its middle alone the edge was a line ruled over the floor. Kept out of the
// walls round it (a lamp hung in a wall stays where it is): it never gets into the next room.
#define GI_LAMP_HALF 0.15
// How far a place in a cell may go each way (low.xy, high.xy, in cells from the cell's corner): over an open side freely, short of a shut one.
float4 GIShutIn(int f, int2 c)
{
    return float4(GISideShut(f, c - int2(1, 0), GI_BLOCK_X) ? GI_IN_WALL : -1.0, GISideShut(f, c - int2(0, 1), GI_BLOCK_Z) ? GI_IN_WALL : -1.0,
        GISideShut(f, c, GI_BLOCK_X) ? 1.0 - GI_IN_WALL : 2.0, GISideShut(f, c, GI_BLOCK_Z) ? 1.0 - GI_IN_WALL : 2.0);
}

float3 StealthLampSpread(float3 p, float3 lamp, float noise)
{
    float2 across = float2(lamp.z - p.z, p.x - lamp.x);
    across /= max(length(across), 1e-3);
    float2 at = (lamp.xz - _RoomGIOrigin.xy) * _RoomGIGrid.w;
    int f = (int)floor((lamp.y - _RoomGIOrigin.z) / _RoomGIHeights.x);
    int2 c = (int2)floor(at);
    if (!GIInside(f, c)) return lamp;
    float4 room = GIShutIn(f, c);
    float2 u = at - c;
    if (any(u < room.xy) || any(u > room.zw)) return lamp;
    float2 to = clamp(at + across * ((noise * 2.0 - 1.0) * GI_LAMP_HALF * _RoomGIGrid.w), c + room.xy + 0.001, c + room.zw - 0.001);
    int2 next = (int2)floor(to);
    if (next.x != c.x || next.y != c.y) // (over an open side: the walls of the cell it came to; past a corner — only where no wall comes to it)
    {
        if (!GIInside(f, next)) return lamp;
        room = GIShutIn(f, next);
        bool2 back = bool2(next.x > c.x ? room.x > 0.0 : room.z < 1.0, next.y > c.y ? room.y > 0.0 : room.w < 1.0);
        if (next.x != c.x && next.y != c.y && any(back)) return lamp;
        to = clamp(to, next + room.xy + 0.001, next + room.zw - 0.001);
    }
    float up = (frac(noise * 7.0) * 2.0 - 1.0) * GI_LAMP_HALF; // (over and under a lintel)
    return float3(to.x / _RoomGIGrid.w + _RoomGIOrigin.x, lamp.y + up, to.y / _RoomGIGrid.w + _RoomGIOrigin.y);
}

// Where a surface stands, by the plan's cell a little off it: STEALTH_OPEN_AIR, a room's number + 1, or 0 where nothing is
// said (no house, a sealed shaft, underground past the plan).
#define GI_OUTDOOR 0x04000000u
#define GI_ROOM 0xFFFu
#define STEALTH_OPEN_AIR (-1)
float4 _OpenSky;            // the sky's light on what stands in the open, on a face looking up (rgb); the street's height (w) — StyleSky.OpenLight
float4 _EyeHold;            // the open air's share of its light; a room's share comes from y metres off, in full from z; w 0: nothing is held — VisualStyles.Hold
float4 _EyeHoldRooms[128];  // the rooms' shares, four a vector (EyeExposure.Held)
int StealthStandsIn(float3 p, float3 n)
{
    int where = 0;
    UNITY_BRANCH
    if (_RoomGIGrid.z > 0.5)
    {
        float3 q = p + n * _RoomGIHeights.z;
        int f = (int)floor((q.y - _RoomGIOrigin.z) / _RoomGIHeights.x);
        int2 c = (int2)floor((q.xz - _RoomGIOrigin.xy) * _RoomGIGrid.w);
        bool open = true;
        UNITY_BRANCH
        if (GIInside(f, c))
        {
            uint cell = GICell(f, c);
            where = (int)(cell & GI_ROOM);
            open = (cell & GI_OUTDOOR) != 0u;
        }
        if (open && q.y > _OpenSky.w - 0.5) where = STEALTH_OPEN_AIR;
    }
    return where;
}

// the sky's soft light on what stands in the open: all of it from above, a third from the ground
float3 StealthOpenSky(int where, float3 n)
{
    return where == STEALTH_OPEN_AIR ? _OpenSky.rgb * lerp(0.35, 1.0, n.y * 0.5 + 0.5) : 0.0;
}

// The light in the sky falls nowhere in the plan's cell a surface looks into, whatever stands open (SkyRooms.cs, by the
// plan's walls): the sky's shadow map says "in shadow" of every point there and need not be read. (SkyRooms.Asked, line for line: asked off the surface sideways and
// up, never down — the underside of a ball on the floor would ask the storey below.)
bool StealthNoSky(float3 p, float3 n)
{
    bool none = false;
    UNITY_BRANCH
    if (_RoomGIGrid.z > 0.5)
    {
        float3 q = p + float3(n.x, max(n.y, 0.0), n.z) * _RoomGIHeights.z;
        int f = (int)floor((q.y - _RoomGIOrigin.z + 0.01) / _RoomGIHeights.x);
        int2 c = (int2)floor((q.xz - _RoomGIOrigin.xy) * _RoomGIGrid.w);
        if (GIInside(f, c)) none = (GICell(f, c) & GI_NO_SKY) != 0u;
    }
    return none;
}

// The share of its light a surface is drawn with for the eye as it is used to its own room now: a brighter room far off and
// the daylight outside are not brightened with it (EyeExposure.Held).
float StealthEyeHeld(int where, float3 p)
{
    float held = 1.0;
    UNITY_BRANCH
    if (_EyeHold.w > 0.5)
    {
        if (where == STEALTH_OPEN_AIR) held = _EyeHold.x;
        else if (where > 0 && where <= 512)
        {
            int r = where - 1;
            held = lerp(1.0, _EyeHoldRooms[r >> 2][r & 3], smoothstep(_EyeHold.y, _EyeHold.z, distance(p, _WorldSpaceCameraPos)));
        }
    }
    return held;
}

// (the square of what is packed, in its own steps: GIScale makes light of it, once for the whole read)
float3 GIRaw(uint c)
{
    float3 v = (c.xxx >> uint3(21u, 10u, 0u)) & uint3(2047u, 2047u, 1023u);
    return v * v;
}
float3 GIScale() { return _RoomGILayers.w * rcp(float3(2047.0 * 2047.0, 2047.0 * 2047.0, 1023.0 * 1023.0)); }

// the light on a surface at one probe (the ambient cube: each axis weighed by the normal's square along it): at — its
// first number, side — which of them face the normal
float3 GIProbe(int at, int3 side, float3 sq, bool direct)
{
    int3 i = at + side;
    if (direct) return sq.x * GIRaw(_RoomGIDirect[i.x]) + sq.y * GIRaw(_RoomGIDirect[i.y]) + sq.z * GIRaw(_RoomGIDirect[i.z]);
    return sq.x * GIRaw(_RoomGIProbes[i.x]) + sq.y * GIRaw(_RoomGIProbes[i.y]) + sq.z * GIRaw(_RoomGIProbes[i.z]);
}

// (home: the cell's first number at this height; to: how far on the neighbours along x and along z are)
float3 GILayer(int home, int2 to, bool openX, bool openZ, bool openD, float2 t, int3 side, float3 sq, bool direct)
{
    float3 c = GIProbe(home, side, sq, direct);
    // (branches, not "?:", which reads the probe of a shut side too and throws it away)
    float3 cx = c, cz = c;
    UNITY_BRANCH
    if (openX) cx = GIProbe(home + to.x, side, sq, direct);
    UNITY_BRANCH
    if (openZ) cz = GIProbe(home + to.y, side, sq, direct);
    float3 cd = (cx + cz) * 0.5;
    UNITY_BRANCH
    if (openD) cd = GIProbe(home + to.x + to.y, side, sq, direct);
    return lerp(lerp(c, cx, t.x), lerp(cz, cd, t.x), t.y);
}

// (`off`: the way the read point steps off the surface, its normal; `n`: the way the light is asked for; `move`: a face
// standing in a wall reads the eye's side; `bounce`: the probes' light without the fixtures' straight one)
float3 RoomGIReadFrom(float3 p, float3 off, float3 n, bool direct, bool move, bool bounce = false)
{
    if (_RoomGIStrength <= 0.0 || _RoomGIGrid.z < 0.5) return 0;
    float3 q = p + off * _RoomGIHeights.z;
    q.y -= _RoomGIOrigin.z;
    int f = (int)floor(q.y / _RoomGIHeights.x);
    // A face standing in a wall (a window's frame, a jamb, a door's lining): asked off itself along its normal it can land
    // on the wall's far side or outside the house — a frame seen from a lit corridor went black. There it reads the side
    // the eye looks from: a seen point has nothing between it and the eye, so a step that way stays where the eye is.
    // (Only the read point moves, before the cell is found once; the direct read, `direct` a constant, has no use for it.)
    if (move)
    {
        float2 g0 = (q.xz - _RoomGIOrigin.xy) * _RoomGIGrid.w;
        int2 c0 = (int2)floor(g0);
        float2 fr = g0 - c0;
        int2 edge = int2(fr.x < 0.3 ? -1 : (fr.x > 0.7 ? 1 : 0), fr.y < 0.3 ? -1 : (fr.y > 0.7 ? 1 : 0));
        bool inWall = !GIInside(f, c0) || (edge.x != 0 && !GIOpen(f, c0, int2(edge.x, 0))) || (edge.y != 0 && !GIOpen(f, c0, int2(0, edge.y)));
        float2 toEye = _WorldSpaceCameraPos.xz - p.xz;
        float len = length(toEye);
        float2 eyeSide = p.xz + toEye / max(len, 1e-4) * min(len, 0.3);
        bool moved = inWall && len > 0.05 && GIInside(f, (int2)floor((eyeSide - _RoomGIOrigin.xy) * _RoomGIGrid.w));
        q.xz = moved ? eyeSide : q.xz;
    }
    float2 g = (q.xz - _RoomGIOrigin.xy) * _RoomGIGrid.w;
    int2 home = (int2)floor(g);
    if (!GIInside(f, home)) return 0;
    float h = q.y - f * _RoomGIHeights.x;
    if (h > _RoomGIHeights.y + 0.1 && (GICell(f, home) & 0x20000000u) == 0u) return 0; // (in the slab, unless an atrium goes on up)
    float2 t = g - home - 0.5;
    int2 s = int2(t.x >= 0 ? 1 : -1, t.y >= 0 ? 1 : -1);
    t = abs(t);
    bool openX = GIOpen(f, home, int2(s.x, 0)), openZ = GIOpen(f, home, int2(0, s.y));
    bool openD = (openX && GIOpen(f, home + int2(s.x, 0), int2(0, s.y))) || (openZ && GIOpen(f, home + int2(0, s.y), int2(s.x, 0)));
    // between which two heights
    int lo = h < _RoomGILayers.y ? 0 : 1;
    float a = lo == 0 ? _RoomGILayers.x : _RoomGILayers.y, b = lo == 0 ? _RoomGILayers.y : _RoomGILayers.z;
    float k = saturate((h - a) / (b - a));
    // (under the lowest height and over the highest one of the two counts for nothing: it is not read)
    float3 e0 = 0, e1 = 0, sq = n * n;
    int3 side = int3(n.x >= 0 ? 0 : 1, n.y >= 0 ? 2 : 3, n.z >= 0 ? 4 : 5);
    int row = 6 * (int)_RoomGIGrid.x, storey = row * (int)_RoomGIGrid.y, at = (f * 3 + lo) * storey + home.y * row + home.x * 6;
    if (bounce) at += storey * 3 * (int)_RoomGIGrid.z;
    int2 to = int2(s.x * 6, s.y * row);
    UNITY_BRANCH
    if (k < 1.0) e0 = GILayer(at, to, openX, openZ, openD, t, side, sq, direct);
    UNITY_BRANCH
    if (k > 0.0) e1 = GILayer(at + storey, to, openX, openZ, openD, t, side, sq, direct);
    return lerp(e0, e1, k) * GIScale() * _RoomGIStrength;
}

float3 RoomGIRead(float3 p, float3 n, bool direct, bool bounce = false) { return RoomGIReadFrom(p, n, n, direct, !direct, bounce); }

// The lifts' cabs near the camera (LiftCabLights.cs): steel boxes under a lamp of their own, outside every room. Each its
// middle and half its size, square to the axes, and the light on its six inner faces (+x, -x, +y, -y, +z, -z the way
// they look; w: how bright such a face looks over that light).
#define LIFT_CABS 3
float _LiftCabCount;
float4 _LiftCabBox[LIFT_CABS * 2];
float4 _LiftCabLight[LIFT_CABS * 6];
// The cab a surface looks into (-1: none).
int StealthLiftCab(float3 p, float3 n)
{
    int cab = -1;
    UNITY_BRANCH
    if (_LiftCabCount > 0.5)
    {
        float3 q = p + n * 0.1;
        [loop] for (int i = 0; i < min((int)_LiftCabCount, LIFT_CABS); i++)
            if (all(abs(q - _LiftCabBox[i * 2].xyz) < _LiftCabBox[i * 2 + 1].xyz + 0.02)) cab = i;
    }
    return cab;
}
// the light that falls there on what looks along n
float3 StealthLiftCabLight(int cab, float3 n)
{
    float3 sq = n * n;
    int3 i = cab * 6 + int3(n.x >= 0.0 ? 0 : 1, n.y >= 0.0 ? 2 : 3, n.z >= 0.0 ? 4 : 5);
    return (sq.x * _LiftCabLight[i.x].rgb + sq.y * _LiftCabLight[i.y].rgb + sq.z * _LiftCabLight[i.z].rgb) * _RoomGIStrength;
}
// and what is seen there along r: the faces that look back (rough steel sees more of all of them)
float3 StealthLiftCabSeen(int cab, float3 r, float rough)
{
    float3 sq = lerp(r * r, 0.3333, rough);
    int3 i = cab * 6 + int3(r.x >= 0.0 ? 1 : 0, r.y >= 0.0 ? 3 : 2, r.z >= 0.0 ? 5 : 4);
    float4 x = _LiftCabLight[i.x], y = _LiftCabLight[i.y], z = _LiftCabLight[i.z];
    return (sq.x * x.rgb * x.w + sq.y * y.rgb * y.w + sq.z * z.rgb * z.w) * _RoomGIStrength;
}

// The room's light on a surface (bounce: without what comes straight from its fixtures — a surface that walks them itself).
float3 RoomGIAt(float3 p, float3 n, bool bounce = false)
{
    int cab = StealthLiftCab(p, n);
    float3 light = 0.0;
    UNITY_BRANCH
    if (cab >= 0) light = StealthLiftCabLight(cab, n);
    else light = RoomGIRead(p, n, false, bounce);
    return light;
}
// (of that, the light straight from the fixtures the room carries)
float3 RoomGIDirectAt(float3 p, float3 n) { return RoomGIRead(p, n, true); }

// The house's baked lamp shadows (LampBake.cs): for every point of a grid in the air the
// share of its room's burning ceiling fixtures' light that arrives past the walls and the furniture — for a surface facing
// up (r), across x (g), across z (b); the storeys' slabs of layers one over another along y. And a table, a texel a plan
// cell (x, storey, z): the room's colour (a byte no room within a lamp's reach shares; 0 none).
TEXTURE3D(_LampBakeTex);                // (read with URP's sampler_LinearClamp)
TEXTURE3D(_LampBakeRooms);              // (loaded, never sampled)
float4 _LampBakeGrid;                   // the plan's corner in the world (x, z), 1 / the grid's cell, the cell
float4 _LampBakeSize;                   // points along x, layers a storey, points along z, storeys
float4 _LampBakePlan;                   // plan cells along x, along z, plan cells a metre, floor to floor
float4 _LampBakeTune;                   // the map is read this many cells off the surface, the room this many metres off it
float _LampBake;                        // 1: the standing house has its maps and its fixtures' list — no ceiling fixture is an engine light, a surface walks its room's fixtures (below), the light through a doorway is in the doors' map; 0: the fallback (no maps yet, or a device that cannot bake them) — the fixtures are engine lights with shadow maps
// The light through the doorways (LampBakeDoors.cs): a second map on the same grid — what
// comes through the room's opening that gives the point the most from the fixtures of the room behind it, for a surface
// facing up (r), across x (g), across z (b), square-rooted, and that opening's byte (a; 0 none); over all of it along y
// the same again for the opening that gives the point the next most — and a table (x that
// byte, y the lit room's colour) of what that opening gives now: the room behind as it burns, its door as far as it is open.
TEXTURE3D(_LampBakeDoorTex);            // (rgb read with sampler_LinearClamp, the byte loaded)
TEXTURE2D(_LampBakeDoors);              // (loaded)
float _LampBakeShow;                    // (global, look tools: 1 = the surfaces show the share they read, 2 = their room's colour, 3 = the light through the doorways alone)

// The share of its room's fixtures' light that arrives at a surface, from the house's baked map — LampBakeGrid.ReadAt and
// Share, line for line (the tests hold the rule there): read half a cell off the surface, inside its own storey's slab of
// layers (two storeys' lie next to each other in the texture); each of the point's three values by the square of the
// normal's part along it. Above or below the slab (a duct, a stair's upper flight, the basement) nothing is baked: all of it.
// Where the maps are read for a surface (in points: x, the storeys' layers one over another, z): half a cell off it, inside
// its own storey's slab of layers. False above or below the slab: nothing is baked there.
bool StealthLampBakeAt(float3 P, float3 N, out float3 at)
{
    float cell = _LampBakeGrid.w, layers = _LampBakeSize.y;
    float3 q = P + N * (_LampBakeTune.x * cell);
    float storey = clamp(floor((q.y + cell) / _LampBakePlan.w), 0.0, _LampBakeSize.w - 1.0);
    float layer = (q.y - storey * _LampBakePlan.w + cell) * _LampBakeGrid.z;
    at = float3((q.x - _LampBakeGrid.x) * _LampBakeGrid.z, storey * layers + clamp(layer, 0.5, layers - 0.5), (q.z - _LampBakeGrid.y) * _LampBakeGrid.z);
    return layer >= -0.5 && layer <= layers + 0.5;
}

float StealthLampBakeShare(float3 P, float3 N)
{
    float share = 1.0;
    float3 at;
    UNITY_BRANCH
    if (StealthLampBakeAt(P, N, at))
    {
        float3 uvw = at / float3(_LampBakeSize.x, _LampBakeSize.y * _LampBakeSize.w, _LampBakeSize.z);
        float3 s = SAMPLE_TEXTURE3D_LOD(_LampBakeTex, sampler_LinearClamp, uvw, 0).rgb;
        float up = max(N.y, 0.0);
        float3 w = float3(up * up, N.x * N.x, N.z * N.z);
        float sum = w.x + w.y + w.z;
        share = sum < 1e-4 ? s.r : dot(w, s) / sum;
    }
    return share;
}

// The colour of the room whose plan cell a place stands in (LampBakeRooms.Table; 0 none).
float StealthLampBakeCell(float3 at)
{
    float storey = clamp(floor(at.y / _LampBakePlan.w), 0.0, _LampBakeSize.w - 1.0);
    float2 c = floor((at.xz - _LampBakeGrid.xy) * _LampBakePlan.z);
    float cell = 0.0;
    UNITY_BRANCH
    if (c.x >= 0.0 && c.y >= 0.0 && c.x < _LampBakePlan.x && c.y < _LampBakePlan.y)
        cell = round(LOAD_TEXTURE3D(_LampBakeRooms, int3((int)c.x, (int)storey, (int)c.y)).r * 255.0);
    return cell;
}

// The one light path (LampFixtures.cs, _LampBake 1): no ceiling fixture is an engine light — a
// surface walks the fixtures of its room that reach its cell of the plan. The list holds every fixture of the house, four
// vectors each (LampFixtureRules.Pack): its face's middle (w: 1 / its light's reach squared) · half the face along x and along z,
// the height its light hangs at, the map of what moves under it + 1 · its light (w 1: a flat face, 0: a point) · a
// spot's cone as URP takes it (x, y).
StructuredBuffer<float4> _LampFixtures;
StructuredBuffer<uint> _LampFixtureCells; // the cells' lists one after another: places in the fixtures' list
TEXTURE3D(_LampFixtureRuns);            // (loaded) a plan cell's list: where it starts among the cells' lists (r + 256 g + 65536 b) and how many it holds (a) — LampFixtureRules.Cells
// The fixtures that reach the cell a place stands in: x where its list starts, y how many (0: no room there, or none reaches).
int2 StealthFixtureRun(float3 at)
{
    float storey = clamp(floor(at.y / _LampBakePlan.w), 0.0, _LampBakeSize.w - 1.0);
    float2 c = floor((at.xz - _LampBakeGrid.xy) * _LampBakePlan.z);
    int2 run = 0;
    UNITY_BRANCH
    if (c.x >= 0.0 && c.y >= 0.0 && c.x < _LampBakePlan.x && c.y < _LampBakePlan.y)
    {
        float4 v = round(LOAD_TEXTURE3D(_LampFixtureRuns, int3((int)c.x, (int)storey, (int)c.y)) * 255.0);
        run = int2((int)(v.r + 256.0 * v.g + 65536.0 * v.b), (int)v.a);
    }
    return run;
}

// The light a surface in a room (its colour in the table) gets through the room's openings from the fixtures of the rooms
// behind them, as they burn and as their doors stand now — LampBakeDoors.Read, Light and Entry, line for line: the map's
// three values, each by the normal's part along it (flatN places the read, N weighs it), times the table's entry of the
// opening the light came through. Every opening the eight points round the place name counts by its own light there: a
// point whose strongest opening is another one, or a shut one, does not cut the light at its cell's side. Where all eight
// name the same two openings (most of a lit floor) two filtered reads give the same. Diffuse light only.
float3 StealthLampBakeDoorLight(float3 P, float3 flatN, float3 N, float room)
{
    float3 light = 0.0;
    float3 at;
    UNITY_BRANCH
    if (room > 0.5 && StealthLampBakeAt(P, flatN, at))
    {
        float3 size = float3(_LampBakeSize.x, _LampBakeSize.y * _LampBakeSize.w, _LampBakeSize.z);
        float3 uvw = at / float3(size.x, size.y * 2.0, size.z);
        float4 a = SAMPLE_TEXTURE3D_LOD(_LampBakeDoorTex, sampler_LinearClamp, uvw, 0);
        UNITY_BRANCH
        if (a.a > 0.0)
        {
            float4 b = SAMPLE_TEXTURE3D_LOD(_LampBakeDoorTex, sampler_LinearClamp, uvw + float3(0.0, 0.5, 0.0), 0);
            float3 w = float3(max(N.y, 0.0), abs(N.x), abs(N.z));
            int3 here = int3(clamp(at, 0.0, size - 1.0)), over = int3(0, (int)size.y, 0);
            float first = round(LOAD_TEXTURE3D(_LampBakeDoorTex, here).a * 255.0), second = 0.0;
            UNITY_BRANCH
            if (b.a > 0.0) second = round(LOAD_TEXTURE3D(_LampBakeDoorTex, here + over).a * 255.0);
            UNITY_BRANCH
            if (abs(a.a * 255.0 - first) <= 0.02 && abs(b.a * 255.0 - second) <= 0.02)
            {
                if (first > 0.5) light += LOAD_TEXTURE2D(_LampBakeDoors, int2((int)first, (int)room)).rgb * dot(w, a.rgb * a.rgb);
                if (second > 0.5) light += LOAD_TEXTURE2D(_LampBakeDoors, int2((int)second, (int)room)).rgb * dot(w, b.rgb * b.rgb);
            }
            else
            {
                float4 v[16]; // (a point's light through one opening by the point's share of the place; a: the opening)
                float3 from = floor(at - 0.5), t = at - 0.5 - from;
                int i, j;
                UNITY_UNROLL
                for (i = 0; i < 16; i++)
                {
                    int3 o = int3(i & 1, (i >> 1) & 1, (i >> 2) & 1);
                    float3 k = lerp(1.0 - t, t, float3(o));
                    v[i] = LOAD_TEXTURE3D(_LampBakeDoorTex, int3(clamp(from + float3(o), 0.0, size - 1.0)) + (i > 7 ? over : int3(0, 0, 0)));
                    v[i] = float4(v[i].rgb * (k.x * k.y * k.z), round(v[i].a * 255.0));
                }
                UNITY_LOOP
                for (i = 0; i < 16; i++)
                {
                    float door = v[i].a;
                    if (door < 0.5) continue;
                    // (the opening's light at the points that name it, met once: at the first of them)
                    float3 s = 0.0;
                    bool met = false;
                    UNITY_UNROLL
                    for (j = 0; j < 16; j++)
                        if (v[j].a == door)
                        {
                            met = met || j < i;
                            s += v[j].rgb;
                        }
                    if (!met) light += LOAD_TEXTURE2D(_LampBakeDoors, int2((int)door, (int)room)).rgb * dot(w, s * s);
                }
            }
        }
    }
    return light;
}

// The room's light at a place, for what does not shade the room's fixtures itself (skin, hair, a cloud's puff): with the
// baked lamp shadows on, the probes carry their fixtures' straight light unhidden (RoomRadiosity.Room.Direct), and the
// map's share hides it here, and the light through the room's doorways comes on top. (A surface does
// the same in StealthFragmentPBR, with the bodies' shade too.)
float3 RoomGIHidden(float3 p, float3 n, float3 light)
{
    UNITY_BRANCH
    if (_LampBake > 0.5)
    {
        float3 direct = min(RoomGIDirectAt(p, n), light);
        light -= direct * (1.0 - StealthLampBakeShare(p, n));
        light += StealthLampBakeDoorLight(p, n, n, StealthLampBakeCell(p + n * _LampBakeTune.y));
    }
    return light;
}
float3 RoomGIHiddenAt(float3 p, float3 n) { return RoomGIHidden(p, n, RoomGIAt(p, n)); }

#endif
