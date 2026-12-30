using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>
    /// Multi-storey building generator (pure: seed in, <see cref="LevelLayout"/> out; geometry is built by
    /// <see cref="LevelBuilder"/>). The floor plan comes from <see cref="PlanGenerator"/> (rooms of any size and shape,
    /// corridors, atriums, shaped corners, doorways); this class turns it into a level: the hatch and spawns in the
    /// lobby, light and darkness per room, furniture (<see cref="Furnisher"/>), patrol points, guards, devices,
    /// cameras, lasers, sliding and locked doors, terminals. It runs the steps in order; each subject has its own
    /// planner: <see cref="HatchPlacer"/>, <see cref="PatrolPlan"/>, <see cref="SecurityPlanner"/>, <see cref="TerminalPlan"/>.
    /// </summary>
    public static class LevelGenerator
    {
        /// <summary>Where generation time goes (milliseconds, summed over calls): for tuning, not for the game.</summary>
        public static class Timing { [System.ThreadStatic] public static long Plan, Check, Furnish, Walk, Grid, Flood, Reach, Barrier, Rounds; public static void Reset() => Plan = Check = Furnish = Walk = Grid = Flood = Reach = Barrier = Rounds = 0; }

        /// <summary>Generates a house. Without settings the defaults are used (tests); the game passes LevelConfig.</summary>
        public static LevelLayout Generate(int seed, int levelIndex, BuildingSettings building = null, SecuritySettings security = null, int players = 1,
            FeatureSettings features = null, bool conspiracy = false)
        {
            var kind = HouseKinds.Of(seed, levelIndex);
            var h = new House
            {
                Seed = seed,
                LevelIndex = levelIndex,
                Players = players,
                Kind = kind,
                Building = HouseKinds.Apply(kind, building ?? new BuildingSettings()),
                Security = security ?? new SecuritySettings(),
                Features = features ?? new FeatureSettings(),
                Conspiracy = conspiracy,
                Rng = new System.Random(seed),
            };
            foreach (var step in Steps) step(h);
            return h.L;
        }

        /// <summary>What the steps of one house's generation share (<see cref="Steps"/>).</summary>
        sealed class House
        {
            public int Seed { get; init; }
            public int LevelIndex { get; init; }
            public int Players { get; init; }
            public HouseKind Kind { get; init; }
            public BuildingSettings Building { get; init; }
            public SecuritySettings Security { get; init; }
            public FeatureSettings Features { get; init; }
            /// <summary>The route map's conspiracy theorist lives here: his room is the main job, if the house has one.</summary>
            public bool Conspiracy { get; init; }
            /// <summary>The house's own stream: the light of the rooms, then the guards (in this order).</summary>
            public System.Random Rng { get; init; }
            /// <summary>Has a storage room (decided before the plan: the program holds it).</summary>
            public bool Storage;
            internal LevelLayout L;
            /// <summary>The walk check of the accepted plan (its grid is reused by the furnisher), or null.</summary>
            internal Furnisher Checker;
            internal Furnisher Furnisher;
            internal PlanRoom EntryRoom;
            public readonly System.Diagnostics.Stopwatch Watch = new();
        }

        /// <summary>
        /// The generation of a house, step by step, in this order (each step reads what the ones before it decided; the
        /// house's own stream <see cref="House.Rng"/> is drawn by <see cref="DarkRooms"/> and then <see cref="Guards"/> only).
        /// </summary>
        static readonly System.Action<House>[] Steps =
        {
            DrawPlan,        // the plan, checked: every room can be walked to (else the next variant of the same house)
            HiddenRoom,      // a room behind illusion walls (the doorways listed again)
            DarkRooms,       // dark rooms, flickering lamps
            Hatches,         // the shaft to the basement, the exit hatch, the spawns; the furnisher starts here
            RoomTypes,       // rule enforcement and zoning (not where the location's plan typed the rooms)
            SpecialRooms,    // the main job, the storage room, the control room
            Ducts,           // the crawl ducts over the ceilings and the ways up to their grates
            Zones,           // every room living, workshop, core or dead (the way out never the core), then the charging rooms by zone and the prison: the furniture follows it
            Furnish,         // patrol points kept free, every room furnished, then walkable
            Guards,          // guards, devices, lasers, terminals (or the quiet house's own doors)
            Extras,          // key doors, crates, the point of interest, the main job's finish, the shelter map, the code safes' notes
            Looks,           // which containers open, which are broken, which are look-alikes with nothing to open
            DoorKinds,       // every door's kind, its way and hinges, round the furniture now there
            Finish,          // the building's bounds, windows, dimming
        };

        /// <summary>So many of a hospital's first plans are held to <see cref="WaysUpOk"/>; the later ones only to being walkable.</summary>
        internal const int WaysUpAttempts = 8;

        /// <summary>
        /// A hospital's every two storeys are joined by all its staircases and by a planned sloped duct (user, 2026-12-14/15;
        /// <see cref="VentPlan"/> joins it up later), and by a lift whose every landing opens into the way through the floor. The slope
        /// needs a plain room on the facade, and the second stair hall takes some of those: one plan in three lacks one.
        /// </summary>
        internal static bool WaysUpOk(HousePlan plan, List<Stair> stairs, BuildingSettings b)
        {
            for (int f = 0; f + 1 < plan.Floors; f++)
                if (stairs.FindAll(s => s.Floor == f).Count < b.HospitalStairs || !plan.Risers.Exists(r => r.Floor == f)) return false;
            return !b.HospitalLifts || plan.Lifts.Count > 0 && LiftPlanner.LandingsOpen(plan);
        }

        static void DrawPlan(House h)
        {
            var building = h.Building;
            var (area, floors) = building.SizeOf(h.Kind, h.Seed);
            if (building.Hospital) building.Profile = HospitalProfile.Of(h.Seed); // (its settings are this house's own copy: HouseKinds.Apply)
            // a hospital laid out program first: its brief decides its floors (and the profile it rolled); one plan, no attempts
            var brief = building.Hospital && building.ProgramFirstHospitals ? HospitalBrief.Of(h.Seed, building, h.Security.Danger) : null;
            if (brief != null) { floors = brief.Floors; building.Profile = brief.Profile; }
            if (building.Apartments) floors++; // its basement under the ground floor (HousePlan.Ground)
            // what the house is made of comes first: its rooms, their types and sizes (corridors not counted); the plan is
            // then laid out to hold them. A storage room (it brings the workers) is decided here, from the house's own stream.
            float roomArea = area / floors * PlanGenerator.RoomShareOfArea;
            h.Storage = building.EveryRoomType || (h.Features.StorageChance > 0f && h.LevelIndex >= h.Features.StorageFromHouse
                && new System.Random(LevelRandom.Mix(h.Seed, Salt.StorageRoom, 0)).NextDouble() < h.Features.StorageChance);
            // Generate and check: a plan where some room cannot be walked to (a doorway that did not fit, a sealed
            // corner) is thrown away and the next variant of the same house is drawn (deterministic: attempt by attempt).
            var watch = h.Watch;
            watch.Restart();
            int attempts = brief != null ? 1 : building.HasRoomLimits ? 64 : 16;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                int planSeed = attempt == 0 ? h.Seed : LevelRandom.Mix(h.Seed, Salt.PlanAttempt, attempt);
                var o = brief != null ? BuildingLevel.Generate(h.Seed, brief, building)
                    : PlanGenerator.Generate(planSeed, floors, RoomProgram.Make(planSeed, floors, roomArea, building, h.Storage), building);
                var l = h.L = new LevelLayout
                {
                    Seed = h.Seed,
                    LevelIndex = h.LevelIndex,
                    Players = Mathf.Max(1, h.Players),
                    Floors = floors,
                    Plan = o.Plan,
                    LobbyRoom = o.Lobby,
                    Mass = o.Mass,
                    Scheme = o.Scheme,
                    Kind = h.Kind,
                    Ceiling = building.Ceiling,
                    OwnPlan = building.Garage || building.Hospital || building.Apartments || building.Station,
                    PlanAttempt = attempt,
                };
                l.Stairs.AddRange(o.Stairs);
                RaiseVents(l, building);
                Doorways(l);
                HouseRules.Of(l).AfterDoorways(l);
                l.HatchPosition = HatchPlacer.EntryHatch(l);
                long planMs = watch.ElapsedMilliseconds;
                bool countOk = brief != null || building.RoomCountOk(BuildingSettings.CountRooms(l)) && building.RoomAreasOk(l) && building.CorridorsOk(l) && building.TypesOk(l)
                    && (attempt >= WaysUpAttempts || !building.Hospital || WaysUpOk(o.Plan, o.Stairs, building));
                h.Checker = o.Unreached == 0 && countOk ? new Furnisher(l, new System.Random(0)) : null;
                bool ok = h.Checker != null && h.Checker.Unreached().Count == 0;
                Timing.Plan += planMs; Timing.Check += watch.ElapsedMilliseconds - planMs;
                watch.Restart();
                if (ok) break;
            }
        }

        /// <summary>Sometimes a room hides behind illusion walls (it changes the openings: the doorways are listed again).</summary>
        static void HiddenRoom(House h)
        {
            var l = h.L;
            l.HiddenRoom = HouseFeatures.HideRoom(l, h.Features);
            if (l.HiddenRoom < 0) return;
            // an illusion wall may now be where a high vent's desks would stand: that vent stays low (no desk in front of the way in)
            for (int i = 0; i < l.Plan.Openings.Count; i++)
            {
                var o = l.Plan.Openings[i];
                if (!o.High || DesksFit(l, o)) continue;
                o.High = false;
                l.Plan.Openings[i] = o;
            }
            l.Doorways.Clear();
            Doorways(l);
            h.Checker = null; // its walk grid knew the old doors
        }

        /// <summary>Light: some rooms are dark (robots see worse there), some lamps flicker. Never the lobby.</summary>
        static void DarkRooms(House h)
        {
            var b = h.Building;
            foreach (var r in h.L.Rooms)
            {
                if (r.Id == h.L.LobbyRoom) continue;
                double roll = h.Rng.NextDouble();
                float dark = b.DarkChance + b.DarkChancePerHouse * Mathf.Min(h.LevelIndex, b.MaxDarkHouses);
                r.Dark = roll < dark * (r.Type == RoomType.Corridor ? 0.6f : 1f);
                r.Flicker = !r.Dark && roll > 1.0 - b.FlickerChance;
            }
        }

        /// <summary>
        /// Where the building meets the sewer: the shaft down to the basement the team arrives in (<see cref="Basement"/>), its
        /// lid in the plant room's corner off the lobby (the building's drain leaves for the sewer there; the lobby's where a
        /// house has no plant room), the exit hatch in a corner of a far room with drains (a wet room; the shop: its workshop).
        /// The furnisher starts here: the lid, the hatch and the high vents' desks are its first pieces.
        /// </summary>
        static void Hatches(House h)
        {
            var l = h.L;
            l.HatchPosition = HatchPlacer.EntryHatch(l);
            var entryRoom = h.EntryRoom = l.Plan.RoomAt(l.HatchPosition + Vector3.up * 0.3f) ?? l.Lobby;
            var furnisher = h.Furnisher = new Furnisher(l, new System.Random(LevelRandom.Mix(h.Seed, Salt.Furniture, 0)));
            if (h.Checker != null) furnisher.ShareWalk(h.Checker);
            furnisher.Reserve(0, l.HatchPosition, 2.0f);
            // (the lid's hinge away from the side a climber steps off to; the basement's tunnel runs under the house)
            l.ShaftExit = HatchPlacer.ShaftExit(l.HatchPosition, entryRoom.Center);
            furnisher.Put(entryRoom, PropKind.ShaftHatch, l.HatchPosition, Mathf.Atan2(l.ShaftExit.x, l.ShaftExit.z) * Mathf.Rad2Deg);
            // (a hospital's brief names the exit's room: the tunnel turned so its passage can come up there)
            var named = l.Plan.Claimed(BriefClaim.Exit);
            l.BasementYaw = Basement.YawUnder(l.HatchPosition, new Rect(0f, 0f, l.SizeX, l.SizeZ),
                named == null ? null : f => HatchPlacer.TryHatchCorner(l, named, null, out _, q => HatchPlacer.ExitReachable(f, q)));
            l.BasementOrigin = Basement.Frame(l.HatchPosition, l.BasementYaw).Origin;
            l.EntryHatch = Basement.StashSpot(l.Cellar); // no hatch down there: where the team's stash is kept
            var exit = HatchPlacer.ExitRoom(l);
            // on a plan cell's middle (its shaft goes down through a hole of 3 x 3 cells) where the sewer's passage can come
            // under it (SewerPlan.PassageFits: clear of the basement's tunnel); a room with no such spot gives way to another
            System.Func<Vector3, bool> reachable = q => HatchPlacer.ExitReachable(l, q);
            if (!HatchPlacer.TryHatchCorner(l, exit, exit.Type == RoomType.Workshop ? HatchPlacer.FarFrom(l, exit) : (Vector3?)null, out var exitSpot, reachable))
            {
                var other = HatchPlacer.ExitRoom(l, reachable, true);
                if (other != null && HatchPlacer.TryHatchCorner(l, other, null, out exitSpot, reachable)) exit = other;
                else exitSpot = HatchPlacer.HatchCorner(l, exit, null);
            }
            exit.Kept = exit.Id != l.LobbyRoom; // the wet room it was chosen for stays one
            l.ExitRoom = exit.Id;
            l.EntryRoom = entryRoom.Id;
            l.ExitHatchPosition = HatchPlacer.OnCells(exitSpot, exitSpot);
            furnisher.Reserve(0, l.ExitHatchPosition, 2.0f);
            // its lid like the entry's: the side the climber steps off to (+Z) away from the tunnel — the passage's last
            // stretch comes up from the tunnel's side, the ladder on the shaft's far wall
            var off = l.Cellar.ToLocal(l.ExitHatchPosition);
            var up = l.Cellar.Dir(new Vector3(0f, 0f, off.z >= 0f ? 1f : -1f));
            furnisher.Put(exit, PropKind.Hatch, l.ExitHatchPosition, Mathf.Atan2(up.x, up.z) * Mathf.Rad2Deg);
            furnisher.PlaceVentDesks();
            l.PlayerSpawns.AddRange(Basement.Spawns(l.Cellar));
        }

        /// <summary>
        /// Every room as its type allows (the shaping after the types may have taken a kitchen's size or its windows), then
        /// zoning: themed rooms capped (one kitchen a floor…), work rooms to the facade, service rooms inside, toilets by the
        /// stairs — where the location lets them retype its rooms (<see cref="HouseRules.RetypesRooms"/>: the apartment block's
        /// every room is its flat's).
        /// </summary>
        static void RoomTypes(House h)
        {
            var l = h.L;
            var b = h.Building;
            bool retype = HouseRules.Of(l).RetypesRooms;
            if (retype) RoomRules.Enforce(l.Plan, b.RoomTypeRules);
            l.RoomSteps = RoomDepth.Of(l.Plan, l.Stairs, l.LobbyRoom);
            if (retype) Zoning.Arrange(l.Plan, l.Stairs, b.RoomTypeRules, l.RoomSteps, b.RoomAdjacency);
        }

        /// <summary>
        /// The house's main job (the vault and its lock panels, or the hostage's cage: their places kept free), the locked
        /// storage room (shelves and a pile; it brings the workers), the robots' control room (their charging rooms come
        /// with the zones: <see cref="Zones"/>).
        /// </summary>
        static void SpecialRooms(House h)
        {
            var l = h.L;
            HouseFeatures.PlanObjective(l, h.Features, h.Furnisher, h.Conspiracy);
            l.RoomRules = h.Building.RoomTypeRules;
            StorageRooms.Plan(l, h.Features, h.Storage);
            TerminalPlan.EnsureControlRoom(l, h.Building);
        }

        /// <summary>
        /// The crawl ducts over the ceilings (the arrival room to the exit room first); a grate is climbed from anywhere
        /// within reach, so the furniture stays where it would be (VentGrate finds a free spot to drop down to).
        /// </summary>
        static void Ducts(House h)
        {
            var b = h.Building;
            VentPlan.Plan(h.L, b.VentCoverage, b.ClosedGrateChance, b.ClimbChance);
            PlaceClimbs(h.L, h.Furnisher);
        }

        /// <summary>
        /// Half the square kept free round a patrol point, metres: in a program-first hospital's narrow rooms (3 m across) and in a prison just
        /// the robot's width — the usual square took the middle of both long walls and left the room bare.
        /// </summary>
        static float PatrolRoom(LevelLayout l, Vector3 p)
        {
            var room = l.Plan.RoomAt(p + Vector3.up * 0.3f);
            if (room is { Type: RoomType.Prison }) return 0.45f; // (its bunks along the walls of a small room)
            if (!l.Plan.FromBrief) return 0.75f;
            return room != null && !RoomTraits.Circulation(room.Type) && Mathf.Min(room.Bounds.width, room.Bounds.height) < 4.5f ? 0.45f : 0.75f;
        }

        /// <summary>Patrol points (room centres and the middles of big rooms) kept free, every room furnished, then made walkable.</summary>
        static void Furnish(House h)
        {
            var l = h.L;
            var furnisher = h.Furnisher;
            PatrolPlan.Plan(l);
            foreach (var p in l.PatrolPoints) furnisher.Reserve(LevelLayout.FloorOf(p.y), p, PatrolRoom(l, p));
            l.WindowLimit = h.Building.WindowLimit(h.Seed); // the furniture keeps the windows clear: it must know which ones there are
            var watch = h.Watch;
            watch.Restart();
            furnisher.FurnishRooms();
            furnisher.ZoneFurniture(); // the robots' machines and stock in the place of some pieces (Docs/HouseZones.md)
            Timing.Furnish += watch.ElapsedMilliseconds;
            watch.Restart();
            furnisher.EnsureWalkable();
            if (furnisher.RestoreFridges()) furnisher.EnsureWalkable(); // every kitchen keeps its one fridge
            DropFailedClimbs(l);
            HouseFeatures.ShelveTreasure(l); // the vault's treasure onto its cash shelves, off the floor
            Timing.Walk += watch.ElapsedMilliseconds;
            ChargingRooms.Docks(l);
        }

        /// <summary>Guards, devices, lasers and terminals — or, in a quiet house (the rooms test), its idle consoles and its own doors.</summary>
        static void Guards(House h)
        {
            var l = h.L;
            if (h.Security.Enemies)
            {
                SecurityPlanner.Place(l, h.Rng, h.Building, h.Security, h.Features != null ? h.Features.StorageWorkers : 0);
                TerminalPlan.Place(l, h.Security);
            }
            else
            {
                TerminalPlan.IdleConsoles(l);
                SecurityPlanner.OwnDoors(l); // a quiet house (the rooms test) still has its flats' and bathrooms' doors
            }
        }

        /// <summary>The danger zones: who stands where, where the traps and the best loot are (<see cref="DangerZones"/>).</summary>
        static void Zones(House h)
        {
            DangerZones.Assign(h.L, h.Security.Danger);
            // the charging rooms by zone, so after the zones (the rooms test keeps every type)
            if (!h.Building.EveryRoomType) {
                ChargingRooms.Convert(h.L, h.Security.Charging);
                Prison.Ensure(h.L); // (the robots' other room, after they took those for their docks)
            }
            HospitalPosts.Assign(h.L); // whose the rooms left to people are: furnished and named by it
        }

        /// <summary>The storage room's finish, key doors, crates, the point of interest, the main job's finish, the shelter map.</summary>
        static void Extras(House h)
        {
            var l = h.L;
            var f = h.Features;
            StorageRooms.Finish(l, f, h.Security.DoorTerminalZones);
            HouseFeatures.KeyDoors(l, f);
            HouseFeatures.Crates(l, f);
            HouseFeatures.PointOfInterest(l);
            HouseFeatures.FinishObjective(l);
            ConspiracyRoom.Finish(l, l.ItemSpots); // (its notes before the safes': theirs take the spots left)
            HouseFeatures.PlanShelterMap(l);
            SafeCodes.Plan(l, f); // (last: the safes stand where they will, the notes take spots the others left)
            DropFailedClimbs(l); // (and anything since that changed their pieces)
        }

        /// <summary>Which containers open and which only look like it (<see cref="ContainerLooks"/>); the rooms test keeps them all.</summary>
        static void Looks(House h)
        {
            if (!h.Building.EveryRoomType) ContainerLooks.Plan(h.L, h.Building.Containers);
        }

        /// <summary>Every door's kind, the way it opens and its hinges, round the furniture now there.</summary>
        static void DoorKinds(House h) => DoorRules.Plan(h.L);

        static void Finish(House h)
        {
            var l = h.L;
            var b = h.Building;
            float height = l.Floors * FloorHeight;
            l.BuildingBounds = new Bounds(new Vector3(l.SizeX / 2f, height / 2f, l.SizeZ / 2f), new Vector3(l.SizeX, height, l.SizeZ));
            l.WindowLimit = b.WindowLimit(h.Seed);
            l.DarkRoomsDim = b.DarkRoomsDim;
            l.DimShare = b.DimShare;
            l.BasementLight = b.BasementLight;
            l.Mood = b.Mood;
        }

        /// <summary>
        /// Some vents go up under the ceiling (own stream: the rest of the house does not shift) — only where the crates
        /// under them fit on both sides: inside the rooms, clear of stairs.
        /// </summary>
        static void RaiseVents(LevelLayout l, BuildingSettings b)
        {
            var plan = l.Plan;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.RaisedVents, l.PlanAttempt));
            for (int i = 0; i < plan.Openings.Count; i++)
            {
                var o = plan.Openings[i];
                bool roll = rng.NextDouble() < b.HighVentChance; // one roll per opening, used or not
                if (o.Kind != EdgeType.Vent || !roll || !DesksFit(l, o)) continue;
                o.High = true;
                plan.Openings[i] = o;
            }
        }

        /// <summary>
        /// A desk can stand under a high vent on both sides, with room in front of it to climb on: inside one room that is
        /// not a corridor (they stay bare) nor the intensive care (only its own pieces there), clear of stairs and of every other opening's doorway space.
        /// </summary>
        public static bool DesksFit(LevelLayout l, PlanOpening o)
        {
            var plan = l.Plan;
            var w = plan.Walls[o.Wall];
            if (w.Exterior || w.Railing || w.Shaped) return false;
            var mid = w.At(o.At);
            var n = new Vector2(-w.Dir.y, w.Dir.x);
            float face = LevelMetrics.WallThickness / 2f, reach = LevelMetrics.VentDeskReach + LevelMetrics.VentDeskAisle;
            foreach (float side in new[] { -1f, 1f })
            {
                PlanRoom room = null;
                for (float depth = 0.1f; depth <= reach + 0.01f; depth += 0.25f)
                    foreach (float along in new[] { -0.85f, -0.4f, 0f, 0.4f, 0.85f })
                    {
                        var p = mid + n * (side * (face + depth)) + w.Dir * along;
                        var p3 = new Vector3(p.x, LevelLayout.FloorY(w.Floor) + 0.1f, p.y);
                        var here = plan.RoomAt(p3);
                        if (here == null || here.Type is RoomType.Corridor or RoomType.IntensiveCare || plan.FromBrief && RoomTraits.OneDoor(here.Type) || (room != null && here != room) || l.NearStair(w.Floor, p3, 0.3f)) return false;
                        room = here;
                        // the space a doorway keeps free (Furnisher): a desk there would block the door
                        foreach (var other in plan.Openings)
                        {
                            if (other.Wall == o.Wall && Mathf.Abs(other.At - o.At) < 0.01f) continue;
                            var ow = plan.Walls[other.Wall];
                            if (ow.Floor != w.Floor) continue;
                            var oc = ow.At(other.At);
                            var od = p - oc;
                            float oAlong = Mathf.Abs(Vector2.Dot(od, ow.Dir)), oAcross = Mathf.Abs(Vector2.Dot(od, new Vector2(-ow.Dir.y, ow.Dir.x)));
                            float half = (other.Kind == EdgeType.Open ? ow.Length : other.Width) / 2f + 0.35f;
                            if (oAlong < half && oAcross < 1.35f) return false;
                        }
                    }
            }
            return true;
        }

        /// <summary>Every opening of the plan as a pose on its wall.</summary>
        static void Doorways(LevelLayout l)
        {
            var plan = l.Plan;
            foreach (var op in plan.Openings)
            {
                var w = plan.Walls[op.Wall];
                var p = w.At(op.At);
                var d = w.Dir;
                l.Doorways.Add(new Doorway
                {
                    Kind = op.Kind,
                    Position = new Vector3(p.x, LevelLayout.FloorY(w.Floor), p.y),
                    Rotation = Quaternion.LookRotation(new Vector3(-d.y, 0f, d.x)),
                    Width = op.Width,
                    Floor = w.Floor,
                    RoomA = w.RoomA,
                    RoomB = w.RoomB,
                    Wall = op.Wall,
                    Exterior = w.Exterior,
                    High = op.High,
                    Street = op.Street,
                });
            }
        }

        /// <summary>
        /// The ways up into the ducts (<see cref="DuctGrate.ClimbDir"/>): handed to the furnisher, which sets them first in
        /// their room — a chest-high piece right under the grate and a step along its side (ClimbRules.ClimbOf) — checked like any
        /// group (no overlap, the room still walkable). <see cref="DropFailedClimbs"/> after the furniture.
        /// </summary>
        static void PlaceClimbs(LevelLayout l, Furnisher furnisher)
        {
            foreach (var net in l.Vents)
                foreach (var g in net.Grates)
                    // (not in the rooms whose walls their own pieces need: a ward's beds, a theatre's and an X-ray room's equipment)
                    if (g.ClimbDir >= 0)
                        furnisher.Climbs[g.Room] = (new Vector3(g.Position.x, LevelLayout.FloorY(net.Floor), g.Position.z), VentPlan.ClimbSide(g.ClimbDir));
        }

        /// <summary>A climb whose pieces did not fit (or were taken out by the walkability check) is no way up.</summary>
        static void DropFailedClimbs(LevelLayout l)
        {
            foreach (var net in l.Vents)
                for (int i = 0; i < net.Grates.Count; i++)
                {
                    var g = net.Grates[i];
                    if (g.ClimbDir < 0) continue;
                    var under = new Vector3(g.Position.x, LevelLayout.FloorY(net.Floor), g.Position.z);
                    if (g.Room >= 0 && ClimbRules.HasClimb(l, l.Plan.Rooms[g.Room].Type, under, VentPlan.ClimbSide(g.ClimbDir))) continue;
                    g.ClimbDir = -1;
                    net.Grates[i] = g;
                }
        }
    }
}
