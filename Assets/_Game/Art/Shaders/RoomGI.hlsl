// The room's solved bounce light (RoomRadiosity.cs, experiment 2026-12-08): every cell of the plan holds, at three heights,
// the light falling on a surface facing each of the six axes (an ambient cube). A surface reads the cell it is in, asked a
// little off itself along its normal (a wall's face answers for the room it looks into), blended with its
// neighbours only where nothing shut stands between (LightGrid's cells), and between the heights.
// Added to the surface's indirect light, so it takes the material's colour and occlusion. Strength: _RoomGIStrength.
#ifndef STEALTH_ROOM_GI_INCLUDED
#define STEALTH_ROOM_GI_INCLUDED

StructuredBuffer<uint> _RoomGICells;  // LightGrid.Cells: two shut sides, open above
StructuredBuffer<uint> _RoomGIProbes;   // RoomRadiosity.Pack: six per probe (+x, −x, +y, −y, +z, −z)
StructuredBuffer<uint> _RoomGIDirect;   // the same, only the part that comes straight from the fixtures the room carries
float4 _RoomGIGrid;    // cells along x, along z, floors, cells per metre
float4 _RoomGIHeights; // floor to floor, a room's height, the step off the surface
float4 _RoomGIOrigin;  // the plan's corner in the world (x, z)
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
#define GI_WALK_STEPS 16
#define GI_IN_WALL 0.12

float _LampWallRange; // metres: a lamp with no shadow map and a range up to this is shut in by the plan's walls (0: none is) — RoomGIField.ShutShortLamps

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
        if ((GICell(f, min(c, c + step)) & (alongX ? GI_BLOCK_X : GI_BLOCK_Z)) != 0u) return true;
        c += step;
        next += alongX ? float2(inv.x, 0.0) : float2(0.0, inv.y);
    }
    return false;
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
// standing in a wall reads the eye's side)
float3 RoomGIReadFrom(float3 p, float3 off, float3 n, bool direct, bool move)
{
    if (_RoomGIStrength <= 0.0 || _RoomGIGrid.z < 0.5) return 0;
    float3 q = p + off * _RoomGIHeights.z;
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
    int2 to = int2(s.x * 6, s.y * row);
    UNITY_BRANCH
    if (k < 1.0) e0 = GILayer(at, to, openX, openZ, openD, t, side, sq, direct);
    UNITY_BRANCH
    if (k > 0.0) e1 = GILayer(at + storey, to, openX, openZ, openD, t, side, sq, direct);
    return lerp(e0, e1, k) * GIScale() * _RoomGIStrength;
}

float3 RoomGIRead(float3 p, float3 n, bool direct) { return RoomGIReadFrom(p, n, n, direct, !direct); }

float3 RoomGIAt(float3 p, float3 n) { return RoomGIRead(p, n, false); }
// (of that, the light straight from the fixtures the room carries)
float3 RoomGIDirectAt(float3 p, float3 n) { return RoomGIRead(p, n, true); }

// The house's baked lamp shadows (LampBake.cs, a trial behind a switch, 2026-12-24): for every point of a grid in the air the
// share of its room's burning ceiling fixtures' light that arrives past the walls and the furniture — for a surface facing
// up (r), across x (g), across z (b); the storeys' slabs of layers one over another along y. And a table, a texel a plan
// cell (x, storey, z): the room's colour (r: a byte no room within a lamp's reach shares; 0 none) and, where a ceiling
// fixture's light hangs, its height over the storey's floor (g: a byte of the storey's height; 0 none).
TEXTURE3D(_LampBakeTex);                // (read with URP's sampler_LinearClamp)
TEXTURE3D(_LampBakeRooms);              // (loaded, never sampled)
float4 _LampBakeGrid;                   // the plan's corner in the world (x, z), 1 / the grid's cell, the cell
float4 _LampBakeSize;                   // points along x, layers a storey, points along z, storeys
float4 _LampBakePlan;                   // plan cells along x, along z, plan cells a metre, floor to floor
float4 _LampBakeTune;                   // the map is read this many cells off the surface, the room this many metres off it, a light's height may be this far from its cell's
float _LampBake;                        // (5: the one light path — no fixture is a light, a surface walks its room's fixtures, below) 0: none, the game as it was; 1: a room's own fixtures read the map; 2: and a fixture without a shadow map stops at the plan's walls (a frame-cost run); 3 and up: a fixture lights its own room alone, the rooms behind its doorways take its light from the doors' map
// The light through the doorways (LampBakeDoors.cs, step 3 of the render plan): a second map on the same grid — what
// comes through the room's openings from the fixtures of the rooms behind them, for a surface facing up (r), across x
// (g), across z (b), square-rooted, and the byte of the opening most of it came through (a; 0 none) — and a table (x that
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

// The plan cell a place stands in (LampBakeRooms.Table): x its room's colour, y the height byte of a ceiling fixture's light there.
float2 StealthLampBakeCell(float3 at)
{
    float storey = clamp(floor(at.y / _LampBakePlan.w), 0.0, _LampBakeSize.w - 1.0);
    float2 c = floor((at.xz - _LampBakeGrid.xy) * _LampBakePlan.z);
    float2 cell = 0.0;
    UNITY_BRANCH
    if (c.x >= 0.0 && c.y >= 0.0 && c.x < _LampBakePlan.x && c.y < _LampBakePlan.y)
        cell = round(LOAD_TEXTURE3D(_LampBakeRooms, int3((int)c.x, (int)storey, (int)c.y)).rg * 255.0);
    return cell;
}

// The one light path (LampFixtures.cs, step 4 of the render plan, _LampBake 5): no ceiling fixture is an engine light — a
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

// A lamp at lampAt (w 0: a directional light, nowhere) is a ceiling fixture's light: it hangs where the table says one
// does, at its height.
bool StealthLampBakeFixture(float4 lampAt, out float room)
{
    float2 cell = StealthLampBakeCell(lampAt.xyz);
    float storey = clamp(floor(lampAt.y / _LampBakePlan.w), 0.0, _LampBakeSize.w - 1.0);
    room = cell.x;
    return lampAt.w > 0.5 && cell.y > 0.5 && abs(lampAt.y - storey * _LampBakePlan.w - cell.y * (_LampBakePlan.w / 255.0)) < _LampBakeTune.z;
}

// The light a surface in a room (its colour in the table) gets through the room's openings from the fixtures of the rooms
// behind them, as they burn and as their doors stand now — LampBakeDoors.Light and Entry, line for line: the map's three
// values, each by the normal's part along it (flatN places the read, N weighs it), times the table's entry of the opening
// the nearest point names. Diffuse light only.
float3 StealthLampBakeDoorLight(float3 P, float3 flatN, float3 N, float room)
{
    float3 light = 0.0;
    float3 at;
    UNITY_BRANCH
    if (room > 0.5 && StealthLampBakeAt(P, flatN, at))
    {
        float3 size = float3(_LampBakeSize.x, _LampBakeSize.y * _LampBakeSize.w, _LampBakeSize.z);
        float door = round(LOAD_TEXTURE3D(_LampBakeDoorTex, int3(clamp(at, 0.0, size - 1.0))).a * 255.0);
        UNITY_BRANCH
        if (door > 0.5)
        {
            float3 s = SAMPLE_TEXTURE3D_LOD(_LampBakeDoorTex, sampler_LinearClamp, at / size, 0).rgb;
            float3 w = float3(max(N.y, 0.0), abs(N.x), abs(N.z));
            light = LOAD_TEXTURE2D(_LampBakeDoors, int2((int)door, (int)room)).rgb * dot(w, s * s);
        }
    }
    return light;
}

// What a lamp at lampAt (w 0: a directional light) keeps of its light at a place, for a shader with a light loop of its
// own (hair): all of it, but with the doors' map (_LampBake 3 and up) a ceiling fixture — which draws no shadow map then —
// lights its own room alone, by the share the baked map leaves it there.
float StealthLampBakeOpen(float4 lampAt, float3 p, float3 n)
{
    float open = 1.0;
    UNITY_BRANCH
    if (_LampBake > 2.5)
    {
        float room;
        UNITY_BRANCH
        if (StealthLampBakeFixture(lampAt, room))
            open = abs(room - StealthLampBakeCell(p + n * _LampBakeTune.y).x) < 0.5 ? StealthLampBakeShare(p, n) : 0.0;
    }
    return open;
}

// The room's light at a place, for what does not shade the room's fixtures itself (skin, hair, a cloud's puff): with the
// baked lamp shadows on, the probes carry their fixtures' straight light unhidden (RoomRadiosity.Room.Direct), and the
// map's share hides it here; with the doors' map, the light through the room's doorways comes on top. (A surface does
// the same in StealthFragmentPBR, with the bodies' shade too.)
float3 RoomGIHidden(float3 p, float3 n, float3 light)
{
    UNITY_BRANCH
    if (_LampBake > 0.5)
    {
        float3 direct = min(RoomGIDirectAt(p, n), light);
        light -= direct * (1.0 - StealthLampBakeShare(p, n));
        UNITY_BRANCH
        if (_LampBake > 2.5) light += StealthLampBakeDoorLight(p, n, n, StealthLampBakeCell(p + n * _LampBakeTune.y).x);
    }
    return light;
}
float3 RoomGIHiddenAt(float3 p, float3 n) { return RoomGIHidden(p, n, RoomGIAt(p, n)); }

#endif
