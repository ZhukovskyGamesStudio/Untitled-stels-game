using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>Light of a room by its type (pure, unit tested).</summary>
    public static class RoomLighting
    {
        /// <summary>Ceiling panels sit this far either side of the room centre (along x).</summary>
        public const float LampOffset = 2.5f;

        /// <summary>
        /// The lamps of a room <paramref name="levels"/> storeys high (an atrium: the floors above are its void, its only floor
        /// is the bottom one) hang under its top ceiling: they reach that much further, and burn that much brighter, to give
        /// its floor what a one-storey room's lamps
        /// give theirs, by the falloff the lamps are drawn with (pure) — 2 to 6 m aside; under a high lamp the floor is evener, and
        /// every lamp of an atrium reaches all of it. One storey: (0, 1). <paramref name="range"/>: the lamp's own.
        /// </summary>
        public static (float extraRange, float boost) TallRoom(int levels, float range)
        {
            if (levels <= 1) return (0f, 1f);
            float extra = (levels - 1) * LevelMetrics.FloorHeight;
            float h0 = LevelMetrics.WallHeight, h = h0 + extra, low = 0f, tall = 0f;
            for (float side = 2f; side <= 6f; side += 2f) // (not the hot spot right under a low lamp: the floor around it)
            {
                low += LightMath.Attenuation(Mathf.Sqrt(h0 * h0 + side * side), range);
                tall += LightMath.Attenuation(Mathf.Sqrt(h * h + side * side), range + extra);
            }
            return (extra, tall > 0f ? Mathf.Clamp(low / tall, 1f, MaxTallBoost) : 1f);
        }

        /// <summary>
        /// The floor a ceiling lamp serves in a room (m²): one per 70 m², but a workshop's hall hangs a row of lamps over its
        /// bays, each a narrower cone (<see cref="TallCone"/>) — pools on the floor and dark between them, not the whole hall
        /// washed evenly by two far lamps (play of P48c, 2026-12-06).
        /// </summary>
        public static float LampArea(PlanRoom r) => r.Type == RoomType.Workshop && r.Levels > 1 ? ShopLampArea : r.Levels <= 1 && EvenLit(r.Type) ? WorkLampArea : SparseLampArea;

        /// <summary>The floor of a lamp where rooms are lit by pools with dark between them (m²): what the even fill counts a lamp as.</summary>
        public const float SparseLampArea = 70f;

        /// <summary>
        /// The fixture kit of a room people work in under even light — a laboratory, a theatre, an open office, a nurse
        /// station: ceiling panels closer together (one per <see cref="WorkLampArea"/> m²), each dimmer
        /// (<see cref="LampShare"/>). A long laboratory under one fixture had a lit end and a dark one; a real one hangs a
        /// row. Other rooms keep one lamp per 70 m² (pools and dark between them), and so does a room several storeys high:
        /// its lamps are spots brightened for the floor far below (<see cref="TallRoom"/>).
        /// </summary>
        public static bool EvenLit(RoomType type) => type is RoomType.Lab or RoomType.Operating or RoomType.OpenSpace or RoomType.NurseStation;

        public const float WorkLampArea = 35f;
        /// <summary>The light a work room's panels give together, in lamps of the sparse rule: two panels at 0.8 where one lamp hung — the floor under each about as lit as it was, and the room evener.</summary>
        public const float WorkRoomLight = 1.6f;

        /// <summary>
        /// What each of the room's <paramref name="lamps"/> burns of its type's light (<see cref="For(RoomType, bool, float)"/>),
        /// and what of a lone lamp the even fill counts it as. Only a work room that really hangs more lamps than the sparse
        /// rule gives is shared out: a small one keeps its single lamp whole, and however the grid rounds (four for three),
        /// the room's light is at most <see cref="WorkRoomLight"/> times the sparse rule's (a lamp never burns brighter than a
        /// lone one) and its fill the sparse rule's.
        /// </summary>
        public static (float intensity, float fill) LampShare(PlanRoom r, int lamps)
        {
            if (r.Levels > 1 || !EvenLit(r.Type)) return (1f, 1f);
            int sparse = Mathf.Max(1, Mathf.RoundToInt(r.Area / SparseLampArea));
            if (lamps <= sparse) return (1f, 1f);
            float share = Mathf.Min(1f, WorkRoomLight * sparse / lamps);
            return (share, sparse / (lamps * share));
        }

        public const float ShopLampArea = 50f;

        /// <summary>The cone (full angle, degrees) of a tall room's lamps: an atrium's reach all its floor; a workshop's hall's light their bays.</summary>
        public static float TallCone(PlanRoom r) => r.Type == RoomType.Workshop ? 90f : AtriumCone;

        /// <summary>The cone of a tall room's lamp (<see cref="RoomLight.Tall"/>), full angle in degrees: wide, the whole floor below.</summary>
        public const float AtriumCone = 130f;

        /// <summary>
        /// The room whose light a room burns: a gallery over a workshop's hall is part of the hall and burns its cold tubes
        /// (play of P48c: its warm office lamp beside the hall's read as another kind of lamp).
        /// </summary>
        public static RoomType LitAs(HousePlan plan, PlanRoom r)
        {
            int by = LitBy(plan, r);
            return by != r.Id ? plan.Rooms[by].Type : r.Type; // (another room only with a plan)
        }

        /// <summary>
        /// The id of the room whose light <paramref name="r"/> burns (<see cref="LitAs"/>): the workshop's hall behind a gallery's
        /// railing, else the room itself. The gallery takes the hall's danger zone too (<see cref="DangerZones"/>): lit like the hall
        /// but zoned apart, its lamps read as another kind of lamp.
        /// </summary>
        public static int LitBy(HousePlan plan, PlanRoom r)
        {
            if (plan == null || r.Type == RoomType.Workshop) return r.Id;
            foreach (var w in plan.Walls)
            {
                if (!w.Railing || (w.RoomA != r.Id && w.RoomB != r.Id)) continue;
                // (the void's side of a railing has no room: its cells hold the tall room's id)
                var mid = w.At(w.Length / 2f);
                var across = new Vector2(-w.Dir.y, w.Dir.x) * (HousePlan.Res / 2f);
                foreach (var p in new[] { mid + across, mid - across })
                {
                    int x = Mathf.FloorToInt(p.x / HousePlan.Res), z = Mathf.FloorToInt(p.y / HousePlan.Res);
                    if (plan.KindAt(w.Floor, x, z) != CellKind.Void) continue;
                    int id = plan.IdAt(w.Floor, x, z);
                    if (id >= 0 && id < plan.Rooms.Count && plan.Rooms[id].Type == RoomType.Workshop) return id;
                }
            }
            return r.Id;
        }

        /// <summary>The most a tall room's lamp is brightened (<see cref="TallRoom"/>).</summary>
        public const float MaxTallBoost = 4f; // (more lit the galleries open to the void too brightly — robots read that light; an atrium's lamps also add up on its floor)

        /// <summary>The soft warm light of this house, or null: the hospital and the abandoned station keep theirs (<see cref="HouseRules.WarmLight"/>).</summary>
        public static LightMood MoodOf(LevelLayout l) => l != null && l.Mood != null && HouseRules.Of(l).WarmLight ? l.Mood : null;

        /// <summary>A room's light in a house's mood (pure): <see cref="For(RoomType, bool, float)"/>, then warmer and softer.</summary>
        public static (Color color, float intensity) For(RoomType room, bool dark, float dimShare, LightMood mood)
        {
            var (color, intensity) = For(room, dark, dimShare);
            return mood == null ? (color, intensity) : (mood.Lamp(color), intensity * mood.Brightness);
        }

        /// <summary>The cold white of the robots' work lamps, the workshop's (luminance kept).</summary>
        public static readonly Color WorkLight = new(0.82f, 0.92f, 1f);
        /// <summary>The core's tint: the machines' own cold teal glow (luminance kept).</summary>
        public static readonly Color CoreLight = new(0.62f, 0.95f, 1f);
        /// <summary>The core's lamps burn this much of their own: darker, its machines glow.</summary>
        public const float CoreDim = 0.8f;

        /// <summary>
        /// A room's light by its zone (pure, Docs/HouseZones.md): the living rooms keep the people's lamps; the workshop's
        /// go cold white; the core's go teal and dimmer; a dead room's are out for good (the switch brings nothing back).
        /// The colour's luminance is kept — robots see by it (<see cref="LightSource.Brightness"/>).
        /// </summary>
        public static (Color color, float intensity) ByZone(DangerZone zone, Color color, float intensity) => zone switch
        {
            DangerZone.Yellow => (Keep(color, Color.Lerp(color, WorkLight, 0.6f)), intensity),
            DangerZone.Red => (Keep(color, Color.Lerp(color, CoreLight, 0.65f)), intensity * CoreDim),
            DangerZone.Dead => (color, 0f),
            _ => (color, intensity),
        };

        /// <summary>
        /// A lamp's colour as its house burns it (pure): <paramref name="share"/> of the way from its own (its room's kind,
        /// its zone) to the house's one <paramref name="white"/>, the luminance of its own kept — robots see by that
        /// (<see cref="LightSource.Brightness"/>), so they see the same at any share. At 1 every lamp of a house is one
        /// kind of tube: a dozen whites, most of them cold or cyan, made every room's colours a little wrong.
        /// </summary>
        public static Color Unified(Color own, Color white, float share) =>
            share <= 0f ? own : Keep(own, Color.Lerp(own, white, Mathf.Clamp01(share)));

        /// <summary><paramref name="to"/> scaled to the luminance of <paramref name="from"/>.</summary>
        static Color Keep(Color from, Color to)
        {
            float lf = Luma(from), lt = Luma(to);
            return lt > 1e-4f ? new Color(to.r * lf / lt, to.g * lf / lt, to.b * lf / lt, from.a) : from; // (a black target has no hue to take: the lamp's own, so robots see what they saw)
        }

        static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        public static (Color color, float intensity) For(RoomType room, bool dark, float dimShare = 0f)
        {
            if (dark && dimShare <= 0f) return (new Color(1f, 0.95f, 0.85f), 0f); // switched off: exit signs, lamps and the moon only
            if (dark) return (new Color(1f, 0.88f, 0.72f), LightMath.RoomIntensity * dimShare); // a dim lamp: a weak warm glow
            return room switch
            {
                RoomType.Server => (new Color(0.55f, 0.75f, 1f), LightMath.RoomIntensity * 0.6f),
                RoomType.Storage => (new Color(1f, 0.92f, 0.8f), LightMath.RoomIntensity * 0.75f),
                RoomType.Lobby => (new Color(0.92f, 1f, 0.95f), LightMath.RoomIntensity * 1.15f),
                // the shop: the hall under cold daylight tubes, the paint booth flooded white (colours must be judged true)
                RoomType.Workshop => (new Color(0.9f, 0.96f, 1f), LightMath.RoomIntensity * 1.1f),
                RoomType.PaintBooth => (new Color(0.95f, 0.98f, 1f), LightMath.RoomIntensity * 1.3f),
                RoomType.Utility => (new Color(1f, 0.9f, 0.75f), LightMath.RoomIntensity * 0.7f), // a bare bulb over the pipes
                // the hospital: theatres flooded cold white, imaging dimmed for the screens, wards warm
                RoomType.Operating => (new Color(0.92f, 0.97f, 1f), LightMath.RoomIntensity * 1.35f),
                RoomType.Imaging => (new Color(0.85f, 0.9f, 1f), LightMath.RoomIntensity * 0.7f),
                RoomType.Morgue => (new Color(0.8f, 0.9f, 1f), LightMath.RoomIntensity * 0.8f), // cold tubes over steel
                RoomType.IntensiveCare => (new Color(0.93f, 0.97f, 1f), LightMath.RoomIntensity * 1.1f), // cool white over the beds
                RoomType.Pharmacy => (new Color(0.95f, 0.98f, 1f), LightMath.RoomIntensity * 1.15f), // bright white panels over the shelves (labels must be read)
                RoomType.Archive => (new Color(0.9f, 0.95f, 1f), LightMath.RoomIntensity * 0.85f), // plain cool tubes over the aisles
                RoomType.Ward => (new Color(1f, 0.93f, 0.84f), LightMath.RoomIntensity * 0.9f),
                RoomType.CleanUtility or RoomType.DirtyUtility => (new Color(0.92f, 0.96f, 1f), LightMath.RoomIntensity * 0.85f), // one plain cool panel
                RoomType.Prison => (new Color(0.92f, 0.96f, 1f), LightMath.RoomIntensity * 0.7f), // one cold tube over the bunks
                // the flats: warm ceiling lamps, a cooler bathroom, a dim hallway
                RoomType.Living or RoomType.Bedroom => (new Color(1f, 0.86f, 0.68f), LightMath.RoomIntensity * 0.85f),
                RoomType.FlatHall => (new Color(1f, 0.88f, 0.72f), LightMath.RoomIntensity * 0.7f),
                RoomType.Bathroom => (new Color(0.95f, 0.97f, 1f), LightMath.RoomIntensity * 0.9f),
                _ => (new Color(1f, 0.95f, 0.86f), LightMath.RoomIntensity),
            };
        }
    }
}
