// The gas outside the house as a field in the world (set by Stealth.Level.GasView; the same formula is in GasView.Density):
// none at the outer walls, full _GasParams.y metres from the nearest of them, full up to _GasParams.z above the ground, thinning above that.
#ifndef STEALTH_GAS_COMMON
#define STEALTH_GAS_COMMON

float _GasOn;
float4 _GasBox;       // the house's bounding box: xy its centre (x, z), zw half size
float4 _GasFarMap;    // xy the corner of the map of distances (x, z), zw 1 / its size
float4 _GasFarFloors; // x storeys, y a storey's height, z how far under its floor a storey begins, w the map's farthest distance, metres
#define GAS_POCKETS 8 // (OpenAir.MaxPockets)
float4 _GasPockets[GAS_POCKETS];   // open air within the box: x, z from .xy to .zw,
float _GasPocketFrom[GAS_POCKETS]; // from this height up
TEXTURE3D(_GasFar);   // metres to the nearest outer wall / _GasFarFloors.w (x, storey, z; OpenAir): 0 inside the house
SAMPLER(sampler_GasFar);
float4 _GasParams;    // x density per metre, y clear distance, z full layer height, w falloff height
float4 _GasColor;     // rgb colour of the gas, a ground height
float4 _GasSkyParams; // x sky exposure (0 = no sky), y camera inside the house (windows show the outside), z how far the sky is
TEXTURECUBE(_GasSky);
SAMPLER(sampler_GasSky);

float GasDensity(float3 p)
{
    float storey = clamp(floor((p.y + _GasFarFloors.z) / _GasFarFloors.y), 0.0, _GasFarFloors.x - 1.0);
    float2 at = (p.xz - _GasFarMap.xy) * _GasFarMap.zw;
    float far = SAMPLE_TEXTURE3D_LOD(_GasFar, sampler_GasFar, float3(at.x, (storey + 0.5) / _GasFarFloors.x, at.y), 0).r * _GasFarFloors.w;
    float ramp = saturate(far / _GasParams.y);
    float above = max(p.y - _GasColor.a - _GasParams.z, 0.0);
    float street = step(_GasColor.a - 1.5, p.y); // none underground (LevelLayout.Underground): the basement's tunnels, the sewer
    return _GasParams.x * ramp * street * exp(-above / max(_GasParams.w, 0.01));
}

// Whether the way between two points inside the bounding box may cross gas: it touches a pocket of open air.
bool GasBetween(float3 a, float3 b)
{
    float2 way = b.xz - a.xz;
    way = float2(abs(way.x) < 1e-4 ? 1e-4 : way.x, abs(way.y) < 1e-4 ? 1e-4 : way.y);
    float top = max(a.y, b.y);
    bool crosses = false;
    [unroll] for (int i = 0; i < GAS_POCKETS; i++)
    {
        float2 t0 = (_GasPockets[i].xy - a.xz) / way;
        float2 t1 = (_GasPockets[i].zw - a.xz) / way;
        float2 into = min(t0, t1), out_ = max(t0, t1);
        crosses = crosses || (top >= _GasPocketFrom[i] && max(max(into.x, into.y), 0.0) <= min(min(out_.x, out_.y), 1.0));
    }
    return crosses;
}

// Optical depth along a ray of length len: steps grow with the distance (fine near the eye), jittered per pixel.
float GasDepth(float3 origin, float3 dir, float len, float jitter)
{
    const int N = 32;
    float tau = 0.0;
    float t0 = 0.0;
    [loop] for (int i = 1; i <= N; i++)
    {
        float a = (float)i / N;
        float t1 = len * a * a;
        tau += GasDensity(origin + dir * lerp(t0, t1, jitter)) * (t1 - t0);
        t0 = t1;
        if (tau > 8.0) break;
    }
    return tau;
}

float GasSkyDistance() { return _GasSkyParams.z > 1.0 ? _GasSkyParams.z : 200.0; }

float3 GasSky(float3 dir)
{
    return SAMPLE_TEXTURECUBE_LOD(_GasSky, sampler_GasSky, dir, 0).rgb * _GasSkyParams.x;
}

#endif
