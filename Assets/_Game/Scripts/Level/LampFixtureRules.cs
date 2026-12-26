using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The one light path's numbers (step 4 of the render plan, -lampbake 5; pure): how a ceiling fixture is written for
    /// the surfaces' shader (<see cref="LampFixtures"/>, SurfaceLighting.hlsl) — every fixture of the house as the lit
    /// rectangle of its face, and for every cell of the plan the fixtures of its room that reach it — and what one such
    /// fixture puts on a surface, line for line as the shader has it. A fixture is no engine light there: a surface
    /// walks the fixtures of its cell, takes each one's light from its face and hides it by the house's baked maps.
    /// </summary>
    public static class LampFixtureRules
    {
        /// <summary>How many vectors a fixture takes in the shader's list.</summary>
        public const int Stride = 4;

        /// <summary>
        /// A face's light on a surface is its form factor, walked through the face's corners (the shader's
        /// StealthLtcRect) — for what stands close: a wall's top, a tall cabinet, the desk under the lamp. From
        /// <see cref="FarFrom"/> half diagonals of the face away it fades into the far form (<see cref="Far"/>: four
        /// points of the face, each a small flat diffuser), which is all of it from <see cref="FarTo"/> on. At three
        /// half diagonals the far form is within 1.6 % of the light straight under the face at that distance, at five
        /// within 0.8 % (measured against the face summed in small pieces: LampFixtureRulesTests).
        /// </summary>
        public const float FarFrom = 3f, FarTo = 5f;

        /// <summary>
        /// The share of the walked form (the rest is the far form) at a distance from the face's middle whose square is
        /// <paramref name="k2"/> times the face's half diagonal's: fading by the square, so nothing steps.
        /// </summary>
        public static float Near(float k2) => Mathf.Clamp01((FarTo * FarTo - k2) / (FarTo * FarTo - FarFrom * FarFrom));

        /// <summary>Where the far form's four points stand on a face, as a share of its half sides (two-point Gauss: 1 / √3).</summary>
        public const float FarPoint = 0.57735f;

        /// <summary>
        /// Fixture <paramref name="k"/> of the list: its face's middle (w: 1 / its light's reach squared; 0 — it reaches
        /// nothing), half of the face along x and z, the height its light hangs at and the map of what moves under it
        /// (<paramref name="tile"/> + 1; 0: none), its light (linear, as a lamp of that intensity straight below; w: 1 a
        /// flat face whose light falls off with the cosine from straight down, 0 a point), and a spot's cone as the
        /// pipeline takes it (<see cref="Cone"/>).
        /// </summary>
        public static void Pack(Vector4[] into, int k, Vector3 face, float halfX, float halfZ, float lightY, float range, Vector3 light, bool flat, float outer, float inner, int tile = -1)
        {
            var cone = Cone(outer, inner);
            into[k * Stride] = new Vector4(face.x, face.y, face.z, range > 1e-3f ? 1f / (range * range) : 0f);
            into[k * Stride + 1] = new Vector4(halfX, halfZ, lightY, tile + 1);
            into[k * Stride + 2] = new Vector4(light.x, light.y, light.z, flat ? 1f : 0f);
            into[k * Stride + 3] = new Vector4(cone.x, cone.y, 0f, 0f);
        }

        /// <summary>
        /// A spot's cone as URP hands it to its shaders (UniversalRenderPipeline.GetSpotAngleAttenuation; full angles in
        /// degrees): the light's share in a direction is saturate(cos × x + y)², cos between the direction and the
        /// spot's axis. <paramref name="outer"/> 0 — a point light: (0, 1), all of it everywhere.
        /// </summary>
        public static Vector2 Cone(float outer, float inner)
        {
            if (outer <= 0f) return new Vector2(0f, 1f);
            float cosOuter = Mathf.Cos(Mathf.Deg2Rad * outer * 0.5f), cosInner = Mathf.Cos(Mathf.Deg2Rad * Mathf.Min(inner, outer) * 0.5f);
            float inv = 1f / Mathf.Max(0.001f, cosInner - cosOuter);
            return new Vector2(inv, -cosOuter * inv);
        }

        /// <summary>The fade of a light to its reach, without its inverse square (URP's DistanceAttenuation × d²): 1 near it, 0 from its reach on.</summary>
        public static float Fade(float d2, float inverseRange2)
        {
            float f = d2 * inverseRange2, s = Mathf.Clamp01(1f - f * f);
            return s * s;
        }

        /// <summary>
        /// The light fixture <paramref name="k"/> puts on a point of a surface facing <paramref name="normal"/>, against its
        /// packed light — the far form of the shader's walk (StealthFragmentPBR, the one light path), line for line: a flat
        /// face as four small flat diffusers at its <see cref="FarPoint"/>s, or a plain point; under the fade to its reach
        /// and its cone, both measured from where its light hangs.
        /// </summary>
        public static float Far(Vector4[] list, int k, Vector3 point, Vector3 normal)
        {
            Vector4 face = list[k * Stride], size = list[k * Stride + 1], light = list[k * Stride + 2], cone = list[k * Stride + 3];
            var toLight = new Vector3(face.x, size.z, face.z) - point;
            float d2 = toLight.sqrMagnitude;
            var rd = (Vector3)face - point;
            if (face.w <= 0f || d2 * face.w >= 1f || rd.y <= 1e-3f) return 0f; // (no reach; past it; level with its face or above)
            var l = toLight / Mathf.Sqrt(Mathf.Max(d2, 1e-6f));
            float spot = Mathf.Clamp01(l.y * cone.x + cone.y);
            float window = Fade(d2, face.w) * spot * spot;
            if (light.w > 0.5f)
            {
                float sum = 0f;
                for (int corner = 0; corner < 4; corner++)
                {
                    var r = rd + new Vector3((corner & 1) == 0 ? -size.x : size.x, 0f, (corner & 2) == 0 ? -size.y : size.y) * FarPoint;
                    float r2 = r.sqrMagnitude;
                    sum += Mathf.Max(0f, Vector3.Dot(normal, r)) / (r2 * r2);
                }
                return window * rd.y * 0.25f * sum;
            }
            return window * Mathf.Max(0f, Vector3.Dot(normal, l)) / Mathf.Max(d2, 1e-6f);
        }

        /// <summary>
        /// Whether a fixture is drawn as a flat face (its light falls off with the cosine from straight down) or as a
        /// point: a spot is a point in its cone; a lamp gathered under itself (the style's pooled lamps,
        /// <see cref="LightMath.PoolCookie"/>) is a flat diffuser as far as <see cref="LightMath.PanelShape"/> says.
        /// </summary>
        public static bool Flat(bool spot, bool pooled, float panelShape) => !spot && pooled && panelShape >= 0.5f;

        /// <summary>
        /// The light a fixture is drawn with (linear), from what its lamp shows now (colour × intensity): under the look's
        /// scale, and what a lamp gathered under itself looks brighter by straight below (<see cref="LightMath.PoolGain"/>) —
        /// as the lamp's own Light was drawn, and as the room's solve takes it (RoomGIField.UnitOf).
        /// </summary>
        public static Vector3 Light(Color shown, bool spot, bool pooled, float scale, float pool)
        {
            float gain = scale * (!spot && pooled ? LightMath.PoolGain(pool) : 1f);
            return new Vector3(shown.r, shown.g, shown.b) * gain;
        }

        /// <summary>How many fixtures one cell's list holds at most (a byte counts them).</summary>
        public const int MostInCell = 255;

        /// <summary>
        /// What a surface finds its fixtures by: for every cell of the plan the fixtures of its room whose light reaches
        /// the cell — a hall of a hundred fixtures is walked eight at a time, not whole. <paramref name="list"/> holds the
        /// cells' lists one after another (indices into the fixtures' list); the table, four bytes a cell, where a cell's
        /// list starts (three bytes, low first) and how many it holds (one, at most <see cref="MostInCell"/>: the nearest
        /// in the room's order are kept); zeros where no room is or none reaches. Laid out as the bake's rooms table
        /// (<see cref="LampBakeRooms.Table"/>): x, then the storey, then z. <paramref name="runs"/> is each room's first
        /// fixture and how many, <paramref name="at"/> and <paramref name="range"/> where each one's light hangs and how
        /// far it reaches (across the plan: heights are not counted), <paramref name="slack"/> how far off its cell a
        /// surface may stand (it looks its cell up a step off itself).
        /// </summary>
        public static byte[] Cells(LightGrid plan, Vector2 origin, IReadOnlyDictionary<int, Vector2Int> runs, IReadOnlyList<Vector3> at, IReadOnlyList<float> range, float slack, List<int> list)
        {
            var table = new byte[plan.NX * plan.Floors * plan.NZ * 4];
            const float cell = HousePlan.Res;
            list.Clear();
            for (int f = 0; f < plan.Floors; f++)
                for (int z = 0; z < plan.NZ; z++)
                    for (int x = 0; x < plan.NX; x++)
                    {
                        int room = plan.RoomAt(f, x, z);
                        if (room < 0 || !runs.TryGetValue(room, out var run) || run.y <= 0) continue;
                        float x0 = origin.x + x * cell, z0 = origin.y + z * cell;
                        int first = list.Count;
                        for (int i = run.x; i < run.x + run.y && list.Count - first < MostInCell; i++)
                        {
                            if (range[i] <= 0f) continue;
                            float dx = Mathf.Max(x0 - at[i].x, 0f, at[i].x - (x0 + cell)), dz = Mathf.Max(z0 - at[i].z, 0f, at[i].z - (z0 + cell));
                            float reach = range[i] + slack;
                            if (dx * dx + dz * dz <= reach * reach) list.Add(i);
                        }
                        int count = list.Count - first;
                        if (count == 0) continue;
                        int k = (x + plan.NX * (f + plan.Floors * z)) * 4;
                        table[k] = (byte)(first & 255);
                        table[k + 1] = (byte)((first >> 8) & 255);
                        table[k + 2] = (byte)((first >> 16) & 255);
                        table[k + 3] = (byte)count;
                    }
            return table;
        }
    }
}
