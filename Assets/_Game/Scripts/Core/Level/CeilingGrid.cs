using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The suspended ceiling's light (Level → Ceiling): a grid of small panels, as offices and hospitals really hang them,
    /// and what of it burns at night.
    /// </summary>
    [Serializable]
    public class CeilingGridSettings
    {
        [Tooltip("Houses with suspended ceilings (offices, the hospital) hang a grid of small panels (0.6 m) instead of one big lamp per 70 m². Off: the old lamps everywhere.")]
        public bool Enabled = true;
        [Tooltip("Panels this far apart (m) in rooms people work in under even light: laboratories, theatres, open offices, kitchens.")]
        [SerializeField] internal float WorkPitch = 2.4f;
        [Tooltip("Panels this far apart (m) everywhere else: corridors, lobbies, wards, small offices, stores.")]
        public float Pitch = 3f;
        [Tooltip("One 600 LED panel's light, as a lamp's intensity (the old big lamp: 3.6); other fittings give their lumens' share of it. A room's light comes from how many hang and how many are on.")]
        public float Intensity = 1f;
        [Header("What each fitting gives (lm, the light that leaves it)")]
        [Tooltip("A 600 × 600 LED panel (typical 3000–4000 lm). The others are drawn against it: a fitting of twice the lumens gives twice the panel's light, and its grid is laid wider by √2, so a room's light stays what its type asks.")]
        [SerializeField] internal float PanelLumens = 3600f;
        [Tooltip("A 1200 × 600 fluorescent fitting with a mirror louvre: two 36 W tubes (2 × 3350 lm) at a light output ratio of about 0.68.")]
        [SerializeField] internal float LouvreLumens = 4500f;
        [Tooltip("A round surface fitting of a wet room (a 28 W 2D lamp or an LED bulkhead behind an opal cover).")]
        [SerializeField] internal float DiscLumens = 1400f;
        [Tooltip("A bare 1200 batten: one 36 W tube (3350 lm) at a light output ratio of about 0.9.")]
        [SerializeField] internal float BattenLumens = 3000f;
        [Tooltip("How far one panel's light reaches (m).")]
        public float Range = 7.5f;
        [Tooltip("A panel with shadows of its own (and the one left on at night) hangs within this of every panel of its room (m); the rest of the grid lights through the room's solved light, without shadow maps.")]
        [SerializeField] internal float KeyReach = 6.5f;
        [Tooltip("Chance that an ordinary room in the living zone is found lit (someone left the light on: with Focus over its work places, LitWholeChance of them the whole grid; without Focus the whole grid); the others keep one panel on, corridors and lobbies every third.")]
        [SerializeField] internal float LeftOnChance = 0.15f;
        [Tooltip("The same chance in the workshop zone (the robots at work).")]
        [SerializeField] internal float WorkshopOnChance = 0.35f;
        [Tooltip("The same chance in the core.")]
        [SerializeField] internal float CoreOnChance = 0.6f;
        [Header("Partly lit rooms (a trial, 2026-12-24)")]
        [Tooltip("A partly lit room burns the panels over what it is for — its tables, beds, counters, machines (CeilingFocus) — not the one over its middle, and a room found lit burns only those, not its whole grid. Off: as before the trial. It changes what robots see: a lit room has dark edges.")]
        public bool Focus = true;
        [Tooltip("With Focus: the most of a room's panels that burn in a room found lit, as a share of its grid.")]
        [Range(0f, 1f), SerializeField] internal float TaskShare = 0.4f;
        [Tooltip("With Focus: a room found lit burns at least this many panels (where it has them), the extra ones by its work places too: a room in use reads brighter than one with a single panel left on.")]
        [Min(1), SerializeField] internal int TaskLeast = 2;
        [Tooltip("With Focus: the chance that a room found lit burns its whole grid all the same, not only the panels over its work places — for variety: someone lit the room, not their desk.")]
        [Range(0f, 1f), SerializeField] internal float LitWholeChance = 0.2f;
        [Tooltip("With Focus: a panel is drawn by what stands within this of the point under it (m, on the plan). Under a 2.75 m ceiling a flat panel still gives there about 40 % of what it gives straight below.")]
        [Min(0.1f), SerializeField] internal float FocusReach = 2.5f;
        [Tooltip("With Focus: what stands within this of a burning panel (m, on the plan) is lit and asks for no panel of its own.")]
        [Min(0f), SerializeField] internal float FocusLit = 2f;
        [Header("An abandoned house (the hospital)")]
        [Tooltip("Share of its panels that are dead: they never light, whatever the room's state and switch.")]
        [SerializeField] internal float BrokenShare = 0.14f;
        [Tooltip("Chance that a room has no power at all: every panel dead, its switch does nothing, the alarm does not light it.")]
        [SerializeField] internal float PowerOutChance = 0.1f;
        [Tooltip("Chance that a whole circuit (half a storey) has no power: its rooms and corridors are dark together. Rooms that never sleep keep theirs.")]
        [SerializeField] internal float CircuitOutChance = 0.12f;
        [Tooltip("Chance that a room that would keep one panel on at night is lit by a random share of its panels instead (what still works was left on years ago).")]
        [SerializeField] internal float PatchyChance = 0.35f;
    }

    /// <summary>What hangs at a spot of a ceiling grid (each its own prefab: LevelArt.FixtureOf).</summary>
    public enum CeilingFixture : byte
    {
        /// <summary>A 600 × 600 LED panel laid in place of a tile.</summary>
        Panel,
        /// <summary>A 1200 × 600 fluorescent fitting with a mirror louvre: corridors, the older rooms.</summary>
        Louvre,
        /// <summary>A round surface fitting: wet rooms, changing rooms.</summary>
        Disc,
        /// <summary>A bare 1200 batten: plant, stores, the morgue.</summary>
        Batten,
    }

    /// <summary>What of a room's ceiling grid burns as the house starts.</summary>
    public enum CeilingState : byte
    {
        /// <summary>Every panel: a room in use.</summary>
        Full,
        /// <summary>The panels with shadows of their own (about every third): corridors and lobbies at night.</summary>
        Night,
        /// <summary>One panel left on: with <see cref="CeilingGridSettings.Focus"/> the one over what the room is for.</summary>
        Single,
        /// <summary>The panels over what the room is for (<see cref="CeilingFocus"/>): a room in use, lit where it is worked in.</summary>
        Task,
    }

    /// <summary>
    /// The ceiling grid's rules (pure): which houses and rooms hang it, where its panels are, which of them cast shadows of
    /// their own, and the room's state at night. A lit office is physically even and low in contrast; the contrast of a
    /// real building at night comes from its state — corridors at a third, most rooms on one panel, a few in use.
    /// </summary>
    public static class CeilingGrid
    {
        /// <summary>A panel's side against the big lamp's (0.58 × 0.56 m of its 1.16 × 1.2 m): what its light leaves through.</summary>
        public const float PanelShare = 0.5f;
        /// <summary>How far under the slab a room's ceiling of tiles hangs (the fixtures lie in it).</summary>
        public const float TileDrop = 0.014f;

        /// <summary>Houses built with suspended ceilings.</summary>
        public static bool Suits(HouseKind kind) =>
            kind is HouseKind.Office or HouseKind.Business or HouseKind.DataCenter or HouseKind.Headquarters or HouseKind.Hospital;

        /// <summary>Whether the room hangs the grid: a house with suspended ceilings, a room one storey high.</summary>
        public static bool Hangs(LevelLayout l, PlanRoom r) =>
            l != null && r != null && l.Ceiling != null && l.Ceiling.Enabled && Suits(l.PlanKind) && r.Levels <= 1;

        /// <summary>Rooms lit evenly for work: the closer grid.</summary>
        public static bool Work(RoomType type) => RoomLighting.EvenLit(type)
            || type is RoomType.Kitchen or RoomType.Imaging or RoomType.Infirmary or RoomType.ControlRoom or RoomType.Server or RoomType.CopyRoom;

        /// <summary>The grid's pitch in a room of this type.</summary>
        public static float PitchOf(RoomType type, CeilingGridSettings s) => Work(type) ? s.WorkPitch : s.Pitch;

        /// <summary>
        /// The grid's pitch for a fitting (pure): a panel's pitch widened by the square root of what the fitting gives
        /// against a panel — a lighting designer hangs fewer, stronger fittings farther apart (a louvre at ~3.4 m, a wet
        /// room's discs at ~1.9 m), and the room's light per square metre stays what its type asks.
        /// </summary>
        public static float PitchOf(RoomType type, CeilingFixture f, CeilingGridSettings s) => PitchOf(type, s) * Mathf.Sqrt(OutputOf(f, s));

        /// <summary>What a fitting gives against a 600 LED panel (pure, from <see cref="CeilingGridSettings"/>' lumens).</summary>
        public static float OutputOf(CeilingFixture f, CeilingGridSettings s)
        {
            float lm = f switch
            {
                CeilingFixture.Louvre => s.LouvreLumens,
                CeilingFixture.Disc => s.DiscLumens,
                CeilingFixture.Batten => s.BattenLumens,
                _ => s.PanelLumens,
            };
            return s.PanelLumens > 0f ? Mathf.Clamp(lm / s.PanelLumens, 0.1f, 4f) : 1f;
        }

        /// <summary>The panels over a rectangle (pure): rows and columns about <paramref name="pitch"/> apart, evenly spread, at least one.</summary>
        public static void Points(Rect b, float pitch, List<Vector2> into)
        {
            pitch = Mathf.Max(0.6f, pitch);
            int cols = Mathf.Max(1, Mathf.RoundToInt(b.width / pitch)), rows = Mathf.Max(1, Mathf.RoundToInt(b.height / pitch));
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                    into.Add(new Vector2(b.xMin + b.width * (i + 0.5f) / cols, b.yMin + b.height * (j + 0.5f) / rows));
        }

        /// <summary>
        /// Which panels cast shadows of their own (pure): the one nearest the middle, then the farthest from those chosen,
        /// until every panel hangs within <paramref name="reach"/> of one. The first is the one left on in a
        /// <see cref="CeilingState.Single"/> room. The same for every peer: ties go to the lower index.
        /// </summary>
        public static bool[] Keys(IReadOnlyList<Vector2> spots, float reach, out int first) => Keys(spots, reach, out first, null);

        /// <summary>
        /// The same for a partly lit room: its strongest burning panels (<paramref name="burning"/>, the first of
        /// <see cref="CeilingFocus.Pick"/>) are the first with shadows of their own — the room's only light cannot be one
        /// the shadow maps leave out — and the first of them is the one left on; the rest are chosen from them outwards as before.
        /// </summary>
        public static bool[] Keys(IReadOnlyList<Vector2> spots, float reach, out int first, IReadOnlyList<int> burning)
        {
            var keys = new bool[spots.Count];
            first = -1;
            if (spots.Count == 0) return keys;
            var nearest = new float[spots.Count];
            if (burning != null && burning.Count > 0)
            {
                first = burning[0];
                for (int i = 0; i < spots.Count; i++) nearest[i] = float.MaxValue;
                foreach (int b in burning)
                {
                    keys[b] = true;
                    for (int i = 0; i < spots.Count; i++) nearest[i] = Mathf.Min(nearest[i], (spots[i] - spots[b]).sqrMagnitude);
                }
            }
            else
            {
                var middle = Vector2.zero;
                foreach (var p in spots) middle += p;
                middle /= spots.Count;
                float best = float.MaxValue;
                for (int i = 0; i < spots.Count; i++)
                {
                    float d = (spots[i] - middle).sqrMagnitude;
                    if (d < best - 1e-4f) { best = d; first = i; }
                }
                keys[first] = true;
                for (int i = 0; i < spots.Count; i++) nearest[i] = (spots[i] - spots[first]).sqrMagnitude;
            }
            float reachSq = reach * reach;
            for (int guard = 0; guard < spots.Count; guard++)
            {
                int far = -1;
                float farthest = reachSq;
                for (int i = 0; i < spots.Count; i++)
                    if (nearest[i] > farthest + 1e-4f) { farthest = nearest[i]; far = i; }
                if (far < 0) break;
                keys[far] = true;
                for (int i = 0; i < spots.Count; i++) nearest[i] = Mathf.Min(nearest[i], (spots[i] - spots[far]).sqrMagnitude);
            }
            return keys;
        }

        /// <summary>Rooms people pass through: a third of their light stays on at night.</summary>
        public static bool Circulation(RoomType type) => type is RoomType.Corridor or RoomType.Hall or RoomType.Lobby or RoomType.FlatHall;

        /// <summary>Rooms that never sleep: staffed or run by machines round the clock.</summary>
        public static bool AlwaysOn(RoomType type) => type is RoomType.NurseStation or RoomType.ControlRoom or RoomType.Server or RoomType.ChargingStation;

        /// <summary>
        /// A room's state as the house starts (pure, from the house's seed): rooms that never sleep are lit, corridors and
        /// lobbies burn every third panel, the rest one — but for the few found fully lit (more of them where the robots work).
        /// </summary>
        public static CeilingState StateOf(RoomType type, DangerZone zone, int seed, int room, CeilingGridSettings s)
        {
            if (AlwaysOn(type)) return CeilingState.Full;
            float chance = zone == DangerZone.Red ? s.CoreOnChance : zone == DangerZone.Yellow ? s.WorkshopOnChance : s.LeftOnChance;
            float roll = (LevelRandom.Mix(seed, Salt.CeilingStates, room) & 0xFFFF) / 65536f;
            // (the same rooms are found lit with the trial and without it: only what "lit" burns differs)
            if (roll >= chance) return Circulation(type) ? CeilingState.Night : CeilingState.Single;
            if (!s.Focus || Circulation(type)) return CeilingState.Full;
            // (a roll of its own: which rooms are found lit does not move with this chance)
            return Roll(seed, Salt.CeilingLitWhole, room) < s.LitWholeChance ? CeilingState.Full : CeilingState.Task;
        }

        /// <summary>The fewest panels a room found lit burns (pure): <see cref="CeilingGridSettings.TaskLeast"/>, where it has them.</summary>
        public static int TaskLeast(int panels, CeilingGridSettings s) => Mathf.Clamp(s.TaskLeast, panels > 0 ? 1 : 0, Mathf.Max(0, panels));

        /// <summary>The most panels a room found lit burns over its work places (pure): a share of its grid, never under the fewest.</summary>
        public static int TaskCount(int panels, CeilingGridSettings s) =>
            panels <= 0 ? 0 : Mathf.Clamp(Mathf.RoundToInt(panels * s.TaskShare), TaskLeast(panels, s), panels);

        /// <summary>
        /// Of a partly lit room's burning panels, how many are lights with shadows of their own whatever the reach says:
        /// the strongest ones. The rest burn as a lit room's other panels do, through the room's solved light — a big
        /// room lit over many desks would else take every shadow map in sight (LightBudget, PanelLights.MaxKeys).
        /// </summary>
        public const int FocusKeys = 2;

        /// <summary>
        /// A room's grid as the house starts (pure; the arrays are per panel of <paramref name="spots"/>): which panels a
        /// partly lit room burns (<paramref name="picked"/>: over what it is for, <see cref="CeilingFocus.Pick"/>, among
        /// those that work), which are lights of their own (<paramref name="keys"/>) and the one a
        /// <see cref="CeilingState.Single"/> room leaves on (<paramref name="first"/>, −1: none works). Without
        /// <see cref="CeilingGridSettings.Focus"/>, in a corridor and in a fully lit room nothing is picked: the keys by
        /// reach from the middle, as before.
        /// </summary>
        public static void Lay(IReadOnlyList<Vector2> spots, IReadOnlyList<bool> works, RoomType type, CeilingState state,
            IReadOnlyList<CeilingFocus.Subject> subjects, CeilingGridSettings s, bool[] keys, bool[] picked, out int first)
        {
            var live = new List<int>();
            var liveSpots = new List<Vector2>();
            for (int k = 0; k < spots.Count; k++)
            {
                keys[k] = picked[k] = false;
                if (works[k]) { live.Add(k); liveSpots.Add(spots[k]); }
            }
            int[] burning = null;
            if (s.Focus && state is CeilingState.Single or CeilingState.Task && !Circulation(type))
                burning = state == CeilingState.Task
                    ? CeilingFocus.Pick(liveSpots, subjects, TaskCount(liveSpots.Count, s), TaskLeast(liveSpots.Count, s), s)
                    : CeilingFocus.Pick(liveSpots, subjects, 1, 1, s);
            int[] own = burning == null || burning.Length <= FocusKeys ? burning : new[] { burning[0], burning[1] };
            var liveKeys = Keys(liveSpots, s.KeyReach, out int liveFirst, own);
            for (int i = 0; i < live.Count; i++) keys[live[i]] = liveKeys[i];
            if (burning != null) foreach (int i in burning) picked[live[i]] = true;
            first = liveFirst >= 0 ? live[liveFirst] : -1;
        }

        /// <summary>The side of a ceiling tile (m): fixtures lie in the tiles' grid.</summary>
        public const float Tile = 0.6f;

        /// <summary>A fixture's footprint on the ceiling (m): along its length, across.</summary>
        public static Vector2 SizeOf(CeilingFixture f) => f switch
        {
            CeilingFixture.Louvre => new Vector2(1.196f, 0.596f),
            CeilingFixture.Disc => new Vector2(0.344f, 0.344f),
            CeilingFixture.Batten => new Vector2(1.22f, 0.062f),
            _ => new Vector2(0.596f, 0.596f),
        };

        /// <summary>The area a fixture's light leaves through, m² (its face glows by it: <see cref="LightMath.FaceGlow"/>).</summary>
        public static float AreaOf(CeilingFixture f)
        {
            var s = SizeOf(f);
            return s.x * s.y;
        }

        /// <summary>The size a fixture's shadows take it for, against the big lamp's (<see cref="RoomLight.PanelRadius"/>).</summary>
        public static float RadiusShareOf(CeilingFixture f) => f switch
        {
            CeilingFixture.Louvre => 0.8f,
            CeilingFixture.Disc => 0.35f,
            CeilingFixture.Batten => 0.6f,
            _ => PanelShare,
        };

        /// <summary>Houses fitted out long ago (pure, from the house's seed): fluorescent louvres where a newer house has LED panels.</summary>
        public static bool Old(HouseKind kind, int seed) => kind == HouseKind.Hospital || (LevelRandom.Mix(seed, Salt.CeilingFixtures, -1) & 0xFF) < 100;

        /// <summary>
        /// What a room's grid hangs (pure, from the house's seed): discs in wet and changing rooms, bare battens in plant
        /// rooms, stores and the morgue, louvres along the corridors of an old house and in some of its rooms, LED panels
        /// in the rest.
        /// </summary>
        public static CeilingFixture FixtureOf(RoomType type, HouseKind kind, int seed, int room)
        {
            if (type is RoomType.Restroom or RoomType.Bathroom or RoomType.LockerRoom or RoomType.NapRoom) return CeilingFixture.Disc;
            if (type is RoomType.Utility or RoomType.Storage or RoomType.Morgue or RoomType.ChargingStation) return CeilingFixture.Batten;
            if (!Old(kind, seed)) return CeilingFixture.Panel;
            if (Circulation(type)) return CeilingFixture.Louvre;
            if (Work(type)) return CeilingFixture.Panel; // (theatres, laboratories: refitted)
            return (LevelRandom.Mix(seed, Salt.CeilingFixtures, room) & 0xFF) < 96 ? CeilingFixture.Louvre : CeilingFixture.Panel;
        }

        /// <summary>Whether a room's long fixtures lie along x (pure): along the room.</summary>
        public static bool AlongX(Rect bounds) => bounds.width >= bounds.height;

        /// <summary>
        /// A fixture's place in the ceiling's tiles (pure): the tiles are <see cref="Tile"/> square from the world's origin;
        /// a square or round fixture takes one, a long one two along its length.
        /// </summary>
        public static Vector2 Snap(Vector2 p, CeilingFixture f, bool alongX)
        {
            static float Cell(float v) => (Mathf.Floor(v / Tile) + 0.5f) * Tile;
            static float Line(float v) => Mathf.Round(v / Tile) * Tile;
            bool two = SizeOf(f).x > Tile * 1.5f;
            return new Vector2(two && alongX ? Line(p.x) : Cell(p.x), two && !alongX ? Line(p.y) : Cell(p.y));
        }

        /// <summary>Half a fixture's footprint along x and z as it hangs in a room.</summary>
        public static Vector2 HalfOf(CeilingFixture f, bool alongX)
        {
            var s = SizeOf(f) * 0.5f;
            return alongX ? s : new Vector2(s.y, s.x);
        }

        /// <summary>Houses left to themselves: dead panels, rooms and circuits without power.</summary>
        public static bool Abandoned(HouseKind kind) => kind == HouseKind.Hospital;

        static float Roll(int seed, int salt, int key) => (LevelRandom.Mix(seed, salt, key) & 0xFFFF) / 65536f;

        /// <summary>The circuit a room hangs on (pure): half a storey, by the side of the house its middle lies on.</summary>
        public static int CircuitOf(int floor, float centerX, float houseWidth) => floor * 2 + (centerX < houseWidth * 0.5f ? 0 : 1);

        /// <summary>
        /// Whether a room of an abandoned house has no power (pure, from the house's seed): its own fault or its circuit's.
        /// Rooms that never sleep keep theirs (the robots saw to it).
        /// </summary>
        public static bool Unpowered(RoomType type, HouseKind kind, int seed, int room, int circuit, CeilingGridSettings s)
        {
            if (!Abandoned(kind) || AlwaysOn(type)) return false;
            return Roll(seed, Salt.CeilingPower, room) < s.PowerOutChance || Roll(seed, Salt.CeilingCircuits, circuit) < s.CircuitOutChance;
        }

        /// <summary>Whether a room has no power (its plan's circuit; a house's dead zone is dark already).</summary>
        public static bool Unpowered(LevelLayout l, PlanRoom r) =>
            Hangs(l, r) && Unpowered(r.Type, l.PlanKind, l.Seed, r.Id, CircuitOf(r.Floor, r.Bounds.center.x, l.Plan.NX * HousePlan.Res), l.Ceiling);

        /// <summary>Whether a panel of an abandoned house is dead (pure, from the house's seed).</summary>
        public static bool Broken(HouseKind kind, int seed, int room, int panel, CeilingGridSettings s) =>
            Abandoned(kind) && Roll(seed, Salt.CeilingBroken, room * 4099 + panel) < s.BrokenShare;

        /// <summary>
        /// Which of a room's <paramref name="count"/> panels burn where what works was simply left on (pure): about a
        /// third of them, at least one.
        /// </summary>
        public static bool LeftOn(int seed, int room, int panel) => Roll(seed, Salt.CeilingStates, room * 8191 + panel + 1) < 0.34f;

        /// <summary>Whether a room that would keep one panel on is lit in patches instead (pure; an abandoned house).</summary>
        public static bool Patchy(HouseKind kind, int seed, int room, CeilingGridSettings s) =>
            Abandoned(kind) && Roll(seed, Salt.CeilingPower, room + 77777) < s.PatchyChance;

        /// <summary>The panel of a room with a failing tube that flickers (pure): one of its <paramref name="count"/>.</summary>
        public static int Flickerer(int seed, int room, int count) => count <= 0 ? -1 : (int)((uint)LevelRandom.Mix(seed, Salt.CeilingFlicker, room) % (uint)count);

        /// <summary>
        /// Whether a panel burns in a state: all of a full room's, the keys of a night one's, the one left on of the rest —
        /// and of a room lit over its work places the panels <see cref="CeilingFocus.Pick"/> chose.
        /// </summary>
        public static bool Burns(CeilingState state, bool key, bool first, bool picked) => state switch
        {
            CeilingState.Full => true,
            CeilingState.Night => key,
            CeilingState.Task => picked,
            _ => first,
        };
    }
}
