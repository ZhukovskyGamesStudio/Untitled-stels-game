using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What is fixed to the house: the rooms' lamps and reflection probes, the staircases, the code safes' notes, the light
    /// switches and the utilities (pipes, ducts, boxes).
    /// </summary>
    public sealed class FixtureBuilder : SiteBuilder
    {
        public FixtureBuilder(BuildSite site) : base(site) { }

        /// <summary>The ceiling lamp prefab's reach (its Light's range).</summary>
        float LampRange => m_LampRangeCache ??= Art.RoomLight != null && Art.RoomLight.GetComponentInChildren<Light>(true) is { } l ? l.range : 9.5f;

        float? m_LampRangeCache;

        /// <summary>Ceiling lights of a room: about one per 70 m², spread over its floor (clear of stair holes), under its own ceiling.</summary>
        internal void BuildLights(PlanRoom r)
        {
            var mood = RoomLighting.MoodOf(Layout); // warm and soft, but for the hospital and the abandoned station
            int by = RoomLighting.LitBy(Plan, r); // (a gallery over the workshop's hall: the hall's light; its zone too — DangerZones.Galleries)
            var type = by != r.Id ? Plan.Rooms[by].Type : r.Type; // (another room only with a plan)
            var (color, intensity) = RoomLighting.For(type, r.Dark, Layout.DarkRoomsDim ? Layout.DimShare : 0f, mood);
            var (litColor, litIntensity) = RoomLighting.For(type, false, 0f, mood); // a light switch turns a dark room on
            var zone = r.Id == Layout.VaultRoom ? DangerZone.Green : Layout.ZoneOf(r.Id); // (the vault keeps its own light)
            if (Layout.Zones != null)
            {
                (color, intensity) = RoomLighting.ByZone(zone, color, intensity);
                (litColor, litIntensity) = RoomLighting.ByZone(zone, litColor, litIntensity);
            }
            // one white through the house (in the house's mood, where it has one), each lamp as bright as its own colour was
            var light = Stealth.Configs.Tuning.Perception.Illumination;
            var white = mood != null ? mood.Lamp(light.LampWhite) : light.LampWhite;
            var (kelvin, tint) = VisualStyles.Look?.Light?.Of(type) ?? (0f, 0f); // (the house's kind of tubes, where its look names them)
            if (kelvin > 0f) white = LampColour.White(kelvin, tint * 0.001f, VisualStyles.Look.Light.AdaptedOr(light.LampAdapted));
            color = RoomLighting.Unified(color, white, light.LampUnify);
            litColor = RoomLighting.Unified(litColor, white, light.LampUnify);
            bool dead = zone == DangerZone.Dead;
            if (r.Floor < Layout.Ground) { intensity *= Layout.BasementLight; litIntensity *= Layout.BasementLight; } // the basement: dim bulbs
            float ceiling = LevelLayout.FloorY(r.Floor + r.Levels - 1) + LevelMetrics.WallHeight;
            var (extraRange, boost) = RoomLighting.TallRoom(r.Levels, LampRange); // an atrium: its floor lies storeys below the lamps
            var lies = new List<bool>();
            var spots = LevelGeometry.LightSpots(Layout, r, lies);
            if (CeilingGrid.Hangs(Layout, r) && Art.Troffer != null)
            {
                BuildGrid(r, spots, lies, zone, color, intensity, litColor, litIntensity, dead, ceiling);
                return;
            }
            float share = RoomLighting.LampShare(r, spots.Count); // (a work room's panels hang closer together, each dimmer)
            intensity *= share;
            litIntensity *= share;
            int k = 0;
            foreach (var p in spots)
            {
                var fixture = Layout.InBasement(r) && Art.BasementLight != null ? Art.BasementLight : Art.RoomLight; // (the basement: bare bulbs)
                var go = Place(fixture, $"Light_{r.Id}_{k}", new Vector3(p.x, ceiling, p.y), Quaternion.identity);
                var lamp = go.GetComponent<RoomLight>();
                lamp.Init(color, intensity * boost, r.Flicker, r.Id * 3.7f + k * 1.9f, r.Id, dead || (r.Dark && !Layout.DarkRoomsDim), litColor, litIntensity * boost); // a dim room's lamps are on: its switch puts them out
                if (boost > 1f) lamp.Tall(extraRange, RoomLighting.TallCone(r));
                k++;
            }
        }

        /// <summary>
        /// A room's suspended ceiling: a small panel at every spot of its grid, each with the same light. What burns as the
        /// house starts is the room's state (<see cref="CeilingGrid.StateOf"/>); its switch lights all of a dark room and puts a
        /// lit one out. A few panels (<see cref="CeilingGrid.Keys"/>) are lights with shadows of their own; the rest reach
        /// the picture through the room's solved light (RoomGIField) and robots through their <see cref="LightSource"/>.
        /// A partly lit room (one panel left on, or lit over its work places) burns the panels over what stands in it
        /// (<see cref="CeilingFocus"/>, the grid's Focus setting).
        /// </summary>
        void BuildGrid(PlanRoom r, List<Vector2> spots, List<bool> lies, DangerZone zone, Color color, float intensity, Color litColor, float litIntensity, bool dead, float ceiling)
        {
            var grid = Layout.Ceiling;
            int seed = Layout.Seed;
            var kind = Layout.PlanKind;
            var fixture = CeilingGrid.FixtureOf(r.Type, kind, seed, r.Id);
            // (the type's light, a dim room's share and the zone's kept: one fitting's part of them, by its lumens)
            float each = grid.Intensity * CeilingGrid.OutputOf(fixture, grid) / LightMath.RoomIntensity;
            var state = CeilingGrid.StateOf(r.Type, zone, seed, r.Id, grid);
            var prefab = Art.FixtureOf(fixture);
            // an abandoned house: a room or its circuit without power, dead panels, one failing tube that flickers
            bool powerless = dead || CeilingGrid.Unpowered(Layout, r);
            int flickerer = r.Flicker && !powerless ? CeilingGrid.Flickerer(seed, r.Id, spots.Count) : -1;
            var keys = new bool[spots.Count];
            var works = new bool[spots.Count];
            var picked = new bool[spots.Count];
            for (int k = 0; k < spots.Count; k++) works[k] = !powerless && (k == flickerer || !CeilingGrid.Broken(kind, seed, r.Id, k, grid));
            // (shadows of their own, the one left on and what a partly lit room burns: among the panels that work)
            var subjects = grid.Focus && state is CeilingState.Single or CeilingState.Task ? CeilingFocus.Subjects(Layout, r) : null;
            CeilingGrid.Lay(spots, works, r.Type, state, subjects, grid, keys, picked, out int first);
            if (flickerer >= 0) keys[flickerer] = true; // (a flicker is a light's own: the room's solved light holds steady)
            bool patchy = state == CeilingState.Single && CeilingGrid.Patchy(kind, seed, r.Id, grid);
            bool dark = dead || (r.Dark && !Layout.DarkRoomsDim);
            for (int k = 0; k < spots.Count; k++)
            {
                var turn = lies[k] ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f); // (the long ones along the room, or the corridor's arm)
                var go = Place(prefab, $"Light_{r.Id}_{k}", new Vector3(spots[k].x, ceiling, spots[k].y), turn);
                var lamp = go.GetComponent<RoomLight>();
                float radius = CeilingGrid.RadiusShareOf(fixture), face = CeilingGrid.AreaOf(fixture);
                if (!works[k])
                {
                    // dead: no light of its own, nothing for robots to count, no switch and no alarm lights it
                    lamp.Panel(true, grid.Range, 0f, radius, true, face);
                    lamp.Init(color, 0f, false, 0f, r.Id, false, litColor, 0f);
                    continue;
                }
                bool burns = k == flickerer || CeilingGrid.Burns(state, keys[k], k == first, picked[k]) || (patchy && CeilingGrid.LeftOn(seed, r.Id, k));
                lamp.Panel(!keys[k], grid.Range, each, radius, false, face);
                lamp.Init(color, burns ? intensity * each : 0f, k == flickerer, r.Id * 3.7f + k * 1.9f, r.Id, dark, litColor, litIntensity * each);
            }
        }

        internal void BuildStair(Stair s)
        {
            var (mirrored, yaw) = StairGeometry.Placement(s.Corner, s.Flip);
            var prefab = s.Stacked && Art.StairsStacked != null ? (mirrored ? Art.StairsStackedMirrored : Art.StairsStacked)
                : mirrored ? Art.StairsMirrored : Art.Stairs;
            var go = Place(prefab, $"Stairs_{s.Floor}", StairGeometry.Origin(s), Quaternion.Euler(0f, yaw, 0f));
            // the look: one per staircase shaft (the same on every floor), from the house seed
            if (go.TryGetComponent<StairLook>(out var look))
                look.Configure(LevelRandom.Mix(Layout.Seed, Salt.StairLooks, Mathf.RoundToInt(s.Origin.x * 4f) * 1009 + Mathf.RoundToInt(s.Origin.y * 4f)));
        }

        /// <summary>The house's services (<see cref="UtilityPlan"/>: ducts, pipes, panels, sockets): one mesh, a submesh per material.</summary>
        /// <summary>A light switch beside every doorway of a room (<see cref="UtilityPlan.SwitchSpots"/>), numbered in the plan's order on every peer.</summary>
        /// <summary>How far over a code note's spot its surface is looked for, metres (and down to the floor below it).</summary>
        const float NoteSearch = 0.5f;

        static readonly RaycastHit[] s_NoteHits = new RaycastHit[16];

        /// <summary>
        /// The code safes' notes (<see cref="LevelLayout.CodeSafes"/>): each lies on the top of the furniture under its spot
        /// (found by a ray down: a spot is a little over the surface), turned to read from the front of that furniture.
        /// </summary>
        internal void BuildCodeNotes()
        {
            if (Art.CodeNote == null || Layout.CodeSafes.Count + Layout.SealedNotes.Count == 0) return;
            Physics.SyncTransforms(); // (the props were just placed)
            foreach (var c in Layout.CodeSafes) PlaceNote(c, $"CodeNote_{c.Prop}", false);
            for (int i = 0; i < Layout.SealedNotes.Count; i++) PlaceNote(Layout.SealedNotes[i], $"SealedNote_{i}", true);
        }

        /// <summary>A code's note on the furniture under its spot; the conspiracy hatch's in red ink.</summary>
        void PlaceNote(CodeSafe c, string name, bool sealedRoom)
        {
            {
                // the upward-facing surface nearest the spot's height, above or below it: the ray used to start 6 cm over the
                // spot and reach 40 cm — a top higher than the planned one began inside the piece (not hit), a lower one was
                // out of reach, and the note hung in the air (play of P46, 2026-12-05)
                var at = c.Note;
                int n = Physics.RaycastNonAlloc(c.Note + Vector3.up * NoteSearch, Vector3.down, s_NoteHits, NoteSearch * 2f + 1.2f, LevelMetrics.SolidAndCeilingMask, QueryTriggerInteraction.Ignore);
                float best = float.PositiveInfinity;
                for (int i = 0; i < n; i++)
                {
                    var h = s_NoteHits[i];
                    float off = Mathf.Abs(h.point.y - c.Note.y);
                    if (h.normal.y > 0.7f && off < best) { best = off; at = h.point + Vector3.up * 0.001f; }
                }
                var go = Place(Art.CodeNote, name, at, Quaternion.Euler(0f, c.NoteYaw, 0f));
                if (go.TryGetComponent<CodeNote>(out var note))
                {
                    note.Show(Items.CodeLock.Text(c.Alphabet, c.Code));
                    if (sealedRoom && note.Label != null) note.Label.color = UI.UiPalette.Stamp;
                }
            }
        }

        readonly List<TheoristPaper> m_Papers = new();
        readonly List<(Vector3 a, Vector3 b)> m_Threads = new();

        /// <summary>
        /// The apartment block's conspiracy theorist's flat (<see cref="TheoristFlat"/>): papers pinned over his walls, red
        /// threads between their pins, piles of secret folders on his tables and floors (laid on what is under them); his
        /// sealed room under the hatch, any house kind, gets the papers and threads too. Decor: no colliders.
        /// </summary>
        internal void BuildTheoristFlat()
        {
            var l = Layout;
            if ((l.MapFlat < 0 && l.SealedRoom < 0) || Art.TheoristPapers == null || Art.TheoristPapers.Length == 0) return;
            TheoristFlat.Papers(Shell, l, m_Papers, m_Threads);
            for (int i = 0; i < m_Papers.Count; i++)
            {
                var p = m_Papers[i];
                var prefab = Art.TheoristPapers[p.Variant % Art.TheoristPapers.Length];
                // its face (−Z) towards the room: the yaw looks into the room, so turn half round; then tilt it on the wall
                var turn = Quaternion.Euler(0f, p.Yaw + 180f, 0f) * Quaternion.Euler(0f, 0f, -p.Roll);
                if (prefab != null) Place(prefab, $"TheoristPaper_{i}", p.Position, turn);
            }
            if (Art.TheoristThread != null)
                for (int i = 0; i < m_Threads.Count; i++)
                {
                    var (a, b) = m_Threads[i];
                    var d = b - a;
                    if (d.sqrMagnitude < 0.0004f) continue;
                    var go = Place(Art.TheoristThread, $"TheoristThread_{i}", a, Quaternion.LookRotation(d));
                    var s = go.transform.localScale;
                    go.transform.localScale = new Vector3(s.x, s.y, d.magnitude);
                }
            if (Art.SecretFolder == null) return;
            Physics.SyncTransforms(); // (the props were just placed)
            int n = 0;
            foreach (var (at, yaw, count) in TheoristFlat.Folders(l))
            {
                // on the upward-facing surface under the point: a table's top, else the floor
                float top = LevelLayout.FloorY(LevelLayout.FloorOf(at.y)), best = float.NegativeInfinity;
                int hits = Physics.RaycastNonAlloc(at + Vector3.up * 0.1f, Vector3.down, s_NoteHits, 2.5f, LevelMetrics.SolidAndCeilingMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < hits; i++)
                    if (s_NoteHits[i].normal.y > 0.7f && s_NoteHits[i].point.y > best && s_NoteHits[i].point.y < at.y) best = s_NoteHits[i].point.y;
                if (best > float.NegativeInfinity) top = best;
                var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.TheoristFlat, 2 + n));
                for (int k = 0; k < count; k++)
                {
                    var off = new Vector3((float)rng.NextDouble() * 0.06f - 0.03f, 0f, (float)rng.NextDouble() * 0.06f - 0.03f);
                    Place(Art.SecretFolder, $"SecretFolder_{n++}", new Vector3(at.x, top + 0.001f + k * 0.012f, at.z) + off,
                        Quaternion.Euler(0f, yaw + (float)rng.NextDouble() * 24f - 12f, 0f));
                }
            }
        }

        /// <summary>
        /// The fire ladders up to the roof terraces (<see cref="PlanFireLadder"/>): the climb's data on a shaft ladder with no
        /// lid (its rungs are the city's fire ladder: <see cref="CityBuilder"/>).
        /// </summary>
        internal void BuildFireLadders()
        {
            if (Art.ShaftLadder == null) return;
            for (int i = 0; i < Plan.FireLadders.Count; i++)
            {
                var l = Plan.FireLadders[i];
                var path = l.Path();
                var foot = Place(Art.ShaftLadder, $"FireLadder_{i}", path[0], Quaternion.identity);
                if (foot.TryGetComponent<ShaftLadder>(out var ladder)) ladder.Setup(path, l.Shaft, ShaftLadder.NoLid, new Vector3(-l.Out.x, 0f, -l.Out.y));
            }
        }

        /// <summary>
        /// The conspiracy theorist's room (<see cref="ConspiracyRoom"/>): the hatch in the floor upstairs with its two code
        /// locks, the ladder under it (its rungs under the lid's hinge) and the ladder's data, the clothes on their hanger.
        /// </summary>
        internal void BuildSealedRoom()
        {
            var l = Layout;
            if (l.Objective != ObjectiveKind.Conspiracy || l.SealedRoom < 0) return;
            var turn = Quaternion.Euler(0f, l.SealedHatchYaw, 0f);
            if (Art.SealedHatch != null)
            {
                var hatch = Place(Art.SealedHatch, "SealedHatch", l.SealedHatch, turn);
                foreach (var lk in hatch.GetComponentsInChildren<Items.HatchLock>(true)) lk.Setup(l.SealedCodes[Mathf.Clamp(lk.Part, 0, 1)]);
            }
            int floor = l.Plan.Rooms[l.SealedRoom].Floor;
            if (Art.SealedLadder != null)
                Place(Art.SealedLadder, "SealedLadder", new Vector3(l.SealedHatch.x, LevelLayout.FloorY(floor), l.SealedHatch.z) + turn * new Vector3(0f, 0f, -Basement.ShaftHalf + 0.05f), turn);
            if (Art.ShaftLadder != null && l.SealedClimb != null)
            {
                var foot = Place(Art.ShaftLadder, "SealedLadderFoot", l.SealedClimb[0], Quaternion.identity);
                if (foot.TryGetComponent<ShaftLadder>(out var ladder)) ladder.Setup(l.SealedClimb, l.SealedHatch, OpenKeys.ConspiracyShaft);
            }
            var item = Player.ClothesUnlocks.ItemOf(l);
            if (Art.ClothesHanger != null && item != null)
            {
                var c = l.SealedClothes;
                var go = Place(Art.ClothesHanger, "ClothesHanger", new Vector3(c.x, c.y, c.z), Quaternion.Euler(0f, c.w, 0f));
                if (go.TryGetComponent<ClothesHanger>(out var hanger)) hanger.Setup(item);
            }
        }

        internal IEnumerable<bool> BuildSwitches()
        {
            if (Art.LightSwitch == null) yield break;
            var spots = UtilityPlan.SwitchSpots(Layout, Shell);
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                var room = Layout.Plan.Rooms.Find(r => r.Id == s.Room);
                var go = Place(Art.LightSwitch, $"LightSwitch_{i}", s.Position, Quaternion.LookRotation(s.Facing));
                if (go.TryGetComponent<LightSwitch>(out var sw)) sw.Setup(i, s.Room, room != null && room.Dark && !Layout.DarkRoomsDim);
                if (FrameBudget.Over) yield return true;
            }
        }

        /// <summary>The house's pipes, ducts and cables as one mesh (and the electric panels), the plan, its faces and the mesh a step each by the frame's budget.</summary>
        internal IEnumerable<bool> BuildUtilitiesSteps()
        {
            if (Art.ElectricPanel != null)
                foreach (var (at, facing) in UtilityPlan.PanelSpots(Layout, Shell)) Place(Art.ElectricPanel, "ElectricPanel", at, Quaternion.LookRotation(facing));
            var mats = Art.UtilityMaterials;
            if (Art.CityPiece == null || mats == null || mats.Length == 0) yield break;
            if (FrameBudget.Over) yield return true;
            // (planned and laid out on a worker thread: pure, and nothing of the plan or the shell changes meanwhile)
            int slots = System.Enum.GetValues(typeof(UtilitySlot)).Length;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>[slots];
            for (int i = 0; i < slots; i++) tris[i] = new List<int>();
            var (layout, shell) = (Layout, Shell);
            foreach (var step in FrameBudget.Await(System.Threading.Tasks.Task.Run(() =>
                     {
                         foreach (var p in UtilityPlan.Make(layout, shell)) UtilityPlan.AddFaces(p, verts, normals, uvs, tris);
                     }))) yield return step;
            if (verts.Count == 0) yield break;
            var mesh = new Mesh { name = "Utilities", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            var used = new List<Material>();
            var subs = new List<List<int>>();
            for (int i = 0; i < slots; i++)
                if (tris[i].Count > 0 && i < mats.Length && mats[i] != null) { used.Add(mats[i]); subs.Add(tris[i]); }
            mesh.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i, false);
            mesh.RecalculateTangents(); // (their surfaces have relief)
            mesh.RecalculateBounds();
            Meshes.Add(mesh);
            var go = Place(Art.CityPiece, "Utilities", Vector3.zero, Quaternion.identity);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = used.ToArray();
        }

        /// <summary>Every room's own reflections (RoomProbes): a picture, robots do not read it.</summary>
        internal IEnumerable<bool> BuildProbes()
        {
            if (Art.RoomProbe == null) yield break;
            foreach (var r in Layout.Rooms) // the room's own reflections (RoomProbes): a picture, robots do not read it
            {
                foreach (var (eye, centre, size) in RoomProbes.Boxes(Plan, r))
                    Place(Art.RoomProbe, $"Probe_{r.Id}", eye, Quaternion.identity).GetComponent<RoomProbe>().Setup(r.Id, eye, centre, size);
                if (FrameBudget.Over) yield return true;
            }
        }
    }
}
