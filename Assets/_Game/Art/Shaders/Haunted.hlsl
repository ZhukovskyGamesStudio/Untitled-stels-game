// The colour-mad eyes, the fifth after-effect of the nurse's sedative (Stealth.Level.HauntedSight, Docs/ColourVisionDebuff.md):
// only on the sleeper's own screen the house is blended toward loud wrong colours by _Hallucinate (0 — as it is). Shared by
// Stealth/Surface (walls, floors, ceilings, furniture) and Stealth/HauntedActors (robots and people, drawn over themselves).
#ifndef STEALTH_HAUNTED_INCLUDED
#define STEALTH_HAUNTED_INCLUDED

float _Hallucinate;             // (global: 0..1, how colour-mad the local player's eyes are; 0 on every other screen)
float _HallucinateTime;         // (global: seconds since the spell began — the clock the colours crawl by)

// a fully saturated hue, 0..1 round the wheel
half3 HauntHue(float h) { return saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0); }

float HauntHash(float n) { return frac(sin(n * 12.9898 + 4.1414) * 43758.5453); }

// the walls' four candy pastels, round and round
half3 HauntPastel(float i)
{
    float k = fmod(abs(i), 4.0);
    return k < 1.0 ? half3(1.0, 0.42, 0.62) : k < 2.0 ? half3(0.4, 1.0, 0.68) : k < 3.0 ? half3(1.0, 0.92, 0.32) : half3(0.66, 0.48, 1.0);
}

// A room's finish by which way it faces: a floor is a loud two-colour checkerboard whose colours turn round the wheel, a
// ceiling a deep violet-to-teal sky shimmering slowly, a wall broad candy bands crawling upward.
half3 HauntedFinish(float3 p, float3 n, float t)
{
    if (n.y > 0.6)
    {
        float2 q = floor(p.xz / 0.8);
        half checker = fmod(abs(q.x + q.y), 2.0);
        float hue = frac(t * 0.045);
        return lerp(HauntHue(hue) * 0.8 + 0.05, HauntHue(hue + 0.5) * 0.8 + 0.05, checker);
    }
    if (n.y < -0.6)
    {
        half k = 0.5 + 0.5 * sin(p.x * 0.7 + p.z * 0.5 + t * 0.6);
        return lerp(half3(0.28, 0.04, 0.55), half3(0.02, 0.5, 0.55), k);
    }
    float band = (p.y * 0.9 - t * 0.15 + 0.13 * sin(p.x * 1.3 + p.z * 1.1 + t * 0.4)) * 4.0;
    float i = floor(band);
    half edge = smoothstep(0.82, 1.0, band - i);                        // (soft between two bands, never a hard line)
    return lerp(HauntPastel(i), HauntPastel(i + 1.0), edge);
}

// A thing (furniture, a fitting): one flat toy-plastic colour per model and per material — the same chair is the same colour
// wherever it stands, a different paint on it another.
half3 HauntedThing(float model, half3 paint)
{
    float h = HauntHash(model * 1.37 + dot(floor(paint * 7.0 + 0.5), float3(1.0, 8.0, 64.0)));
    return HauntHue(h) * 0.82 + 0.08;
}

// How light or dark the true colour was, kept under the wrong one: a pattern, a stain, a dark seam still show through.
half HauntShade(half3 albedo) { return lerp(0.7, 1.15, saturate(dot(albedo, half3(0.2126, 0.7152, 0.0722)) * 2.5)); }

#endif
