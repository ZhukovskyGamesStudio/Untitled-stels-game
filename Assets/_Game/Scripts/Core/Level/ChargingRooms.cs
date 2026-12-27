using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>Tuning of the robots' charging rooms (LevelConfig → Security → Charging).</summary>
    [System.Serializable]
    public class ChargingSettings
    {
        [Tooltip("Charging rooms in the workshop (yellow): its guards rest there, the workshop's robots charge there.")]
        [SerializeField] internal int YellowRooms = 1;
        [Tooltip("Charging rooms in the core (red): the core's robots charge only there; guards may too. A hospital laid out program first has one in each of its cores instead.")]
        [SerializeField] internal int RedRooms = 1;
        [Tooltip("The smallest room the robots take for a charging room, m² (docks all round its walls, a way through).")]
        [SerializeField] internal float MinArea = 24f;
        [Tooltip("The core's robots resting on a red charging room's docks from the start (the rest of them patrol; an alarm wakes those).")]
        [SerializeField] internal int RedSleepers = 2;
        [Tooltip("Seconds a full battery lasts a mobile servant robot away from a charging dock (every one but the ears-only " +
                 "listener): flat, it drops what it was doing — a chase too — and goes to the nearest free dock, blind and deaf on the " +
                 "way, and charges there (its RechargeTime fills an empty battery). 0: batteries never run down.")]
        public float BatteryLife = 120f;
        [Tooltip("After the overload terminal's overflow: seconds until the terminal itself goes dark (its screen still shows the burning room till then).")]
        public float OverflowOffDelay = 5f;
        [Tooltip("How long the docks and the terminal burn after an overflow (flames and sparks), seconds; smoke a little longer.")]
        public float OverflowFireTime = 18f;
        [Tooltip("The overload terminal's screen: a new picture of its charging room this often while someone watches it, seconds.")]
        public float FeedPeriod = 0.15f;
    }

    /// <summary>
    /// The power dial of a charging room's overload terminal (pure): 0..<see cref="Steps"/> in steps of 10 % (0 % … 200 %),
    /// <see cref="Default"/> 100 %. The docks charge at <see cref="Rate"/> of their speed (0 %: not at all); turned to the
    /// top it overflows — the robots resting on the room's docks burn, the docks and the terminal are dead for good.
    /// The server keeps the setting as one key of the house's state per terminal (<see cref="OpenKeys.Power"/>), its
    /// overflow as <see cref="OpenKeys.Overload"/>; a request to turn it travels packed (<see cref="Pack"/>).
    /// </summary>
    public static class ChargePower
    {
        public const int Steps = 20, Default = 10;
        /// <summary>The dial's turn from 100 % to either end, degrees (0 % to the lower left, 200 % to the lower right).</summary>
        public const float HalfSweep = 135f;
        const int Span = 32;

        public static int Percent(int level) => Mathf.Clamp(level, 0, Steps) * 10;
        /// <summary>How fast the docks charge at this setting, a share of their speed (0 … 2).</summary>
        public static float Rate(int level) => Mathf.Clamp(level, 0, Steps) / (float)Default;
        public static bool Overflows(int level) => level >= Steps;
        /// <summary>The dial's turn for a setting, degrees clockwise as seen from the front (0 at 100 %).</summary>
        public static float Angle(float level) => (level - Default) / Default * HalfSweep;

        /// <summary>
        /// The dial a moment later on its way from <paramref name="shown"/> to <paramref name="level"/>: a hand's turn of it — many steps at an
        /// even pace, the last one slowing down (the server's setting is there at once, the hand and the knob follow).
        /// </summary>
        public static float Turned(float shown, int level, float dt) =>
            Mathf.MoveTowards(shown, level, Mathf.Clamp(Mathf.Abs(level - shown) * TurnEase, TurnSlowest, TurnFastest) * dt);

        /// <summary>How a hand turns the dial: it slows down to its setting (1/s), but never under the slowest, nor goes over the fastest, steps a second.</summary>
        const float TurnEase = 10f, TurnSlowest = 2f, TurnFastest = 14f;

        /// <summary>A request to set terminal <paramref name="terminal"/>'s dial (one int: the use's index).</summary>
        public static int Pack(int terminal, int level) => terminal * Span + Mathf.Clamp(level, 0, Steps);
        public static (int terminal, int level) Unpack(int packed) => (packed / Span, packed % Span);

        /// <summary>Its dial's setting in the house's state (<paramref name="opened"/>: its open keys); an overflowed one stays at the top.</summary>
        public static int LevelOf(IKeySet opened, int terminal)
        {
            if (opened.Contains(OpenKeys.Overload(terminal))) return Steps;
            var turned = opened.Of(OpenKind.Power); // (the dials not at 100 %: none, nearly always)
            if (turned.Count == 0) return Default;
            // (the set's own enumerator: through the interface it would be boxed, every frame a dial is shown)
            if (turned is HashSet<int> set)
            {
                foreach (int key in set)
                    if (IsDialOf(key, terminal, out int level)) return level;
                return Default;
            }
            foreach (int key in turned)
                if (IsDialOf(key, terminal, out int level)) return level;
            return Default;
        }

        /// <summary>A dial's key is this terminal's: its setting.</summary>
        static bool IsDialOf(int key, int terminal, out int level)
        {
            (int its, int at) = Unpack(OpenKeys.IndexOf(key));
            level = at;
            return its == terminal;
        }

        /// <summary>The overload terminal of charging room <paramref name="room"/> (its prop index), −1 none.</summary>
        public static int TerminalOf(LevelLayout l, int room)
        {
            if (room < 0) return -1;
            foreach (var kv in l.OverloadRooms) if (kv.Value == room) return kv.Key;
            return -1;
        }

        /// <summary>How fast a robot docked at <paramref name="dock"/> charges: 1 without a dial, 0 once the room overflowed.</summary>
        public static float RateAt(LevelLayout l, Vector3 dock, IKeySet opened)
        {
            if (l == null) return 1f;
            int t = TerminalOf(l, l.RoomOfDock(new Pose(dock, Quaternion.identity)));
            if (t < 0) return 1f;
            return opened.Contains(OpenKeys.Overload(t)) ? 0f : Rate(LevelOf(opened, t));
        }

        /// <summary>
        /// Where the terminal's screen looks into its charging room from: high in the corner that sees most of its docks,
        /// over the room's middle and a little down. Rooms that are not rectangles: their bounds' corners pulled 0.4 m in.
        /// </summary>
        public static Pose View(LevelLayout l, int room)
        {
            var r = l.Rooms[room];
            var b = r.Bounds;
            float y = LevelLayout.FloorY(r.Floor) + LevelMetrics.WallHeight - 0.35f;
            var middle = new Vector3(b.center.x, LevelLayout.FloorY(r.Floor) + 0.6f, b.center.y);
            Pose best = default;
            int most = -1;
            float bestFar = 0f;
            foreach (var (cx, cz) in new[] { (b.xMin, b.yMin), (b.xMax, b.yMin), (b.xMin, b.yMax), (b.xMax, b.yMax) })
            {
                var at = new Vector3(cx + Mathf.Sign(b.center.x - cx) * 0.4f, y, cz + Mathf.Sign(b.center.y - cz) * 0.4f);
                if (l.RoomAt(new Vector3(at.x, LevelLayout.FloorY(r.Floor) + 0.3f, at.z))?.Id != room) continue;
                var look = (middle - at).normalized;
                int seen = 0;
                foreach (var d in l.ChargingDocks)
                {
                    if (l.RoomOfDock(d) != room) continue;
                    var to = d.position - at;
                    if (Vector3.Angle(new Vector3(to.x, 0f, to.z), new Vector3(look.x, 0f, look.z)) < 40f) seen++;
                }
                float far = (middle - at).sqrMagnitude;
                if (seen < most || (seen == most && far <= bestFar)) continue;
                most = seen;
                bestFar = far;
                best = new Pose(at, Quaternion.LookRotation(look, Vector3.up));
            }
            if (most < 0) best = new Pose(new Vector3(b.center.x, y, b.center.y), Quaternion.LookRotation(Vector3.down + Vector3.forward * 0.3f, Vector3.up));
            return best;
        }
    }

    /// <summary>
    /// The robots' charging rooms (pure, own stream), made in two steps, as the robots made them: <see cref="Convert"/>
    /// picks rooms the humans used for machines — a server room, a lab, a copy room (an office if the house has none of
    /// those) — one in the workshop and one in the core (<see cref="ChargingSettings"/>; a hospital's brief: one in every core), big ones, and takes them over
    /// (<see cref="RoomType.ChargingStation"/>, <see cref="LevelLayout.ChargingFrom"/> remembers what each was); the
    /// furnisher then fills each with what the robots built — charging docks all round, battery stacks, a generator, cable
    /// masses — around one piece the humans left (<see cref="Remnant"/>). After the furniture <see cref="Docks"/> reads the
    /// docks: where the robots rest and charge (<see cref="LevelLayout.ChargingDocks"/>). The core's robots charge only in
    /// a core charging room (<see cref="MayCharge"/>), the rest anywhere.
    /// </summary>
    public static class ChargingRooms
    {
        /// <summary>How much the robots want a room of this type (0: never): the machine rooms first.</summary>
        public static float Preference(RoomType t) => t switch
        {
            RoomType.Server => 4f,
            RoomType.Lab => 3.5f,
            RoomType.CopyRoom => 3f,
            RoomType.Office => 1f,
            RoomType.OpenSpace => 0.6f,
            RoomType.Meeting => 0.4f,
            // the houses with plans of their own: the hospital's machine rooms, the shop's offices, a flat's rooms
            RoomType.Imaging => 3f,
            RoomType.Operating => 2.5f,
            // (not a treatment room: the medical table, the hospital's point of interest, belongs there — HouseFeatures)
            RoomType.Ward => 0.8f,
            // a flat's room: only on the apartment block's ground floor (Convert), where nothing else is a machine room
            RoomType.Bedroom => 0.4f,
            RoomType.Living => 0.35f,
            RoomType.Kitchen => 0.3f,
            _ => 0f,
        };

        /// <summary>A robot of zone <paramref name="robot"/> charges at a dock in a room of zone <paramref name="room"/>: the core's only in the core.</summary>
        public static bool MayCharge(DangerZone robot, DangerZone room) => robot != DangerZone.Red || room == DangerZone.Red;

        /// <summary>
        /// The overload of charging room <paramref name="room"/> burns a robot: only one resting on a dock (<paramref name="resting"/>)
        /// whose dock (<paramref name="dock"/>) is in that room — a robot just walking through, or charging elsewhere, is spared.
        /// </summary>
        public static bool Burns(LevelLayout l, int room, bool resting, Vector3 dock)
            => resting && room >= 0 && l.RoomOfDock(new Pose(dock, Quaternion.identity)) == room;

        /// <summary>
        /// Picks the rooms and takes them over (after the zones, before the furniture): the workshop's, then the core's —
        /// each in its zone, the biggest machine room first. Not the lobby, the vault, the hidden room, the storage room,
        /// the exit's room, the hostage's room, nor a room on the stairs or with a way up to the ducts. A hospital's brief names
        /// one in each core (<see cref="BriefClaim.Charging"/>): those first, whatever the settings' number, then the zones
        /// still short of theirs. Returns how many.
        /// </summary>
        public static int Convert(LevelLayout l, ChargingSettings s = null)
        {
            s ??= new ChargingSettings();
            int made = 0, yellow = 0, red = 0;
            foreach (var r in l.Plan.Rooms)
            {
                if (r.Claim != BriefClaim.Charging || r.Id == l.VaultRoom || l.HoldsCage(r.Id)) continue;
                TakeOver(l, r);
                made++;
                if (l.ZoneOf(r.Id) == DangerZone.Red) red++;
                else yellow++;
            }
            for (int i = yellow; i < s.YellowRooms; i++) made += Take(l, s, DangerZone.Yellow, i) != null ? 1 : 0;
            for (int i = red; i < s.RedRooms; i++) made += Take(l, s, DangerZone.Red, i) != null ? 1 : 0;
            return made;
        }

        static PlanRoom Take(LevelLayout l, ChargingSettings s, DangerZone zone, int n)
        {
            const float AwayFromHatch = 14f; // the guards rest there: nothing hostile starts by the team's way in
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.ChargingRoom, (int)zone * 16 + n));
            PlanRoom best = null;
            float bestScore = 0f;
            // a second pass without keeping away from the team's way in (a small house: every room is near it)
            // (over a basement — the apartment block, whose docks stay down below — a third pass takes a room there whatever its
            // colour for the yellow's robots, which may charge anywhere: MayCharge)
            for (int pass = 0; pass < (l.Ground > 0 && zone == DangerZone.Yellow ? 3 : 2) && best == null; pass++)
            foreach (var r in l.Plan.Rooms)
            {
                float pref = HouseRules.Of(l).ChargingPreference(l, r);
                if (pref <= 0f || r.Area < s.MinArea || r.Levels != 1 || r.Landmark != Landmark.None || (pass < 2 && l.ZoneOf(r.Id) != zone)) continue;
                // the apartment block's floors above the ground are one typical floor: the robots take a room down below
                if (!HouseRules.Of(l).ChargingRoomOn(l, r)) continue;
                if (r.Id == l.LobbyRoom || r.Id == l.VaultRoom || r.Id == l.HiddenRoom || r.Id == l.StorageRoom || l.IsChargingRoom(r.Id)) continue;
                if (l.ExitRoom == r.Id || r.ClaimedBut(BriefClaim.Charging)) continue;
                bool onStairs = false;
                foreach (var st in l.Stairs) onStairs |= st.Room == r.Id || st.RoomAbove == r.Id;
                if (onStairs || l.HoldsCage(r.Id) || HasClimb(l, r)) continue;
                if (pass == 0 && r.Floor == 0 && Vector3.Distance(r.Center, l.HatchPosition) < AwayFromHatch) continue;
                float aspect = Mathf.Max(r.Bounds.width, r.Bounds.height) / Mathf.Max(0.5f, Mathf.Min(r.Bounds.width, r.Bounds.height));
                if (aspect > 3.2f) continue; // a strip of a room: no place for the docks and a way past them
                // (big rooms first: many docks)
                float score = pref * (1f + l.DepthShare(r.Id)) * (1f + 0.2f * (float)rng.NextDouble()) * Mathf.Sqrt(r.Area / 20f);
                // the last room of its kind in the house only if nothing else will do (the house keeps a server room, a lab:
                // the office's programming console stands there first)
                int same = 0;
                foreach (var o in l.Plan.Rooms) if (o.Type == r.Type) same++;
                if (same <= 1) score *= 0.2f;
                if (score > bestScore) { bestScore = score; best = r; }
            }
            if (best == null) return null;
            if (l.ZoneOf(best.Id) != zone) l.Zones[best.Id] = zone; // (the basement's room of the third pass: the robots live there now)
            TakeOver(l, best);
            return best;
        }

        static void TakeOver(LevelLayout l, PlanRoom r)
        {
            l.ChargingFrom[r.Id] = r.Type;
            r.Type = RoomType.ChargingStation;
            l.ChargingRooms.Add(r.Id);
        }

        /// <summary>The room has a way up to the ducts (planned before the rooms are taken: VentPlan keeps the robots' rooms clear of them).</summary>
        internal static bool HasClimb(LevelLayout l, PlanRoom r)
        {
            foreach (var p in l.Props)
                if (l.IsClimbPiece(p.Position) && l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Id == r.Id) return true;
            return false;
        }

        /// <summary>The piece the humans left behind in the room they had (pushed aside, askew): what it was is still readable.</summary>
        public static PropKind Remnant(RoomType from) => from switch
        {
            RoomType.Server => PropKind.ServerRack,
            RoomType.Lab => PropKind.LabBench,
            RoomType.CopyRoom => PropKind.Plotter,
            RoomType.Meeting => PropKind.RoundTable,
            _ => PropKind.Desk,
        };

        /// <summary>A guard resting at a dock stands this far in front of it, facing the room.</summary>
        public const float DockStandOff = 0.7f; // its back against the dock (half its depth 0.32 + the robot's 0.38)

        /// <summary>
        /// After the furniture: the docks in the charging rooms → where the robots rest, facing out into the room; then, up
        /// to <paramref name="atLeast"/> in <paramref name="room"/>, resting spots on that room's open floor (a small room
        /// took fewer docks: the rest of its robots stand by, still in the room).
        /// </summary>
        public static void Docks(LevelLayout l, int room = -1, int atLeast = 0)
        {
            if (room < 0)
            {
                l.ChargingDocks.Clear();
                foreach (var p in l.Props)
                {
                    if (p.Kind != PropKind.ChargingDock || !l.IsChargingRoom(l.Plan.RoomAt(p.Position + Vector3.up * 0.3f)?.Id ?? -1)) continue;
                    var facing = Quaternion.Euler(0f, p.RotationY, 0f) * Vector3.forward;
                    var stand = p.Position + facing * DockStandOff;
                    bool free = true; // docks round a corner: their robots would stand on each other
                    foreach (var d in l.ChargingDocks) free &= (d.position - stand).magnitude > 1.0f;
                    if (free) l.ChargingDocks.Add(new Pose(stand, Quaternion.LookRotation(facing)));
                }
                return;
            }
            int have = 0;
            foreach (var d in l.ChargingDocks) if (l.RoomOfDock(d) == room) have++;
            var r = l.Plan.Rooms[room];
            float y = LevelLayout.FloorY(r.Floor);
            var b = r.Bounds;
            for (float x = b.xMin + 0.9f; x < b.xMax - 0.8f && have < atLeast; x += 0.5f)
                for (float z = b.yMin + 0.9f; z < b.yMax - 0.8f && have < atLeast; z += 0.5f)
                {
                    var p = new Vector3(x, y, z);
                    if (l.Plan.SpaceAt(r.Floor, new Vector2(x, z)) != r.Id || !Items.LootPlanner.ClearOfFurniture(l, p, r.Floor, 0.5f)) continue;
                    bool apart = true;
                    foreach (var d in l.ChargingDocks) apart &= (d.position - p).magnitude > 1.1f;
                    if (!apart) continue;
                    var look = new Vector3(r.Center.x, y, r.Center.z) - p;
                    l.ChargingDocks.Add(new Pose(p, Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : Vector3.forward)));
                    have++;
                }
        }
    }
}
