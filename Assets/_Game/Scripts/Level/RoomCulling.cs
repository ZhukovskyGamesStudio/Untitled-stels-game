using System.Collections.Generic;
using System.Threading.Tasks;
using Stealth.Enemies;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What the camera cannot see is not drawn (rendering only, every peer; ticked by <see cref="LightBudget"/> on the
    /// level's root). A big house looked along its length had nearly all of itself in the frustum — 40 million triangles
    /// and four thousand renderers a frame behind walls. Which rooms are seen is <see cref="RoomSight"/>'s, worked out off
    /// the main thread as the camera moves or a door opens or shuts (a shut door hides the room behind it; one that starts
    /// to open shows it within the frame when it is near); a room stays drawn a moment after it was last seen.
    /// <list type="bullet">
    /// <item>A room's contents: its furniture drawn merged (<see cref="PropBatches.RoomBatches"/>), the furniture that draws
    /// itself (cupboards that open), its doors, light switches, vent grates and the glowing panels of its lamps.</item>
    /// <item>The shell and the style's decor (<see cref="Area"/>): each merged piece draws while a room it stands in or
    /// against is drawn, or a square of the yard it touches was seen through a window (<see cref="RoomSight.Under"/>) —
    /// the other storeys, the far wings and the walls round rooms behind shut doors are not drawn.</item>
    /// <item>The zones round the house (<see cref="ViewZones"/>): the city only when a look sees out of the house, the
    /// basement and the sewer only from down there or at a shaft's mouth; from underground the house shows only up the
    /// shaft the eye stands at.</item>
    /// </list>
    /// From the street everything of the house is drawn. Everything that moves (robots, loot, players) is always drawn — but
    /// the car while the underground it stands in is not —, and a thing marked through walls (<see cref="MarkedThings"/>) is drawn wherever it is.
    /// </summary>
    public static class RoomCulling
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static SewerLocation TheSewer => SewerLocation.Active;
        static Car TheCar => Car.Active;

        /// <summary>The car down in the sewer: drawn while the sewer is (what it carries goes by its own rules).</summary>
        static void ApplyCar()
        {
            var car = TheCar;
            bool hide = car != null && !BelowShown && car.transform.position.y < LevelLayout.Underground;
            if (!hide || car != s_Car) ShowCar();
            s_Car = car;
            if (!hide) return;
            if (s_CarHidden.Count == 0) GatherCarParts(car);
            // (a mark on a seat puts the whole car on its layer: then it shows through walls, as everything marked)
            foreach (var r in s_CarHidden)
            {
                if (r == null) continue;
                bool off = !XrayPasses.Shows(r);
                if (r.forceRenderingOff != off) r.forceRenderingOff = off;
            }
        }

        static void GatherCarParts(Car car)
        {
            foreach (var r in car.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || !r.enabled || r.forceRenderingOff) continue;
                if (r.GetComponentInParent<CargoPiece>() != null || r.GetComponentInParent<Stealth.Items.WorldItem>() != null) continue; // (these put their own on and off)
                s_CarHidden.Add(r);
            }
        }

        /// <summary>A mark was set: what it shows through walls comes at the next tick, not a quarter second on.</summary>
        public static void Remark() => s_NextApply = 0f;

        static void ShowCar()
        {
            foreach (var r in s_CarHidden) if (r != null) r.forceRenderingOff = false;
            s_CarHidden.Clear();
        }

        /// <summary>Off: everything is drawn (the profiling scenario compares).</summary>
        public static bool Enabled = true;

        /// <summary>
        /// For a while everything is drawn, for every camera (the rooms' reflection pictures taken at load —
        /// RoomProbeField.Prime: the culling's forceRenderingOff hides a room from a probe's camera too, its picture came out
        /// empty). Applied at the next look.
        /// </summary>
        public static bool Paused
        {
            get => s_Paused;
            set
            {
                if (s_Paused == value) return;
                s_Paused = value;
                s_NextApply = 0f;
            }
        }
        static bool s_Paused;

        /// <summary>A room stays drawn this long after it was last seen, seconds.</summary>
        const float Linger = 1f;
        /// <summary>The camera moved this far: the rooms are looked at again, metres.</summary>
        const float MoveStep = 0.3f;
        /// <summary>A jump this far (a teleport, a fall) is looked at within the frame, metres.</summary>
        const float Jump = 3f;
        /// <summary>A door this near that opens or shuts is looked at within the frame, metres.</summary>
        const float DoorNear = 12f;
        /// <summary>The rooms' state is put on their renderers this often, seconds (marks and the linger change it between looks).</summary>
        const float ApplyEvery = 0.25f;

        /// <summary>Root pieces of the house that belong to a room (beside its furniture): by the start of their names.</summary>
        static readonly string[] RoomPieces = { "Door", "LightSwitch", "VentGrate", "Light_" };
        /// <summary>Root pieces of the city round the house (<see cref="LevelBuilder"/>) and of the basement under it.</summary>
        static readonly string[] CityPieces = { "City" }, BelowPieces = { "Basement" };

        sealed class Room
        {
            public readonly List<Renderer> Batches = new(), Things = new();
            public bool Shown = true;
            internal float SeenAt = float.NegativeInfinity;
        }

        /// <summary>A piece that stands in several rooms (a door between two): drawn while any of them is.</summary>
        struct Shared
        {
            public Renderer Renderer;
            public int[] Rooms { get; init; }
        }

        /// <summary>A merged piece of the shell or the decor: drawn while a room it stands in or a square of the yard it touches is.</summary>
        struct Area
        {
            public Renderer Renderer;
            public int[] Rooms { get; init; }
            public int[] Yard { get; init; }
        }

        /// <summary>A door of the house: the plan's opening it stands in and what it is to the eye when shut (<see cref="RoomSight.ShutState"/>).</summary>
        struct Door
        {
            public AutoDoor It { get; init; }
            public int Opening { get; init; }
            public byte Shut { get; init; }
        }

        static readonly List<Shared> s_Shared = new();
        static readonly List<Area> s_Areas = new();
        static readonly List<Door> s_Doors = new();
        static readonly List<Renderer> s_City = new(), s_Below = new();
        /// <summary>The car's renderers the culling has hidden (empty: it is drawn).</summary>
        static readonly List<Renderer> s_CarHidden = new();
        static Car s_Car;
        /// <summary>The holes knocked in the house's floors that the sight knows (<see cref="LevelShell.FloorHoles"/>).</summary>
        static int s_Holes;
        static List<Rect> s_Shafts;
        static int[] s_ShaftRooms;
        static int s_OpenShafts;
        static SewerLocation s_Sewer;
        static bool s_SewerBuilt;
        /// <summary>What stands in each opening of the plan, as the last look had it (the look's thread reads it: written only between looks).</summary>
        static byte[] s_DoorStates;
        /// <summary>The count of doors opened and shut (<see cref="AutoDoor.ShutChanges"/>) they were looked at by; −1: not yet.</summary>
        static int s_DoorsOf = -1;
        static Room[] s_Rooms;
        static RoomSight s_Sight;
        static GameObject s_Root;
        static int s_Version = -1;
        static bool[] s_Seen, s_Next, s_Yard, s_YardNext;
        static float[] s_Share, s_ShareNext;
        static float[] s_YardAt;
        static bool s_All = true, s_SawOut = true, s_InHouse;
        static Task<(bool inside, bool sawOut, bool part)> s_Task;
        static Vector3 s_AskedAt;
        static bool s_Asked;
        static float s_NextApply;

        /// <summary>Rooms of the house whose contents are not drawn now / rooms it has.</summary>
        public static int Hidden { get; private set; }
        public static int Rooms => s_Rooms?.Length ?? 0;
        /// <summary>Whether the room's contents are drawn now (the camera sees into it, or saw it a moment ago); any room
        /// it does not know (−1, no house) counts as seen. The lamps' shadow budget goes to seen rooms first.</summary>
        public static bool Shows(int room) => s_Rooms == null || room < 0 || room >= s_Rooms.Length || s_Rooms[room].Shown;
        /// <summary>The share of the eye's all-round fan of rays that crosses the room as the last look had it (0…1; its own
        /// room 1; a shut glazed door lets the share through at any distance — the light behind it reaches the eye), or −1
        /// when there is no such look (outside the house, under it, no house).
        /// What the lamps' shadow budget is shared out by.</summary>
        public static float ViewShare(int room) =>
            !s_InHouse || s_Share == null || room < 0 || room >= s_Share.Length ? -1f : s_Share[room];
        /// <summary>Merged pieces of the shell and the decor not drawn now / pieces told by what they stand in.</summary>
        public static int AreasHidden { get; private set; }
        public static int Areas => s_Areas.Count;
        /// <summary>The city / the underground are drawn now.</summary>
        public static bool CityShown { get; private set; } = true;
        public static bool BelowShown { get; private set; } = true;

        /// <summary>
        /// The underground is not drawn: every shaft in sight is shut. Its lamps give no light then (<see cref="LightBudget"/>):
        /// what is not drawn casts no shadow, and they would shine through the shaft's walls and its shut lid.
        /// </summary>
        public static bool BelowDark => s_Rooms != null && !BelowShown;
        /// <summary>Goes up when a room starts or stops being drawn (<see cref="Shows"/>).</summary>
        public static int ShownVersion { get; private set; } // survives Play: only ever compared with its last value

        /// <summary>The shafts whose lids are not shut now, a bit each (as in the layout's shaft holes: the entry, the exit).</summary>
        static int OpenShafts()
        {
            int open = 0;
            for (int i = 0; s_Shafts != null && i < s_Shafts.Count; i++)
            {
                int key = i == 0 ? OpenKeys.Shaft : OpenKeys.ExitShaft;
                if (World.IsOpened(key) || ShaftHatch.OpenShareOf(key) > 0f) open |= 1 << i;
            }
            return open;
        }

        /// <summary>One of these shafts is in a room that is drawn.</summary>
        static bool ShaftSeen(int shafts)
        {
            for (int i = 0; s_ShaftRooms != null && i < s_ShaftRooms.Length; i++)
                if ((shafts & (1 << i)) != 0 && Shows(s_ShaftRooms[i])) return true;
            return false;
        }

        /// <summary>
        /// Once a frame, with the camera's place. A fault here must not take its caller down (the lamps' budget): it is
        /// logged once, everything draws again and the culling stays off.
        /// </summary>
        public static void Tick(Vector3 eye, float now)
        {
            if (s_Broken) return;
            try { Look(eye, now); }
            catch (System.Exception e)
            {
                s_Broken = true;
                Debug.LogException(e);
                try { Forget(true); } catch (System.Exception) { s_Rooms = null; }
            }
        }

        static bool s_Broken;

        /// <summary>
        /// A room a screen shows (a terminal's feed camera looks into it): drawn as if the eye saw it, for <see cref="Linger"/>
        /// after the last call — the culling's forceRenderingOff hides a room from every camera, and the charging room on an
        /// overload terminal's screen came out bare walls, its docks not drawn.
        /// </summary>
        public static void Watch(int room, float now)
        {
            if (s_Rooms == null || room < 0 || room >= s_Rooms.Length) return;
            s_Rooms[room].SeenAt = now;
            if (!s_Rooms[room].Shown) s_NextApply = 0f; // (at the next tick, not a quarter second on)
        }

        /// <summary>
        /// Everything within <paramref name="sight"/> metres of a camera drawn for it alone though the eye does not see it: a
        /// room's reflection picture taken from the drive has its things, the rooms through its doorways and the city in its
        /// windows. <see cref="GiveBack"/> after that camera.
        /// </summary>
        public static void Lend(Vector3 camera, float sight)
        {
            GiveBack();
            var plan = ActiveLevel.Layout?.Plan;
            if (s_Rooms == null || plan == null) return;
            float reach = sight * sight;
            if (s_Near == null || s_Near.Length != s_Rooms.Length) s_Near = new bool[s_Rooms.Length];
            for (int i = 0; i < s_Rooms.Length; i++)
            {
                s_Near[i] = i < plan.Rooms.Count && LightBudget.BoxOf(plan.Rooms[i]).SqrDistance(camera) <= reach;
                if (!s_Near[i] || s_Rooms[i].Shown) continue;
                foreach (var b in s_Rooms[i].Batches) Borrow(b);
                foreach (var t in s_Rooms[i].Things) Borrow(t);
            }
            foreach (var s in s_Shared)
                foreach (int id in s.Rooms)
                    if (s_Near[id]) { Borrow(s.Renderer); break; }
            foreach (var a in s_Areas)
                if (a.Renderer != null && a.Renderer.forceRenderingOff && a.Renderer.bounds.SqrDistance(camera) <= reach) Borrow(a.Renderer);
            if (!CityShown) foreach (var r in s_City) Borrow(r);

            static void Borrow(Renderer r)
            {
                if (r == null || !r.forceRenderingOff) return;
                r.forceRenderingOff = false;
                s_Lent.Add(r);
            }
        }

        /// <summary>What <see cref="Lend"/> drew is hidden again.</summary>
        public static void GiveBack()
        {
            foreach (var r in s_Lent) if (r != null) r.forceRenderingOff = true;
            s_Lent.Clear();
        }
        static readonly List<Renderer> s_Lent = new();
        static bool[] s_Near;

        static void Look(Vector3 eye, float now)
        {
            var root = ActiveLevel.Root;
            var layout = ActiveLevel.Layout;
            if (root == null || layout == null || layout.Plan == null || !ActiveLevel.Ready || !PropBatches.Complete)
            {
                Forget(root != null && root == s_Root);
                return;
            }
            if (root != s_Root || s_Version != PropBatches.Version)
            {
                Forget(root == s_Root);
                Register(root, layout);
            }
            if (s_Rooms == null) return;
            var sewer = TheSewer;
            if (sewer != s_Sewer || (sewer != null && sewer.Built != s_SewerBuilt)) RegisterBelow(root, sewer);
            if (s_Task == null && TellHoles()) s_Asked = false; // (a hole knocked in a floor: looked at anew)
            bool under = eye.y < LevelLayout.Underground;
            if (s_Task != null && s_Task.IsCompleted)
            {
                if (s_Task.Status == TaskStatus.RanToCompletion && !under)
                {
                    (s_Seen, s_Next) = (s_Next, s_Seen);
                    (s_Share, s_ShareNext) = (s_ShareNext, s_Share);
                    (s_Yard, s_YardNext) = (s_YardNext, s_Yard);
                    bool part;
                    (s_InHouse, s_SawOut, part) = s_Task.Result;
                    s_All = !s_InHouse && !part;
                }
                s_Task = null;
                s_NextApply = 0f;
            }
            float moved = s_Asked ? (eye - s_AskedAt).magnitude : float.MaxValue;
            if (s_Task == null)
            {
                // the doors as they stand now: one that opened or shut asks for a look as moving does
                bool doorMoved = false, doorNear = false;
                bool ask = s_DoorsOf != AutoDoor.ShutChanges; // (no door has opened or shut since: they stand as they did)
                s_DoorsOf = AutoDoor.ShutChanges;
                if (ask) foreach (var d in s_Doors)
                {
                    if (d.It == null) continue;
                    byte state = d.It.Shut ? d.Shut : RoomSight.Open;
                    if (s_DoorStates[d.Opening] == state) continue;
                    s_DoorStates[d.Opening] = state;
                    doorMoved = true;
                    doorNear |= (d.It.transform.position - eye).sqrMagnitude < DoorNear * DoorNear;
                }
                if (moved >= MoveStep || doorMoved)
                {
                    bool jumped = moved >= Jump;
                    s_AskedAt = eye;
                    s_Asked = true;
                    if (under)
                    {
                        // down in the basement or the sewer: only up the shaft the eye stands at (a look of its own, at once)
                        LookFromBelow(eye);
                        s_NextApply = 0f;
                    }
                    else
                    {
                        var sight = s_Sight;
                        var into = s_Next;
                        var share = s_ShareNext;
                        var yard = s_YardNext;
                        var doors = s_DoorStates;
                        if (jumped || doorNear)
                        {
                            // a teleport, a fall through a hole, the first look, a door opening by the camera: at once
                            // (a frame of a room without its furniture shows)
                            s_InHouse = sight.See(eye, into, doors, yard, share);
                            s_SawOut = sight.YardSeen;
                            // (outside: the rooms its windows show — every room drawn from the street was twice the frame)
                            s_All = !s_InHouse && !sight.SeeFromOutside(eye, into, doors);
                            (s_Seen, s_Next) = (s_Next, s_Seen);
                            (s_Share, s_ShareNext) = (s_ShareNext, s_Share);
                            (s_Yard, s_YardNext) = (s_YardNext, s_Yard);
                            s_NextApply = 0f;
                        }
                        else s_Task = Task.Run(() =>
                        {
                            bool inside = sight.See(eye, into, doors, yard, share);
                            return (inside, sight.YardSeen, !inside && sight.SeeFromOutside(eye, into, doors));
                        });
                    }
                }
            }
            // (a lid moved: what is under it shows or goes in this frame)
            int shafts = OpenShafts();
            if (shafts != s_OpenShafts) s_NextApply = 0f;
            s_OpenShafts = shafts;
            if (now < s_NextApply) return;
            s_NextApply = now + ApplyEvery;
            Apply(now, eye);
        }

        /// <summary>From underground: the room at the top of the shaft the eye stands at, nothing else of the house.</summary>
        static void LookFromBelow(Vector3 eye)
        {
            System.Array.Clear(s_Seen, 0, s_Seen.Length);
            System.Array.Clear(s_Yard, 0, s_Yard.Length);
            int shaft = ViewZones.NearestShaft(eye, s_Shafts);
            if (shaft >= 0 && shaft < s_ShaftRooms.Length && s_ShaftRooms[shaft] >= 0) s_Seen[s_ShaftRooms[shaft]] = true;
            s_InHouse = false;
            s_SawOut = false;
            s_All = false;
        }

        static void Apply(float now, Vector3 eye)
        {
            int hidden = 0;
            bool all = !Enabled || s_Paused || s_All;
            for (int i = 0; i < s_Rooms.Length; i++)
            {
                var room = s_Rooms[i];
                if (all || s_Seen[i]) room.SeenAt = now;
                bool show = now - room.SeenAt < Linger;
                if (!show) hidden++;
                if (show != room.Shown)
                {
                    room.Shown = show;
                    ShownVersion++;
                    foreach (var b in room.Batches)
                        if (b != null) b.forceRenderingOff = !show;
                }
                else if (show) continue; // (drawn and was drawn: nothing to do)
                // its things one by one: a thing marked through walls draws wherever it is
                foreach (var t in room.Things)
                {
                    if (t == null) continue;
                    bool off = !show && !XrayPasses.Shows(t);
                    if (t.forceRenderingOff != off) t.forceRenderingOff = off;
                }
            }
            foreach (var s in s_Shared)
            {
                if (s.Renderer == null) continue;
                bool show = false;
                foreach (int id in s.Rooms) show |= s_Rooms[id].Shown;
                bool off = !show && !XrayPasses.Shows(s.Renderer);
                if (s.Renderer.forceRenderingOff != off) s.Renderer.forceRenderingOff = off;
            }
            // the shell and the decor: by the rooms they stand in and the yard they touch
            for (int i = 0; i < s_YardAt.Length; i++)
                if (all || s_Yard[i]) s_YardAt[i] = now;
            int areasHidden = 0;
            foreach (var a in s_Areas)
            {
                if (a.Renderer == null) continue;
                bool show = all;
                for (int k = 0; !show && k < a.Rooms.Length; k++) show = s_Rooms[a.Rooms[k]].Shown;
                for (int k = 0; !show && k < a.Yard.Length; k++) show = now - s_YardAt[a.Yard[k]] < Linger;
                if (!show) areasHidden++;
                if (a.Renderer.forceRenderingOff == show) a.Renderer.forceRenderingOff = !show;
            }
            // the zones round the house
            var view = ViewZones.Of(eye, s_InHouse, s_SawOut, s_Shafts, ShaftSeen(s_OpenShafts));
            Show(s_City, CityShown = !Enabled || s_Paused || view.City);
            Show(s_Below, BelowShown = !Enabled || s_Paused || view.Below);
            ApplyCar();
            Hidden = hidden;
            AreasHidden = areasHidden;
        }

        static void Show(List<Renderer> list, bool show)
        {
            foreach (var r in list)
                if (r != null && r.forceRenderingOff == show) r.forceRenderingOff = !show;
        }

        /// <summary>The holes knocked in the floors since the last call, told to the sight; whether there were any.</summary>
        static bool TellHoles()
        {
            var made = ActiveLevel.Shell?.FloorHoles;
            if (made == null || made.Count <= s_Holes) return false;
            for (; s_Holes < made.Count; s_Holes++) s_Sight.Cut(made[s_Holes].floor, made[s_Holes].hole);
            return true;
        }

        /// <summary>The house's rooms and what each holds, as it stands merged now.</summary>
        static void Register(GameObject root, LevelLayout layout)
        {
            s_Root = root;
            s_Version = PropBatches.Version;
            var plan = layout.Plan;
            s_Sight = new RoomSight(layout);
            s_Holes = 0;
            TellHoles();
            s_Rooms = new Room[plan.Rooms.Count];
            for (int i = 0; i < s_Rooms.Length; i++) s_Rooms[i] = new Room();
            s_Shared.Clear();
            s_Areas.Clear();
            s_Doors.Clear();
            s_City.Clear();
            s_DoorStates = new byte[s_Sight.Openings];
            s_DoorsOf = -1;
            foreach (var door in AutoDoor.All)
            {
                if (door == null || door.Spot < 0 || !door.transform.IsChildOf(root.transform)) continue;
                int opening = s_Sight.OpeningAt(door.transform.position);
                // (the outer doors come after the inner ones and have no look of their own in the layout: glazed, as a street door)
                byte shut = door.Spot < layout.AutoDoors.Count ? RoomSight.ShutState(DoorRules.Of(layout, door.Spot).Kind) : RoomSight.ShutSlot;
                if (opening >= 0 && shut != RoomSight.Open) s_Doors.Add(new Door { It = door, Opening = opening, Shut = shut });
            }
            s_Seen = new bool[s_Rooms.Length];
            s_Next = new bool[s_Rooms.Length];
            s_Share = new float[s_Rooms.Length];
            s_ShareNext = new float[s_Rooms.Length];
            s_Yard = new bool[s_Sight.YardCells];
            s_YardNext = new bool[s_Sight.YardCells];
            s_YardAt = new float[s_Sight.YardCells];
            for (int i = 0; i < s_YardAt.Length; i++) s_YardAt[i] = float.NegativeInfinity;
            s_All = true;
            s_SawOut = true;
            s_InHouse = false;
            s_Asked = false;
            s_Task = null;
            s_NextApply = 0f;
            s_Shafts = layout.ShaftHoles;
            s_ShaftRooms = new int[s_Shafts.Count];
            for (int i = 0; i < s_Shafts.Count; i++)
                s_ShaftRooms[i] = plan.RoomAt(new Vector3(s_Shafts[i].center.x, 0.3f, s_Shafts[i].center.y))?.Id ?? -1;
            Room Of(int id) => id < 0 || id >= s_Rooms.Length ? null : s_Rooms[id];
            var inRooms = new HashSet<Renderer>();
            foreach (var (room, renderer) in PropBatches.RoomBatches)
                if (renderer != null && Of(room) != null) { Of(room).Batches.Add(renderer); inRooms.Add(renderer); }
            var found = new List<MeshRenderer>();
            // the furniture that draws itself: in the room it stands in
            foreach (var prop in ActiveLevel.Props)
            {
                if (prop == null) continue;
                var room = plan.RoomAt(prop.transform.position + Vector3.up * 0.3f);
                if (room == null) continue;
                prop.GetComponentsInChildren(found);
                foreach (var r in found)
                    if (Hides(r)) Of(room.Id).Things.Add(r);
            }
            // doors, switches, grates, lamps: in every room they touch (a door stands between two); the city round the house
            var t = root.transform;
            var rooms = new HashSet<int>();
            for (int i = 0; i < t.childCount; i++)
            {
                var piece = t.GetChild(i);
                if (Named(piece.name, CityPieces))
                {
                    piece.GetComponentsInChildren(found);
                    foreach (var r in found) if (Hides(r)) s_City.Add(r);
                    continue;
                }
                if (!Named(piece.name, RoomPieces)) continue;
                piece.GetComponentsInChildren(found);
                rooms.Clear();
                var p = piece.position;
                foreach (var d in Around)
                {
                    var room = plan.RoomAt(p + d);
                    if (room != null) rooms.Add(room.Id);
                }
                if (rooms.Count == 0) continue;
                int[] ids = null;
                foreach (var r in found)
                {
                    if (!Hides(r)) continue;
                    if (rooms.Count == 1) { foreach (int id in rooms) Of(id).Things.Add(r); continue; }
                    if (ids == null)
                    {
                        ids = new int[rooms.Count];
                        rooms.CopyTo(ids);
                    }
                    s_Shared.Add(new Shared { Renderer = r, Rooms = ids });
                }
            }
            // the shell and the decor merged: by what each piece stands in or against
            var roomList = new List<int>();
            var yardList = new List<int>();
            void AddArea(Renderer r)
            {
                if (r == null || inRooms.Contains(r) || !r.enabled || r.forceRenderingOff) return;
                if (!s_Sight.Under(r.bounds, roomList, yardList)) return; // (reaches out past the yard: always drawn)
                s_Areas.Add(new Area { Renderer = r, Rooms = roomList.ToArray(), Yard = yardList.ToArray() });
            }
            foreach (var go in PropBatches.Batches)
                if (go != null && go.TryGetComponent<MeshRenderer>(out var r)) AddArea(r);
            foreach (var go in StyleDecor.Batches)
            {
                if (go == null) continue;
                go.GetComponentsInChildren(found);
                foreach (var r in found) AddArea(r);
            }
            RegisterBelow(root, TheSewer);
        }

        /// <summary>Whether the culling may hide it: drawn now, and no lamp's own caster — hidden, the lamp would lose its shadow map and light through walls (ShadowCache, StillLamps).</summary>
        static bool Hides(MeshRenderer r) => r.enabled && !r.forceRenderingOff && r.name != StillLamps.AnchorName;

        /// <summary>The basement's pieces and the sewer under the house (once it stands whole).</summary>
        static void RegisterBelow(GameObject root, SewerLocation sewer)
        {
            Show(s_Below, true);
            s_Below.Clear();
            s_Sewer = sewer;
            s_SewerBuilt = sewer != null && sewer.Built;
            var found = new List<MeshRenderer>();
            var t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                var piece = t.GetChild(i);
                if (!Named(piece.name, BelowPieces)) continue;
                piece.GetComponentsInChildren(found);
                foreach (var r in found) if (Hides(r)) s_Below.Add(r);
            }
            if (s_SewerBuilt)
            {
                sewer.GetComponentsInChildren(found);
                foreach (var r in found) if (Hides(r)) s_Below.Add(r);
            }
        }

        /// <summary>Where a piece on a wall's line is asked for its rooms: either side of it, both ways.</summary>
        static readonly Vector3[] Around =
        {
            new(0f, 0.3f, 0f), new(0.6f, 0.3f, 0f), new(-0.6f, 0.3f, 0f), new(0f, 0.3f, 0.6f), new(0f, 0.3f, -0.6f),
        };

        static bool Named(string name, string[] starts)
        {
            foreach (var n in starts)
                if (name.StartsWith(n, System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// Nothing is known any more; with <paramref name="show"/>, what was hidden of the house draws again first (the
        /// house still stands). The underground and the city draw again whatever happens (the sewer outlives the house).
        /// </summary>
        static void Forget(bool show)
        {
            Show(s_Below, true);
            Show(s_City, true);
            ShowCar();
            s_Below.Clear();
            s_City.Clear();
            s_Sewer = null;
            s_SewerBuilt = false;
            CityShown = BelowShown = true;
            // (the last house's view shares, read by the next house's room ids, would light and darken lamps there — the
            // lamp budget reads them — until its first look)
            s_InHouse = false;
            if (s_Rooms == null) return;
            if (show)
            {
                foreach (var room in s_Rooms)
                {
                    if (room == null) continue;
                    foreach (var b in room.Batches) if (b != null) b.forceRenderingOff = false;
                    foreach (var t in room.Things) if (t != null) t.forceRenderingOff = false;
                }
                foreach (var s in s_Shared) if (s.Renderer != null) s.Renderer.forceRenderingOff = false;
                foreach (var a in s_Areas) if (a.Renderer != null) a.Renderer.forceRenderingOff = false;
            }
            s_Shared.Clear();
            s_Areas.Clear();
            s_Doors.Clear();
            s_Rooms = null;
            s_Sight = null;
            s_Root = null;
            s_Task = null;
            s_Version = -1;
            Hidden = 0;
            AreasHidden = 0;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Enabled = true;
            s_Paused = default;
            s_Lent.Clear();
            s_Near = default;
            s_Shared.Clear();
            s_Areas.Clear();
            s_Doors.Clear();
            s_City.Clear();
            s_CarHidden.Clear();
            s_Car = default;
            s_Holes = default;
            s_Shafts = default;
            s_ShaftRooms = default;
            s_OpenShafts = default;
            s_Sewer = default;
            s_SewerBuilt = default;
            s_DoorStates = default;
            s_DoorsOf = -1;
            s_Rooms = default;
            s_Sight = default;
            s_Root = default;
            s_Version = -1;
            s_Seen = default;
            s_Next = default;
            s_Yard = default;
            s_YardNext = default;
            s_Share = default;
            s_ShareNext = default;
            s_YardAt = default;
            s_All = true;
            s_SawOut = true;
            s_InHouse = default;
            s_AskedAt = default;
            s_Asked = default;
            s_NextApply = default;
            Hidden = default;
            AreasHidden = default;
            CityShown = true;
            BelowShown = true;
            s_Broken = default;
        }
    }
}
