using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    // LevelBuilder: what is fixed to the house — lamps and their range, staircases, the code safes' notes, switches,
    // the utilities (pipes, ducts, boxes).
    public sealed partial class LevelBuilder
    {
        /// <summary>The ceiling lamp prefab's reach (its Light's range).</summary>
        float LampRange => m_LampRangeCache ??= m_Art.RoomLight != null && m_Art.RoomLight.GetComponentInChildren<Light>(true) is { } l ? l.range : 9.5f;

        float? m_LampRangeCache;

        /// <summary>Ceiling lights of a room: about one per 70 m², spread over its floor (clear of stair holes), under its own ceiling.</summary>
        void BuildLights(PlanRoom r)
        {
            var mood = RoomLighting.MoodOf(m_Layout); // warm and soft, but for the hospital and the abandoned station
            int by = RoomLighting.LitBy(m_Plan, r); // (a gallery over the workshop's hall: the hall's light; its zone too — DangerZones.Galleries)
            var type = by != r.Id ? m_Plan.Rooms[by].Type : r.Type; // (another room only with a plan)
            var (color, intensity) = RoomLighting.For(type, r.Dark, m_Layout.DarkRoomsDim ? m_Layout.DimShare : 0f, mood);
            var (litColor, litIntensity) = RoomLighting.For(type, false, 0f, mood); // a light switch turns a dark room on
            var zone = r.Id == m_Layout.VaultRoom ? DangerZone.Green : m_Layout.ZoneOf(r.Id); // (the vault keeps its own light)
            if (m_Layout.Zones != null)
            {
                (color, intensity) = RoomLighting.ByZone(zone, color, intensity);
                (litColor, litIntensity) = RoomLighting.ByZone(zone, litColor, litIntensity);
            }
            bool dead = zone == DangerZone.Dead;
            float ceiling = LevelLayout.FloorY(r.Floor + r.Levels - 1) + LevelMetrics.WallHeight;
            var (extraRange, boost) = RoomLighting.TallRoom(r.Levels, LampRange); // an atrium: its floor lies storeys below the lamps
            int k = 0;
            foreach (var p in LevelGeometry.LightSpots(m_Layout, r))
            {
                var go = Place(m_Art.RoomLight, $"Light_{r.Id}_{k}", new Vector3(p.x, ceiling, p.y), Quaternion.identity);
                var lamp = go.GetComponent<RoomLight>();
                lamp.Init(color, intensity * boost, r.Flicker, r.Id * 3.7f + k * 1.9f, r.Id, dead || (r.Dark && !m_Layout.DarkRoomsDim), litColor, litIntensity * boost); // a dim room's lamps are on: its switch puts them out
                // (more lamps than one per 70 m²: the fill counts them as that many, it stands for the light the floor gets)
                if (boost > 1f) lamp.Tall(extraRange, boost, RoomLighting.TallCone(r), RoomLighting.LampArea(r) / 70f);
                k++;
            }
        }

        void BuildStair(Stair s)
        {
            var (mirrored, yaw) = StairGeometry.Placement(s.Corner, s.Flip);
            var prefab = s.Stacked && m_Art.StairsStacked != null ? (mirrored ? m_Art.StairsStackedMirrored : m_Art.StairsStacked)
                : mirrored ? m_Art.StairsMirrored : m_Art.Stairs;
            var go = Place(prefab, $"Stairs_{s.Floor}", StairGeometry.Origin(s), Quaternion.Euler(0f, yaw, 0f));
            // the look: one per staircase shaft (the same on every floor), from the house seed
            if (go.TryGetComponent<StairLook>(out var look))
                look.Configure(LevelRandom.Mix(m_Layout.Seed, Salt.StairLooks, Mathf.RoundToInt(s.Origin.x * 4f) * 1009 + Mathf.RoundToInt(s.Origin.y * 4f)));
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
        void BuildCodeNotes()
        {
            if (m_Art.CodeNote == null || m_Layout.CodeSafes.Count == 0) return;
            Physics.SyncTransforms(); // (the props were just placed)
            foreach (var c in m_Layout.CodeSafes)
            {
                // the upward-facing surface nearest the spot's height, above or below it: the ray used to start 6 cm over the
                // spot and reach 40 cm — a top higher than the planned one began inside the piece (not hit), a lower one was
                // out of reach, and the note hung in the air (play of P46, 2026-12-05)
                var at = c.Note;
                int n = Physics.RaycastNonAlloc(c.Note + Vector3.up * NoteSearch, Vector3.down, s_NoteHits, NoteSearch * 2f + 1.2f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.PositiveInfinity;
                for (int i = 0; i < n; i++)
                {
                    var h = s_NoteHits[i];
                    float off = Mathf.Abs(h.point.y - c.Note.y);
                    if (h.normal.y > 0.7f && off < best) { best = off; at = h.point + Vector3.up * 0.001f; }
                }
                var go = Place(m_Art.CodeNote, $"CodeNote_{c.Prop}", at, Quaternion.Euler(0f, c.NoteYaw, 0f));
                if (go.TryGetComponent<CodeNote>(out var note)) note.Show(Items.CodeLock.Text(c.Alphabet, c.Code));
            }
        }

        void BuildSwitches()
        {
            if (m_Art.LightSwitch == null) return;
            var spots = UtilityPlan.SwitchSpots(m_Layout, Shell);
            for (int i = 0; i < spots.Count; i++)
            {
                var s = spots[i];
                var room = m_Layout.Plan.Rooms.Find(r => r.Id == s.Room);
                var go = Place(m_Art.LightSwitch, $"LightSwitch_{i}", s.Position, Quaternion.LookRotation(s.Facing));
                if (go.TryGetComponent<LightSwitch>(out var sw)) sw.Setup(i, s.Room, room != null && room.Dark && !m_Layout.DarkRoomsDim);
            }
        }

        void BuildUtilities()
        {
            if (m_Art.ElectricPanel != null)
                foreach (var (at, facing) in UtilityPlan.PanelSpots(m_Layout, Shell)) Place(m_Art.ElectricPanel, "ElectricPanel", at, Quaternion.LookRotation(facing));
            var mats = m_Art.UtilityMaterials;
            if (m_Art.CityPiece == null || mats == null || mats.Length == 0) return;
            var parts = UtilityPlan.Make(m_Layout, Shell);
            if (parts.Count == 0) return;
            int slots = System.Enum.GetValues(typeof(UtilitySlot)).Length;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>[slots];
            for (int i = 0; i < slots; i++) tris[i] = new List<int>();
            foreach (var p in parts) UtilityPlan.AddFaces(p, verts, normals, uvs, tris);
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
            var go = Place(m_Art.CityPiece, "Utilities", Vector3.zero, Quaternion.identity);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterials = used.ToArray();
        }
    }
}
